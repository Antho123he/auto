using GorillaLocomotion;
using GorillaBranchMod.Classes;
using HarmonyLib;
using UnityEngine;

namespace GorillaBranchMod.Patches;

public static class HarmonyPatches
{
    [HarmonyPatch(typeof(GTPlayer))]
    public static class BranchPatch
    {
        [HarmonyPatch("Awake", MethodType.Normal)]
        [HarmonyPostfix]
        private static void AwakePatch(GTPlayer __instance)
        {
            Plugin.LogStatic("Player spawned, initializing MoCap pipeline...");

            // Spawn in dependency order.
            // BranchHandler + BranchAnimator: read GT player state
            new GameObject("BranchHandler").AddComponent<BranchHandler>();
            new GameObject("BranchAnimator").AddComponent<BranchAnimator>();

            // MotionCaptureService also AddComponent<MotionBuffer> to itself
            // — do NOT spawn a separate MotionBuffer GO or we get two singletons.
            new GameObject("MotionCaptureService").AddComponent<MotionCaptureService>();

            // AnimationGenerator: loads existing clips from disk, needs MotionBuffer
            new GameObject("AnimationGenerator").AddComponent<AnimationGenerator>();

            // GapDetector: compares live motion vs. library → triggers generation
            new GameObject("GapDetector").AddComponent<GapDetector>();

            // AnimationInjector: plays generated clips on a bot avatar
            new GameObject("AnimationInjector").AddComponent<AnimationInjector>();

            Plugin.LogStatic("All MoCap pipeline systems initialized!");
        }
    }

    private static HarmonyLib.Harmony? _harmonyInstance;

    private static HarmonyLib.Harmony HarmonyInstance
    {
        get
        {
            _harmonyInstance ??= new HarmonyLib.Harmony(Constants.Guid);
            return _harmonyInstance;
        }
    }

    public static void Patch()
    {
        HarmonyInstance.PatchAll();
    }

    public static void Unpatch()
    {
        HarmonyInstance.UnpatchSelf();
    }
}
