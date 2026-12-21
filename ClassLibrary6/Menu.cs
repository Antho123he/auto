using System;
using GorillaLocomotion;
using HarmonyLib;
using UnityEngine;

namespace StupidTemplate.Patches;

public class Menu
{
	private static Harmony? harmony;

	public static void ApplyHarmonyPatches()
	{
		if (harmony != null) return;
		harmony = new Harmony("com.Tracker.fys.contact-strokes");
		harmony.Patch(AccessTools.Method(typeof(GTPlayer), "LateUpdate"),
			prefix: new HarmonyMethod(typeof(Menu), nameof(BeforeLocomotion)),
			postfix: new HarmonyMethod(typeof(Menu), nameof(AfterLocomotion)));
		// LateUpdate moves the rig before FirstIteration reads a child controller.
		// Reapply world-space hand inputs at consumption, not only at frame entry.
		harmony.Patch(AccessTools.Method(typeof(GTPlayer.HandState), "FirstIteration"),
			prefix: new HarmonyMethod(typeof(Menu), nameof(BeforeHandIteration)));
		// Body translation moves child controllers again before the second cast.
		harmony.Patch(AccessTools.Method(typeof(GTPlayer.HandState), "FinalizeHandPosition"),
			prefix: new HarmonyMethod(typeof(Menu), nameof(BeforeHandFinalize)));
		// FixedUpdate saw XR input, not this frame's controlled palm. Re-run the
		// native validity/distance/raycast check before it clears contact in LateUpdate.
		try
		{
			var stuckMethod = AccessTools.Method(typeof(GTPlayer), "StuckHandsCheckLateUpdate") ?? AccessTools.Method(typeof(GTPlayer), "stuckHandsCheckLateUpdate");
			if (stuckMethod != null)
				harmony.Patch(stuckMethod, prefix: new HarmonyMethod(typeof(Menu), nameof(BeforeStuckHandsCheck)));
		}
		catch (Exception e) { Debug.LogException(e); }
		// PC mode has no controllers: tell the game both hands are tracked so hand contact is not ignored.
		try
		{
			var handler = AccessTools.TypeByName("ConnectedControllerHandler");
			if (handler != null)
				foreach (var getter in new[] { "get_RightValid", "get_LeftValid", "get_rightValid", "get_leftValid" })
				{
					var mi = AccessTools.Method(handler, getter);
					if (mi != null) harmony.Patch(mi, postfix: new HarmonyMethod(typeof(Menu), nameof(ForceHandsTracked)));
				}
		}
		catch (Exception e) { Debug.LogException(e); }
	}

	private static void ForceHandsTracked(ref bool __result)
	{
		if (DesktopControl.Enabled) __result = true;
	}

	public static void RemoveHarmonyPatches()
	{
		harmony?.UnpatchSelf();
		harmony = null;
	}

	private static void BeforeHandIteration(GTPlayer.HandState __instance)
	{
		HarmonyPatches.ApplySolverHandCommand(__instance.controllerTransform);
	}

	private static void BeforeHandFinalize(GTPlayer.HandState __instance)
	{
		HarmonyPatches.FinalizeSolverHandCommand(__instance.controllerTransform);
	}

	private static void BeforeStuckHandsCheck(GTPlayer __instance)
	{
		if (__instance == GTPlayer.Instance) HarmonyPatches.RecheckControlledHandStuckState();
	}

	private static void AfterLocomotion(GTPlayer __instance)
	{
		if (__instance != GTPlayer.Instance) return;
		try { HarmonyPatches.ObserveContactResult(); }
		catch (Exception error)
		{
			HarmonyPatches.RecordLocomotionException(error);
			Debug.LogException(error);
		}
	}

	private static void BeforeLocomotion(GTPlayer __instance)
	{
		if (__instance != GTPlayer.Instance) return;
		try
		{
			DesktopControl.PressAutoButton();
			HarmonyPatches.BeginHandCommandFrame();
			HarmonyPatches.AutoBranch();
		}
		catch (Exception error)
		{
			HarmonyPatches.RecordLocomotionException(error);
			// Don't silently leave a stale planted hand after an error.
			HarmonyPatches.isBranchSwinging = false;
			HarmonyPatches.ResetContactStrokes();
			HarmonyPatches.handSmoothingInitialized = false;
			Debug.LogException(error);
		}
	}
}
