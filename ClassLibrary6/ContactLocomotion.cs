using System.Reflection;
using GorillaLocomotion;
using UnityEngine;

namespace StupidTemplate.Patches;

public partial class HarmonyPatches
{
	private static Collider? branchSwingCollider;
	private static Vector3 branchLaunchDirection;
	private static Vector3 branchRecoveryStart;
	private static Vector3 branchCatchPoint;
	private static Vector3 branchCatchNormal;
	private static Collider? branchCatchCollider;
	private static Vector3 lockedBranchTarget;
	private static float branchPushElapsed;
	private static float branchLostContactTime;
	private static bool branchReleasing;
	private static bool directBranchHit;
	// Deliberately survives B/branch toggles and stroke resets: those are not
	// new collisions and must never rearm a planted launch.
	private static ContactStroke.BranchAssistLatch branchAssistLatch;
	private static float nextDirectBranchRetry;
	private static Vector3 failedDirectGaze;
	private static float branchReleaseTime;
	private static float lockedTargetTime;
	private static float nextRescueScan;
	private static Vector3 contactTravelIntent;
	private static bool contactTransferPush;
	private static Collider? transitionContactCollider;
	private static bool transitionContactIsWall;
	private static bool transitionContactRight;
	private static Vector3 transitionContactPoint;
	private static Vector3 transitionContactNormal;
	private static Collider? transitionSupportCollider;
	private static Vector3 transitionSupportPoint;
	private static Vector3 transitionSupportNormal;
	private static Vector3 transitionTravel;
	private static float transitionLostContactTime;
	private static Collider? wallStrokeCollider;
	private static Collider? doubleWallLeft, doubleWallRight;
	private static bool wallActiveRight = true;
	private static float wallPushElapsed;
	private static float wallPhaseTime;
	private static bool wallRecovering;
	private static bool wallHadContact;
	private static Vector3 wallRecoveryStart;
	private static Vector3 wallRecoveryNormal;
	public static string contactMotionNotice = "Contact controller ready";

	private struct SolverHandCommand
	{
		public bool valid;
		public Vector3 palm;
		public Quaternion rotation;
		public Vector3 intent;
		public bool transfer;
		public bool trackingSupport;
		public bool consumed;
		public Vector3 consumedPalm;
	}
	private static SolverHandCommand rightSolverCommand, leftSolverCommand;
	private static Vector3 observedContactVelocity;
	private static float stalledContactTime;
	private static bool strokeCommanded;
	private static Collider? branchWrapCollider;
	private static Vector3 branchWrapTop, branchWrapNormal, branchWrapOutside, branchWrapAbove, branchWrapRise;
	private static bool branchWrapRight, branchWrapSupportRight;
	private static int branchWrapPhase;
	private static float branchWrapStart;
	private static float branchSteerScanTime;
	private static Vector3 branchPushGaze;
	private static int blockedHandCommands;
	private static Vector3 wallPushStart;
	private static float wallNoTravelTime;
	private struct BranchCatchPlan
	{
		public Collider collider;
		public Vector3 node, point, normal, palm, arrival, launch;
		public float flight;
	}
	private static BranchCatchPlan plannedBranchCatch;
	private static readonly Vector3[] branchCandidates = new Vector3[8];
	private static readonly float[] branchCandidateScores = new float[8];
	private static float branchCatchDeadline;
	private static bool HasReleasedBranchCatch => plannedBranchCatch.collider != null && branchCatchDeadline > 0f;
	// Written on every release path, even when no catch could be planned. While this
	// window is open the airborne controller owns flight and runs its rescue scan, so
	// a direct hit or a cleared plan can never drop the player with neutral arms.
	private const float AirborneRescueWindow = 1.9f;
	private static float airborneRescueUntil;
	/// <summary>True while a branch stroke, direct hit, committed release or rescue flight owns the body.</summary>
	public static bool IsBranchRecoveryLocked => directBranchHit || isBranchSwinging || HasReleasedBranchCatch || Time.time < airborneRescueUntil;
	private static Vector3 doubleWallAxis;
	private static readonly Collider[] branchGeometryBuffer = new Collider[48];
	private static float nextBranchPlanRetry;
	private static Vector3 lastBranchPlanGaze;
	private static float nextBranchLaunchSolve;
	private static bool autoContactActive;
	private static Collider? settlingBranchCollider;
	private static Vector3 settlingBranchPoint;
	private static bool settlingBranchRight;
	private static float branchSupportElapsed;
	private static Collider? idleBranchCollider;
	private static Vector3 idleBranchRig, idleBranchPoint;
	private static bool idleBranchRight, branchIdleReleasing;
	private static float branchIdleElapsed, branchIdleReleaseUntil;
	private static Vector3 branchStrokeVelocity;
	private static Vector3 observedDepartureVelocity;
	private static bool departureSampleValid;
	private static Vector3 commandFrameRig, lastSolvedRig, supportRigDrift;
	private static bool solvedRigValid;
	// The native solver turns palm motion RELATIVE to the rig into body speed. A world-fixed
	// stroke target loses that motion as the player accelerates, so a full-arm pull gave back
	// almost nothing and scaling rose only until the palm stopped travelling. Strokes add this
	// frame's rig translation so the palm keeps its whole sweep in body space.
	private static Vector3 strokeBodyDelta, strokeBodyPrevious;
	private static bool strokeBodyValid;
	private static float nextAutomaticWoodScan;
	private static Collider? automaticWoodCollider;
	private static Vector3 automaticWoodPoint, automaticWoodNormal;
	private static bool automaticWoodRight;
	private static float automaticWoodStarted;
	private static Collider? failedWoodCollider;
	private static Vector3 failedWoodPoint;
	private static float failedWoodUntil;
	private static bool branchNeedsReplant;
	private static float branchReplantStarted;
	private static float nextBranchReplantScan;
	private static Vector3 branchReplantPoint, branchReplantNormal;
	private static bool branchReplantTargetValid;
	private static bool branchReplantSupportRight;
	private static Collider? releasedWoodCollider;
	private static Vector3 releasedWoodPoint;
	private static float releasedWoodUntil;
	private static bool groundBranchLaunchPending;
	private static Vector3 groundBranchDestination;
	private static float groundBranchLaunchStarted;
	private static Collider? landedBranchCollider;
	private static Vector3 landedBranchPoint;
	private static float landedBranchTime;
	private static float nextBranchSupportScan;
	private static Collider? reachableHandoffCollider, failedHandoffCollider;
	private static Vector3 reachableHandoffPoint, failedHandoffPoint;
	private static float reachableHandoffStarted, failedHandoffUntil;
	private static float nextWallObstacleScan, wallObstaclePace = 1f, nextWallManeuverRetry;
	private static float doubleWallCycleTimer;
	private static ContactStroke.DoubleWallStyle activeDoubleWallStyle = ContactStroke.DoubleWallStyle.Elevator;
	// Unknown's DC Branch Mod state: hit off branch -> hit threshold -> extend out -> freeze -> smooth return -> re-DC for both controllerTransforms
	private static Vector3 dcPrevLeftHandPos, dcPrevRightHandPos;
	private static Vector3 dcPrevLeftHandVel, dcPrevRightHandVel;
	private static bool dcPrevLeftInRearCone, dcPrevRightInRearCone;
	private static bool dcLeftHandActive, dcRightHandActive;
	private static float dcLeftHandStartTime, dcRightHandStartTime;
	private static Vector3 dcLeftStartLocalPos, dcRightStartLocalPos;
	private static Vector3 dcLeftTargetLocalPos, dcRightTargetLocalPos;
	private static Vector3 dcSmoothedLeftPalm, dcSmoothedRightPalm;
	private static Quaternion dcSmoothedLeftRot = Quaternion.identity, dcSmoothedRightRot = Quaternion.identity;
	private static ContactStroke.DcBranchPhase dcLeftPhase, dcRightPhase;
	// 2nd-order muscle spring state so DC extensions have real arm mass instead of teleport-lerp
	private static Vector3 dcLeftSpringVel, dcRightSpringVel;
	// Body motion the hand must inherit: smoothing in world space pins a falling player's
	// controller in place, because the stored palm never follows the rig downward.
	private static Vector3 dcLastRigPos, dcRigDelta;
	private static bool dcHasLastRig;
	private static bool dcLeftArmedAfterHit, dcRightArmedAfterHit;
	private static float dcLeftLastHitTime, dcRightLastHitTime;
	private static bool dcTrackingInitialized;
	private static Collider? wallManeuverSource;
	private static RaycastHit wallManeuverPlant;
	private static bool wallManeuverSupportRight, wallManeuverPushing;
	private static float wallManeuverStarted, wallManeuverPushStarted;
	private static Vector3 wallManeuverTravel, wallManeuverHeadStart;
	// Human branch motor layer: per-stroke motor plan, AR(1) cadence, and per-hand limb/wrist filters.
	private static HumanBranchMotion.StrokeSample branchStrokeSample;
	private static bool branchStrokeSampled;
	private static int branchStrokeCounter;
	private static float branchCadenceAr;
	private static bool humanHandDriveLeftValid, humanHandDriveRightValid;
	private static Vector3 humanHandDriveLeftVel, humanHandDriveRightVel;
	private static Vector3 humanHandDriveLeftTarget, humanHandDriveRightTarget;
	private static Vector3 humanHandDriveLeftPos, humanHandDriveRightPos;
	private static bool humanWristValidLeft, humanWristValidRight;
	private static Vector3 humanWristAngVelLeft, humanWristAngVelRight;
	private static Quaternion humanWristRotLeft = Quaternion.identity, humanWristRotRight = Quaternion.identity;
	private static Quaternion humanWristTargetLeft = Quaternion.identity, humanWristTargetRight = Quaternion.identity;
	private static bool branchPlacementRight, branchPlacementLeft;
	private static float humanHandDriveOffDwellLeft, humanHandDriveOffDwellRight;
	private static float branchGazeCancelTime;
	private static readonly MethodInfo? NativeScaleAdjustment = typeof(GTPlayer).GetMethod("ApplyNativeScaleAdjustment", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
	private static readonly MethodInfo? NativeExtraVelocity = typeof(GTPlayer).GetMethod("ExtraVelMultiplier", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
	private static readonly MethodInfo? NativeExtraVelMax = typeof(GTPlayer).GetMethod("ExtraVelMaxMultiplier", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
	private static readonly FieldInfo? NativeMaxJumpSpeedField = typeof(GTPlayer).GetField("maxJumpSpeed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
	private static readonly PropertyInfo? NativeSiJumpMultiplierProperty = typeof(GTPlayer).GetProperty("siJumpMultiplier", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
	private static readonly System.Type? NativeControllerTracking = typeof(GTPlayer).Assembly.GetType("ConnectedControllerHandler");
	private static readonly PropertyInfo? NativeControllerInstance = NativeControllerTracking?.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
	private static readonly PropertyInfo? NativeRightTracked = NativeControllerTracking?.GetProperty("RightValid", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
	private static readonly PropertyInfo? NativeLeftTracked = NativeControllerTracking?.GetProperty("LeftValid", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
	private static readonly MethodInfo? NativeStuckHandsCheck = typeof(GTPlayer).GetMethod("stuckHandsCheckFixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.IgnoreCase);

	public static void BeginHandCommandFrame()
	{
		rightSolverCommand.valid = leftSolverCommand.valid = false;
		rightSolverCommand.consumed = leftSolverCommand.consumed = false;
		strokeCommanded = false;
		blockedHandCommands = 0;
		BeginDiagnosticCommands();
		bool active = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
		if (active && !autoContactActive)
		{
			ResetContactStrokes();
			isBranchSwinging = false;
			targetedNextBranch = Vector3.zero;
			branchVaultCooldown = 0f;
			lastSwungTarget = Vector3.zero;
			lastSwungTimestamp = float.NegativeInfinity;
		}
		autoContactActive = active;
		if (GTPlayer.Instance != null)
		{
			commandFrameRig = GTPlayer.Instance.transform.position;
			supportRigDrift = solvedRigValid ? commandFrameRig - lastSolvedRig : Vector3.zero;
			float liveScale = GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f;
			Vector3 bodyStep = strokeBodyValid ? commandFrameRig - strokeBodyPrevious : Vector3.zero;
			// A respawn or teleport is not a stroke: discard implausible frame travel.
			strokeBodyDelta = bodyStep.sqrMagnitude > 0.25f * liveScale * liveScale ? Vector3.zero : bodyStep;
			strokeBodyPrevious = commandFrameRig;
			strokeBodyValid = true;
		}
	}

	public static void ApplySolverHandCommand(Transform controller)
	{
		if (GTPlayer.Instance == null || controller == null || ControllerInputPoller.instance == null
			|| !ControllerInputPoller.instance.rightControllerSecondaryButton) return;
		bool right = controller == GTPlayer.Instance.RightHand.controllerTransform;
		if (!right && controller != GTPlayer.Instance.LeftHand.controllerTransform) return;
		SolverHandCommand command = right ? rightSolverCommand : leftSolverCommand;
		if (!command.valid) return;
		float scale = GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f;
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		bool solverContact = hand.isColliding || hand.wasColliding;
		bool branchDrive = right ? branchPlacementRight : branchPlacementLeft;
		bool diagnosticBlocked = false;
		Vector3 diagnosticResolved = hand.GetLastPosition();
		Vector3 palm = solverContact && !ContactStroke.IsWithdrawal(hand.GetLastPosition(), command.palm, hand.lastHitInfo.normal, scale)
			? ContactStroke.ReachLimitedStroke(hand.GetLastPosition(), command.palm, head, GetHandReach(right, scale))
			: ContactStroke.ClampReach(command.palm, head, GetHandReach(right, scale));
		if (solverContact && hand.lastHitInfo.collider != null)
		{
			Vector3 resolved = hand.GetLastPosition();
			Vector3 normal = hand.lastHitInfo.normal.normalized;
			bool wall = !command.transfer && (Mathf.Abs(normal.y) < 0.35f
				|| wallStrokeCollider != null && Mathf.Abs(normal.y) < 0.7f
				|| doubleWallLeft != null || doubleWallRight != null);
			float tolerance = ContactStroke.ContactCompression(PalmRadius(scale), scale);
			if (!ContactStroke.IsWithdrawal(resolved, palm, normal, scale)
				&& !ContactStroke.IsSafeContactTarget(resolved, palm, normal, command.intent, wall, tolerance))
			{
				blockedHandCommands++;
				diagnosticBlocked = true;
				// Refusing a branch command must not itself discard reachable support,
				// EXCEPT when the command was intentionally withdrawing/releasing off the wood.
				Vector3 hold = ContactStroke.HoldContactTarget(resolved, normal, PalmRadius(scale), scale);
				bool retainBranch = !command.trackingSupport && Vector3.Dot(palm - resolved, normal) <= 0.01f * scale
					&& hand.isColliding && IsBranchSurface(hand.lastHitInfo.collider, hand.lastHitInfo.point, scale)
					&& Vector3.Distance(head, hold) <= GetHandReach(right, scale);
				palm = retainBranch ? hold
					: ContactStroke.SafeRelease(resolved, normal, head, GetHandReach(right, scale), RecoveryClearance(scale));
			}
		}
		Vector3 trackingOffset = Vector3.zero;
		if (command.trackingSupport && solverContact && hand.lastHitInfo.collider != null)
		{
			// Keep the native rig-follow component for an idle support. Deliberate
			// strokes/releases stay fixed-world and still use the intent guard above.
			Vector3 drift = supportRigDrift + GTPlayer.Instance.transform.position - commandFrameRig;
			Vector3 tracked = ContactStroke.ClampReach(ContactStroke.SupportContactTarget(hand.GetLastPosition(),
				hand.lastHitInfo.normal, drift, PalmRadius(scale), scale, Time.deltaTime), head, GetHandReach(right, scale));
			trackingOffset = tracked - palm;
			palm = tracked;
		}
		NoteDiagnosticConsumption(right, diagnosticResolved, palm, diagnosticBlocked, trackingOffset);
		if (tagFlickActiveThisFrame && right == tagFlickRightArm && !solverContact)
		{
			palm = ContactStroke.ClampReach(tagFlickWorldPos, head, GetHandReach(right, scale));
			command.rotation = tagFlickWorldRot;
		}
		if (enableDcBranch && !solverContact && !command.transfer && (right ? dcRightHandActive : dcLeftHandActive))
		{
			float elapsed = Time.time - (right ? dcRightHandStartTime : dcLeftHandStartTime);
			Vector3 dcStartWorld = GTPlayer.Instance.transform.TransformPoint(right ? dcRightStartLocalPos : dcLeftStartLocalPos);
			Vector3 dcWorldTarget = GTPlayer.Instance.transform.TransformPoint(right ? dcRightTargetLocalPos : dcLeftTargetLocalPos);
			float extDur = Mathf.Clamp(dcDuration * 0.35f, 0.045f, 0.14f);
			float frzDur = Mathf.Max(0.04f, dcDuration);
			float retDur = Mathf.Clamp(dcDuration * 0.65f, 0.09f, 0.24f);
			Vector3 cyclePalm = ContactStroke.EvaluateDcBranchCyclePose(elapsed, extDur, frzDur, retDur,
				dcStartWorld, dcWorldTarget, palm, head, GetHandReach(right, scale), out var phase);
			if (right) dcRightPhase = phase;
			else dcLeftPhase = phase;
			if (phase != ContactStroke.DcBranchPhase.Idle)
			{
				Vector3 prevSmoothed = right ? dcSmoothedRightPalm : dcSmoothedLeftPalm;
				if (prevSmoothed == Vector3.zero)
				{
					prevSmoothed = palm;
					if (right) dcRightSpringVel = Vector3.zero; else dcLeftSpringVel = Vector3.zero;
				}
				// Carry the stored pose with the body first, so a fall or jump moves the arm with
				// the player instead of leaving the controller hanging in world space.
				prevSmoothed += dcRigDelta;
				float reach = GetHandReach(right, scale) * 0.94f;
				// Second-order muscle spring: real arm mass/tendon elasticity instead of an instant lerp, so
				// the extension accelerates and settles like a limb instead of snapping between keyframes.
				float omega = phase == ContactStroke.DcBranchPhase.Frozen ? 26f
					: phase == ContactStroke.DcBranchPhase.Extending ? 19f : 16f;
				Vector3 springVel = right ? dcRightSpringVel : dcLeftSpringVel;
				Vector3 sprung = ContactStroke.StepHumanMuscleSpring(prevSmoothed, ref springVel, cyclePalm, head, reach, omega, Time.deltaTime);
				if (right) dcRightSpringVel = springVel; else dcLeftSpringVel = springVel;
				// Physiological micro-tremor: a frozen arm still breathes and shakes slightly; nobody holds
				// a controller perfectly still. Damped hard during the freeze so it reads as tension, not noise.
				float tremorAmp = (phase == ContactStroke.DcBranchPhase.Frozen ? 0.32f : 1f) * ContactStroke.HumanMotionVariance;
				palm = ContactStroke.ClampReach(sprung + ContactStroke.HumanPhysiologicalTremorOffset(Time.time, right, tremorAmp, scale), head, reach);
				float cyclePhase = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, extDur + frzDur + retDur));
				// Wrist life: the hand naturally pronates rolling out on the extend, holds, then
				// supinates over the return so the palm leads the arm instead of pointing rigidly forward.
				Vector3 handDir = palm - head;
				if (handDir.sqrMagnitude < 0.0001f) handDir = command.rotation * Vector3.forward;
				Vector3 look = handDir.normalized;
				Vector3 upRef = Vector3.ProjectOnPlane(Vector3.up, look);
				if (upRef.sqrMagnitude < 0.01f) upRef = command.rotation * Vector3.up;
				Quaternion naturalRot = Quaternion.LookRotation(look, upRef.normalized);
				float roll = (right ? 1f : -1f) * Mathf.Lerp(-14f, 16f, cyclePhase)
					* (phase == ContactStroke.DcBranchPhase.Returning ? -0.7f : 1f);
				Quaternion wristRot = ContactStroke.HumanWristBiomechanics ? naturalRot * Quaternion.Euler(0f, 0f, roll) : command.rotation;
				Quaternion prevRot = right ? dcSmoothedRightRot : dcSmoothedLeftRot;
				command.rotation = Quaternion.Slerp(prevRot, wristRot,
					1f - Mathf.Exp(-(phase == ContactStroke.DcBranchPhase.Frozen ? 19f : 13f) * Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f)));
				if (right) { dcSmoothedRightPalm = palm; dcSmoothedRightRot = command.rotation; }
				else { dcSmoothedLeftPalm = palm; dcSmoothedLeftRot = command.rotation; }
			}
			else
			{
				if (right) { dcRightHandActive = false; dcRightSpringVel = Vector3.zero; }
				else { dcLeftHandActive = false; dcLeftSpringVel = Vector3.zero; }
			}
		}
		else if (enableDcBranch && !branchDrive)
		{
			// Between DC cycles the hand is a free limb: light spring inertia plus the same
			// physiological tremor, so hitting off a branch and re-arming never looks pinned.
			Vector3 prevSmoothed = right ? dcSmoothedRightPalm : dcSmoothedLeftPalm;
			if (prevSmoothed == Vector3.zero || solverContact)
			{
				prevSmoothed = palm;
				if (right) dcRightSpringVel = Vector3.zero; else dcLeftSpringVel = Vector3.zero;
			}
			else
			{
				// Free limb still rides the rig: same body-follow correction as the active cycle.
				prevSmoothed += dcRigDelta;
				float reach = GetHandReach(right, scale);
				Vector3 springVel = right ? dcRightSpringVel : dcLeftSpringVel;
				Vector3 sprung = ContactStroke.StepHumanMuscleSpring(prevSmoothed, ref springVel, palm, head, reach, 13f, Time.deltaTime);
				if (right) dcRightSpringVel = springVel; else dcLeftSpringVel = springVel;
				palm = ContactStroke.ClampReach(sprung + ContactStroke.HumanPhysiologicalTremorOffset(Time.time, right,
					0.55f * ContactStroke.HumanMotionVariance, scale), head, reach);
			}
			Quaternion prevRot = right ? dcSmoothedRightRot : dcSmoothedLeftRot;
			command.rotation = Quaternion.Slerp(prevRot, command.rotation, 1f - Mathf.Exp(-20f * Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f)));
			if (right) { dcSmoothedRightPalm = palm; dcSmoothedRightRot = command.rotation; }
			else { dcSmoothedLeftPalm = palm; dcSmoothedLeftRot = command.rotation; }
		}
		if (!branchDrive)
		{
			float offDt = Mathf.Clamp(Time.deltaTime, 0f, 0.04f);
			if (right) humanHandDriveOffDwellRight = Mathf.Min(0.5f, humanHandDriveOffDwellRight + offDt);
			else humanHandDriveOffDwellLeft = Mathf.Min(0.5f, humanHandDriveOffDwellLeft + offDt);
		}
		if (branchDrive)
		{
			// Live branch mode runs the human limb layer regardless of the DC menu toggle.
			// Velocity feed-forward keeps a steady sweep at full speed; a step in the motor
			// command resolves as a real arm with bounded speed, acceleration and reach.
			float hdt = Mathf.Clamp(Time.deltaTime, 0.0005f, 0.04f);
			Vector3 targetPalm = palm;
			Vector3 prevPos = right ? humanHandDriveRightPos : humanHandDriveLeftPos;
			Vector3 prevTarget = right ? humanHandDriveRightTarget : humanHandDriveLeftTarget;
			Vector3 driveVel = right ? humanHandDriveRightVel : humanHandDriveLeftVel;
			bool driveValid = right ? humanHandDriveRightValid : humanHandDriveLeftValid;
			float offDwell = right ? humanHandDriveOffDwellRight : humanHandDriveOffDwellLeft;
			// branchPlacement* toggles with native contact inside one swing; a reset on that toggle
			// re-seeds prevPos=targetPalm and freezes the palm for a frame. Only a real off-dwell
			// (or no live stroke) resets the spring.
			if (!driveValid || offDwell >= 0.10f || !isBranchSwinging)
			{
				prevPos = targetPalm; prevTarget = targetPalm; driveVel = Vector3.zero;
			}
			if (right) humanHandDriveOffDwellRight = 0f; else humanHandDriveOffDwellLeft = 0f;
			float reach = GetHandReach(right, scale);
			float omega = command.transfer ? 30f : 21f;
			float driveSpeed = Mathf.Clamp(15.6f * Mathf.Clamp(armSpeed, 1f, 1.5f) * scale, 6.5f, 16.5f);
			float driveAccel = (command.transfer ? 1200f : 380f) * scale;
			Vector3 driven = HumanBranchMotion.StepHumanHandDrive(prevPos, prevTarget, ref driveVel, targetPalm,
				head, reach, omega, driveSpeed, driveAccel, hdt);
			Vector3 drivePos = driven; // pre-tremor position feeds the spring so it never integrates its own noise
			float tremorAmp = (command.transfer ? 0.8f : 0.55f) * ContactStroke.HumanMotionVariance;
			driven = ContactStroke.ClampReach(driven + ContactStroke.HumanPhysiologicalTremorOffset(Time.time, right, tremorAmp, scale), head, reach);
			if (solverContact && hand.isColliding && hand.lastHitInfo.collider != null && !command.transfer && command.trackingSupport)
			{
				// Idle branch hold: never drift past the safe envelope around the native-resolved palm.
				Vector3 resolved = hand.GetLastPosition();
				Vector3 normal = hand.lastHitInfo.normal.normalized;
				float tolerance = ContactStroke.ContactCompression(PalmRadius(scale), scale);
				if (!ContactStroke.IsWithdrawal(resolved, driven, normal, scale)
					&& !ContactStroke.IsSafeContactTarget(resolved, driven, normal, command.intent, false, tolerance))
					driven = ContactStroke.HoldContactTarget(resolved, normal, PalmRadius(scale), scale);
			}
			palm = driven;
			Quaternion prevWrist = right ? humanWristRotRight : humanWristRotLeft;
			Quaternion prevWristTarget = right ? humanWristTargetRight : humanWristTargetLeft;
			Vector3 wristVel = right ? humanWristAngVelRight : humanWristAngVelLeft;
			bool wristValid = right ? humanWristValidRight : humanWristValidLeft;
			Quaternion targetRot = command.rotation;
			if (!wristValid) { prevWrist = targetRot; prevWristTarget = targetRot; wristVel = Vector3.zero; }
			Quaternion drivenRot = HumanBranchMotion.StepHumanWristRotationTracked(prevWrist, ref wristVel, prevWristTarget,
				targetRot, 24f, 1080f, hdt);
			command.rotation = drivenRot;
			if (right)
			{
				humanHandDriveRightPos = drivePos; humanHandDriveRightTarget = targetPalm; humanHandDriveRightVel = driveVel; humanHandDriveRightValid = true;
				humanWristRotRight = drivenRot; humanWristTargetRight = targetRot; humanWristAngVelRight = wristVel; humanWristValidRight = true;
			}
			else
			{
				humanHandDriveLeftPos = drivePos; humanHandDriveLeftTarget = targetPalm; humanHandDriveLeftVel = driveVel; humanHandDriveLeftValid = true;
				humanWristRotLeft = drivenRot; humanWristTargetLeft = targetRot; humanWristAngVelLeft = wristVel; humanWristValidLeft = true;
			}
		}
		controller.rotation = command.rotation;
		controller.position = ContactStroke.SolverControllerPosition(palm, command.rotation, hand.handOffset, scale);
		command.consumed = true;
		command.consumedPalm = palm;
		if (right) rightSolverCommand = command;
		else leftSolverCommand = command;
	}

	public static void FinalizeSolverHandCommand(Transform controller)
	{
		if (GTPlayer.Instance == null || controller == null || !autoContactActive) return;
		bool right = controller == GTPlayer.Instance.RightHand.controllerTransform;
		if (!right && controller != GTPlayer.Instance.LeftHand.controllerTransform) return;
		SolverHandCommand command = right ? rightSolverCommand : leftSolverCommand;
		if (!command.valid || !command.consumed) return;
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		float scale = GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f;
		// Replay the SAME safety-checked world palm, not another stroke or drift
		// addition. Finalization must not see the child controller's body translation.
		controller.rotation = command.rotation;
		controller.position = ContactStroke.SolverControllerPosition(command.consumedPalm, command.rotation, hand.handOffset, scale);
	}

	public static void RecheckControlledHandStuckState()
	{
		if (!autoContactActive || GTPlayer.Instance == null || NativeStuckHandsCheck == null
			|| !(rightSolverCommand.valid && rightSolverCommand.consumed
				|| leftSolverCommand.valid && leftSolverCommand.consumed)) return;
		if (!stuckFieldsCached)
		{
			stuckFieldsCached = true;
			fiStuckLeft = typeof(GTPlayer).GetField("stuckLeft", BindingFlags.Instance | BindingFlags.NonPublic);
			fiStuckRight = typeof(GTPlayer).GetField("stuckRight", BindingFlags.Instance | BindingFlags.NonPublic);
		}
		object? previousLeft = fiStuckLeft?.GetValue(GTPlayer.Instance);
		object? previousRight = fiStuckRight?.GetValue(GTPlayer.Instance);
		// Preserve the native invalid-tracking, distance and obstructed-ray policy.
		// Only its input timing changes, and an uncontrolled hand keeps its old flag.
		NativeStuckHandsCheck.Invoke(GTPlayer.Instance, null);
		if (!leftSolverCommand.consumed && previousLeft != null) fiStuckLeft?.SetValue(GTPlayer.Instance, previousLeft);
		if (!rightSolverCommand.consumed && previousRight != null) fiStuckRight?.SetValue(GTPlayer.Instance, previousRight);
	}

	public static void ObserveContactResult()
	{
		if (GTPlayer.Instance == null || GorillaTagger.Instance == null) return;
		float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.04f);
		// Rig translation excludes headset bob/pitch; the prefix begins after some
		// physics motion, so use native outgoing velocity separately for flight.
		observedContactVelocity = (GTPlayer.Instance.transform.position - commandFrameRig) / dt;
		// Apply once AFTER native velocity averaging/jump logic, using this solver's
		// actual contact result, not a ray, wasColliding, or an earlier-frame token.
		TryApplyBranchContactAssist();
		observedDepartureVelocity = GTPlayer.Instance.GetComponent<Rigidbody>().linearVelocity;
		departureSampleValid = true;
		lastSolvedRig = GTPlayer.Instance.transform.position;
		solvedRigValid = true;
		var settlingHand = settlingBranchRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (!settlingHand.isColliding || settlingHand.lastHitInfo.collider != settlingBranchCollider
			|| Vector3.Distance(settlingHand.lastHitInfo.point, settlingBranchPoint) > 0.18f * GTPlayer.Instance.scale)
			branchSupportElapsed = 0f;
		bool active = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
		stalledContactTime = active && strokeCommanded && Vector3.Dot(observedContactVelocity, contactTravelIntent.normalized) < 0.1f
			? stalledContactTime + dt : 0f;
		if (stalledContactTime > 0.25f)
		{
			contactMotionNotice = "Contact stalled/reversed: reacquiring (not a successful push)";
			currentLocomotionState = contactMotionNotice + (blockedHandCommands > 0 ? " / command blocked" : " / native traction or reach");
		}
		UpdateDcBranchDriftState(active, dt, GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f);
		SampleMovementOverlay(active);
		CaptureLocomotionDiagnostics(active);
	}

	private static void UpdateDcBranchDriftState(bool active, float dt, float scale)
	{
		if (!active || !enableBranches || !enableDcBranch || GTPlayer.Instance == null || GorillaTagger.Instance == null)
		{
			dcLeftHandActive = dcRightHandActive = false;
			dcLeftPhase = dcRightPhase = ContactStroke.DcBranchPhase.Idle;
			dcPrevLeftInRearCone = dcPrevRightInRearCone = false;
			dcLeftArmedAfterHit = dcRightArmedAfterHit = false;
			dcSmoothedLeftPalm = dcSmoothedRightPalm = Vector3.zero;
			dcLeftSpringVel = dcRightSpringVel = Vector3.zero;
			dcRigDelta = Vector3.zero;
			dcHasLastRig = false;
			dcTrackingInitialized = false;
			return;
		}
		Transform head = GorillaTagger.Instance.headCollider.transform;
		Vector3 headPos = head.position;
		Vector3 rigPos = GTPlayer.Instance.transform.position;
		// Body motion since the last solve is handed to the controller smoothing so the arms
		// travel with the player during falls instead of staying parked in world space.
		dcRigDelta = dcHasLastRig ? rigPos - dcLastRigPos : Vector3.zero;
		if (dcRigDelta.sqrMagnitude > 4f * scale * scale) dcRigDelta = Vector3.zero;
		dcLastRigPos = rigPos;
		dcHasLastRig = true;
		Vector3 forward = head.forward;
		forward.y = 0f;
		if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
		else forward.Normalize();

		var leftHand = GTPlayer.Instance.LeftHand;
		var rightHand = GTPlayer.Instance.RightHand;
		Vector3 leftPos = leftHand.GetLastPosition();
		Vector3 rightPos = rightHand.GetLastPosition();
		if (!dcTrackingInitialized)
		{
			dcPrevLeftHandPos = leftPos;
			dcPrevRightHandPos = rightPos;
			dcPrevLeftHandVel = dcPrevRightHandVel = Vector3.zero;
			dcSmoothedLeftPalm = leftPos;
			dcSmoothedRightPalm = rightPos;
			dcSmoothedLeftRot = leftHand.controllerTransform != null ? leftHand.controllerTransform.rotation : Quaternion.identity;
			dcSmoothedRightRot = rightHand.controllerTransform != null ? rightHand.controllerTransform.rotation : Quaternion.identity;
			dcTrackingInitialized = true;
		}

		bool leftTouchingBranch = (leftHand.isColliding || leftHand.wasColliding)
			&& leftHand.lastHitInfo.collider != null && IsBranchSurface(leftHand.lastHitInfo.collider, leftHand.lastHitInfo.point, scale);
		bool rightTouchingBranch = (rightHand.isColliding || rightHand.wasColliding)
			&& rightHand.lastHitInfo.collider != null && IsBranchSurface(rightHand.lastHitInfo.collider, rightHand.lastHitInfo.point, scale);
		bool inWallOrScalingMode = wallStrokeCollider != null || doubleWallLeft != null || doubleWallRight != null
			|| wallManeuverSource != null || IsWallTransitionActive
			|| (leftTouchingBranch && Mathf.Abs(leftHand.lastHitInfo.normal.y) < 0.7f && (ContactStroke.WantsTreeScaling(head.forward) || ContactStroke.WantsTreeTrunkScaling(head.forward, leftHand.lastHitInfo.normal)))
			|| (rightTouchingBranch && Mathf.Abs(rightHand.lastHitInfo.normal.y) < 0.7f && (ContactStroke.WantsTreeScaling(head.forward) || ContactStroke.WantsTreeTrunkScaling(head.forward, rightHand.lastHitInfo.normal)));
		if (inWallOrScalingMode)
		{
			dcLeftHandActive = dcRightHandActive = false;
			dcLeftArmedAfterHit = dcRightArmedAfterHit = false;
			dcLeftPhase = dcRightPhase = ContactStroke.DcBranchPhase.Idle;
		}
		else
		{
			if (leftTouchingBranch && isBranchSwinging && !branchSwingHandRight) { dcLeftArmedAfterHit = true; dcLeftLastHitTime = Time.time; }
			if (rightTouchingBranch && isBranchSwinging && branchSwingHandRight) { dcRightArmedAfterHit = true; dcRightLastHitTime = Time.time; }
		}

		// Prevent DC Branch freeze from freezing the arm when the player is touching or reaching for a branch!
		if (leftTouchingBranch || (isBranchSwinging && !branchSwingHandRight))
		{
			dcLeftHandActive = false;
			dcLeftPhase = ContactStroke.DcBranchPhase.Idle;
		}
		if (rightTouchingBranch || (isBranchSwinging && branchSwingHandRight))
		{
			dcRightHandActive = false;
			dcRightPhase = ContactStroke.DcBranchPhase.Idle;
		}

		float extDur = Mathf.Clamp(dcDuration * 0.35f, 0.045f, 0.14f);
		float frzDur = Mathf.Max(0.04f, dcDuration);
		float retDur = Mathf.Clamp(dcDuration * 0.65f, 0.09f, 0.24f);
		float totalCycleDur = extDur + frzDur + retDur;

		Vector3 desiredBranchDir = branchLaunchDirection.sqrMagnitude > 0.01f
			? branchLaunchDirection.normalized
			: contactTravelIntent.sqrMagnitude > 0.01f
				? contactTravelIntent.normalized
				: head.forward;

		// Left controllerTransform DC Branch cycle: hit off branch -> hit threshold -> extend out -> freeze -> smooth return -> re-DC
		Vector3 rawLeftVel = dt > 0.0001f ? (leftPos - dcPrevLeftHandPos) / dt : Vector3.zero;
		Vector3 leftVel = Vector3.Lerp(dcPrevLeftHandVel, rawLeftVel, 0.55f);
		Vector3 leftAcc = dt > 0.0001f ? (leftVel - dcPrevLeftHandVel) / dt : Vector3.zero;
		dcPrevLeftHandPos = leftPos;
		dcPrevLeftHandVel = leftVel;
		bool leftInCone = ContactStroke.IsHandInDcRearCone(leftPos, headPos, forward, dcRearAngle);
		dcPrevLeftInRearCone = leftInCone;
		if (dcLeftHandActive && Time.time - dcLeftHandStartTime >= totalCycleDur)
		{
			dcLeftHandActive = false;
			dcLeftPhase = ContactStroke.DcBranchPhase.Idle;
		}
		if (!dcLeftHandActive && dcLeftArmedAfterHit && !leftTouchingBranch && Time.time - dcLeftLastHitTime <= 0.30f)
		{
			float effectiveLeftSpeedThresh = Mathf.Min(dcSpeedThreshold, 1.8f);
			float effectiveLeftAccelThresh = Mathf.Min(dcAccelThreshold, 20f);
			Vector3 triggerVel = leftVel.sqrMagnitude > observedContactVelocity.sqrMagnitude ? leftVel : -observedContactVelocity;
			if (triggerVel.magnitude < 3.5f * scale)
				triggerVel = -desiredBranchDir * (4.2f * scale);
			if (ContactStroke.TryComputeDcBranchDriftTarget(leftPos, headPos, rigPos, triggerVel, leftAcc,
				effectiveLeftSpeedThresh, false, effectiveLeftAccelThresh,
				dcDriftIntensity, GetHandReach(false, scale), scale, out var leftLocal, desiredBranchDir))
			{
				dcLeftStartLocalPos = GTPlayer.Instance.transform.InverseTransformPoint(leftPos);
				dcLeftTargetLocalPos = leftLocal;
				dcLeftHandStartTime = Time.time;
				dcLeftHandActive = true;
				dcLeftArmedAfterHit = false;
				dcLeftPhase = ContactStroke.DcBranchPhase.Extending;
			}
		}

		// Right controllerTransform DC Branch cycle: hit off branch -> hit threshold -> extend out -> freeze -> smooth return -> re-DC
		Vector3 rawRightVel = dt > 0.0001f ? (rightPos - dcPrevRightHandPos) / dt : Vector3.zero;
		Vector3 rightVel = Vector3.Lerp(dcPrevRightHandVel, rawRightVel, 0.55f);
		Vector3 rightAcc = dt > 0.0001f ? (rightVel - dcPrevRightHandVel) / dt : Vector3.zero;
		dcPrevRightHandPos = rightPos;
		dcPrevRightHandVel = rightVel;
		bool rightInCone = ContactStroke.IsHandInDcRearCone(rightPos, headPos, forward, dcRearAngle);
		dcPrevRightInRearCone = rightInCone;
		if (dcRightHandActive && Time.time - dcRightHandStartTime >= totalCycleDur)
		{
			dcRightHandActive = false;
			dcRightPhase = ContactStroke.DcBranchPhase.Idle;
		}
		if (!dcRightHandActive && dcRightArmedAfterHit && !rightTouchingBranch && Time.time - dcRightLastHitTime <= 0.30f)
		{
			float effectiveRightSpeedThresh = Mathf.Min(dcSpeedThreshold, 1.8f);
			float effectiveRightAccelThresh = Mathf.Min(dcAccelThreshold, 20f);
			Vector3 triggerVel = rightVel.sqrMagnitude > observedContactVelocity.sqrMagnitude ? rightVel : -observedContactVelocity;
			if (triggerVel.magnitude < 3.5f * scale)
				triggerVel = -desiredBranchDir * (4.2f * scale);
			if (ContactStroke.TryComputeDcBranchDriftTarget(rightPos, headPos, rigPos, triggerVel, rightAcc,
				effectiveRightSpeedThresh, false, effectiveRightAccelThresh,
				dcDriftIntensity, GetHandReach(true, scale), scale, out var rightLocal, desiredBranchDir))
			{
				dcRightStartLocalPos = GTPlayer.Instance.transform.InverseTransformPoint(rightPos);
				dcRightTargetLocalPos = rightLocal;
				dcRightHandStartTime = Time.time;
				dcRightHandActive = true;
				dcRightArmedAfterHit = false;
				dcRightPhase = ContactStroke.DcBranchPhase.Extending;
			}
		}
	}

	private static bool TryApplyBranchContactAssist()
	{
		var player = GTPlayer.Instance;
		if (player == null || GorillaTagger.Instance == null) return false;
		float scale = player.scale;
		bool leftWoodContact = player.LeftHand.isColliding
			&& player.LeftHand.lastHitInfo.collider != null && IsBranchSurface(player.LeftHand.lastHitInfo.collider, player.LeftHand.lastHitInfo.point, scale);
		bool rightWoodContact = player.RightHand.isColliding
			&& player.RightHand.lastHitInfo.collider != null && IsBranchSurface(player.RightHand.lastHitInfo.collider, player.RightHand.lastHitInfo.point, scale);
		branchAssistLatch.Observe(leftWoodContact || rightWoodContact, Time.unscaledTime);
		bool active = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
		if (!active || !enableBranches || !enableBranchAssist || !branchAssistLatch.Armed
			|| wallStrokeCollider != null || doubleWallLeft != null || doubleWallRight != null
			|| wallManeuverSource != null || IsWallTransitionActive) return false;
		Rigidbody body = player.GetComponent<Rigidbody>();
		if (body == null || body.isKinematic || player.disableMovement || Time.timeScale <= 0f) return false;
		Transform head = GorillaTagger.Instance.headCollider.transform;
		for (int i = 0; i < 2; i++)
		{
			bool right = i == 0;
			var hand = right ? player.RightHand : player.LeftHand;
			Collider surface = hand.lastHitInfo.collider;
			bool wood = surface != null && surface.enabled && surface.gameObject.activeInHierarchy
				&& IsBranchSurface(surface, hand.lastHitInfo.point, scale);
			bool tracked = IsBranchAssistTracked(right);
			if (Vector3.Distance(head.position, hand.GetLastPosition()) > GetHandReach(right, scale) + PalmRadius(scale)) continue;
			// Require the physical arm stroke to have swept across the branch for at least 45ms
			// (or significant physical hand travel) BEFORE applying the body launch velocity,
			// so the player NEVER moves from a tiny invisible micro-hit on frame 1!
			if (isBranchSwinging && branchSwingHandRight == right && branchPushElapsed < 0.045f) continue;
			Vector3 targetBranch = lockedBranchTarget != Vector3.zero ? lockedBranchTarget
				: targetedNextBranch != Vector3.zero ? targetedNextBranch
				: GetGazeTargetedBranch(head.position, head.forward, scale, hand.lastHitInfo.point);
			if (targetBranch == Vector3.zero)
				targetBranch = FindLocalBranchCatch(head.position, head.forward, hand.lastHitInfo.point, scale);
			float dist = targetBranch != Vector3.zero ? Vector3.Distance(head.position, targetBranch) : 4.8f * scale;
			float baseWantedSpeed = branchSpeed;
			float effectiveBranchSpeed = ContactStroke.DistanceBoostedBranchSpeed(baseWantedSpeed, dist, head.forward.y, player.maxJumpSpeed * scale, scale) / Mathf.Max(0.01f, scale);
			Vector3 assistDirection = head.forward;
			if (targetBranch != Vector3.zero)
			{
				Vector3 toTarget = targetBranch - head.position;
				if (toTarget.y > 0.08f * scale && assistDirection.y < 0.68f)
				{
					float liftBias = Mathf.Clamp((toTarget.y / Mathf.Max(0.45f * scale, toTarget.magnitude)) * 0.62f, 0.22f, 0.52f);
					assistDirection = (assistDirection.normalized + Vector3.up * liftBias).normalized;
				}
				if (TryResolveBranchSurface(targetBranch, head.position, scale, out var assistPlan))
				{
					float reach = GetHandReach(!right, scale);
					if (ContactStroke.TryBallisticBranchLaunch(head.position, assistPlan.palm, assistPlan.normal, reach,
						PalmRadius(scale), Physics.gravity, player.maxJumpSpeed * scale, hand.lastHitInfo.normal, assistDirection, out var arcLaunch, out var arcFlight))
					{
						assistDirection = arcLaunch.normalized;
						effectiveBranchSpeed = Mathf.Max(effectiveBranchSpeed, arcLaunch.magnitude / Mathf.Max(0.01f, scale));
						assistPlan.launch = arcLaunch;
						assistPlan.flight = arcFlight;
						assistPlan.arrival = ContactStroke.PredictPosition(head.position, arcLaunch, Physics.gravity, arcFlight);
					}
					plannedBranchCatch = assistPlan;
					lockedBranchTarget = targetedNextBranch = targetBranch;
					lockedTargetTime = Time.time;
					branchCatchCollider = assistPlan.collider;
					branchCatchPoint = assistPlan.point;
					branchCatchNormal = assistPlan.normal;
				}
			}
			else if (assistDirection.y > -0.10f && assistDirection.y < 0.55f)
			{
				assistDirection = (assistDirection.normalized + Vector3.up * 0.28f).normalized;
			}
			if (!ContactStroke.TryBranchAssistVelocity(active, enableBranches && enableBranchAssist, tracked,
				hand.isColliding, wood, branchAssistLatch.Armed, assistDirection, hand.lastHitInfo.normal,
				body.linearVelocity, effectiveBranchSpeed, player.maxJumpSpeed * scale, scale, out var assisted)) continue;
			// Prepare normal hand withdrawal first. Keep every world collider enabled;
			// do not teleport visible hands or send remote sound RPCs.
			// The one-shot toggle is consumed only by a real assist write, never by a frame
			// where the contact/latch gates were not met.
			enableBranchAssist = false;
			BeginAssistedBranchRelease(right, assistDirection, scale, assisted);
			branchAssistLatch.Consume(Time.unscaledTime);
			body.linearVelocity = assisted;
			NaturalMotion.RecordBranchAssist(assisted);
			currentLocomotionState = contactMotionNotice = "Branch assist: full swing + max-power gaze/chain launch";
			return true;
		}
		return false;
	}

	private static bool IsBranchAssistTracked(bool right)
	{
		// The installed tracking handler is internal; use its own public validity
		// properties through cached reflection, and refuse if unavailable.
		object? tracking = NativeControllerInstance?.GetValue(null, null);
		PropertyInfo? valid = right ? NativeRightTracked : NativeLeftTracked;
		return tracking != null && valid != null && valid.GetValue(tracking, null) is bool tracked && tracked;
	}

	private static void BeginAssistedBranchRelease(bool right, Vector3 gaze, float scale, Vector3 launchVelocity)
	{
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		branchSwingCollider = hand.lastHitInfo.collider;
		branchSwingContact = hand.lastHitInfo.point;
		branchSwingPush = hand.lastHitInfo.normal.normalized;
		branchSwingHandRight = lastBranchHandRight = right;
		branchPushGaze = gaze;
		// Follow the direction/speed actually written to the body so the release swing and
		// catch-deadline arc agree with the launch instead of re-deriving a capped gaze vector.
		branchLaunchDirection = launchVelocity.sqrMagnitude > 0.01f
			? launchVelocity
			: gaze.normalized * Mathf.Min(Mathf.Clamp(Mathf.Max(branchSpeed, 14f), 2f, 14f) * scale, GTPlayer.Instance.maxJumpSpeed * scale);
		branchRecoveryStart = hand.GetLastPosition();
		// Enter the full follow-through release swing after the physical push stroke completes,
		// and preserve any committed next-branch catch plan so the player chains branch to branch without falling!
		branchReleaseTime = Time.time;
		branchReleasing = true;
		branchStrokeVelocity = contactTravelIntent = Vector3.zero;
		contactTransferPush = false;
		releasedWoodCollider = branchSwingCollider;
		releasedWoodPoint = branchSwingContact;
		releasedWoodUntil = Time.time + 0.22f;
		airborneRescueUntil = Time.time + AirborneRescueWindow;
		if (plannedBranchCatch.collider != null)
		{
			branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime, plannedBranchCatch.flight > 0.05f ? plannedBranchCatch.flight : 0.65f);
		}
		else
		{
			// No solved plan: keep whatever target intent exists and let the airborne
			// rescue scan look for a real reachable branch during the rescue window.
			branchCatchDeadline = 0f;
		}
		directBranchHit = isBranchSwinging = true;
		stalledContactTime = 0f;
		branchNeedsReplant = branchReplantTargetValid = branchIdleReleasing = false;
		branchWrapCollider = automaticWoodCollider = null;
		ClearGroundTransition();
		wallStrokeCollider = doubleWallLeft = doubleWallRight = wallManeuverSource = null;
		HideBranchPathVisualizer();
		ReleaseWallHand(right, gaze, scale);
		ReleaseWallHand(!right, gaze, scale);
	}

	private static float NativeBranchLaunchGain()
	{
		var player = GTPlayer.Instance;
		float extra = NativeExtraVelocity != null ? (float)NativeExtraVelocity.Invoke(player, null) : 1f;
		float gain = player.jumpMultiplier * player.siJumpMultiplier * extra;
		if (NativeScaleAdjustment != null) gain = (float)NativeScaleAdjustment.Invoke(player, new object[] { gain });
		return Mathf.Max(1f, gain);
	}

	// Native jump ceiling: GTPlayer caps the launch at ApplyNativeScaleAdjustment(maxJumpSpeed *
	// ExtraVelMaxMultiplier()) * siJumpMultiplier (GTPlayer.cs:2675-2676). Arcs and release
	// gates are solved against this number, never the raw 13.5-14x hand-sweep speed.
	private static float NativeBranchLaunchCap(float scale)
	{
		var player = GTPlayer.Instance;
		float maxJump = NativeMaxJumpSpeedField != null ? (float)NativeMaxJumpSpeedField.GetValue(player) : 6.5f;
		if (maxJump <= 0.01f) maxJump = 6.5f;
		float extraMax = NativeExtraVelMax != null ? (float)NativeExtraVelMax.Invoke(player, null) : scale;
		if (extraMax <= 0.01f) extraMax = scale;
		float si = NativeSiJumpMultiplierProperty != null ? (float)NativeSiJumpMultiplierProperty.GetValue(player) : 1f;
		float cap = maxJump * extraMax;
		if (NativeScaleAdjustment != null) cap = (float)NativeScaleAdjustment.Invoke(player, new object[] { cap });
		return Mathf.Max(3f * scale, cap * si);
	}

	// Physical palm sweep direction/speed. Native jump magnitude is capped (~6.5x scale), so the
	// hand keeps its full-power sweep while the planned body arc stays on the native ceiling.
	private static Vector3 BranchHandDrive(Vector3 launch, float scale)
	{
		if (launch.sqrMagnitude < 0.0001f) return launch;
		float sweep = Mathf.Clamp(15.6f * Mathf.Clamp(armSpeed, 1f, 1.5f), 15.6f, 16.5f) * scale;
		return launch.normalized * Mathf.Max(launch.magnitude, sweep);
	}

	private static bool IsIdleBranchCoolingDown(Collider collider, Vector3 point, float scale)
		=> collider == idleBranchCollider && Time.time < branchIdleReleaseUntil
			&& Vector3.Distance(point, idleBranchPoint) < 0.25f * scale;

	public static bool ContinueBranchIdleRecovery(Vector3 gaze, float scale)
	{
		if (!branchIdleReleasing) return false;
		var hand = idleBranchRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if ((!hand.isColliding && !hand.wasColliding) || Time.time >= branchIdleReleaseUntil)
		{
			branchIdleReleasing = false;
			return false;
		}
		contactTravelIntent = Vector3.zero;
		ReleaseWallHand(idleBranchRight, gaze, scale);
		ReleaseWallHand(!idleBranchRight, gaze, scale);
		currentLocomotionState = contactMotionNotice = "No branch progress: releasing stalled palm / reacquiring";
		return true;
	}

	private static bool RecoverIdleBranchSupport(Vector3 contact, bool right, Vector3 gaze, float scale)
	{
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Vector3 rig = GTPlayer.Instance.transform.position;
		Vector3 headPos = GorillaTagger.Instance.headCollider.transform.position;
		if (idleBranchCollider != hand.lastHitInfo.collider || idleBranchRight != right
			|| Vector3.Distance(idleBranchPoint, contact) > 0.18f * scale
			|| ContactStroke.HasBranchIdleProgress(idleBranchRig, rig, gaze, scale))
		{
			idleBranchCollider = hand.lastHitInfo.collider;
			idleBranchRight = right;
			idleBranchPoint = contact;
			idleBranchRig = rig;
			branchIdleElapsed = 0f;
		}
		branchIdleElapsed += Mathf.Min(Time.deltaTime, 0.04f);
		bool rearOrUnderHold = ContactStroke.ShouldReleaseRearOrUnderBranchHold(
			headPos, gaze, hand.GetLastPosition(), hand.lastHitInfo.normal, branchIdleElapsed, scale);
		// While the planner is actively retrying or holds a committed next-branch plan,
		// give the planted support a longer stare budget so waiting on a 0.12-0.15 s
		// plan retry never withdraws a solid anchor out from under the player.
		bool planCommitted = Time.time < nextBranchPlanRetry
			|| (lockedBranchTarget != Vector3.zero && plannedBranchCatch.collider != null);
		bool idleExpired = planCommitted ? branchIdleElapsed >= 0.95f : ContactStroke.BranchIdleExpired(branchIdleElapsed);
		if (!rearOrUnderHold && !idleExpired) return false;
		// Infeasible geometry is not permission for a blind hit, but neither may
		// it pin the same palm forever (especially behind the back or under a branch).
		// Withdraw quickly, then return to front and reacquire elsewhere.
		branchIdleReleasing = true;
		branchIdleReleaseUntil = Time.time + 0.25f;
		branchIdleElapsed = branchSupportElapsed = 0f;
		branchNeedsReplant = branchReplantTargetValid = false;
		lockedBranchTarget = targetedNextBranch = Vector3.zero;
		plannedBranchCatch = default;
		branchCatchCollider = settlingBranchCollider = null;
		ClearGroundTransition();
		wallStrokeCollider = null;
		NoteMovementGeometry("no branch progress within idle support budget");
		return ContinueBranchIdleRecovery(gaze, scale);
	}

	private static bool SettleBranchSupport(Vector3 contact, bool right, Vector3 gaze, float scale)
	{
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		bool same = settlingBranchCollider == hand.lastHitInfo.collider && settlingBranchRight == right
			&& Vector3.Distance(settlingBranchPoint, contact) <= 0.18f * scale;
		if (!same)
		{
			settlingBranchCollider = hand.lastHitInfo.collider;
			settlingBranchPoint = contact;
			settlingBranchRight = right;
			branchSupportElapsed = 0f;
		}
		branchSupportElapsed = hand.isColliding && hand.wasColliding
			? branchSupportElapsed + Mathf.Min(Time.deltaTime, 0.04f) : 0f;
		if (ContactStroke.IsSupportSettled(hand.isColliding, hand.wasColliding, branchSupportElapsed)) return true;
		contactTravelIntent = Vector3.zero;
		SetHandPlacement(right, hand.GetLastPosition(), SurfaceRotation(gaze, hand.lastHitInfo.normal), GetHandReach(right, scale) / scale, true);
		var other = right ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
		if (other.isColliding) SetHandPlacement(!right, other.GetLastPosition(), SurfaceRotation(gaze, other.lastHitInfo.normal), GetHandReach(!right, scale) / scale, true);
		else ReleaseWallHand(!right, gaze, scale);
		currentLocomotionState = contactMotionNotice = "Branch support settling: no launch on acquisition";
		return false;
	}

	private static bool TryAcquireStandingBranch(Transform head, Vector3 gaze, float scale)
	{
		// A mesh ray below the head proposes a support reach; it is NEVER a hit-off
		// until the native hand solver confirms actual contact on a later frame.
		if (!Physics.Raycast(head.position, Vector3.down, out var hit, Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale)),
			ContactMask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.35f || !IsBranchSurface(hit.collider, hit.point, scale)) return false;
		if (IsIdleBranchCoolingDown(hit.collider, hit.point, scale)) return false;
		if (hit.collider == failedWoodCollider && Time.time < failedWoodUntil
			&& Vector3.Distance(hit.point, failedWoodPoint) < 0.2f * scale) return false;
		if (hit.collider == releasedWoodCollider && Time.time < releasedWoodUntil
			&& Vector3.Distance(hit.point, releasedWoodPoint) < 0.35f * scale) return false;
		bool right = Vector3.Distance(GTPlayer.Instance.RightHand.GetLastPosition(), hit.point)
			<= Vector3.Distance(GTPlayer.Instance.LeftHand.GetLastPosition(), hit.point);
		Vector3 palm = hit.point + hit.normal * ContactStroke.PalmStandoff(PalmRadius(scale));
		if (Vector3.Distance(head.position, palm) > GetHandReach(right, scale)) return false;
		contactTravelIntent = Vector3.zero;
		bool reaching = TryPlaceBranchAcquisition(right, palm, hit.collider, hit.point, gaze, scale);
		if (!reaching)
		{
			failedWoodCollider = hit.collider;
			failedWoodPoint = hit.point;
			failedWoodUntil = Time.time + 0.45f;
			ReleaseWallHand(right, gaze, scale);
		}
		ReleaseWallHand(!right, gaze, scale);
		currentLocomotionState = contactMotionNotice = reaching ? "Acquiring branch beneath: waiting for native palm contact"
			: "Branch beneath: palm approach obstructed";
		return true;
	}

	// One deterministic motor plan per branch stroke: AR(1) cadence deviation, side, reach, grip
	// timing, follow-through, wrist and acquisition bow all derive from the stroke seed.
	private static void BeginBranchStrokeSample(bool isRight)
	{
		branchStrokeCounter++;
		int seed = unchecked(branchStrokeCounter * 7919 + (isRight ? 104729 : 1299709));
		branchCadenceAr = Mathf.Clamp(0.80f * branchCadenceAr + HumanBranchMotion.Gaussian(seed, 40) * 0.06f, -0.16f, 0.16f);
		branchStrokeSample = HumanBranchMotion.Sample(seed, isRight, branchCadenceAr, 0.30f);
		branchStrokeSampled = true;
		HumanBranchMotion.ActivateStroke(branchStrokeSample);
	}

	private static void ResetHumanBranchFilters()
	{
		branchStrokeSampled = false;
		HumanBranchMotion.ResetWrist();
		humanHandDriveLeftValid = humanHandDriveRightValid = false;
		humanHandDriveLeftVel = humanHandDriveRightVel = Vector3.zero;
		humanHandDriveLeftTarget = humanHandDriveRightTarget = Vector3.zero;
		humanHandDriveLeftPos = humanHandDriveRightPos = Vector3.zero;
		humanWristValidLeft = humanWristValidRight = false;
		humanWristAngVelLeft = humanWristAngVelRight = Vector3.zero;
		branchPlacementLeft = branchPlacementRight = false;
		humanHandDriveOffDwellLeft = humanHandDriveOffDwellRight = 0f;
		branchGazeCancelTime = 0f;
	}

	private static bool TryPlaceBranchAcquisition(bool right, Vector3 goal, Collider? collider, Vector3 point, Vector3 gaze, float scale)
	{
		if (collider == null || collider.isTrigger || IsPlayerCollider(collider)) return false;
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (hand.isColliding || hand.wasColliding)
		{
			if (hand.lastHitInfo.collider == collider && Vector3.Distance(hand.lastHitInfo.point, point) < 0.18f * scale)
				SetHandPlacement(right, hand.GetLastPosition(), SurfaceRotation(gaze, hand.lastHitInfo.normal), GetHandReach(right, scale) / scale, true);
			else ReleaseWallHand(right, gaze, scale);
			return true;
		}
		Vector3 from = hand.GetLastPosition();
		Vector3 headPos = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 desiredNormal = (goal - point).sqrMagnitude > 0.00001f ? (goal - point).normalized : Vector3.up;
		// When planting ON TOP of an overhead branch from below, NEVER drive straight up into the bottom of the branch!
		// Arc AROUND the side and UP above the branch first, then drop cleanly DOWN onto the top face.
		if (desiredNormal.y > 0.25f && from.y < point.y + 0.04f * scale)
		{
			Vector3 headRight = GorillaTagger.Instance.headCollider.transform.right;
			Vector3 sideOut = Vector3.ProjectOnPlane(from - point, Vector3.up);
			if (sideOut.sqrMagnitude < 0.0025f) sideOut = right ? headRight : -headRight;
			else sideOut.Normalize();
			Vector3 overWaypoint = point + sideOut * (0.34f * scale) + Vector3.up * (0.24f * scale);
			float reach = GetHandReach(right, scale);
			overWaypoint = ContactStroke.ClampReach(overWaypoint, headPos, reach);
			float acqDt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.04f);
			Vector3 linearArc = Vector3.MoveTowards(from, overWaypoint, 16.5f * scale * acqDt);
			Vector3 arcTravel = overWaypoint - from;
			Vector3 arcSide = arcTravel.sqrMagnitude > 0.0001f
				? Vector3.Cross(Vector3.up, arcTravel.normalized).normalized : (right ? Vector3.right : Vector3.left);
			float acqBowOver = branchStrokeSampled ? branchStrokeSample.acqBow : 0.03f;
			float acqLiftOver = branchStrokeSampled ? branchStrokeSample.acqLift : 0.022f;
			// Curved wrap-around approach: bows out and up mid-arc, then collapses onto the waypoint.
			Vector3 arcStep = HumanBranchMotion.BowAcquisitionStep(from, linearArc, overWaypoint,
				(arcSide * (right ? 1f : -1f) * acqBowOver + Vector3.up * acqLiftOver) * scale);
			SetHandPlacement(right, arcStep, SurfaceRotation(gaze, desiredNormal), reach / scale, true);
			return true;
		}
		Vector3 delta = goal - from;
		float hitDistance = -1f;
		if (Physics.CheckSphere(from, PalmRadius(scale) * 0.98f, ContactMask, QueryTriggerInteraction.Ignore)) return false;
		if (delta.sqrMagnitude > 0.000001f && Physics.SphereCast(from, PalmRadius(scale), delta.normalized, out var hit,
			delta.magnitude, ContactMask, QueryTriggerInteraction.Ignore))
		{
			if (hit.collider != collider || Vector3.Distance(hit.point, point) > 0.22f * scale) return false;
			hitDistance = hit.distance;
		}
		// Move the hand quickly (15.5 m/s) into the surface with full contact compression so it plants solidly instead of stopping short!
		Vector3 pressedGoal = goal - desiredNormal * ContactStroke.ContactCompression(PalmRadius(scale), scale);
		Vector3 linearTarget = ContactStroke.AcquisitionTarget(from, pressedGoal, 15.5f * scale, Time.deltaTime,
			hitDistance, ContactStroke.ContactCompression(PalmRadius(scale), scale) * 2.5f);
		Vector3 lineDir = delta.sqrMagnitude > 0.000001f ? delta.normalized : desiredNormal;
		Vector3 acqBowDir = Vector3.Cross(lineDir, desiredNormal);
		if (acqBowDir.sqrMagnitude < 0.01f) acqBowDir = Vector3.Cross(lineDir, Vector3.up);
		if (acqBowDir.sqrMagnitude < 0.01f) acqBowDir = right ? Vector3.right : Vector3.left;
		acqBowDir.Normalize();
		float acqBow = branchStrokeSampled ? branchStrokeSample.acqBow : 0.03f;
		float acqLift = branchStrokeSampled ? branchStrokeSample.acqLift : 0.022f;
		// First-contact approach bows laterally and slightly off the surface mid-flight, vanishes at the
		// plant, and never exceeds the straight step's length, so the first-hit bound still governs.
		Vector3 target = HumanBranchMotion.BowAcquisitionStep(from, linearTarget, pressedGoal,
			(acqBowDir * (right ? 1f : -1f) * acqBow + desiredNormal * acqLift) * scale);
		SetHandPlacement(right, target, SurfaceRotation(gaze, desiredNormal), GetHandReach(right, scale) / scale, true);
		return true;
	}

	private static Vector3 LimitPassiveAcquisition(Vector3 from, Vector3 goal, float scale)
	{
		Vector3 delta = goal - from;
		if (delta.sqrMagnitude < 0.00000001f) return goal;
		// With no confirmed support and no propulsion intent, a reach is not a
		// license to pull through wood on the first collision frame.
		if (Physics.CheckSphere(from, PalmRadius(scale) * 0.98f, ContactMask, QueryTriggerInteraction.Ignore)) return from;
		float distance = -1f;
		if (Physics.SphereCast(from, PalmRadius(scale), delta.normalized, out var hit,
			delta.magnitude, ContactMask, QueryTriggerInteraction.Ignore)) distance = hit.distance;
		return ContactStroke.AcquisitionTarget(from, goal, 10.5f * scale, Time.deltaTime,
			distance, ContactStroke.ContactCompression(PalmRadius(scale), scale));
	}

	private static readonly FieldInfo? HandArmLengthField = typeof(GTPlayer.HandState).GetField("maxArmLength", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

	private static float GetHandReach(bool isRight, float scale)
	{
		var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		float length = HandArmLengthField != null ? (float)HandArmLengthField.GetValue(hand) : GTPlayer.Instance.maxArmLength;
		if (length <= 0.3f) length = GTPlayer.Instance.maxArmLength > 0.3f ? GTPlayer.Instance.maxArmLength : 0.95f;
		return length * scale * 0.98f;
	}

	private static float RecoveryClearance(float scale)
		=> Mathf.Max(0.16f * scale, GTPlayer.Instance.minimumRaycastDistance * scale * 2f + 0.04f * scale);

	private static float PalmRadius(float scale) => GTPlayer.Instance.minimumRaycastDistance * scale;

	private static int ContactMask => GTPlayer.LocomotionEnabledLayers.value != 0
		? GTPlayer.LocomotionEnabledLayers.value
		: ~LayerMask.GetMask("Player", "GorillaPlayer", "Gorilla Body", "Gorilla Head", "Ignore Raycast");

	private static bool TryProjectContact(Collider collider, Vector3 candidate, Vector3 normal, float scale,
		out Vector3 point, out Vector3 surfaceNormal)
	{
		point = candidate;
		surfaceNormal = normal;
		if (collider == null || collider.isTrigger || IsPlayerCollider(collider)) return false;
		if (!collider.Raycast(new Ray(candidate + normal * (0.35f * scale), -normal), out var hit, 0.70f * scale)) return false;
		point = hit.point;
		surfaceNormal = hit.normal.normalized;
		return surfaceNormal.sqrMagnitude > 0.5f;
	}

	private static bool TryVerifiedStrokeStep(Collider collider, Vector3 from, Vector3 candidate, Vector3 normal,
		float scale, out Vector3 shortened, out Vector3 point, out Vector3 hitNormal)
	{
		shortened = candidate;
		point = from;
		hitNormal = normal;
		// Narrow limbs and polygon seams need a shorter step, not an all-or-nothing
		// failure at high speed. Each accepted step remains on the original stroke line.
		for (int i = 0; i < 6; i++)
		{
			if (TryProjectContact(collider, shortened, normal, scale, out point, out hitNormal)
				&& !ContactStroke.ShouldReplantFacet(normal, hitNormal)) return true;
			shortened = Vector3.Lerp(from, shortened, 0.5f);
		}
		return false;
	}

	private static bool TrySamplePracticeGround(Vector3 probe, float scale, int surfaceMask, out Vector3 point, out Vector3 normal)
	{
		point = Vector3.zero;
		normal = Vector3.up;
		if (!Physics.Raycast(probe + Vector3.up * (0.65f * scale), Vector3.down, out var hit,
			2.5f * scale, surfaceMask, QueryTriggerInteraction.Ignore)) return false;
		if (hit.collider == null || hit.collider.isTrigger || IsPlayerCollider(hit.collider)
			|| hit.normal.y < 0.35f || IsBranchSurface(hit.collider, hit.point, scale)
			|| IsRedWallSurface(hit.collider, hit.point, hit)) return false;
		point = hit.point;
		normal = hit.normal.normalized;
		return true;
	}

	private static void BuildGroundStrokePose(bool isRight, float cycle, Transform head, Vector3 headPos,
		Vector3 groundForward, float scale, float reachScale, int surfaceMask, out Vector3 handPos, out Quaternion handRot)
	{
		BuildGroundStrokePose(isRight, cycle, head, headPos, groundForward, scale, reachScale, surfaceMask,
			Vector3.zero, Vector3.up, out handPos, out handRot);
	}

	private static void BuildGroundStrokePose(bool isRight, float cycle, Transform head, Vector3 headPos,
		Vector3 groundForward, float scale, float reachScale, int surfaceMask,
		Vector3 fallbackGroundPoint, Vector3 fallbackGroundNormal, out Vector3 handPos, out Quaternion handRot)
	{
		bool dominantFront = isRight == groundDominantHandRight;
		float travel = ContactStroke.GroundTravel(groundSpeed) * reachScale;
		float clearance = RecoveryClearance(scale) / scale;
		Vector2 baseSample = ContactStroke.Sample(cycle, travel, clearance, 0.010f * Mathf.Clamp(groundSpeed / 8f, 0.65f, 1.5f));
		Vector2 stroke = ContactStroke.SampleHumanGroundRun(cycle, travel, Mathf.Min(baseSample.y > 0f ? baseSample.y : clearance, 0.09f), dominantFront);
		Vector3 armRelPose = ContactStroke.HumanGroundArmPose(cycle, travel, isRight, dominantFront, scale);
		float lateralOffset = ContactStroke.GroundScoopLateralOffset(cycle, isRight, dominantFront);
		Vector3 footprint = headPos + head.right * (lateralOffset * scale)
			+ groundForward * (stroke.x * scale);
		if (TrySamplePracticeGround(footprint, scale, surfaceMask, out var point, out var normal)
			|| (fallbackGroundPoint != Vector3.zero && UseFallbackGroundSample(footprint, fallbackGroundPoint, fallbackGroundNormal, out point, out normal)))
		{
			// Rock floors change facet every few centimetres; feeding that straight into the arm
			// plane is what made the ground stroke buzz. Damp the sampled plane per hand.
			SmoothGroundSample(isRight ? 0 : 1, scale, ref point, ref normal);
			normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
			Vector3 tangent = Vector3.ProjectOnPlane(groundForward, normal).normalized;
			if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.ProjectOnPlane(head.forward, normal).normalized;
			Vector3 rightTangent = Vector3.ProjectOnPlane(head.right, normal).normalized;
			// Keep BOTH hands strictly tangent/parallel to the ground plane (zero downward angle) so the rig stays glued low to the floor!
			Vector3 scoopDir = dominantFront
				? (tangent + rightTangent * (isRight ? -0.22f : 0.08f)).normalized
				: tangent;
			float handReach = GetHandReach(isRight, scale);
			// The virtual palm drives onto the real ground itself. This used to depend on the player's
			// actual controller already colliding with the floor (groundedPalm), which is why the run
			// only worked with your real arms down. Now the stroke supplies the contact every cycle.
			float floorDist = Mathf.Max(0f, Vector3.Dot(headPos - point, normal));
			// Cap downward reach to 80% of arm length so elbows stay naturally bent (never fully extending straight down!).
			float downReach = Mathf.Clamp(floorDist, 0.05f * scale, handReach * 0.80f);
			// Ground plane pulled up the normal to whatever the arm can actually reach: continuous in
			// both cases, so the hand never pops between the floor and a mid-air pose frame to frame.
			Vector3 floorUnderPalm = point + normal * (floorDist - downReach);
			float press = cycle < ContactStroke.PushEnd ? 0f
				: Mathf.Sin((cycle - ContactStroke.PushEnd) / (1f - ContactStroke.PushEnd) * Mathf.PI);
			Vector3 surface = floorUnderPalm - normal * (ContactStroke.ContactCompression(PalmRadius(scale), scale) * 0.4f);
			Vector3 sweep = tangent * armRelPose.z + rightTangent * armRelPose.x;
			// Keep ground running strictly PARALLEL to the ground: ultra-low horizontal skim (2.8cm) on recovery,
			// never lifting high and chopping straight down into the floor!
			float skimLift = Mathf.Min(clearance * 0.18f, 0.028f * scale);
			Vector3 groundTarget = surface + sweep + normal * (skimLift * press);
			Vector3 boundedGround = ContactStroke.ClampHumanGroundHandEnvelope(groundTarget, headPos, groundForward, head.right,
				isRight, dominantFront, handReach, scale);
			// Bow the swing around the shoulder instead of slicing a straight line through the chest.
			Vector3 arcTarget = ContactStroke.ApplyShoulderElbowArc(boundedGround, headPos, head.forward, head.right, isRight, handReach, scale);
			handPos = ContactStroke.ClampHumanGroundHandEnvelope(arcTarget, headPos, groundForward, head.right,
				isRight, dominantFront, handReach, scale);
			var groundHand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			bool onGroundNow = (groundHand.isColliding || groundHand.wasColliding)
				&& groundHand.lastHitInfo.collider != null
				&& groundHand.lastHitInfo.normal.y >= 0.35f
				&& !IsBranchSurface(groundHand.lastHitInfo.collider, groundHand.lastHitInfo.point, scale);
			if (onGroundNow)
			{
				Vector3 resolved = groundHand.GetLastPosition();
				Vector3 gNorm = groundHand.lastHitInfo.normal.sqrMagnitude > 0.01f ? groundHand.lastHitInfo.normal.normalized : normal;
				Vector3 flatFwd = Vector3.ProjectOnPlane(groundForward, Vector3.up);
				if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
				flatFwd = flatFwd.sqrMagnitude > 0.01f ? flatFwd.normalized : Vector3.forward;
				float palmFwd = Vector3.Dot(resolved - headPos, flatFwd);
				// Enforce human-legit ground arm limits (matching videoplayback.mp4 00:13-00:19):
				// front hand stays in front of chest (+0.06m); back hand stays tight beside hip (-0.12m).
				bool pastHumanBackLimit = dominantFront ? (palmFwd < 0.06f * scale) : (palmFwd < -0.12f * scale);
				if (cycle < ContactStroke.PushEnd && !pastHumanBackLimit)
				{
					// Strong, visible horizontal pull along floor: right (front) hand pulls IN toward stomach; back hand drives back!
					float pushPace = Mathf.Clamp(groundSpeed * 1.45f, 10.5f, 14.0f);
					Vector3 pullAxis = scoopDir.sqrMagnitude > 0.01f ? scoopDir : groundForward;
					handPos = ContactStroke.GroundPushTarget(resolved, pullAxis, gNorm, pushPace, scale, Time.deltaTime);
					handPos = ContactStroke.ClampHumanGroundHandEnvelope(handPos, headPos, groundForward, head.right,
						isRight, dominantFront, handReach, scale);
					handPos = ContactStroke.ReachLimitedStroke(resolved, handPos, headPos, handReach * 0.80f);
					handRot = SurfaceRotation(pullAxis, gNorm, isRight, true, cycle);
					strokeCommanded = true;
				}
				else
				{
					// Crisp 4.5cm parallel micro-lift: cleanly breaks floor friction so the arm glides all the way forward without jittering!
					handPos = ContactStroke.WallReleaseTarget(resolved, gNorm, 0.045f * scale);
					handRot = SurfaceRotation(scoopDir.sqrMagnitude > 0.01f ? scoopDir : tangent, gNorm, isRight, false, cycle);
					strokeCommanded = false;
				}
			}
			else
			{
				if (cycle < ContactStroke.PushEnd && floorDist <= handReach)
				{
					// Glide gently onto the ground plane with capped normal descent so touchdown never bounces the rig up!
					float heightAboveFloor = Vector3.Dot(handPos - surface, normal);
					if (heightAboveFloor > -0.0015f * scale)
						handPos -= normal * Mathf.Min(heightAboveFloor + 0.0015f * scale, 0.018f * scale);
					handPos = ContactStroke.ClampReach(handPos, headPos, handReach * 0.80f);
				}
				handRot = SurfaceRotation(scoopDir.sqrMagnitude > 0.01f ? scoopDir : tangent, normal, isRight,
					cycle < ContactStroke.PushEnd && floorDist <= handReach, cycle);
				strokeCommanded = cycle < ContactStroke.PushEnd && floorDist <= handReach;
			}
		}
		else
		{
			handPos = GetRealControllerWorldPos(isRight);
			handRot = GetRealControllerWorldRot(isRight);
		}
	}

	private static readonly Vector3[] groundSamplePoint = new Vector3[2];
	private static readonly Vector3[] groundSampleNormal = new Vector3[2] { Vector3.up, Vector3.up };
	private static readonly bool[] groundSampleValid = new bool[2];

	/// <summary>Keeps the ground stroke's reference plane steady across rock facets without lagging a real
	/// step to a new floor (a big jump in the sample passes straight through).</summary>
	private static void SmoothGroundSample(int index, float scale, ref Vector3 point, ref Vector3 normal)
	{
		if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
		normal = normal.normalized;
		float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
		if (index >= 0 && index < 2)
		{
			if (groundSampleValid[index] && (point - groundSamplePoint[index]).sqrMagnitude < 0.25f * scale * scale)
			{
				point = ContactStroke.DampTarget(groundSamplePoint[index], point, 24f, dt, 0.25f * scale);
				normal = Vector3.Slerp(groundSampleNormal[index], normal, 1f - Mathf.Exp(-16f * dt)).normalized;
			}
			groundSamplePoint[index] = point;
			groundSampleNormal[index] = normal;
			groundSampleValid[index] = true;
		}
	}

	private static bool UseFallbackGroundSample(Vector3 footprint, Vector3 groundPoint, Vector3 groundNormal, out Vector3 point, out Vector3 normal)
	{
		normal = groundNormal.sqrMagnitude > 0.01f ? groundNormal.normalized : Vector3.up;
		// Project the footprint onto the already-detected ground plane under the player
		Vector3 delta = footprint - groundPoint;
		point = footprint - normal * Vector3.Dot(delta, normal);
		return true;
	}

	private static bool IsBranchSurface(Collider collider, Vector3 point, float scale)
	{
		if (collider == null || collider.isTrigger || IsPlayerCollider(collider)) return false;
		string name = collider.name.ToLowerInvariant();
		if (name.Contains("wall") || name.Contains("cliff") || name.Contains("rock") || name.Contains("ground")
			|| name.Contains("lamp") || name.Contains("light") || name.Contains("sign")
			|| name.Contains("fence") || name.Contains("bench") || name.Contains("table")) return false;
		if (IsBranchOrWood(collider))
		{
			if (name.Contains("stump") && !IsNearKnownBranch(point, 2.2f * scale)) return false;
			return true;
		}
		return IsNearKnownBranch(point, 0.85f * scale);
	}

	private static bool IsStructuralCanopySurface(Collider collider, Vector3 point, float scale)
	{
		if (collider == null) return false;
		Transform t = collider.transform;
		int depth = 0;
		while (t != null && depth < 5)
		{
			if (ContactStroke.IsStructuralCanopyName(t.name)) return true;
			t = t.parent;
			depth++;
		}
		string name = collider.name.ToLowerInvariant();
		if (!name.Contains("tree") && !name.Contains("trunk") && !name.Contains("pine")
			&& !name.Contains("stump") && IsNearKnownBranch(point, 2.2f * scale))
			return true;
		return false;
	}

	private static bool ShouldScaleTreeCollider(Collider collider, Vector3 point, Vector3 gaze, Vector3 normal, float scale)
	{
		if (collider == null || IsStructuralCanopySurface(collider, point, scale)) return false;
		return ContactStroke.WantsTreeScaling(gaze) || ContactStroke.WantsTreeTrunkScaling(gaze, normal);
	}

	private static bool TryAutomaticWoodContact(Transform head, Vector3 gaze, float scale)
	{
		if (automaticWoodCollider != null)
		{
			var receiving = automaticWoodRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			contactTravelIntent = Vector3.zero;
			if (receiving.isColliding && receiving.lastHitInfo.collider == automaticWoodCollider
				&& Vector3.Distance(receiving.lastHitInfo.point, automaticWoodPoint) < 0.2f * scale)
			{
				automaticWoodCollider = null;
				return false;
			}
			Vector3 palm = automaticWoodPoint + automaticWoodNormal * ContactStroke.PalmStandoff(PalmRadius(scale));
			if (Time.time - automaticWoodStarted < 0.20f && Vector3.Distance(head.position, palm) <= GetHandReach(automaticWoodRight, scale)
				&& !ContactStroke.ShouldReleaseRearOrUnderBranchHold(head.position, gaze, palm, automaticWoodNormal, Time.time - automaticWoodStarted, scale)
				&& TryPlaceBranchAcquisition(automaticWoodRight, palm, automaticWoodCollider, automaticWoodPoint, gaze, scale))
			{
				ReleaseWallHand(!automaticWoodRight, gaze, scale);
				currentLocomotionState = "Automatic wood reach: gaze controls travel, not support selection";
				return true;
			}
			failedWoodCollider = automaticWoodCollider;
			failedWoodPoint = automaticWoodPoint;
			failedWoodUntil = Time.time + 0.45f;
			automaticWoodCollider = null;
		}
		if (Time.time < nextAutomaticWoodScan) return false;
		nextAutomaticWoodScan = Time.time + 0.06f;
		float best = float.NegativeInfinity;
		Vector3 horizontal = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
		if (horizontal.sqrMagnitude < 0.01f) horizontal = Vector3.forward;
		// Probe real nearby surfaces in ALL directions (front, sides, overhead, and adjacent rear)
		// so we never miss branches above, beside, or right behind the player!
		float maxArmReach = Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale));
		for (int i = 0; i < 34; i++)
		{
			Vector3 direction;
			if (i == 24) direction = Vector3.up;
			else if (i == 25) direction = Vector3.down;
			else if (i >= 26)
			{
				// Extra dense upper-hemisphere ring (45 deg up) so overhead branches are NEVER missed!
				direction = (Quaternion.AngleAxis((i - 26) * 45f, Vector3.up) * horizontal * 0.55f + Vector3.up * 0.84f).normalized;
			}
			else
			{
				direction = (Quaternion.AngleAxis((i % 8) * 45f, Vector3.up) * horizontal + Vector3.up * ((i / 8 - 1) * 0.65f)).normalized;
			}
			if (!Physics.SphereCast(head.position, PalmRadius(scale) * 0.75f, direction, out var hit, maxArmReach,
				ContactMask, QueryTriggerInteraction.Ignore) && !Physics.Raycast(head.position, direction, out hit, maxArmReach,
				ContactMask, QueryTriggerInteraction.Ignore)) continue;
			if (!IsBranchSurface(hit.collider, hit.point, scale)) continue;
			// If the ray hit the underside or opposing face of a branch, reposition onto the top or
			// forward-supporting face of that branch so the hand lands where it can push effectively!
			Vector3 hitPt = hit.point;
			Vector3 hitNorm = hit.normal.normalized;
			RepositionBelowBranchTarget(hit.collider, head.position, gaze, scale, maxArmReach, ref hitPt, ref hitNorm);
			hit.point = hitPt;
			hit.normal = hitNorm;
			if (IsIdleBranchCoolingDown(hit.collider, hit.point, scale)) continue;
			if (hit.collider == failedWoodCollider && Time.time < failedWoodUntil
				&& Vector3.Distance(hit.point, failedWoodPoint) < 0.2f * scale) continue;
			if (hit.collider == releasedWoodCollider && Time.time < releasedWoodUntil
				&& Vector3.Distance(hit.point, releasedWoodPoint) < 0.35f * scale) continue;
			Vector3 incoming = departureSampleValid ? observedDepartureVelocity : Vector3.zero;
			// Do not let IsForwardCatch veto grabbing the top or side of a branch when jumping up from below!
			if (hit.normal.y < -0.10f && !ContactStroke.IsForwardCatch(incoming, hit.normal, scale)) continue;
			// Human gate: never reach for wood we cannot actually swing off. The hit-off launch (from this
			// face, along gaze) must leave the surface and still point where we are looking, and the palm
			// must be comfortably inside arm reach (not a straining 100% reach that never connects).
			Vector3 gateLaunch = ComputeFallbackBranchLaunch(gaze, hit.normal, hit.point.y > head.position.y - 0.18f * scale && hit.normal.y < 0.20f && gaze.y >= -0.14f, 1f).normalized;
			if (Vector3.Dot(gateLaunch, hit.normal) < 0.05f) continue;
			if (Vector3.Dot(gateLaunch, gaze.normalized) < 0.45f) continue;
			if (Vector3.Distance(head.position, hit.point + hit.normal * ContactStroke.PalmStandoff(PalmRadius(scale))) > maxArmReach * 0.92f) continue;
			bool canPush = true;
			bool preferredRight = ContactStroke.SelectBranchArmSide(head.position, head.right, hit.point, !lastBranchHandRight, scale);
			for (int h = 0; h < 2; h++)
			{
				bool right = h == 0 ? preferredRight : !preferredRight;
				var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
				if (hand.isColliding || hand.wasColliding) continue;
				// Reject extreme cross-body reaches while allowing front center-line reaches (especially overhead)
				float sideCheck = Vector3.Dot(hit.point - head.position, head.right);
				if ((right && sideCheck < -0.22f * scale) || (!right && sideCheck > 0.22f * scale)) continue;
				Vector3 palm = hit.point + hit.normal * ContactStroke.PalmStandoff(PalmRadius(scale));
				Vector3 staging = hit.point + hit.normal * (PalmRadius(scale) + 0.04f * scale);
				if (Vector3.Distance(head.position, palm) > GetHandReach(right, scale)) continue;
				// When reaching up and around an overhead branch from below, allow reaching onto its top/side
				// even if the straight line from the hand below clips that same branch collider.
				bool wrappingOverhead = hit.point.y > head.position.y + 0.05f * scale && hit.normal.y >= -0.05f;
				if (!wrappingOverhead && !IsPalmPathClear(hand.GetLastPosition(), staging, PalmRadius(scale))) continue;
				float sideBonus = (right == preferredRight) ? 2.5f : 0f;
				float launchAlign = Mathf.Max(0f, Vector3.Dot(hit.normal.normalized, gaze.normalized)) * 2.5f;
				float topLeverage = (gaze.y >= -0.15f && hit.normal.y > 0.35f) ? 3.2f : (hit.normal.y > 0.1f ? 1.2f : -0.5f);
				float verticalDirBonus = Mathf.Abs(gaze.y) > 0.14f
					? Mathf.Sign(gaze.y) * ((hit.point.y - head.position.y) / scale) * 2.8f : 0f;
				float score = (canPush ? 3.5f : 0f) + topLeverage + launchAlign + sideBonus + verticalDirBonus
					- hit.distance / scale - Vector3.Distance(hand.GetLastPosition(), staging) / scale * 0.5f;
				if (score <= best) continue;
				best = score;
				automaticWoodCollider = hit.collider;
				automaticWoodPoint = hit.point;
				automaticWoodNormal = hit.normal;
				automaticWoodRight = right;
			}
		}
		if (automaticWoodCollider == null) return false;
		automaticWoodStarted = Time.time;
		contactTravelIntent = Vector3.zero;
		TryPlaceBranchAcquisition(automaticWoodRight, automaticWoodPoint + automaticWoodNormal * ContactStroke.PalmStandoff(PalmRadius(scale)),
			automaticWoodCollider, automaticWoodPoint, gaze, scale);
		ReleaseWallHand(!automaticWoodRight, gaze, scale);
		currentLocomotionState = "Automatic wood acquisition / awaiting actual contact";
		return true;
	}

	private static bool TryReplantBranchSupport(bool supportRight, Vector3 gaze, float scale)
	{
		var support = supportRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		var receiving = supportRight ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
		if (receiving.isColliding && receiving.wasColliding
			&& IsBranchSurface(receiving.lastHitInfo.collider, receiving.lastHitInfo.point, scale)
			&& ContactStroke.TryBranchLaunchDirection(gaze, receiving.lastHitInfo.normal, out _)
			&& ContactStroke.IsUsefulReplant(support.lastHitInfo.point, receiving.lastHitInfo.point, gaze, scale))
		{
			ReleaseWallHand(supportRight, gaze, scale);
			branchNeedsReplant = false;
			branchReplantTargetValid = false;
			settlingBranchCollider = null;
			stalledContactTime = 0f;
			branchStrokeVelocity = Vector3.zero;
			lastBranchHandRight = supportRight;
			contactMotionNotice = "Real wood support handoff: retrying directional hit";
			return true;
		}
		contactTravelIntent = Vector3.zero;
		SetHandPlacement(supportRight, support.GetLastPosition(), SurfaceRotation(gaze, support.lastHitInfo.normal), GetHandReach(supportRight, scale) / scale, true);
		if (Time.time - branchReplantStarted > 0.35f)
		{
			branchNeedsReplant = false;
			nextBranchPlanRetry = Time.time + 0.15f;
			lastBranchPlanGaze = gaze;
			ReleaseWallHand(!supportRight, gaze, scale);
			NoteMovementGeometry("local wood replant not acquired");
			contactMotionNotice = "Local wood replant unavailable: retaining support / retrying gaze";
			return true;
		}
		if (branchReplantTargetValid)
		{
			branchReplantTargetValid = ContactStroke.IsUsefulReplant(support.lastHitInfo.point, branchReplantPoint, gaze, scale)
				&& TryPlaceBranchAcquisition(!supportRight, branchReplantPoint + branchReplantNormal * ContactStroke.PalmStandoff(PalmRadius(scale)),
					support.lastHitInfo.collider, branchReplantPoint, gaze, scale);
			if (!branchReplantTargetValid) ReleaseWallHand(!supportRight, gaze, scale);
			contactMotionNotice = "No safe transfer: holding support / acquiring useful local palm";
			return true;
		}
		if (Time.time < nextBranchReplantScan)
		{
			ReleaseWallHand(!supportRight, gaze, scale);
			contactMotionNotice = "No safe transfer: holding support / acquiring useful local palm";
			return true;
		}
		nextBranchReplantScan = Time.time + 0.06f;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 along = Vector3.ProjectOnPlane(gaze, support.lastHitInfo.normal).normalized;
		Vector3 probe = support.lastHitInfo.point + along * (0.18f * scale);
		bool found = false;
		if (TryProjectContact(support.lastHitInfo.collider, probe, support.lastHitInfo.normal, scale, out var point, out var normal)
			&& ContactStroke.IsUsefulBranchContact(normal, gaze)
			&& ContactStroke.IsUsefulReplant(support.lastHitInfo.point, point, gaze, scale))
		{
			found = TryPlaceBranchAcquisition(!supportRight, point + normal * ContactStroke.PalmStandoff(PalmRadius(scale)), support.lastHitInfo.collider, point, gaze, scale);
			if (found) { branchReplantPoint = point; branchReplantNormal = normal; }
		}
		// Search a small patch on the SAME physical limb, including top and far-side
		// faces along gaze so reaching around a trunk/limb does not loop on the near face.
		Vector3 lookDir = gaze.sqrMagnitude > 0.01f ? gaze.normalized : Vector3.forward;
		for (int i = 0; !found && i < 31; i++)
		{
			RaycastHit hit;
			if (i < 27)
			{
				Vector3 sample = support.lastHitInfo.point + new Vector3(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1) * (0.18f * scale);
				Vector3 ray = sample - head;
				if (!support.lastHitInfo.collider.Raycast(new Ray(head, ray.normalized), out hit, ray.magnitude + 0.2f * scale)) continue;
			}
			else
			{
				Vector3 probeDir = i == 27 ? lookDir : i == 28 ? Vector3.up
					: i == 29 ? (lookDir + Vector3.up).normalized : (lookDir - support.lastHitInfo.normal).normalized;
				Vector3 origin = support.lastHitInfo.point + probeDir * (0.55f * scale);
				if (!support.lastHitInfo.collider.Raycast(new Ray(origin, -probeDir), out hit, 0.70f * scale)) continue;
			}
			if (!ContactStroke.TryBranchLaunchDirection(gaze, hit.normal, out _)
				|| !ContactStroke.IsUsefulReplant(support.lastHitInfo.point, hit.point, gaze, scale)) continue;
			Vector3 goal = hit.point + hit.normal * ContactStroke.PalmStandoff(PalmRadius(scale));
			if (Vector3.Distance(head, goal) > GetHandReach(!supportRight, scale)) continue;
			found = TryPlaceBranchAcquisition(!supportRight, goal, support.lastHitInfo.collider, hit.point, gaze, scale);
			if (found) { branchReplantPoint = hit.point; branchReplantNormal = hit.normal; }
		}
		branchReplantTargetValid = found;
		if (!found) ReleaseWallHand(!supportRight, gaze, scale);
		contactMotionNotice = "No travel: holding real support / repositioning other palm";
		return true;
	}

	private static bool TryFindReachableSurface(Transform head, Vector3 gaze, float scale, bool branchOnly,
		out Collider? bestCollider, out Vector3 bestPoint, out Vector3 bestNormal, out bool handRight)
	{
		bestCollider = null;
		bestPoint = Vector3.zero;
		bestNormal = Vector3.up;
		handRight = !lastBranchHandRight;
		Vector3 origin = head.position;
		float reach = Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale));
		Collider[] nearby = Physics.OverlapSphere(origin, reach + PalmRadius(scale), ContactMask, QueryTriggerInteraction.Ignore);
		float bestScore = float.NegativeInfinity;
		Vector3 look = gaze.sqrMagnitude > 0.001f ? gaze.normalized : head.forward;
		for (int i = 0; i < nearby.Length; i++)
		{
			Collider collider = nearby[i];
			if (collider == null || collider.isTrigger || IsPlayerCollider(collider)) continue;
			Vector3 toCenter = collider.bounds.center - origin;
			if (toCenter.sqrMagnitude < 0.0001f) continue;
			Vector3 hitPoint;
			Vector3 normal;
			if (collider.Raycast(new Ray(origin, toCenter.normalized), out RaycastHit hit, reach + PalmRadius(scale)))
			{
				hitPoint = hit.point;
				normal = hit.normal.normalized;
			}
			else
			{
				hitPoint = SafeClosestPoint(collider, origin);
				Vector3 outward = origin - hitPoint;
				if (outward.sqrMagnitude < 0.0001f) continue;
				normal = outward.normalized;
				if (!collider.Raycast(new Ray(hitPoint + normal * (0.35f * scale), -normal), out hit, 0.70f * scale)) continue;
				hitPoint = hit.point;
				normal = hit.normal.normalized;
			}
			if (Vector3.Dot(normal, origin - hitPoint) < 0f) normal = -normal;
			if (branchOnly)
			{
				RepositionBelowBranchTarget(collider, origin, look, scale, reach, ref hitPoint, ref normal);
			}
			if (branchOnly ? !IsBranchSurface(collider, hitPoint, scale) : Mathf.Abs(normal.y) >= 0.35f) continue;
			bool isRight = Vector3.Dot(hitPoint - origin, head.right) >= 0f;
			float handReach = GetHandReach(isRight, scale);
			Vector3 palm = hitPoint + normal * ContactStroke.PalmStandoff(PalmRadius(scale));
			float distance = Vector3.Distance(origin, palm);
			if (distance > handReach || Mathf.Abs(palm.y - origin.y) > handReach * 0.98f) continue;
			var reachHand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			bool wrappingOverhead = branchOnly && hitPoint.y > origin.y + 0.05f * scale && normal.y >= -0.05f;
			if (!wrappingOverhead && !reachHand.isColliding && !reachHand.wasColliding
				&& !IsPalmPathClear(reachHand.GetLastPosition(), hitPoint + normal * (PalmRadius(scale) + 0.04f * scale), PalmRadius(scale))) continue;
			Vector3 toSurface = hitPoint - origin;
			float alignment = Vector3.Dot(toSurface.normalized, look);
			if (alignment < -0.15f) continue;
			float vertical = Mathf.Abs(look.y) > 0.25f ? Mathf.Sign(look.y) * toSurface.normalized.y : 0f;
			float score = alignment * 5f + vertical * 3f - distance * 0.4f;
			if (score <= bestScore) continue;
			bestScore = score;
			bestCollider = collider;
			bestPoint = hitPoint;
			bestNormal = normal;
			handRight = isRight;
		}
		return bestCollider != null;
	}

	public static bool TryFindReachableBranchSurface(Transform head, Vector3 gaze, float scale,
		out Collider? collider, out Vector3 point, out Vector3 normal, out bool handRight)
	{
		return TryFindReachableSurface(head, gaze, scale, true, out collider, out point, out normal, out handRight);
	}

	private static bool StartGroundTransition(bool branchOnly, Transform head, Vector3 gaze, float scale,
		Vector3 targetBranch, Collider? groundCollider, Vector3 groundPoint, Vector3 groundNormal,
		Vector3 rightGroundPos, Quaternion rightGroundRot, Vector3 leftGroundPos, Quaternion leftGroundRot)
	{
		if (branchOnly && (targetBranch == Vector3.zero
			|| !ContactStroke.IsBranchTargetCandidate(head.position, targetBranch, lastSwungTarget, gaze, scale))) return false;
		if (groundCollider == null && Physics.Raycast(head.position + Vector3.up * (0.25f * scale), Vector3.down,
			out var groundHit, 1.25f * scale, ContactMask, QueryTriggerInteraction.Ignore)
			&& groundHit.collider != null && !IsPlayerCollider(groundHit.collider) && groundHit.normal.y >= 0.35f
			&& !IsBranchSurface(groundHit.collider, groundHit.point, scale))
		{
			groundCollider = groundHit.collider;
			groundPoint = groundHit.point;
			groundNormal = groundHit.normal;
		}
		// Keep ground sprinting until a branch is directly reachable by hand or within a
		// close, reliable single-arm jump distance. Reaching a directly reachable branch
		// first avoids premature distant jumps from the ground that fall short.
		if (!TryFindReachableSurface(head, gaze, scale, branchOnly,
			out var collider, out var point, out var normal, out var isRight))
			return branchOnly && TryStartGroundBranchLaunch(head, gaze, scale, targetBranch, groundCollider, groundPoint, groundNormal);
		if (branchOnly && Vector3.Distance(point, targetBranch) > 1.8f * scale)
			return TryStartGroundBranchLaunch(head, gaze, scale, targetBranch, groundCollider, groundPoint, groundNormal);
		if (transitionContactCollider != collider || transitionContactIsWall == branchOnly)
		{
			wallStrokeCollider = collider;
			wallActiveRight = isRight;
			ResetWallStroke();
		}
		transitionContactCollider = collider;
		transitionContactIsWall = !branchOnly;
		transitionContactRight = isRight;
		transitionContactPoint = point;
		transitionContactNormal = normal;
		transitionLostContactTime = 0f;
		transitionTravel = gaze.normalized;
		transitionSupportCollider = groundCollider;
		transitionSupportPoint = groundPoint;
		transitionSupportNormal = groundNormal.sqrMagnitude > 0.1f ? groundNormal.normalized : Vector3.up;
		Vector3 verifiedGroundPoint = groundPoint;
		Vector3 verifiedGroundNormal = transitionSupportNormal;
		bool hasGroundSupport = groundCollider != null && TryProjectContact(groundCollider, groundPoint,
			transitionSupportNormal, scale, out verifiedGroundPoint, out verifiedGroundNormal);
		if (hasGroundSupport)
		{
			transitionSupportPoint = verifiedGroundPoint;
			transitionSupportNormal = verifiedGroundNormal;
		}
		bool supportRight = !isRight;
		Vector3 savedIntent = contactTravelIntent;
		contactTravelIntent = Vector3.zero;
		if (supportRight)
		{
			var supportHand = GTPlayer.Instance.RightHand;
			Vector3 supportTarget = supportHand.isColliding && supportHand.lastHitInfo.collider == groundCollider
				? supportHand.GetLastPosition() : hasGroundSupport
				? transitionSupportPoint + transitionSupportNormal * ContactStroke.PalmStandoff(PalmRadius(scale))
				: rightGroundPos;
			SetHandPlacement(true, supportTarget, hasGroundSupport ? SurfaceRotation(gaze, transitionSupportNormal) : rightGroundRot,
				GetHandReach(true, scale) / scale, hasGroundSupport);
		}
		else
		{
			var supportHand = GTPlayer.Instance.LeftHand;
			Vector3 supportTarget = supportHand.isColliding && supportHand.lastHitInfo.collider == groundCollider
				? supportHand.GetLastPosition() : hasGroundSupport
				? transitionSupportPoint + transitionSupportNormal * ContactStroke.PalmStandoff(PalmRadius(scale))
				: leftGroundPos;
			SetHandPlacement(false, supportTarget, hasGroundSupport ? SurfaceRotation(gaze, transitionSupportNormal) : leftGroundRot,
				GetHandReach(false, scale) / scale, hasGroundSupport);
		}
		contactTravelIntent = savedIntent;
		if (!TryPlaceBranchAcquisition(isRight, point + normal * ContactStroke.PalmStandoff(PalmRadius(scale)), collider, point, gaze, scale))
		{
			ClearGroundTransition();
			ReleaseWallHand(isRight, gaze, scale);
			return false;
		}
		currentLocomotionState = branchOnly ? "Ground-to-Branch Contact Reach" : "Ground-to-Wall Contact Reach";
		return true;
	}

	public static bool BeginContactTransition(bool branchOnly, Transform head, Vector3 gaze, float scale,
		Vector3 targetBranch, Collider groundCollider, Vector3 groundPoint, Vector3 groundNormal,
		Vector3 rightGroundPos, Quaternion rightGroundRot, Vector3 leftGroundPos, Quaternion leftGroundRot)
		=> StartGroundTransition(branchOnly, head, gaze, scale, targetBranch, groundCollider, groundPoint, groundNormal,
			rightGroundPos, rightGroundRot, leftGroundPos, leftGroundRot);

	private static bool TryStartGroundBranchLaunch(Transform head, Vector3 gaze, float scale, Vector3 destination,
		Collider? groundCollider, Vector3 point, Vector3 normal)
	{
		Vector3 delta = destination - head.position;
		float horizontalDist = Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
		if (groundCollider == null || gaze.y <= 0.12f || delta.magnitude > 5.2f * scale || horizontalDist > 4.2f * scale || delta.y > 4.2f * scale
			|| !IsGroundSupport(groundCollider, point, normal, scale)) return false;
		float jumpLimit = Mathf.Max(GTPlayer.Instance.maxJumpSpeed * 1.25f, 10.5f) * scale;
		if (!TryPlanBranchCatch(head.position, destination, normal, gaze, jumpLimit, scale, out var launch, out _))
		{
			// Compute an explosive diagonal ground jump aimed at the branch so ground-to-branch
			// launches high and forward into arm reach of the branch!
			Vector3 toDest = delta.sqrMagnitude > 0.01f ? delta.normalized : gaze.normalized;
			Vector3 flatToDest = Vector3.ProjectOnPlane(toDest, Vector3.up);
			if (flatToDest.sqrMagnitude < 0.01f) flatToDest = Vector3.ProjectOnPlane(gaze, Vector3.up);
			flatToDest = flatToDest.sqrMagnitude > 0.01f ? flatToDest.normalized : Vector3.forward;
			float upBias = Mathf.Clamp(0.72f + Mathf.Max(0f, delta.y) / (4.0f * scale) * 0.22f, 0.72f, 0.94f);
			float horizBias = Mathf.Sqrt(Mathf.Max(0.10f, 1f - upBias * upBias));
			Vector3 jumpDir = (flatToDest * horizBias + Vector3.up * upBias).normalized;
			launch = jumpDir * Mathf.Clamp(Mathf.Max(jumpLimit, 11.2f * scale), 10.5f * scale, 13.5f * scale);
			if (TryResolveBranchSurface(destination, head.position, scale, out var jumpPlan))
			{
				jumpPlan.launch = launch;
				jumpPlan.flight = Mathf.Clamp(delta.magnitude / Mathf.Max(launch.magnitude, 4f * scale), 0.22f, 0.75f);
				plannedBranchCatch = jumpPlan;
			}
		}
		else
		{
			// Ensure the planned ground jump always has strong upward pop so it clears branch height!
			float minUp = Mathf.Clamp(0.68f + Mathf.Max(0f, delta.y) / (4.5f * scale) * 0.20f, 0.68f, 0.90f);
			Vector3 dir = launch.normalized;
			if (dir.y < minUp)
			{
				Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
				flat = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.ProjectOnPlane(gaze, Vector3.up).normalized;
				dir = (flat * Mathf.Sqrt(Mathf.Max(0.10f, 1f - minUp * minUp)) + Vector3.up * minUp).normalized;
			}
			launch = dir * Mathf.Clamp(Mathf.Max(launch.magnitude, 11.0f * scale), 10.5f * scale, 13.5f * scale);
		}
		bool right = GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider == groundCollider;
		bool left = GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider == groundCollider;
		transitionContactRight = right || !left && Vector3.Distance(GTPlayer.Instance.RightHand.GetLastPosition(), point)
			<= Vector3.Distance(GTPlayer.Instance.LeftHand.GetLastPosition(), point);
		transitionSupportCollider = groundCollider;
		transitionSupportPoint = point;
		transitionSupportNormal = normal.normalized;
		groundBranchDestination = destination;
		groundBranchLaunchStarted = Time.time;
		groundBranchLaunchPending = true;
		branchLaunchDirection = launch;
		branchPushGaze = gaze;
		lastBranchHandRight = transitionContactRight;
		branchStrokeVelocity = Vector3.zero;
		branchPushElapsed = 0f;
		return ContinueGroundBranchLaunch(head, gaze, scale);
	}

	private static bool ContinueGroundBranchLaunch(Transform head, Vector3 gaze, float scale)
	{
		bool right = transitionContactRight;
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (!enableBranches || !enableGround || Time.time - groundBranchLaunchStarted > 0.55f
			|| transitionSupportCollider == null)
		{
			ClearGroundTransition();
			plannedBranchCatch = default;
			return false;
		}
		bool confirmed = hand.isColliding && hand.lastHitInfo.collider != null && hand.lastHitInfo.normal.y >= 0.35f;
		float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.04f);
		contactTransferPush = true;
		contactTravelIntent = branchLaunchDirection;
		if (!PrepareBranchCatchHand(!right, scale))
		{
			// Throw the free catching arm high & wide toward the first branch during takeoff (videoplayback.mp4 00:19-00:20)!
			var freeHand = !right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			if (freeHand.isColliding || freeHand.wasColliding)
			{
				ReleaseWallHand(!right, gaze, scale);
			}
			else
			{
				float freeSide = !right ? 1f : -1f;
				Vector3 toDest = (groundBranchDestination - head.position).sqrMagnitude > 0.01f
					? (groundBranchDestination - head.position).normalized : gaze.normalized;
				Vector3 takeoffLead = head.position
					+ toDest * (0.48f * scale)
					+ head.right * (freeSide * 0.30f * scale)
					+ Vector3.up * (0.22f * scale);
				float freeReach = GetHandReach(!right, scale);
				takeoffLead = ContactStroke.ClampReach(takeoffLead, head.position, freeReach * 0.85f);
				SetHandPlacement(!right, Vector3.MoveTowards(freeHand.GetLastPosition(), takeoffLead, 13.0f * scale * dt),
					SurfaceRotation(toDest, Vector3.up, !right, false, 0.25f), freeReach / scale, false);
			}
		}
		Rigidbody body = GTPlayer.Instance.GetComponent<Rigidbody>();
		Vector3 bodyVel = body != null ? body.linearVelocity : (departureSampleValid ? observedDepartureVelocity : Vector3.zero);
		bool transferReady = departureSampleValid && ContactStroke.IsTransferVelocityReady(observedDepartureVelocity, branchLaunchDirection, scale);
		// Release into airborne branch-catch once we've delivered a full upward jump push!
		bool jumpLaunched = branchPushElapsed >= 0.045f && (transferReady || bodyVel.y >= 4.8f * scale || branchPushElapsed >= 0.135f);
		if (confirmed && jumpLaunched)
		{
			lockedBranchTarget = targetedNextBranch = groundBranchDestination;
			lockedTargetTime = Time.time;
			branchCatchDeadline = ContactStroke.BranchCatchDeadline(Time.time, plannedBranchCatch.flight > 0.05f ? plannedBranchCatch.flight : 0.70f);
			airborneRescueUntil = Time.time + AirborneRescueWindow;
			lastBranchHandRight = right;
			branchReleaseTime = Time.time;
			ReleaseWallHand(right, gaze, scale);
			ClearGroundTransition();
			currentLocomotionState = "Single-arm ground launch / branch catch";
			return true;
		}
		if (!confirmed)
		{
			if (branchPushElapsed > 0f)
			{
				// Contact ended after pushing off the ground -> immediately transition to airborne branch catch!
				lockedBranchTarget = targetedNextBranch = groundBranchDestination;
				lockedTargetTime = Time.time;
				branchCatchDeadline = ContactStroke.BranchCatchDeadline(Time.time, plannedBranchCatch.flight > 0.05f ? plannedBranchCatch.flight : 0.70f);
				airborneRescueUntil = Time.time + AirborneRescueWindow;
				branchReleaseTime = Time.time;
				ClearGroundTransition();
				UpdateCommittedCatch(scale);
				return true;
			}
			// Drive the jump hand rapidly straight DOWN onto the ground collider to plant for the jump punch!
			contactTravelIntent = Vector3.zero;
			Vector3 fromAir = hand.GetLastPosition();
			Vector3 floorGoal = transitionSupportPoint - transitionSupportNormal * (0.015f * scale);
			float reach = GetHandReach(right, scale);
			Vector3 slamTarget = ContactStroke.ClampReach(
				Vector3.MoveTowards(fromAir, floorGoal, 16.0f * scale * dt), head.position, reach);
			SetHandPlacement(right, slamTarget, SurfaceRotation(branchLaunchDirection, transitionSupportNormal), reach / scale, true);
			currentLocomotionState = "Single-arm ground launch / planting palm";
			return true;
		}
		branchPushElapsed += dt;
		Vector3 from = hand.GetLastPosition();
		Vector3 normal = hand.lastHitInfo.normal.normalized;
		// Drive the palm directly OPPOSITE branchLaunchDirection (DOWN into the floor + BACK)!
		// Combine BranchPushCandidate's planar push with the full downward normal punch into the floor
		// so GTPlayer.IterativeCollisionSphereCast launches the body UPWARD into the branches!
		float jumpSpeed = Mathf.Clamp(Mathf.Max(branchLaunchDirection.magnitude, 12.8f * scale), 12.0f * scale, 14.0f * scale);
		Vector3 jumpDir = branchLaunchDirection.sqrMagnitude > 0.001f ? branchLaunchDirection.normalized : (Vector3.up * 0.85f + Vector3.ProjectOnPlane(gaze, Vector3.up).normalized * 0.52f).normalized;
		branchStrokeVelocity = jumpDir * jumpSpeed;
		Vector3 planarCandidate = ContactStroke.BranchPushCandidate(from, branchStrokeVelocity, normal, scale, dt, 0f);
		float normalLaunchSpeed = Mathf.Max(0f, Vector3.Dot(branchStrokeVelocity, normal));
		Vector3 target = planarCandidate - normal * (normalLaunchSpeed * dt);
		target = ContactStroke.ReachLimitedStroke(from, target, head.position, GetHandReach(right, scale));
		strokeCommanded = true;
		contactTravelIntent = branchStrokeVelocity;
		contactTransferPush = true;
		SetHandPlacement(right, target, SurfaceRotation(branchLaunchDirection, normal), GetHandReach(right, scale) / scale, true);
		currentLocomotionState = "Single-arm ground-to-branch explosive jump push";
		return true;
	}

	private static bool ReachTowardSurface(bool branchOnly, Transform head, Vector3 gaze, float scale)
	{
		if (!TryFindReachableSurface(head, gaze, scale, branchOnly, out var collider, out var point, out var normal, out var isRight))
			return false;
		if (transitionContactCollider == null || transitionContactCollider != collider || transitionContactIsWall == branchOnly)
		{
			transitionContactCollider = collider;
			transitionContactIsWall = !branchOnly;
			transitionContactRight = isRight;
			transitionContactPoint = point;
			transitionContactNormal = normal;
			transitionLostContactTime = 0f;
		}
		var activeHand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (activeHand.isColliding && activeHand.lastHitInfo.collider == collider)
		{
			if (branchOnly)
			{
				branchSwingCollider = collider;
				ClearGroundTransition();
				BeginBranchStroke(activeHand.lastHitInfo.point, activeHand.lastHitInfo.normal, isRight, gaze, scale);
				if (isBranchSwinging) ExecuteBranchStroke(scale);
				return true;
			}
			else
			{
				Vector3 wallContact = activeHand.lastHitInfo.point;
				Vector3 wallNormal = activeHand.lastHitInfo.normal;
				ClearGroundTransition();
				ExecuteWallStroke(collider, wallContact, wallNormal, gaze, scale);
				return true;
			}
		}
		else
		{
			transitionLostContactTime += Mathf.Min(Time.deltaTime, 0.04f);
			if (transitionLostContactTime > 0.22f)
			{
				ClearGroundTransition();
				ReleaseWallHand(isRight, gaze, scale);
				return false;
			}
		}
		Vector3 target = point + normal * ContactStroke.PalmStandoff(PalmRadius(scale));
		if (!TryPlaceBranchAcquisition(isRight, target, collider, point, gaze, scale))
		{
			ClearGroundTransition();
			ReleaseWallHand(isRight, gaze, scale);
			return false;
		}
		bool other = !isRight;
		ReleaseWallHand(other, gaze, scale);
		currentLocomotionState = branchOnly ? "Ground-to-Branch Contact Reach" : "Ground-to-Wall Contact Reach";
		return true;
	}
	private static bool CheckPhysicalBranchContact(Transform head, out Vector3 branchContact,
		out Vector3 branchNormal, out bool useRightHand, out bool isOverhead)
	{
		branchContact = Vector3.zero;
		branchNormal = Vector3.up;
		useRightHand = !lastBranchHandRight;
		isOverhead = false;
		float scale = GTPlayer.Instance.scale > 0.01f ? GTPlayer.Instance.scale : 1f;
		var heldSupport = settlingBranchRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		bool retainedSupport = heldSupport.isColliding && heldSupport.lastHitInfo.collider == settlingBranchCollider
			&& Vector3.Distance(heldSupport.lastHitInfo.point, settlingBranchPoint) <= 0.18f * scale;
		bool firstRight = retainedSupport ? settlingBranchRight : !lastBranchHandRight;
		var preferred = firstRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		var alternate = firstRight ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
		Vector3 branchPos = preferred.isColliding ? preferred.lastHitInfo.point : (alternate.isColliding ? alternate.lastHitInfo.point : Vector3.zero);
		if (!retainedSupport && branchPos != Vector3.zero)
		{
			float sideVal = Vector3.Dot(branchPos - head.position, head.right);
			if (sideVal > 0.04f * scale) firstRight = true;
			else if (sideVal < -0.04f * scale) firstRight = false;
			preferred = firstRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			alternate = firstRight ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
		}
		// A new useful native palm wins over an old opposing face. Merely touching
		// a second patch must not force a release/replant cycle before the hit.
		if (!ContactStroke.IsUsefulBranchContact(preferred.lastHitInfo.normal, head.forward)
			&& alternate.isColliding && IsBranchTravelSurface(alternate.lastHitInfo.collider, alternate.lastHitInfo.point, scale)
			&& ContactStroke.IsUsefulBranchContact(alternate.lastHitInfo.normal, head.forward)) firstRight = !firstRight;
		for (int i = 0; i < 2; i++)
		{
			// Keep a settling/held palm's ownership while it remains real. Alternation
			// belongs to confirmed transfers, not incidental second-hand touches.
			bool isRight = i == 0 ? firstRight : !firstRight;
			var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			if (!hand.isColliding || hand.lastHitInfo.collider == null || !IsBranchTravelSurface(hand.lastHitInfo.collider, hand.lastHitInfo.point, scale)) continue;
			if (IsIdleBranchCoolingDown(hand.lastHitInfo.collider, hand.lastHitInfo.point, scale)) continue;
			if (hand.lastHitInfo.collider == releasedWoodCollider && Time.time < releasedWoodUntil) continue;
			bool rescueContact = automaticWoodCollider != null && hand.lastHitInfo.collider == automaticWoodCollider
				&& Vector3.Distance(hand.lastHitInfo.point, automaticWoodPoint) < 0.2f * scale;
			if (HasReleasedBranchCatch && !HasCommittedBranchContact(hand.lastHitInfo.collider, hand.lastHitInfo.point, scale))
			{
				// Ignore only the departing source palm. Any other real wood contact
				// is a shortfall landing and must not be thrown away for a stale marker.
				bool source = isRight == lastBranchHandRight
					&& (hand.lastHitInfo.collider == branchSwingCollider || hand.lastHitInfo.collider == releasedWoodCollider)
					&& Vector3.Distance(hand.lastHitInfo.point, branchSwingContact) < 0.35f * scale;
				if (source) continue;
				rescueContact = true;
			}
			Vector3 normal = hand.lastHitInfo.normal.normalized;
			if (Mathf.Abs(normal.y) < 0.7f && enableWalls && !IsNearKnownBranch(hand.lastHitInfo.point, 1.85f * scale)
				&& !IsStructuralCanopySurface(hand.lastHitInfo.collider, hand.lastHitInfo.point, scale)
				&& ContactStroke.WantsTreeScaling(head.forward)) continue;
			if (Vector3.Distance(head.position, hand.lastHitInfo.point) > GetHandReach(isRight, scale) + PalmRadius(scale)) continue;
			// Native contact is authoritative even just after an aborted stroke.
			// A time blacklist here discarded the only support while replanning.
			if ((rescueContact || HasCommittedBranchContact(hand.lastHitInfo.collider, hand.lastHitInfo.point, scale))
				&& settlingBranchCollider == hand.lastHitInfo.collider && settlingBranchRight == isRight
				&& Vector3.Distance(settlingBranchPoint, hand.lastHitInfo.point) <= 0.18f * scale
				&& ContactStroke.IsSupportSettled(hand.isColliding, hand.wasColliding, branchSupportElapsed))
			{
				automaticWoodCollider = null;
				lockedBranchTarget = Vector3.zero;
				branchCatchCollider = null;
				plannedBranchCatch = default;
				landedBranchCollider = hand.lastHitInfo.collider;
				landedBranchPoint = hand.lastHitInfo.point;
				landedBranchTime = Time.time;
				branchCatchDeadline = nextBranchPlanRetry = 0f;
				branchReleasing = false;
				branchStrokeVelocity = Vector3.zero;
			}
			branchContact = hand.lastHitInfo.point;
			branchNormal = normal;
			branchSwingCollider = hand.lastHitInfo.collider;
			useRightHand = isRight;
			isOverhead = normal.y < -0.35f;
			return true;
		}
		return false;
	}

	private static bool HasCommittedBranchContact(Collider collider, Vector3 point, float scale)
		=> lockedBranchTarget != Vector3.zero && ((collider == branchCatchCollider
			&& Vector3.Distance(point, branchCatchPoint) < 0.3f * scale)
			|| Vector3.Distance(point, lockedBranchTarget) < 0.3f * scale);

	// Gaze changes replan contacted pushes. A geometry-planned airborne catch stays
	// committed until real contact; existing momentum is native physics, never a force.
	// The renderer consumes this same commitment rather than showing another target mid-flight.
	private static Vector3 GetCommittedBranchTarget(Vector3 proposed)
	{
		return ContactStroke.CommittedTarget(lockedBranchTarget, proposed);
	}

	private static bool IsBranchTravelSurface(Collider collider, Vector3 point, float scale)
		=> collider != null && !IsPlayerCollider(collider) && !collider.isTrigger
			&& (IsBranchSurface(collider, point, scale) || IsBranchOrWood(collider));

	private static Vector3 FindLocalBranchCatch(Vector3 head, Vector3 gaze, Vector3 exclude, float scale)
	{
		Vector3 best = Vector3.zero;
		float score = float.NegativeInfinity;
		Vector3 across = Vector3.Cross(gaze, Vector3.up).normalized;
		if (across.sqrMagnitude < 0.01f) across = Vector3.right;
		Vector3 rise = Vector3.Cross(across, gaze).normalized;
		for (int i = 0; i < 9; i++)
		{
			Vector3 direction = (gaze + across * ((i % 3 - 1) * 0.15f) + rise * ((i / 3 - 1) * 0.15f)).normalized;
			if (!Physics.Raycast(head, direction, out var hit, 5f * scale, ContactMask, QueryTriggerInteraction.Ignore)
				|| !IsBranchTravelSurface(hit.collider, hit.point, scale)
				|| !ContactStroke.IsBranchTargetCandidate(head, hit.point, exclude, gaze, scale)) continue;
			float value = Vector3.Dot(direction, gaze.normalized) * 5f - hit.distance / scale;
			if (value <= score) continue;
			score = value;
			best = hit.point;
		}
		return best;
	}

	private static bool TryResolveBranchSurface(Vector3 node, Vector3 approach, float scale,
		out BranchCatchPlan surface)
	{
		surface = default;
		float best = float.PositiveInfinity;
		int count = Physics.OverlapSphereNonAlloc(node, 0.85f * scale, branchGeometryBuffer,
			ContactMask, QueryTriggerInteraction.Ignore);
		// Buffer saturation is not a complete geometry query: don't make a blind plan.
		if (count >= branchGeometryBuffer.Length) return false;
		for (int i = 0; i < count; i++)
		{
			Collider collider = branchGeometryBuffer[i];
			if (collider == null || collider.isTrigger || IsPlayerCollider(collider)) continue;
			for (int j = 0; j < 7; j++)
			{
				Vector3 origin = j == 0 ? approach : node + (j == 1 ? Vector3.up : j == 2 ? Vector3.down
					: j == 3 ? Vector3.right : j == 4 ? Vector3.left : j == 5 ? Vector3.forward : Vector3.back) * (0.85f * scale);
				Vector3 ray = node - origin;
				if (ray.sqrMagnitude < 0.0001f || !collider.Raycast(new Ray(origin, ray.normalized), out var hit,
					ray.magnitude + 0.45f * scale) || Vector3.Distance(hit.point, node) > 0.8f * scale
					|| !IsBranchTravelSurface(collider, hit.point, scale)) continue;
				// Prefer the face that supports pushing in our travel direction (top/forward-facing bark when going up or straight).
				if (Vector3.Dot(approach - hit.point, hit.normal) < PalmRadius(scale)
					|| !ContactStroke.IsForwardCatch(node - approach, hit.normal, scale)) continue;
				Vector3 travelDir = (node - approach).sqrMagnitude > 0.001f ? (node - approach).normalized : Vector3.forward;
				if (hit.normal.y < -0.35f && travelDir.y > -0.35f) continue;
				float topBonus = (travelDir.y >= -0.15f && hit.normal.y >= 0.35f) ? -0.35f * scale : (hit.normal.y < -0.25f ? 0.45f * scale : 0f);
				float score = Vector3.Distance(hit.point, node) + Vector3.Distance(hit.point, approach) * 0.15f + topBonus;
				if (score >= best) continue;
				best = score;
				surface = new BranchCatchPlan { collider = collider, node = node, point = hit.point,
					normal = hit.normal.normalized,
					palm = hit.point + hit.normal.normalized * ContactStroke.PalmStandoff(PalmRadius(scale)) };
			}
		}
		return surface.collider != null;
	}

	private static bool IsFlightCorridorClear(Vector3 from, Vector3 motion, float time, float scale)
	{
		float radius = GTPlayer.Instance.headCollider.radius * scale;
		Vector3 previous = from;
		if (Physics.CheckSphere(from, radius * 0.95f, ContactMask, QueryTriggerInteraction.Ignore)) return false;
		int steps = Mathf.CeilToInt(time / 0.04f);
		for (int i = 1; i <= steps; i++)
		{
			Vector3 next = ContactStroke.PredictPosition(from, motion, Physics.gravity, time * i / steps);
			Vector3 delta = next - previous;
			if (delta.sqrMagnitude > 0.000001f && Physics.SphereCast(previous, radius, delta.normalized,
				out var hit, delta.magnitude, ContactMask, QueryTriggerInteraction.Ignore)) return false;
			if (Physics.CheckSphere(next, radius * 0.95f, ContactMask, QueryTriggerInteraction.Ignore)) return false;
			previous = next;
		}
		return true;
	}

	// One speed scalar for planning: the native jump can only deliver NativeBranchLaunchCap
	// (~6.5x scale), so arcs are solved at min(human full-power request, native ceiling).
	private static float BranchStrokeLaunchSpeed(float scale)
		=> Mathf.Min(Mathf.Clamp(Mathf.Max(branchSpeed, 14f), 13.5f, 14f) * scale, NativeBranchLaunchCap(scale));

	private static bool TryPlanBranchCatch(Vector3 head, Vector3 branch, Vector3 normal, Vector3 gaze,
		float limit, float scale, out Vector3 launch, out float flightTime)
	{
		launch = Vector3.zero;
		flightTime = 0f;
		BranchCatchPlan plan = plannedBranchCatch;
		if (plan.collider == null || Vector3.Distance(plan.node, branch) > 0.15f * scale)
		{
			if (!TryResolveBranchSurface(branch, head, scale, out plan)) return false;
		}
		else if (!TryProjectContact(plan.collider, plan.point, plan.normal, scale, out var verified, out var verifiedNormal)
			|| Vector3.Distance(verified, plan.point) > 0.1f * scale) return false;
		float reach = Mathf.Min(GetHandReach(true, scale), GetHandReach(false, scale));
		Vector3 near = ContactStroke.CatchApproach(head, plan.palm, reach);
		float headClearance = GTPlayer.Instance.headCollider.radius * scale + 0.08f * scale;
		float separation = Vector3.Dot(near - plan.palm, plan.normal);
		plan.arrival = near + plan.normal * Mathf.Max(0f, headClearance - separation);
		if (!ContactStroke.IsCatchWindow(plan.arrival, plan.palm, plan.normal, reach, PalmRadius(scale))) return false;
		// Keep launch exactly on gaze, search speed/time for a hand-reachable catch.
		// Gravity bends flight; infeasible gaze holds support rather than steering elsewhere.
		float best = float.PositiveInfinity;
		float bestTime = 0f;
		float targetDist = Vector3.Distance(head, branch);
		float preferredSpeed = ContactStroke.DistanceBoostedBranchSpeed(branchSpeed, targetDist, gaze.y, limit, scale);
		for (int i = 0; i <= 30; i++)
		{
			float time = 0.18f + i * 0.04f;
			if (!ContactStroke.TryGazeTransferAtTime(head, plan.palm, plan.normal, reach, PalmRadius(scale),
				Physics.gravity, time, limit, normal, gaze, out var candidate)
				|| !ContactStroke.IsForwardCatch(candidate, plan.normal, scale)
				|| !ContactStroke.IsDirectedDeparture(candidate, plan.palm - head, gaze, scale)) continue;
			float score = ContactStroke.BranchTransferScore(candidate.magnitude, time, preferredSpeed);
			if (score >= best) continue;
			best = score;
			bestTime = time;
		}
		if (bestTime > 0f)
		{
			// Math search is cheap; limit expensive physics sweeps to seven nearby arcs.
			for (int i = 0; i < 7; i++)
			{
				float offset = i == 0 ? 0f : ((i + 1) / 2) * 0.08f * (i % 2 == 0 ? -1f : 1f);
				float time = bestTime + offset;
				if (time < 0.18f || time > 1.38f
					|| !ContactStroke.TryGazeTransferAtTime(head, plan.palm, plan.normal, reach, PalmRadius(scale),
						Physics.gravity, time, limit, normal, gaze, out var candidate)
					|| !ContactStroke.IsForwardCatch(candidate, plan.normal, scale)
					|| !ContactStroke.IsDirectedDeparture(candidate, plan.palm - head, gaze, scale) || !IsFlightCorridorClear(head, candidate, time, scale)) continue;
				launch = candidate;
				flightTime = time;
				break;
			}
		}
		if (flightTime <= 0f && ContactStroke.TryBallisticBranchLaunch(head, plan.palm, plan.normal, reach,
			PalmRadius(scale), Physics.gravity, limit, normal, gaze, out var ballistic, out var ballisticTime)
			&& ContactStroke.IsForwardCatch(ballistic, plan.normal, scale)
			&& IsFlightCorridorClear(head, ballistic, ballisticTime, scale))
		{
			launch = ballistic;
			flightTime = ballisticTime;
		}
		if (flightTime <= 0f) return false;
		plan.arrival = ContactStroke.PredictPosition(head, launch, Physics.gravity, flightTime);
		plan.launch = launch;
		plan.flight = flightTime;
		plannedBranchCatch = plan;
		return true;
	}

	private static void RefreshBranchIntent(Vector3 head, Vector3 gaze, float scale)
	{
		contactTravelIntent = gaze;
		contactTransferPush = false;
		if (branchWrapCollider != null) return;
		// Direct hits read live gaze in execution; route selection cannot cancel or
		// redirect them, even if a highlighted catch lies elsewhere.
		if (directBranchHit) return;
		if (!isBranchSwinging && lockedBranchTarget != Vector3.zero && branchCatchCollider == null
			&& plannedBranchCatch.collider == null && Time.time >= branchSteerScanTime)
		{
			branchSteerScanTime = Time.time + 0.06f;
			Vector3 gazeTarget = GetGazeTargetedBranch(head, gaze, scale, lastSwungTarget);
			if (gazeTarget != Vector3.zero && ContactStroke.IsGazeAligned(gazeTarget - head, gaze)
				&& Vector3.Distance(gazeTarget, lockedBranchTarget) > 0.15f * scale)
			{
				lockedBranchTarget = targetedNextBranch = gazeTarget;
				branchCatchCollider = null;
				plannedBranchCatch = default;
				lockedTargetTime = Time.time;
			}
		}
		Vector3 intentOrigin = head;
		bool changed = ContactStroke.ShouldRetargetBranch(intentOrigin, lockedBranchTarget, gaze);
		if (branchNeedsReplant && Vector3.Dot(lastBranchPlanGaze.normalized, gaze.normalized) < 0.995f)
		{
			branchNeedsReplant = branchReplantTargetValid = false;
			nextBranchPlanRetry = 0f;
		}
		if (isBranchSwinging && !branchReleasing)
		{
			// Steering updates the real push while contact exists, not only after a
			// 90-degree reversal. No body steering is fabricated once airborne.
			changed |= !ContactStroke.IsCurrentBranchGaze(branchPushGaze, gaze);
			// Never keep commanding an old-direction stroke during the scan cooldown.
			// If a checked replan cannot run now, cancel into real support below.
			if (changed && branchSwingCollider != null && Time.time >= branchSteerScanTime)
			{
				branchSteerScanTime = Time.time + 0.06f;
				Vector3 proposed = GetGazeTargetedBranch(head, gaze, scale, branchSwingContact);
				if (proposed != Vector3.zero && TryPlanBranchCatch(head, proposed, branchSwingPush, gaze,
					BranchStrokeLaunchSpeed(scale), scale, out var launch, out var flight))
				{
					lockedBranchTarget = targetedNextBranch = proposed;
					branchLaunchDirection = launch;
					branchStrokeVelocity = Vector3.zero;
					branchPushGaze = gaze;
					branchCatchCollider = null;
					return;
				}
			}
		}
		if (!changed) return;
		// Once release has begun, keep its catch. Native momentum cannot follow
		// a newly selected marker without another real contact.
		if (isBranchSwinging && branchReleasing) return;
		// During flight keep the feasible catch instead of steering a marker while
		// native momentum continues toward the old limb. Replan after real contact.
		if (!isBranchSwinging && HasReleasedBranchCatch) return;
		// A live swing keeps its committed plan and support: ExecuteBranchStroke's gaze
		// hysteresis owns cancellation and releases through BeginBranchRelease (armed catch).
		if (isBranchSwinging) return;
		plannedBranchCatch = default;
		lockedBranchTarget = Vector3.zero;
		branchCatchCollider = null;
		targetedNextBranch = Vector3.zero;
		contactMotionNotice = "Direction changed: retaining support / replanning";
	}

	private static void StartBranchTopPull(Vector3 contact, Vector3 normal, bool handRight, Vector3 gaze, float scale)
	{
		if (TryStartDirectBranchHit(contact, normal, handRight, gaze, scale)) return;
		lockedBranchTarget = targetedNextBranch = Vector3.zero;
		plannedBranchCatch = default;
		branchLaunchDirection = gaze.normalized * Mathf.Min(branchSpeed * scale, GTPlayer.Instance.maxJumpSpeed * scale * 0.85f);
		branchPushGaze = gaze;
		branchSwingContact = contact;
		branchSwingPush = normal.normalized;
		branchSwingHandRight = lastBranchHandRight = handRight;
		branchSwingStartTime = Time.time;
		branchPushElapsed = branchLostContactTime = 0f;
		branchStrokeVelocity = Vector3.zero;
		branchReleasing = false;
		isBranchSwinging = true;
		contactMotionNotice = "Confirmed top contact: upward gaze pull";
	}

	private static bool IsPalmPathClear(Vector3 from, Vector3 to, float radius)
	{
		Vector3 delta = to - from;
		if (Physics.CheckSphere(from, radius * 0.98f, ContactMask, QueryTriggerInteraction.Ignore)) return false;
		if (delta.sqrMagnitude < 0.000001f) return true;
		return !Physics.SphereCast(from, radius, delta.normalized, out var hit, delta.magnitude,
			ContactMask, QueryTriggerInteraction.Ignore);
	}

	private static bool TryBeginBranchWrap(Vector3 contact, Vector3 normal, bool supportRight, Vector3 gaze, float scale)
	{
		if (!ContactStroke.ShouldWrapBranch(normal, gaze) || branchSwingCollider == null) return false;
		Transform head = GorillaTagger.Instance.headCollider.transform;
		bool reachRight = !supportRight;
		float reach = GetHandReach(reachRight, scale);
		float radius = PalmRadius(scale);
		Vector3 side = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized * (reachRight ? 1f : -1f);
		Vector3 start = (reachRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand).GetLastPosition();
		float best = float.PositiveInfinity;
		bool found = false;
		// Probe the actual collider from above, then find an unobstructed around-edge path.
		// Bounds are only a ray origin, never accepted as a contact or branch top.
		Vector3 along = Vector3.ProjectOnPlane(gaze, Vector3.up).normalized;
		if (along.sqrMagnitude < 0.01f) along = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
		if (along.sqrMagnitude < 0.01f) along = Vector3.forward;
		Vector3 across = Vector3.Cross(Vector3.up, along);
		for (int i = 0; i < 25; i++)
		{
			Vector3 column = contact + (along * (i % 5 - 2) + across * (i / 5 - 2)) * (0.08f * scale);
			float high = Mathf.Min(branchSwingCollider.bounds.max.y + radius * 2f, contact.y + reach);
			if (!branchSwingCollider.Raycast(new Ray(new Vector3(column.x, high, column.z), Vector3.down), out var top, reach * 1.5f)
				|| top.normal.y < 0.35f || Vector3.Distance(top.point, contact) > reach) continue;
			Vector3 topPalm = top.point + top.normal * ContactStroke.PalmStandoff(radius);
			if (Vector3.Distance(head.position, topPalm) > reach) continue;
			for (int j = 1; j <= 12; j++)
			{
				Vector3 outside = contact + side * (j * 0.05f * scale) - Vector3.up * (radius + 0.05f * scale);
				Vector3 above = new Vector3(outside.x, topPalm.y + radius + 0.04f * scale, outside.z);
				if (Vector3.Distance(head.position, outside) > reach || Vector3.Distance(head.position, above) > reach) continue;
				Vector3 over = new Vector3(topPalm.x, above.y, topPalm.z);
				if (Vector3.Distance(head.position, over) > reach || !IsPalmPathClear(outside, above, radius)
					|| !IsPalmPathClear(above, over, radius)) continue;
				// First waypoint is below/outside the wood. A planted reaching palm releases
				// before this is attempted; reject paths through intervening geometry.
				Vector3 freeStart = start;
				var reachingHand = reachRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
				if (reachingHand.isColliding) freeStart += reachingHand.lastHitInfo.normal * RecoveryClearance(scale);
				if (!IsPalmPathClear(freeStart, outside, radius)) continue;
				float score = Vector3.Distance(freeStart, outside) + Vector3.Distance(outside, above) + Vector3.Distance(above, over);
				if (score >= best) continue;
				best = score;
				branchWrapOutside = outside;
				branchWrapAbove = over;
				branchWrapTop = topPalm;
				branchWrapNormal = top.normal;
				// Store the vertical outside waypoint separately from the over-top waypoint.
				branchWrapRise = above;
				found = true;
			}
		}
		if (!found)
		{
			contactTravelIntent = Vector3.zero;
			var support = supportRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			SetHandPlacement(supportRight, support.GetLastPosition(), SurfaceRotation(gaze, normal), GetHandReach(supportRight, scale) / scale, true);
			ReleaseWallHand(!supportRight, gaze, scale);
			NoteMovementGeometry("top patch unreachable or route obstructed");
			contactMotionNotice = "Under-branch: top unreachable/obstructed, retaining support";
			return true;
		}
		branchWrapCollider = branchSwingCollider;
		branchWrapRight = reachRight;
		branchWrapSupportRight = supportRight;
		branchWrapPhase = 0;
		branchWrapStart = Time.time;
		isBranchSwinging = false;
		contactMotionNotice = "Under-branch: release / reach around to verified top";
		return true;
	}

	private static bool ContinueBranchWrap(Transform head, Vector3 gaze, float scale)
	{
		if (branchWrapCollider == null) return false;
		var reaching = branchWrapRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		var support = branchWrapSupportRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (gaze.y <= -0.08f || Time.time - branchWrapStart > 0.38f
			|| Vector3.Distance(head.position, branchWrapTop) > GetHandReach(branchWrapRight, scale)
			|| ContactStroke.ShouldReleaseRearOrUnderBranchHold(head.position, gaze, support.GetLastPosition(), support.lastHitInfo.normal, Time.time - branchWrapStart, scale))
		{
			ReleaseWallHand(branchWrapRight, gaze, scale);
			ReleaseWallHand(branchWrapSupportRight, gaze, scale);
			if (gaze.y > 0.15f) NoteMovementGeometry("top reach timed out or left arm envelope");
			branchWrapCollider = null;
			contactMotionNotice = "Top reach canceled/unreachable: returning arms to front";
			return true;
		}
		if (reaching.isColliding && reaching.lastHitInfo.collider == branchWrapCollider
			&& ContactStroke.IsTopBranchContact(reaching.lastHitInfo.point, reaching.lastHitInfo.normal, branchWrapTop, scale))
		{
			branchSwingCollider = branchWrapCollider;
			branchWrapCollider = null;
			ReleaseWallHand(branchWrapSupportRight, gaze, scale);
			StartBranchTopPull(reaching.lastHitInfo.point, reaching.lastHitInfo.normal, branchWrapRight, gaze, scale);
			ExecuteBranchStroke(scale);
			return true;
		}
		if (support.isColliding) SetHandPlacement(branchWrapSupportRight, support.GetLastPosition(),
			SurfaceRotation(gaze, support.lastHitInfo.normal), GetHandReach(branchWrapSupportRight, scale) / scale, true);
		if (reaching.isColliding)
		{
			ReleaseWallHand(branchWrapRight, gaze, scale);
			currentLocomotionState = "Under-branch top reach: withdrawing free palm";
			return true;
		}
		Vector3 waypoint = branchWrapPhase == 0 ? branchWrapOutside : branchWrapPhase == 1 ? branchWrapRise
			: branchWrapPhase == 2 ? branchWrapAbove : branchWrapTop;
		Vector3 from = reaching.GetLastPosition();
		if (branchWrapPhase < 3 && !IsPalmPathClear(from, waypoint, PalmRadius(scale)))
		{
			branchWrapCollider = null;
			ReleaseWallHand(branchWrapRight, gaze, scale);
			NoteMovementGeometry("top reach path obstructed");
			contactMotionNotice = "Top reach path obstructed: canceled";
			return true;
		}
		Vector3 target = Vector3.MoveTowards(from, waypoint, Mathf.Clamp(armSpeed, 0.8f, 2f) * 14f * scale * Mathf.Min(Time.deltaTime, 0.04f));
		SetHandPlacement(branchWrapRight, target, SurfaceRotation(gaze, branchWrapNormal), GetHandReach(branchWrapRight, scale) / scale, true);
		if (branchWrapPhase < 3 && Vector3.Distance(from, waypoint) < 0.06f * scale) branchWrapPhase++;
		currentLocomotionState = "Under-branch top reach: " + branchWrapPhase + " / waiting for top collision";
		return true;
	}

	private static void BeginBranchStroke(Vector3 contact, Vector3 normal, bool handRight, Vector3 forward, float scale)
	{
		// When touching the BOTTOM of a branch from below while looking level/up, ALWAYS wrap around the side
		// to the TOP of the branch first instead of trying to push off the underside!
		if (ContactStroke.ShouldWrapBranch(normal, forward) && TryBeginBranchWrap(contact, normal, handRight, forward, scale))
		{
			if (branchWrapCollider != null) ContinueBranchWrap(GorillaTagger.Instance.headCollider.transform, forward, scale);
			return;
		}
		// If we are on the SIDE of a tree or branch (normal facing perpendicular/away from gaze) while looking toward
		// a branch/path in front of us, shift/relocate the palm onto the top or forward-facing area of that surface
		// first so the swing launches cleanly in the exact direction we're looking!
		if (branchSwingCollider != null && Mathf.Abs(normal.y) < 0.40f && Vector3.Dot(normal.normalized, forward.normalized) < 0.15f)
		{
			Vector3 shiftPt = contact;
			Vector3 shiftNorm = normal;
			Vector3 headPosShift = GorillaTagger.Instance.headCollider.transform.position;
			RepositionBelowBranchTarget(branchSwingCollider, headPosShift, forward, scale, GetHandReach(handRight, scale) * 0.92f, ref shiftPt, ref shiftNorm);
			if (Vector3.Distance(shiftPt, contact) > 0.08f * scale
				&& (shiftNorm.y >= 0.30f || Vector3.Dot(shiftNorm.normalized, forward.normalized) > Vector3.Dot(normal.normalized, forward.normalized) + 0.25f))
			{
				Vector3 shiftGoal = shiftPt + shiftNorm * ContactStroke.PalmStandoff(PalmRadius(scale));
				if (TryPlaceBranchAcquisition(handRight, shiftGoal, branchSwingCollider, shiftPt, forward, scale))
				{
					currentLocomotionState = contactMotionNotice = "Side-of-tree/branch: shifting palm to top/front before swing";
					return;
				}
			}
		}
		if (TryStartDirectBranchHit(contact, normal, handRight, forward, scale)) return;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		if (RecoverIdleBranchSupport(contact, handRight, forward, scale)) return;
		if (branchNeedsReplant)
		{
			var oldSupport = branchReplantSupportRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			if (oldSupport.isColliding && TryReplantBranchSupport(branchReplantSupportRight, forward, scale)) return;
			branchNeedsReplant = false;
			branchReplantTargetValid = false;
		}
		if (!SettleBranchSupport(contact, handRight, forward, scale)) return;
		// The native confirmed-contact settling gate above is sufficient after a
		// landing too; do not add another animation/catch cooldown here.
		if (Time.time < nextBranchPlanRetry && Vector3.Dot(lastBranchPlanGaze, forward) > 0.995f)
		{
			contactTravelIntent = Vector3.zero;
			SetHandPlacement(handRight, (handRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand).GetLastPosition(),
				SurfaceRotation(forward, normal), GetHandReach(handRight, scale) / scale, true);
			ReleaseWallHand(!handRight, forward, scale);
			contactMotionNotice = "No safe transfer: retaining support until bounded retry";
			return;
		}
		if (!ContactStroke.IsUsefulBranchContact(normal, forward) && TryBeginBranchWrap(contact, normal, handRight, forward, scale))
		{
			if (branchWrapCollider != null) ContinueBranchWrap(GorillaTagger.Instance.headCollider.transform, forward, scale);
			return;
		}
		// Reaching the committed branch advances the route only after a real collision.
		if (branchSwingCollider != null && HasCommittedBranchContact(branchSwingCollider, contact, scale))
		{
			lockedBranchTarget = Vector3.zero;
			branchCatchCollider = null;
			plannedBranchCatch = default;
		}
		Vector3 proposed = lockedBranchTarget != Vector3.zero ? lockedBranchTarget : targetedNextBranch;
		if (proposed == Vector3.zero) proposed = GetGazeTargetedBranch(head, forward, scale, contact);
		if (proposed == Vector3.zero) proposed = FindLocalBranchCatch(head, forward, contact, scale);
		if (proposed != Vector3.zero && !ContactStroke.IsBranchTargetCandidate(contact, proposed, contact, forward, scale))
			proposed = Vector3.zero;
		if (proposed != Vector3.zero && Vector3.Distance(contact, proposed) < 0.45f * scale)
			proposed = GetGazeTargetedBranch(head, forward, scale, contact);
		if (proposed != Vector3.zero && Vector3.Distance(head, proposed) > GetHandReach(!handRight, scale)
			&& ContactStroke.ShouldDropToBranch(contact, proposed, forward, scale))
		{
			Vector3 fallingMotion = GTPlayer.Instance.GetComponent<Rigidbody>().linearVelocity;
			bool safeDrop = false;
			if (TryResolveBranchSurface(proposed, head, scale, out var dropPlan))
			{
				for (float t = 0.08f; t <= 1.4f; t += 0.04f)
				{
					Vector3 arrival = ContactStroke.PredictPosition(head, fallingMotion, Physics.gravity, t);
					if (!ContactStroke.IsCatchWindow(arrival, dropPlan.palm, dropPlan.normal, GetHandReach(!handRight, scale), PalmRadius(scale))
						|| !IsFlightCorridorClear(head, fallingMotion, t, scale)) continue;
					dropPlan.arrival = arrival;
					dropPlan.launch = fallingMotion;
					dropPlan.flight = t;
					plannedBranchCatch = dropPlan;
					safeDrop = true;
					break;
				}
			}
			if (!safeDrop)
			{
				// Direction intent alone does not make a distant lower limb catchable.
				contactTravelIntent = Vector3.zero;
				var support = handRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
				SetHandPlacement(handRight, support.GetLastPosition(), SurfaceRotation(forward, normal), GetHandReach(handRight, scale) / scale, true);
				ReleaseWallHand(!handRight, forward, scale);
				lockedBranchTarget = targetedNextBranch = Vector3.zero;
				plannedBranchCatch = default;
				nextBranchPlanRetry = Time.time + 0.15f;
				lastBranchPlanGaze = forward;
				NoteMovementGeometry("lower branch outside checked drop corridor");
				contactMotionNotice = "Lower branch outside drop corridor: retaining support";
				return;
			}
			// A top-contact palm cannot push the rig down through its branch. Downward
			// routing is a controlled release/catch, not another upward ballistic hop.
			lockedBranchTarget = targetedNextBranch = proposed;
			lockedTargetTime = Time.time;
			branchSwingContact = contact;
			branchSwingPush = normal.normalized;
			branchSwingHandRight = lastBranchHandRight = handRight;
			lastSwungTarget = contact;
			lastSwungTimestamp = Time.time;
			branchLaunchDirection = forward.normalized;
			branchReleasing = isBranchSwinging = true;
			branchReleaseTime = branchSwingStartTime = Time.time;
			airborneRescueUntil = branchReleaseTime + AirborneRescueWindow;
			branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime, plannedBranchCatch.flight);
			branchPushElapsed = branchLostContactTime = 0f;
			contactMotionNotice = "Downward route: release support / catch lower branch";
			return;
		}
		// Within reach, hand the support directly to the destination instead of launching
		// a ballistic hop past a nearby lower/higher limb.
		if (proposed != Vector3.zero && Vector3.Distance(head, proposed) <= GetHandReach(!handRight, scale)
			&& !(Time.time < failedHandoffUntil && failedHandoffCollider == branchSwingCollider
				&& Vector3.Distance(proposed, failedHandoffPoint) < 0.2f * scale))
		{
			if (reachableHandoffCollider != branchSwingCollider || Vector3.Distance(reachableHandoffPoint, proposed) > 0.2f * scale)
			{
				reachableHandoffCollider = branchSwingCollider;
				reachableHandoffPoint = proposed;
				reachableHandoffStarted = Time.time;
			}
			lockedBranchTarget = proposed;
			targetedNextBranch = proposed;
			lockedTargetTime = Time.time;
			contactTravelIntent = forward;
			// Do not hand upward intent to an underside and stop lifting. A reachable
			// useful face can hand off; otherwise continue the supporting hit below.
			bool usefulCatch = TryResolveBranchSurface(proposed, head, scale, out var reachablePlan)
				&& ContactStroke.IsUsefulBranchContact(reachablePlan.normal, forward);
			var receivingHand = handRight ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
			bool received = receivingHand.isColliding && receivingHand.wasColliding
				&& HasCommittedBranchContact(receivingHand.lastHitInfo.collider, receivingHand.lastHitInfo.point, scale);
			bool handoffAvailable = ContactStroke.BranchHandoffAvailable(Time.time - reachableHandoffStarted, received);
			if (usefulCatch && handoffAvailable && TryCatchCommittedBranch(!handRight, scale))
			{
				lastBranchHandRight = handRight;
				if (received)
				{
					reachableHandoffCollider = null;
					settlingBranchCollider = null;
					ReleaseWallHand(handRight, forward, scale);
				}
				else
				{
					var support = handRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
					SetHandPlacement(handRight, support.GetLastPosition(), SurfaceRotation(forward, normal),
						GetHandReach(handRight, scale) / scale, true);
				}
				contactMotionNotice = "Reachable branch handoff / awaiting destination contact";
				return;
			}
			if (!handoffAvailable)
			{
				failedHandoffCollider = branchSwingCollider;
				failedHandoffPoint = proposed;
				NoteMovementGeometry("nearby branch handoff not acquired in time");
				failedHandoffUntil = Time.time + 0.45f;
				reachableHandoffCollider = null;
				ReleaseWallHand(!handRight, forward, scale);
			}
		}
		float nativeLimit = GTPlayer.Instance.maxJumpSpeed * scale;
		float strokeLaunchLimit = Mathf.Max(BranchStrokeLaunchSpeed(scale), nativeLimit);
		Vector3 launch = Vector3.zero;
		float flightTime = 0f;
		bool planned = proposed != Vector3.zero && TryPlanBranchCatch(head, proposed, normal, forward,
			strokeLaunchLimit, scale, out launch, out flightTime);
		bool explicitGazeTarget = Physics.Raycast(head, forward.normalized, out var directGaze, 9.5f * scale,
			ContactMask, QueryTriggerInteraction.Ignore) && IsBranchSurface(directGaze.collider, directGaze.point, scale)
			&& proposed != Vector3.zero && Vector3.Distance(proposed, directGaze.point) < 0.18f * scale;
		if (!planned && !explicitGazeTarget)
		{
			// Search a safer, closer transfer only when no specific visible branch owns intent.
			float best = float.PositiveInfinity;
			Vector3 safe = Vector3.zero;
			BranchCatchPlan safePlan = default;
			int count = 0;
			Vector3 local = FindLocalBranchCatch(head, forward, contact, scale);
			if (local != Vector3.zero) count = ContactStroke.InsertBranchCandidate(branchCandidates, branchCandidateScores, count,
				local, ContactStroke.BranchCandidateScore(head, local, forward, scale));
			for (int i = 0; i < allBranches.Count; i++)
			{
				if (i >= TreeBranchOffsets.Length && i < TreeBranchOffsets.Length + TreeStumpOffsets.Length + PlatformOffsets.Length) continue;
				Vector3 branch = allBranches[i];
				Vector3 delta = branch - head;
				if (!ContactStroke.IsBranchTargetCandidate(contact, branch, contact, forward, scale)
					|| delta.magnitude > 5f * scale) continue;
				count = ContactStroke.InsertBranchCandidate(branchCandidates, branchCandidateScores, count, branch,
					ContactStroke.BranchCandidateScore(head, branch, forward, scale));
			}
			for (int i = 0; i < count; i++)
			{
				Vector3 branch = branchCandidates[i];
				Vector3 delta = branch - head;
				if (!TryPlanBranchCatch(head, branch, normal, forward,
					strokeLaunchLimit, scale, out var candidate, out var time)) continue;
				float score = ContactStroke.BranchTransferScore(candidate.magnitude, time, Mathf.Min(branchSpeed * scale, strokeLaunchLimit)) + delta.magnitude * 0.3f
					+ (1f - Vector3.Dot(delta.normalized, forward.normalized)) * 4f;
				if (score >= best) continue;
				best = score;
				safe = branch;
				launch = candidate;
				flightTime = time;
				safePlan = plannedBranchCatch;
			}
			plannedBranchCatch = safePlan;
			proposed = safe;
			planned = safe != Vector3.zero;
		}
		// Reliability first: do not leave support without a real receiving surface.
		// No target-free leap or blind down release if catch planning fails.
		if (!planned)
		{
			// A surface facing against gaze cannot give a non-backward hit.
			// Only the dedicated confirmed reach-over maneuver owns a top-only pull.
			// No fabricated destination or fixed horizontal vault when the route is infeasible.
			lockedBranchTarget = Vector3.zero;
			plannedBranchCatch = default;
			nextBranchPlanRetry = Time.time + 0.15f;
			lastBranchPlanGaze = forward;
			targetedNextBranch = Vector3.zero;
			isBranchSwinging = false;
			branchNeedsReplant = true;
			branchReplantStarted = Time.time;
			nextBranchReplantScan = 0f;
			branchReplantTargetValid = false;
			branchReplantSupportRight = handRight;
			NoteMovementGeometry("no verified gaze-directed catch route");
			contactMotionNotice = "No safe gaze-directed catch: trying a verified local replant, not a blind launch";
			contactTravelIntent = Vector3.zero;
			var supportHand = handRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			SetHandPlacement(handRight, supportHand.GetLastPosition(),
				SurfaceRotation(forward, normal), GetHandReach(handRight, scale) / scale, true);
			ReleaseWallHand(!handRight, forward, scale);
			return;
		}
		lockedBranchTarget = proposed;
		lockedTargetTime = Time.time;
		targetedNextBranch = proposed;
		branchLaunchDirection = launch;
		branchIdleElapsed = 0f;
		branchPushGaze = forward;
		branchSwingContact = contact;
		branchSwingPush = normal.normalized;
		branchSwingHandRight = handRight;
		lastBranchHandRight = handRight;
		lastSwungTarget = contact;
		lastSwungTimestamp = Time.time;
		branchSwingStartTime = Time.time;
		branchPushElapsed = 0f;
		stalledContactTime = 0f;
		branchStrokeVelocity = Vector3.zero;
		branchLostContactTime = 0f;
		branchReleasing = false;
		isBranchSwinging = true;
		branchVaultCooldown = 0.1f;
		branchRecoveryStart = contact;
		contactMotionNotice = normal.y < -0.35f ? "Under-branch transfer" : normal.y < 0.35f ? "Side-branch transfer" : "Top-branch transfer";
		PlayHandTap(!handRight, GetSurfaceSoundIndex(branchSwingCollider), GetAuthenticTapVolume());
	}

	private static void RepositionBelowBranchTarget(Collider collider, Vector3 headPos, Vector3 gaze, float scale,
		float maxReach, ref Vector3 point, ref Vector3 normal)
	{
		if (collider == null) return;
		if (normal.y >= 0.35f && ContactStroke.IsUsefulBranchContact(normal, gaze)) return;
		if (gaze.y < -0.20f && normal.y >= 0.15f) return;
		Vector3 flatGaze = Vector3.ProjectOnPlane(gaze, Vector3.up);
		if (flatGaze.sqrMagnitude < 0.01f) flatGaze = Vector3.forward;
		else flatGaze.Normalize();
		Vector3 side = Vector3.Cross(Vector3.up, flatGaze).normalized;
		Vector3 towardHead = Vector3.ProjectOnPlane(headPos - point, Vector3.up);
		if (towardHead.sqrMagnitude < 0.01f) towardHead = -flatGaze;
		else towardHead.Normalize();
		float bestScore = float.NegativeInfinity;
		Vector3 bestPt = point;
		Vector3 bestNorm = normal;
		// Start probes well outside thick branches (0.65-0.80m) so collider.Raycast never starts inside the mesh,
		// and include both top faces AND pullable side faces facing the player!
		Vector3[] offsets = new Vector3[11]
		{
			Vector3.up * (0.78f * scale),
			Vector3.up * (0.72f * scale) + flatGaze * (0.22f * scale),
			Vector3.up * (0.72f * scale) - flatGaze * (0.22f * scale),
			Vector3.up * (0.62f * scale) + side * (0.42f * scale),
			Vector3.up * (0.62f * scale) - side * (0.42f * scale),
			Vector3.up * (0.35f * scale) + side * (0.58f * scale),
			Vector3.up * (0.35f * scale) - side * (0.58f * scale),
			Vector3.up * (0.25f * scale) + towardHead * (0.58f * scale),
			Vector3.up * (0.20f * scale) + flatGaze * (0.55f * scale),
			side * (0.60f * scale) + Vector3.up * (0.12f * scale),
			-side * (0.60f * scale) + Vector3.up * (0.12f * scale)
		};
		Vector3 aimCenter = point + Vector3.up * (0.12f * scale);
		for (int i = 0; i < offsets.Length; i++)
		{
			Vector3 probeOrigin = point + offsets[i];
			Vector3 dir = (aimCenter - probeOrigin).normalized;
			if (!collider.Raycast(new Ray(probeOrigin, dir), out var candidateHit, offsets[i].magnitude + 0.45f * scale)) continue;
			Vector3 n = candidateHit.normal.normalized;
			// Reject underside faces (n.y < -0.15): we want top or vertical side bark where a downward/back pull launches UP & forward!
			if (n.y < -0.15f) continue;
			Vector3 palm = candidateHit.point + n * ContactStroke.PalmStandoff(PalmRadius(scale));
			float dist = Vector3.Distance(headPos, palm);
			if (dist > maxReach) continue;
			float topOrSideScore = n.y >= 0.25f ? (3.2f + n.y * 2.0f) : (2.2f + n.y * 1.5f);
			float score = topOrSideScore + Vector3.Dot(n, flatGaze) * 1.8f + Vector3.Dot(n, towardHead) * 0.9f - dist / scale * 0.6f;
			if (score > bestScore)
			{
				bestScore = score;
				bestPt = candidateHit.point;
				bestNorm = n;
			}
		}
		if (bestScore > float.NegativeInfinity)
		{
			point = bestPt;
			normal = bestNorm;
		}
	}

	private static Vector3 ComputeFallbackBranchLaunch(Vector3 gaze, Vector3 normal, bool belowOverheadBranch, float speed)
	{
		Vector3 look = gaze.sqrMagnitude > 0.001f ? gaze.normalized : Vector3.forward;
		Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
		Vector3 flatLook = Vector3.ProjectOnPlane(look, Vector3.up);
		if (flatLook.sqrMagnitude < 0.01f)
			flatLook = Vector3.ProjectOnPlane(GorillaTagger.Instance.headCollider.transform.forward, Vector3.up);
		if (flatLook.sqrMagnitude < 0.01f) flatLook = Vector3.forward;
		else flatLook.Normalize();
		// 1. Downward branching (looking down below -0.14): launch fast forward (or forward-down on side/under bark)
		// so the player shoots quickly along the downward gaze corridor to catch lower branches!
		if (look.y < -0.14f)
		{
			if (n.y > 0.25f)
			{
				// On top of a branch looking down: push fast forward + slight clearance arc off the top of the branch
				// (pushing down through solid wood is impossible; shooting forward lets gravity drop us onto the lower branch).
				Vector3 forwardHop = (flatLook * 0.96f + Vector3.up * 0.20f).normalized;
				return forwardHop * speed;
			}
			// On side or underside of a branch looking down: drive directly along downward gaze!
			Vector3 downDir = (flatLook * Mathf.Max(0.45f, Mathf.Sqrt(Mathf.Max(0.1f, 1f - look.y * look.y)))
				+ Vector3.up * Mathf.Clamp(look.y, -0.85f, -0.12f)).normalized;
			return downDir * speed;
		}
		// 2. Upward branching (looking up above +0.12) or below an overhead branch:
		// boost upward vertical lift strongly so the player climbs high to upper canopy branches!
		if (belowOverheadBranch || look.y > 0.12f || n.y < 0.15f)
		{
			float upComp = Mathf.Clamp(Mathf.Max(0.55f, look.y + 0.36f), 0.50f, 0.92f);
			float horizComp = Mathf.Sqrt(Mathf.Max(0.12f, 1f - upComp * upComp));
			Vector3 upDir = (flatLook * horizComp + Vector3.up * upComp).normalized;
			return upDir * speed;
		}
		// 3. Level/straight branching: fast forward drive with enough upward arc to clear branch-to-branch gaps.
		Vector3 levelDir = (flatLook * 0.90f + Vector3.up * Mathf.Max(0.36f, look.y + 0.28f)).normalized;
		// Guarantee the launch direction never points INTO the solid bark/trunk (which would get blocked by the safety guard),
		// so every branch/tree/surface hit cleanly launches in the direction you are looking!
		float inwardDot = Vector3.Dot(levelDir, n);
		if (inwardDot < 0.05f)
			levelDir = (levelDir - n * (inwardDot - 0.08f)).normalized;
		return levelDir * speed;
	}

	/// <summary>Applies the active stroke's launch yaw/pitch/speed humanization only when the predicted
	/// arrival stays within 0.06 * scale of the nominal plan (or no catch was planned and the jittered
	/// direction still passes forward-catch). The catch solver keeps authority: a rejected jitter
	/// returns the nominal launch untouched.</summary>
	private static Vector3 HumanizeBranchLaunch(Vector3 launch, Vector3 head, float scale)
	{
		if (!branchStrokeSampled || launch.sqrMagnitude < 0.01f) return launch;
		float yaw = branchStrokeSample.launchYawDeg;
		float pitch = branchStrokeSample.launchPitchDeg;
		float speedFactor = branchStrokeSample.launchSpeedFactor;
		if (plannedBranchCatch.collider != null && plannedBranchCatch.flight > 0.05f)
		{
			Vector3 candidate = ContactStroke.JitteredBranchLaunch(launch, yaw, pitch, speedFactor);
			if (candidate.sqrMagnitude < 0.01f) return launch;
			Vector3 nominalArrival = ContactStroke.PredictPosition(head, launch, Physics.gravity, plannedBranchCatch.flight);
			Vector3 jitteredArrival = ContactStroke.PredictPosition(head, candidate, Physics.gravity, plannedBranchCatch.flight);
			float corridor = 0.06f * scale;
			if ((jitteredArrival - nominalArrival).sqrMagnitude > corridor * corridor
				|| !ContactStroke.IsForwardCatch(candidate, plannedBranchCatch.normal, scale))
				return launch;
			return candidate;
		}
		// Planless launches have no predicted arrival to validate against: bound speed to 0.97-1.03
		// and scale yaw/pitch so the direction error stays inside the same 0.06x scale corridor.
		float dist = Vector3.Distance(head, branchSwingContact);
		float directionScale = Mathf.Min(1f, 0.06f * scale / Mathf.Max(0.5f, dist));
		speedFactor = Mathf.Clamp(speedFactor, 0.97f, 1.03f);
		Vector3 bounded = ContactStroke.JitteredBranchLaunch(launch, yaw * directionScale, pitch * directionScale, speedFactor);
		if (bounded.sqrMagnitude < 0.01f || !ContactStroke.IsForwardCatch(bounded, branchSwingPush, scale)) return launch;
		return bounded;
	}

	private static bool TryStartDirectBranchHit(Vector3 contact, Vector3 normal, bool right, Vector3 gaze, float scale)
	{
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (Time.time < nextDirectBranchRetry && ContactStroke.IsCurrentBranchGaze(failedDirectGaze, gaze)) return false;
		if (hand.lastHitInfo.collider == null) return false;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		float targetDist = 4.2f * scale;
		if (Physics.Raycast(head, gaze.normalized, out var gazeHit, 9.5f * scale, ContactMask, QueryTriggerInteraction.Ignore)
			&& IsBranchTravelSurface(gazeHit.collider, gazeHit.point, scale))
			targetDist = gazeHit.distance;
		else if (lockedBranchTarget != Vector3.zero)
			targetDist = Vector3.Distance(head, lockedBranchTarget);
		else if (targetedNextBranch != Vector3.zero)
			targetDist = Vector3.Distance(head, targetedNextBranch);
		// Plan on the native jump ceiling: native jump caps magnitude at maxJumpSpeed * ExtraVelMax * siJump.
		float nativeMax = NativeBranchLaunchCap(scale);
		float baseHitSpeed = Mathf.Max(branchSpeed, 14f);
		float speed = ContactStroke.DistanceBoostedBranchSpeed(baseHitSpeed, targetDist, gaze.y, nativeMax, scale);
		bool belowOverheadBranch = hand.GetLastPosition().y > head.y - 0.18f * scale && normal.y < 0.20f && gaze.y >= -0.14f;
		if (!ContactStroke.TryDirectBranchLaunch(hand.isColliding, gaze, normal, speed, out var launch))
		{
			if (!hand.isColliding || gaze.sqrMagnitude < 0.01f || normal.sqrMagnitude < 0.01f) return false;
			launch = ComputeFallbackBranchLaunch(gaze, normal, belowOverheadBranch, speed);
		}
		// Sample the per-stroke human motor plan before planning the chain. Launch-angle jitter is
		// applied after the catch solve so the corridor test runs against the final ballistic plan.
		BeginBranchStrokeSample(right);
		// Plan ahead to the next branch along gaze (including upward and downward branches)
		Vector3 nextChainBranch = GetGazeTargetedBranch(head, gaze, scale, contact);
		if (nextChainBranch == Vector3.zero) nextChainBranch = FindLocalBranchCatch(head, gaze, contact, scale);
		if (nextChainBranch != Vector3.zero && TryResolveBranchSurface(nextChainBranch, head, scale, out var chainPlan))
		{
			float reach = Mathf.Min(GetHandReach(true, scale), GetHandReach(false, scale));
			if (ContactStroke.TryBallisticBranchLaunch(head, chainPlan.palm, chainPlan.normal, reach,
				PalmRadius(scale), Physics.gravity, speed, normal, gaze, out var chainLaunch, out var chainFlight)
				&& ContactStroke.IsForwardCatch(chainLaunch, chainPlan.normal, scale)
				&& IsFlightCorridorClear(head, chainLaunch, chainFlight, scale))
			{
				// Keep the ballistic launch direction inside the native ceiling so the stored
				// flight time matches what the body can actually deliver.
				float calibratedSpeed = Mathf.Clamp(chainLaunch.magnitude, 2.2f * scale, nativeMax);
				launch = chainLaunch.normalized * calibratedSpeed;
				chainPlan.launch = launch;
				chainPlan.flight = chainFlight;
				chainPlan.arrival = ContactStroke.PredictPosition(head, launch, Physics.gravity, chainFlight);
				plannedBranchCatch = chainPlan;
				lockedBranchTarget = targetedNextBranch = nextChainBranch;
				lockedTargetTime = Time.time;
				branchCatchCollider = chainPlan.collider;
				branchCatchPoint = chainPlan.point;
				branchCatchNormal = chainPlan.normal;
			}
			else if (chainPlan.normal.y >= -0.25f)
			{
				// Even if the strict corridor check rejected twigs/leaves, compute a clean parabolic jump
				// directly to the next branch — ONLY if it aligns tightly with where you're looking (>= 0.72 dot)
				// so a side/rear branch NEVER causes a random sideways launch!
				Vector3 deltaToNext = (chainPlan.palm + Vector3.up * (0.28f * scale)) - head;
				float dNext = deltaToNext.magnitude;
				float tFlight = Mathf.Clamp(dNext / (7.2f * scale), 0.24f, 0.78f);
				Vector3 arcVel = (deltaToNext - 0.5f * Physics.gravity * (tFlight * tFlight)) / tFlight;
				float arcSpeed = Mathf.Clamp(arcVel.magnitude, 2.2f * scale, nativeMax);
				Vector3 arcLaunch = arcVel.sqrMagnitude > 0.01f ? arcVel.normalized * arcSpeed : Vector3.zero;
				if (arcLaunch.sqrMagnitude > 0.01f && Vector3.Dot(arcLaunch.normalized, gaze.normalized) >= 0.72f
					&& TryRefitCappedArc(head, deltaToNext, arcLaunch, chainPlan.normal, scale, out float refitFlight))
				{
					launch = arcLaunch;
					chainPlan.launch = launch;
					chainPlan.flight = refitFlight;
					chainPlan.arrival = ContactStroke.PredictPosition(head, launch, Physics.gravity, refitFlight);
					lockedBranchTarget = targetedNextBranch = nextChainBranch;
					lockedTargetTime = Time.time;
					plannedBranchCatch = chainPlan;
					branchCatchCollider = chainPlan.collider;
					branchCatchPoint = chainPlan.point;
					branchCatchNormal = chainPlan.normal;
				}
				else
				{
					lockedBranchTarget = targetedNextBranch = Vector3.zero;
					plannedBranchCatch = default;
					branchCatchCollider = null;
				}
			}
			else
			{
				lockedBranchTarget = targetedNextBranch = Vector3.zero;
				plannedBranchCatch = default;
				branchCatchCollider = null;
			}
		}
		else
		{
			lockedBranchTarget = targetedNextBranch = Vector3.zero;
			plannedBranchCatch = default;
			branchCatchCollider = null;
		}
		// Human launch variation, accepted only when the predicted arrival stays inside the planned
		// catch corridor (0.06 * scale); otherwise the nominal launch is thrown unchanged.
		Vector3 humanLaunch = HumanizeBranchLaunch(launch, head, scale);
		if (humanLaunch != launch && plannedBranchCatch.collider != null && plannedBranchCatch.flight > 0.05f)
		{
			plannedBranchCatch.launch = humanLaunch;
			plannedBranchCatch.arrival = ContactStroke.PredictPosition(head, humanLaunch, Physics.gravity, plannedBranchCatch.flight);
		}
		launch = humanLaunch;
		// No receiving branch, settling timer, handoff animation or retry cooldown
		// may veto a fresh feasible hit from actual wood contact. Only a just-failed
		// physical stroke has a bounded retry cooldown.
		branchSwingCollider = hand.lastHitInfo.collider;
		branchSwingContact = contact;
		branchSwingPush = normal.normalized;
		branchSwingHandRight = lastBranchHandRight = right;
		branchLaunchDirection = launch;
		branchPushGaze = gaze;
		branchSwingStartTime = Time.time;
		branchPushElapsed = branchLostContactTime = stalledContactTime = 0f;
		branchStrokeVelocity = Vector3.zero;
		branchNeedsReplant = branchReplantTargetValid = branchIdleReleasing = false;
		branchIdleElapsed = branchSupportElapsed = 0f;
		automaticWoodCollider = branchWrapCollider = null;
		branchCatchDeadline = 0f;
		ClearGroundTransition();
		wallStrokeCollider = doubleWallLeft = doubleWallRight = wallManeuverSource = null;
		branchReleasing = false;
		directBranchHit = isBranchSwinging = true;
		contactMotionNotice = "Direct gaze hit-off: max-power launch + branch chain plan";
		return true;
	}

	// Re-solve the flight time for a speed-clamped fallback arc so the stored plan lands on
	// the palm it was aimed at; reject when no valid root or corridor exists.
	private static bool TryRefitCappedArc(Vector3 head, Vector3 delta, Vector3 launch, Vector3 targetNormal,
		float scale, out float flight)
	{
		flight = 0f;
		Vector3 g = Physics.gravity;
		float a = 0.5f * g.sqrMagnitude;
		if (a < 1e-6f) return false;
		float b = Vector3.Dot(g, delta);
		float speed = launch.magnitude;
		float c = delta.sqrMagnitude - speed * speed;
		float disc = b * b - 4f * a * c;
		if (disc < 0f) return false;
		float root = Mathf.Sqrt(disc);
		float t1 = (-b - root) / (2f * a);
		float t2 = (-b + root) / (2f * a);
		float t = t1 >= 0.18f && t1 <= 1.2f ? t1 : (t2 >= 0.18f && t2 <= 1.2f ? t2 : -1f);
		if (t < 0f || !IsFlightCorridorClear(head, launch, t, scale)
			|| !ContactStroke.IsForwardCatch(launch, targetNormal, scale)) return false;
		flight = t;
		return true;
	}

	// Single entry into release for direct hits and gaze cancellations: every release arms the
	// airborne rescue window and a catch deadline, and fills a rescue target when no plan exists.
	private static void BeginBranchRelease(Vector3 gaze, Vector3 from, float scale)
	{
		branchReleasing = true;
		branchReleaseTime = Time.time;
		branchRecoveryStart = from;
		airborneRescueUntil = branchReleaseTime + AirborneRescueWindow;
		branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime,
			plannedBranchCatch.flight > 0.05f ? plannedBranchCatch.flight : 0.65f);
		if (plannedBranchCatch.collider == null && lockedBranchTarget == Vector3.zero)
		{
			Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
			Vector3 rescue = FindLocalBranchCatch(head, gaze, from, scale);
			if (rescue != Vector3.zero) { lockedBranchTarget = targetedNextBranch = rescue; lockedTargetTime = Time.time; }
		}
	}

	private static void ExecuteDirectBranchHit(float scale)
	{
		bool right = branchSwingHandRight;
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Vector3 gaze = GorillaTagger.Instance.headCollider.transform.forward;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.04f);
		Collider? source = branchSwingCollider;
		bool confirmed = source != null && hand.isColliding && hand.lastHitInfo.collider == source;
		if (confirmed) branchLostContactTime = 0f;
		else branchLostContactTime += dt;
		float directLostGrace = branchStrokeSampled ? Mathf.Clamp(branchStrokeSample.lostContactGrace * 0.46f, 0.045f, 0.075f) : 0.055f;
		float directGripWindow = branchStrokeSampled
			? Mathf.Clamp((branchStrokeSample.releaseMinContact + 0.07f) * branchStrokeSample.durationFactor, 0.125f, 0.22f)
			: 0.145f;
		if (!branchReleasing && !confirmed && (branchLostContactTime > directLostGrace || branchPushElapsed >= directGripWindow))
		{
			// Only release after sustained contact loss or a full stroke window, never on a 1-frame mesh flicker!
			BeginBranchRelease(gaze, hand.GetLastPosition(), scale);
		}
		if (!branchReleasing)
		{
			Vector3 normal = confirmed && hand.lastHitInfo.normal.sqrMagnitude > 0.01f
				? hand.lastHitInfo.normal.normalized : branchSwingPush;
			float targetDist = 4.2f * scale;
			if (Physics.Raycast(head, gaze.normalized, out var gazeHit, 9.5f * scale, ContactMask, QueryTriggerInteraction.Ignore)
				&& IsBranchTravelSurface(gazeHit.collider, gazeHit.point, scale))
				targetDist = gazeHit.distance;
			float nativeMax = NativeBranchLaunchCap(scale);
			float baseHitSpeed = Mathf.Max(branchSpeed, 14f);
			float speed = ContactStroke.DistanceBoostedBranchSpeed(baseHitSpeed, targetDist, gaze.y, nativeMax, scale);
			Vector3 from = hand.GetLastPosition();
			bool belowOverheadBranch = from.y > head.y - 0.18f * scale && normal.y < 0.20f && gaze.y >= -0.14f;
			Vector3 launch;
			if (plannedBranchCatch.collider != null && plannedBranchCatch.flight > 0.05f
				&& branchLaunchDirection.sqrMagnitude > 0.01f)
			{
				// Commitment wins over live gaze drift: the receiving hand is already staged to
				// this plan. Only RefreshBranchIntent may explicitly abandon it.
				launch = branchLaunchDirection;
			}
			else
			{
				if (!ContactStroke.TryDirectBranchLaunch(confirmed || branchLostContactTime <= directLostGrace, gaze, normal, speed, out launch))
					launch = ComputeFallbackBranchLaunch(gaze, normal, belowOverheadBranch, speed);
				launch = HumanizeBranchLaunch(launch, head, scale);
			}
			branchSwingPush = normal;
			branchPushGaze = gaze;
			branchLaunchDirection = contactTravelIntent = launch;
			contactTransferPush = true;
			branchPushElapsed += dt;
			float gain = NativeBranchLaunchGain();
			Vector3 observedDeparture = departureSampleValid ? observedDepartureVelocity : Vector3.zero;
			bool ready = ContactStroke.DirectBranchReleaseReady(observedContactVelocity, observedDeparture,
				launch, gain, branchPushElapsed, scale);
			// Release only once the native jump actually fired along the launch: the observed
			// departure velocity is the post-jump body velocity, not the support-locked zero.
			bool nativeDeparted = departureSampleValid && ContactStroke.IsTransferVelocityReady(observedDeparture, launch, scale);
			// Require a FULL arm swing before releasing (at least 0.125s or 0.48m of palm travel across the branch,
			// or 88% arm reach extension) so the arm never does a small half-swing!
			bool fullSwingCompleted = branchPushElapsed >= (branchStrokeSampled ? branchStrokeSample.directSwingMinTime : 0.125f)
				|| Vector3.Distance(from, branchSwingContact) >= 0.48f * scale
				|| Vector3.Distance(head, from) >= GetHandReach(right, scale) * 0.88f;
			if (ready && nativeDeparted && fullSwingCompleted)
			{
				BeginBranchRelease(gaze, from, scale);
			}
			else
			{
				// Hand sweep keeps full physical speed; the planned body launch stays on the native ceiling.
				branchStrokeVelocity = ContactStroke.DirectBranchStrokeVelocity(BranchHandDrive(launch, scale), branchStrokeVelocity,
					gain, branchPushElapsed, scale, dt);
				Vector3 effectiveNormal = normal;
				if (source != null && (belowOverheadBranch || (effectiveNormal.y < -0.35f && gaze.y >= -0.10f)))
				{
					Vector3 wrapPt = from;
					Vector3 wrapNorm = effectiveNormal;
					RepositionBelowBranchTarget(source, head, gaze, scale, GetHandReach(right, scale), ref wrapPt, ref wrapNorm);
					if (wrapNorm.y > effectiveNormal.y + 0.25f)
					{
						effectiveNormal = wrapNorm;
					}
					else
					{
						Vector3 sideProbe = from + Vector3.up * (0.10f * scale);
						if (source.Raycast(new Ray(sideProbe + normal * (0.28f * scale), -normal), out var sideHit, 0.50f * scale)
							&& sideHit.normal.y > effectiveNormal.y)
						{
							effectiveNormal = sideHit.normal.normalized;
						}
					}
				}
				Vector3 sweepVel = Vector3.ProjectOnPlane(branchStrokeVelocity, effectiveNormal);
				if (sweepVel.sqrMagnitude < 0.01f) sweepVel = branchStrokeVelocity;
				else sweepVel = sweepVel.normalized * branchStrokeVelocity.magnitude;
				// Prevent an angled bark facet from deflecting the launch in a random sideways/backward direction!
				if (launch.sqrMagnitude > 0.01f && Vector3.Dot(sweepVel.normalized, launch.normalized) < 0.55f)
				{
					sweepVel = Vector3.Slerp(sweepVel.normalized, launch.normalized, 0.70f).normalized * branchStrokeVelocity.magnitude;
				}
				// Guarantee the sweep never moves outward along effectiveNormal (which would cause GTPlayer's SphereCast to miss the branch!).
				float outwardDot = Vector3.Dot(-sweepVel, effectiveNormal);
				if (outwardDot > 0f)
					sweepVel += effectiveNormal * outwardDot;
				Vector3 probe = from - sweepVel * dt;
				Vector3 shortened = from, point = from, nextNormal = effectiveNormal;
				bool verified = source != null && TryVerifiedStrokeStep(source, from, probe, effectiveNormal, scale,
					out shortened, out point, out nextNormal);
				if (!verified)
				{
					shortened = probe;
					nextNormal = effectiveNormal;
					verified = branchPushElapsed < 0.15f;
				}
				float fraction = probe == from ? 1f : Mathf.Clamp01((shortened - from).magnitude / (probe - from).magnitude);
				Vector3 target = ContactStroke.BranchPushTarget(from, shortened, effectiveNormal, branchStrokeVelocity * fraction, dt);
				target = ContactStroke.BranchContactTarget(from, target, effectiveNormal, launch, PalmRadius(scale), scale);
				target = ContactStroke.BoundHumanBranchStep(from, target, 14.0f * Mathf.Clamp(armSpeed, 1.0f, 1.5f), scale, dt);
				// Anchor the full-power step into the actual curved bark surface so GTPlayer.IterativeCollisionSphereCast
				// hits the branch cylinder on EVERY frame of the swing and delivers 100% of (from - target) to the body!
				float reachLimit = GetHandReach(right, scale);
				float stepDistance = 15.6f * Mathf.Clamp(armSpeed, 1.0f, 1.5f) * scale * dt;
				Vector3 tangentStep = -sweepVel.normalized * stepDistance;
				// Bound the tangent step on the arm-reach sphere BEFORE building the target so a far/high
				// branch cannot collapse to a zero-length step (ReachLimitedStroke returning `from`) and self-release.
				float tangentStepSq = tangentStep.sqrMagnitude;
				if (tangentStepSq > 1e-10f)
				{
					Vector3 rel = from - head;
					float qa = tangentStepSq;
					float qb = 2f * Vector3.Dot(rel, tangentStep);
					float qc = rel.sqrMagnitude - reachLimit * reachLimit * 0.96f;
					float qdisc = qb * qb - 4f * qa * qc;
					float kMax = qdisc > 0f ? (-qb + Mathf.Sqrt(qdisc)) / (2f * qa) : 0f;
					tangentStep *= Mathf.Clamp(kMax, 0f, 1f);
				}
				if (verified && source != null && point != from)
				{
					// Follow the 3D curvature of the branch mesh (point) and press 1.2 cm inward into nextNormal
					Vector3 curvedSurfacePalm = point + nextNormal * (ContactStroke.PalmStandoff(PalmRadius(scale)) - 0.014f * scale);
					float normalDrop = Vector3.Dot(curvedSurfacePalm - from, effectiveNormal);
					target = from + tangentStep + effectiveNormal * Mathf.Min(-0.012f * scale, normalDrop);
				}
				else
				{
					target = from + tangentStep - effectiveNormal * (0.016f * scale);
				}
				target = ContactStroke.ReachLimitedStroke(from, target, head, reachLimit);
				if (!verified
					|| (from - target).sqrMagnitude < 0.00000001f
					|| stalledContactTime > (branchStrokeSampled ? branchStrokeSample.stallTimeout + 0.04f : 0.18f)
					|| Time.time - branchSwingStartTime > (branchStrokeSampled ? branchStrokeSample.forcedReleaseTimeout : 0.24f)
					|| ContactStroke.ShouldReleaseRearOrUnderBranchHold(head, gaze, from, normal, branchPushElapsed, scale))
				{
					BeginBranchRelease(gaze, from, scale);
					branchStrokeVelocity = contactTravelIntent = Vector3.zero;
					contactTransferPush = false;
					releasedWoodCollider = branchSwingCollider;
					releasedWoodPoint = branchSwingContact;
					releasedWoodUntil = Time.time + 0.20f;
					nextDirectBranchRetry = Time.time + 0.05f;
					failedDirectGaze = gaze;
					branchNeedsReplant = false;
					branchReplantTargetValid = false;
					NoteMovementGeometry("direct hit blocked by bark/reach/traction");
					contactMotionNotice = "Direct hit completed/released: full follow-through swing to front";
				}
				else
				{
					strokeCommanded = true;
					branchRecoveryStart = target;
					Vector3 actualCounterDir = (from - target).sqrMagnitude > 0.000001f ? (from - target).normalized * launch.magnitude : launch;
					contactTravelIntent = actualCounterDir;
					contactTransferPush = true;
					SetHandPlacement(right, target, SurfaceRotation(gaze, effectiveNormal, right, true,
						Mathf.Clamp01(branchPushElapsed / Mathf.Max(0.16f, 0.25f * (branchStrokeSampled ? branchStrokeSample.durationFactor : 1f)))),
						GetHandReach(right, scale) / scale, true);
					// Only the supporting palm owns propulsion. A free XR return is
					// passive acquisition, not permission for a second accidental push.
					contactTravelIntent = Vector3.zero;
					contactTransferPush = false;
					ReleaseWallHand(!right, gaze, scale);
					contactTravelIntent = actualCounterDir;
					contactTransferPush = true;
					currentLocomotionState = contactMotionNotice = "Direct gaze hit-off / physical push";
					return;
				}
			}
		}
		branchStrokeVelocity = Vector3.zero;
		releasedWoodCollider = branchSwingCollider;
		releasedWoodPoint = branchSwingContact;
		releasedWoodUntil = Time.time + 0.18f;
		float relElapsed = Time.time - branchReleaseTime;
		float directFollowWindow = HumanBranchMotion.FollowVariationEnabled ? HumanBranchMotion.ActiveFollowTotal : 0.26f;
		if (relElapsed <= directFollowWindow)
		{
			// Always execute the full downward/backward follow-through swing on release (never pop +16cm upward via ReleaseWallHand!).
			Transform headT = GorillaTagger.Instance.headCollider.transform;
			Vector3 currentPalm = hand.GetLastPosition();
			Vector3 followStart = branchRecoveryStart != Vector3.zero ? branchRecoveryStart : currentPalm;
			Vector3 followPos = ContactStroke.BranchFollowThroughPose(followStart, headT.position, headT.forward,
				headT.right, branchLaunchDirection, right, relElapsed, GetHandReach(right, scale), scale);
			if (hand.isColliding || hand.wasColliding)
			{
				// Peel outward off the bark normal while continuing the downward/backward follow-through whip!
				Vector3 peelNormal = hand.lastHitInfo.normal.sqrMagnitude > 0.01f ? hand.lastHitInfo.normal.normalized : branchSwingPush;
				Vector3 downBackDir = branchLaunchDirection.sqrMagnitude > 0.01f ? -branchLaunchDirection.normalized : (-headT.forward - Vector3.up * 0.5f).normalized;
				followPos = ContactStroke.ClampReach(currentPalm + downBackDir * (0.10f * scale) + peelNormal * (0.045f * scale),
					headT.position, GetHandReach(right, scale) * 0.94f);
			}
			// Keep transfer intent active during follow-through so LimitPassiveAcquisition and DC-spring never freeze the swing!
			Vector3 followCounter = (currentPalm - followPos).sqrMagnitude > 0.000001f
				? (currentPalm - followPos).normalized * Mathf.Max(branchLaunchDirection.magnitude, 12f * scale)
				: (branchLaunchDirection.sqrMagnitude > 0.01f ? branchLaunchDirection : headT.forward * (12f * scale));
			contactTravelIntent = followCounter;
			contactTransferPush = true;
			SetHandPlacement(right, followPos, SurfaceRotation(gaze, branchSwingPush, right, false,
				Mathf.Clamp01(0.55f + relElapsed / Mathf.Max(0.12f, directFollowWindow) * 0.45f)), GetHandReach(right, scale) / scale, true);
			contactTravelIntent = Vector3.zero;
			contactTransferPush = false;
		}
		else
		{
			contactTravelIntent = Vector3.zero;
			contactTransferPush = false;
			ReleaseWallHand(right, gaze, scale);
		}
		if (!TryCatchCommittedBranch(!right, scale) && !PrepareBranchCatchHand(!right, scale))
		{
			ReleaseWallHand(!right, gaze, scale);
		}
		currentLocomotionState = contactMotionNotice = "Direct gaze hit-off / release (native momentum)";
		if ((!hand.isColliding && !hand.wasColliding && relElapsed > directFollowWindow) || relElapsed > directFollowWindow + 0.04f)
		{
			directBranchHit = isBranchSwinging = branchReleasing = false;
			branchSwingCollider = null;
		}
	}

	private static Quaternion SurfaceRotation(Vector3 direction, Vector3 normal)
	{
		return SurfaceRotation(direction, normal, false, false, 0f);
	}

	/// <summary>Surface-aligned palm rotation with anatomically natural wrist pronation on the strike, follow-through whip on release, and slight supination in recovery. This is the single rotation path for every hand placement, so wrist life applies to ground, walls, branches, double walls and catches at once.</summary>
	private static Quaternion SurfaceRotation(Vector3 direction, Vector3 normal, bool isRight, bool contacting, float strokePhase)
	{
		Vector3 tangent = Vector3.ProjectOnPlane(direction, normal).normalized;
		if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(normal, Vector3.right).normalized;
		if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(normal, Vector3.up).normalized;
		Quaternion planar = Quaternion.LookRotation(tangent, normal);
		if (!ContactStroke.HumanWristBiomechanics || !contacting && strokePhase <= 0f) return planar;
		return ContactStroke.HumanBiomechanicalWristRotation(direction, normal, isRight, strokePhase, contacting);
	}

	private static void ExecuteBranchStroke(float scale)
	{
		if (directBranchHit) { ExecuteDirectBranchHit(scale); return; }
		bool active = branchSwingHandRight;
		// Non-direct strokes (drop routes, handoffs, box pulls) sample on first execution frame.
		if (!branchStrokeSampled && !branchReleasing) BeginBranchStrokeSample(active);
		var hand = active ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		float dt = Mathf.Min(Time.deltaTime, 0.04f);
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 observed = observedContactVelocity;
		Vector3 departure = departureSampleValid ? observedDepartureVelocity : Vector3.zero;
		Vector3 currentGaze = GorillaTagger.Instance.headCollider.transform.forward;
		if (!branchReleasing)
		{
			if (ContactStroke.IsCurrentBranchGaze(branchPushGaze, currentGaze))
			{
				branchGazeCancelTime = 0f;
			}
			else
			{
				// Hysteresis: IsCurrentBranchGaze drops at ~18 deg (dot 0.95). A glance in that band
				// finishes the swing; only a hard turn held below dot 0.90 (~26 deg) for > 0.08 s cancels.
				float gazeDot = branchPushGaze.sqrMagnitude > 0.5f && currentGaze.sqrMagnitude > 0.5f
					? Vector3.Dot(branchPushGaze.normalized, currentGaze.normalized) : 1f;
				branchGazeCancelTime = gazeDot < 0.90f ? branchGazeCancelTime + dt : Mathf.Max(0f, branchGazeCancelTime - dt * 2f);
				if (gazeDot < 0.90f && branchGazeCancelTime > 0.08f)
				{
					BeginBranchRelease(currentGaze, hand.GetLastPosition(), scale);
					branchGazeCancelTime = 0f;
					branchStrokeVelocity = contactTravelIntent = Vector3.zero;
					contactTransferPush = false;
					NoteMovementGeometry("gaze reversal: swing released into armed catch");
					contactMotionNotice = "Gaze changed: releasing swing to armed catch";
				}
			}
		}
		if (!branchReleasing) contactTravelIntent = branchLaunchDirection;
		contactTransferPush = !branchReleasing;
		bool confirmed = hand.isColliding && hand.lastHitInfo.collider == branchSwingCollider;
		var receiver = active ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
		if (branchReleasing && receiver.isColliding && HasCommittedBranchContact(receiver.lastHitInfo.collider, receiver.lastHitInfo.point, scale))
		{
			// Arrival wins over a lingering source wasColliding flag. Otherwise the
			// releasing animation monopolized the frame and delayed the next stroke.
			isBranchSwinging = false;
			branchReleasing = false;
			contactTransferPush = false;
			contactTravelIntent = Vector3.zero;
			SetHandPlacement(!active, receiver.GetLastPosition(), SurfaceRotation(branchPushGaze, receiver.lastHitInfo.normal),
				GetHandReach(!active, scale) / scale, true);
			ReleaseWallHand(active, branchPushGaze, scale);
			contactMotionNotice = "Receiving branch contact: settling next support";
			return;
		}
		if (!branchReleasing && !confirmed)
		{
			branchLostContactTime += dt;
			if (branchLostContactTime > (branchStrokeSampled ? branchStrokeSample.lostContactGrace : 0.12f))
			{
				branchReleasing = true;
				branchReleaseTime = Time.time;
				airborneRescueUntil = branchReleaseTime + AirborneRescueWindow;
				branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime, plannedBranchCatch.flight);
				if (plannedBranchCatch.collider == null && lockedBranchTarget == Vector3.zero)
				{
					Vector3 rescue = FindLocalBranchCatch(head, branchPushGaze, hand.GetLastPosition(), scale);
					if (rescue != Vector3.zero) { lockedBranchTarget = targetedNextBranch = rescue; lockedTargetTime = Time.time; }
				}
			}
			// Lost native support must not replay a stationary source arm while
			// waiting out its loss timer. The verified receiver owns recovery now.
			if (!TryCatchCommittedBranch(!active, scale) && !PrepareBranchCatchHand(!active, scale))
				ReleaseWallHand(!active, branchPushGaze, scale);
			ReleaseWallHand(active, branchPushGaze, scale);
			if (branchReleasing) isBranchSwinging = false;
			return;
		}
		if (!branchReleasing)
		{
			// Re-solve the committed arrival from actual rig progress. Reusing the
			// launch computed at the old head position can overdrive a narrow catch.
			if (confirmed && plannedBranchCatch.collider != null && Time.time >= nextBranchLaunchSolve)
			{
				nextBranchLaunchSolve = Time.time + (branchStrokeSampled ? branchStrokeSample.solveInterval : 0.08f);
				float solveLimit = BranchStrokeLaunchSpeed(scale);
				if (TryPlanBranchCatch(head, lockedBranchTarget, hand.lastHitInfo.normal, branchPushGaze,
					solveLimit, scale, out var corrected, out var flight))
				{
					Vector3 humanized = HumanizeBranchLaunch(corrected, head, scale);
					if (humanized != corrected && ContactStroke.IsGazeAligned(humanized, branchPushGaze)
						&& ContactStroke.IsForwardCatch(humanized, plannedBranchCatch.normal, scale))
					{
						plannedBranchCatch.launch = humanized;
						plannedBranchCatch.arrival = ContactStroke.PredictPosition(head, humanized, Physics.gravity, flight);
						corrected = humanized;
					}
					branchLaunchDirection = corrected;
				}
			}
			contactTravelIntent = branchLaunchDirection;
			branchLostContactTime = confirmed ? 0f : branchLostContactTime + dt;
			float strokeReach = BranchStrokeReach * (branchStrokeSampled ? branchStrokeSample.reachFactor * branchStrokeSample.durationFactor : 1f);
			float pushDuration = Mathf.Clamp(strokeReach * scale / Mathf.Max(1f, branchLaunchDirection.magnitude), 0.16f, 0.32f);
			float wristPhaseDuration = Mathf.Max(0.14f, 0.30f * (branchStrokeSampled ? branchStrokeSample.durationFactor : 1f));
			// Advance only while the native solver reports wood contact. No timer-only air swipe.
			if (confirmed) branchPushElapsed += dt;
			bool velocityReady = false;
			if (lockedBranchTarget == Vector3.zero && confirmed && branchPushElapsed >= pushDuration
				&& ContactStroke.IsTransferVelocityReady(observed, branchLaunchDirection, scale))
			{
				// A reach-over pull may reposition the rig, but no destination means
				// no blind release. Replan from the newly gained height on real support.
				contactTravelIntent = Vector3.zero;
				contactTransferPush = false;
				isBranchSwinging = false;
				nextBranchPlanRetry = Time.time + (branchStrokeSampled ? branchStrokeSample.planRetryInterval : 0.08f);
				lastBranchPlanGaze = branchPushGaze;
				SetHandPlacement(active, hand.GetLastPosition(), SurfaceRotation(branchLaunchDirection, branchSwingPush),
					GetHandReach(active, scale) / scale, true);
				ReleaseWallHand(!active, branchLaunchDirection, scale);
				currentLocomotionState = contactMotionNotice = "Upward pull gained travel: retaining top / replanning";
				return;
			}
			bool catchPathClear = IsReceivingHandPathClear(!active, scale);
			if (departureSampleValid && plannedBranchCatch.collider != null && catchPathClear
				&& ContactStroke.IsForwardCatch(departure, plannedBranchCatch.normal, scale)
				&& ContactStroke.IsDirectedDeparture(departure, plannedBranchCatch.palm - head, branchPushGaze, scale))
			{
				var catcher = active ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
				Vector3 staging = plannedBranchCatch.point + plannedBranchCatch.normal * (PalmRadius(scale) + 0.06f * scale);
				float lead = Mathf.Max(0.06f, Vector3.Distance(catcher.GetLastPosition(), staging) / (6f * scale));
				for (float t = lead; t < 1.4f; t += 0.02f)
				{
					if (!ContactStroke.IsCatchTimingWindow(head, departure, Physics.gravity, plannedBranchCatch.palm,
						plannedBranchCatch.normal, GetHandReach(!active, scale), PalmRadius(scale), t, 0.06f)
						|| !IsFlightCorridorClear(head, departure, t + 0.03f, scale)) continue;
					velocityReady = ContactStroke.CanReleaseToCatch(plannedBranchCatch.collider != null, catchPathClear,
						ContactStroke.IsDirectedDeparture(departure, plannedBranchCatch.palm - head, branchPushGaze, scale), true);
					plannedBranchCatch.flight = t; // Deadline follows the measured release arc, not the earlier ideal solve.
					break;
				}
			}
			bool pullComplete = confirmed && ContactStroke.NeedsBranchReplant(hand.GetLastPosition(), head,
				branchLaunchDirection, GetHandReach(active, scale));
			if (!velocityReady && pullComplete && plannedBranchCatch.collider != null)
			{
				// Using the whole arm IS the completed pull, not a failed route. Keep the committed
				// catch and release through the normal follow-through so the speed and the chain to
				// the next branch survive instead of both hands dropping.
				branchReleasing = true;
				branchReleaseTime = Time.time;
				airborneRescueUntil = branchReleaseTime + AirborneRescueWindow;
				branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime,
					plannedBranchCatch.flight > 0.05f ? plannedBranchCatch.flight : 0.65f);
				branchRecoveryStart = hand.GetLastPosition();
			}
			else if (!velocityReady && confirmed && (pullComplete
				|| stalledContactTime > (branchStrokeSampled ? branchStrokeSample.stallTimeout : 0.14f)
				|| Time.time - branchSwingStartTime > 0.42f * (branchStrokeSampled ? branchStrokeSample.durationFactor : 1f)
				|| ContactStroke.ShouldReleaseRearOrUnderBranchHold(head, currentGaze, hand.GetLastPosition(), hand.lastHitInfo.normal, branchPushElapsed, scale)))
			{
				// Never leave the arm attached to the branch pulling the player slowly close to it:
				// release cleanly when the swing duration or reach is exhausted. A verified
				// next-branch plan is kept; without one, the airborne rescue window owns flight.
				bool rearHold = true;
				contactTravelIntent = Vector3.zero;
				contactTransferPush = false;
				isBranchSwinging = false;
				branchStrokeVelocity = Vector3.zero;
				stalledContactTime = 0f;
				nextBranchReplantScan = 0f;
				branchNeedsReplant = !rearHold;
				branchReplantStarted = Time.time;
				branchReplantTargetValid = false;
				branchReplantSupportRight = active;
				branchReleaseTime = Time.time;
				airborneRescueUntil = branchReleaseTime + AirborneRescueWindow;
				if (plannedBranchCatch.collider != null)
				{
					branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime,
						plannedBranchCatch.flight > 0.05f ? plannedBranchCatch.flight : 0.65f);
				}
				else
				{
					lockedBranchTarget = targetedNextBranch = Vector3.zero;
					plannedBranchCatch = default;
					nextBranchPlanRetry = Time.time + 0.12f;
					lastBranchPlanGaze = branchPushGaze;
				}
				if (rearHold)
				{
					releasedWoodCollider = branchSwingCollider;
					releasedWoodPoint = branchSwingContact;
					releasedWoodUntil = Time.time + 0.22f;
					ReleaseWallHand(active, branchLaunchDirection, scale);
				}
				else
				{
					SetHandPlacement(active, hand.GetLastPosition(), SurfaceRotation(branchLaunchDirection, branchSwingPush),
						GetHandReach(active, scale) / scale, true);
				}
				ReleaseWallHand(!active, branchLaunchDirection, scale);
				currentLocomotionState = contactMotionNotice = "Transfer short of catch corridor: releasing support";
				return;
			}
			if (ContactStroke.ShouldReleaseBranch(velocityReady, branchPushElapsed, pushDuration,
				Vector3.Dot(observed, branchLaunchDirection.normalized), branchLostContactTime,
				Time.time - branchSwingStartTime, scale))
			{
				branchReleasing = true;
				branchReleaseTime = Time.time;
				airborneRescueUntil = branchReleaseTime + AirborneRescueWindow;
				branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime,
					plannedBranchCatch.flight > 0.05f ? plannedBranchCatch.flight : 0.65f);
				if (plannedBranchCatch.collider == null && lockedBranchTarget == Vector3.zero)
				{
					Vector3 rescue = FindLocalBranchCatch(head, branchPushGaze, hand.GetLastPosition(), scale);
					if (rescue != Vector3.zero) { lockedBranchTarget = targetedNextBranch = rescue; lockedTargetTime = Time.time; }
				}
				branchRecoveryStart = hand.GetLastPosition();
			}
			else
			{
				Vector3 from = hand.GetLastPosition();
				Vector3 localNormal = confirmed ? hand.lastHitInfo.normal.normalized : branchSwingPush;
				if (confirmed) branchSwingPush = localNormal;
				if (!ContactStroke.IsUsefulBranchContact(localNormal, branchLaunchDirection))
				{
					// Contact can change to the underside at a seam/catch on the same tree.
					// Stop before negative normal projection erases the upward part.
					isBranchSwinging = false;
					branchStrokeVelocity = Vector3.zero;
					contactTravelIntent = Vector3.zero;
					SetHandPlacement(active, from, SurfaceRotation(branchPushGaze, localNormal), GetHandReach(active, scale) / scale, true);
					ReleaseWallHand(!active, branchPushGaze, scale);
					contactMotionNotice = "Wood face opposes requested lift: repositioning before hit";
					return;
				}
				branchStrokeVelocity = ContactStroke.BranchStrokeVelocity(BranchHandDrive(branchLaunchDirection, scale), branchStrokeVelocity,
					NativeBranchLaunchGain(), branchPushElapsed, scale, dt);
				if (!ContactStroke.IsGazeAligned(branchStrokeVelocity, branchPushGaze)) branchStrokeVelocity = Vector3.zero;
				// Probe strictly opposite the launch direction in world space (do not add strokeBodyDelta, which cancels or reverses the stroke).
				Vector3 pullAnchor = from;
				Vector3 candidate = ContactStroke.BranchPushCandidate(pullAnchor, branchStrokeVelocity, localNormal,
					scale, dt, 0f);
				// Keep the inward (normal) component of the stroke: projecting it out stripped the press that
				// makes the native solver push the body along the launch normal.
				Vector3 surfaceProbe = candidate;
				if (branchSwingCollider != null && TryVerifiedStrokeStep(branchSwingCollider, from, surfaceProbe, localNormal,
					scale, out var verifiedProbe, out var point, out var normal))
				{
					if (confirmed && ContactStroke.ShouldReplantFacet(localNormal, normal))
					{
						contactTravelIntent = Vector3.zero;
						isBranchSwinging = false;
						branchNeedsReplant = true;
						branchReplantStarted = Time.time;
						branchReplantTargetValid = false;
						branchReplantSupportRight = active;
						SetHandPlacement(active, from, SurfaceRotation(branchPushGaze, localNormal), GetHandReach(active, scale) / scale, true);
						ReleaseWallHand(!active, branchPushGaze, scale);
						contactMotionNotice = "Wood facet changed: holding / repositioning palm";
						return;
					}
					Vector3 intendedSurface = verifiedProbe;
					float fraction = surfaceProbe == from ? 1f : Mathf.Clamp01((verifiedProbe - from).magnitude / (surfaceProbe - from).magnitude);
					Vector3 target = ContactStroke.BranchPushTarget(from, intendedSurface, localNormal, branchStrokeVelocity * fraction, dt);
					target = ContactStroke.BranchContactTarget(from, target, localNormal, branchLaunchDirection, PalmRadius(scale), scale);
					target = ContactStroke.BoundHumanBranchStep(from, target, 14.0f * Mathf.Clamp(armSpeed, 1.0f, 1.5f), scale, dt);
					if (!confirmed)
					{
						contactTravelIntent = Vector3.zero;
						TryPlaceBranchAcquisition(active, point + normal * ContactStroke.PalmStandoff(PalmRadius(scale)),
							branchSwingCollider, point, branchPushGaze, scale);
						ReleaseWallHand(!active, branchPushGaze, scale);
						return;
					}
					if (confirmed) target = ContactStroke.ReachLimitedStroke(from, target, GorillaTagger.Instance.headCollider.transform.position, GetHandReach(active, scale));
					strokeCommanded = confirmed;
					SetHandPlacement(active, target, SurfaceRotation(branchLaunchDirection, normal, active, true,
						Mathf.Clamp01(branchPushElapsed / wristPhaseDuration)), GetHandReach(active, scale) / scale, true);
					currentLocomotionState = contactMotionNotice + " / physical push";
				}
				else if (confirmed && branchPushElapsed < (branchStrokeSampled ? branchStrokeSample.stallTimeout : 0.14f))
				{
					// Continue the physical push along the local tangent plane when sweeping off a narrow branch edge
					// so the hand delivers a full-power swing instead of stopping dead at the polygon edge!
					Vector3 target = ContactStroke.BranchPushTarget(from, surfaceProbe, localNormal, branchStrokeVelocity, dt);
					target = ContactStroke.BranchContactTarget(from, target, localNormal, branchLaunchDirection, PalmRadius(scale), scale);
					target = ContactStroke.BoundHumanBranchStep(from, target, 14.0f * Mathf.Clamp(armSpeed, 1.0f, 1.5f), scale, dt);
					target = ContactStroke.ReachLimitedStroke(from, target, GorillaTagger.Instance.headCollider.transform.position, GetHandReach(active, scale));
					strokeCommanded = true;
					SetHandPlacement(active, target, SurfaceRotation(branchLaunchDirection, localNormal, active, true,
						Mathf.Clamp01(branchPushElapsed / wristPhaseDuration)), GetHandReach(active, scale) / scale, true);
					currentLocomotionState = contactMotionNotice + " / physical edge follow-through push";
				}
				else
				{
					// The mesh ends here. Do not call an edge miss a completed hit-off.
					contactTravelIntent = Vector3.zero;
					contactTransferPush = false;
					SetHandPlacement(active, from, SurfaceRotation(branchLaunchDirection, localNormal), GetHandReach(active, scale) / scale, true);
					NoteMovementGeometry("bark edge: no verified stroke continuation");
					contactMotionNotice = "Branch edge: retaining contact / awaiting catch corridor";
				}
			}
		}
		if (branchReleasing)
		{
			// Drop/hop receivers remain unplanted until the source releases. Keep
			// the planned catch rather than returning the free hand to an XR pose,
			// and finish the human follow-through swing before returning to neutral.
			releasedWoodCollider = branchSwingCollider;
			releasedWoodPoint = branchSwingContact;
			releasedWoodUntil = Time.time + 0.16f;
			contactTransferPush = false;
			float relElapsed = Time.time - branchReleaseTime;
			float branchFollowWindow = HumanBranchMotion.FollowVariationEnabled ? HumanBranchMotion.ActiveFollowTotal : 0.20f;
			if (relElapsed <= 0.08f && (hand.isColliding || hand.wasColliding))
			{
				SetHandPlacement(active, ContactStroke.WallReleaseTarget(hand.GetLastPosition(), branchSwingPush, RecoveryClearance(scale)),
					SurfaceRotation(branchLaunchDirection, branchSwingPush), GetHandReach(active, scale) / scale, true);
			}
			else if (!hand.isColliding && !hand.wasColliding && relElapsed <= branchFollowWindow)
			{
				Transform headT = GorillaTagger.Instance.headCollider.transform;
				Vector3 followStart = branchRecoveryStart != Vector3.zero ? branchRecoveryStart : hand.GetLastPosition();
				Vector3 followPos = ContactStroke.BranchFollowThroughPose(followStart, headT.position, headT.forward,
					headT.right, branchLaunchDirection, active, relElapsed, GetHandReach(active, scale), scale);
				SetHandPlacement(active, followPos, SurfaceRotation(branchLaunchDirection, branchSwingPush, active, false,
					Mathf.Clamp01(0.55f + relElapsed / Mathf.Max(0.10f, branchFollowWindow) * 0.45f)), GetHandReach(active, scale) / scale, false);
			}
			else
			{
				ReleaseWallHand(active, branchLaunchDirection, scale);
			}
			currentLocomotionState = "Committed Branch Release / Catch";
			if ((!hand.isColliding && !hand.wasColliding && relElapsed > branchFollowWindow) || relElapsed > branchFollowWindow + 0.04f)
			{
				isBranchSwinging = false;
				branchSwingCollider = null;
				branchVaultCooldown = 0f;
			}
		}
		// Start the next catch while the pushing hand releases, not after a full animation finishes.
		// Do not plant a second static anchor during the launch: native movement averages
		// both contacts, so a catching/holding hand can halve or cancel the pushing stroke.
		if (branchReleasing && TryCatchCommittedBranch(!active, scale)) return;
		if (PrepareBranchCatchHand(!active, scale)) return;
		if (!branchReleasing || !TryCatchCommittedBranch(!active, scale))
		{
			// An unreachable catch has no verified pose; release any old support rather than
			// keeping a second planted hand that opposes the active hand's body motion.
			ReleaseWallHand(!active, branchPushGaze, scale);
		}
	}

	private static bool IsReceivingHandPathClear(bool right, float scale)
	{
		if (plannedBranchCatch.collider == null) return false;
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (hand.isColliding || hand.wasColliding) return false;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 staging = ContactStroke.BranchStagingTarget(head, plannedBranchCatch.point, plannedBranchCatch.normal,
			PalmRadius(scale), GetHandReach(right, scale), scale);
		return IsPalmPathClear(hand.GetLastPosition(), staging, PalmRadius(scale));
	}

	private static bool PrepareBranchCatchHand(bool isRight, float scale)
	{
		if (plannedBranchCatch.collider == null) return false;
		var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (hand.isColliding || hand.wasColliding) return false;
		// A staged reach is a promise the player will actually get there. If the staging
		// point is outside this arm's envelope, or the commitment has gone stale, do not
		// extend at all: that half-finished reach toward a far high limb is pure nonsense motion.
		// Plan age runs from stroke start until release, then from release time: the direct grip
		// window (0.125-0.22 s) plus follow-through outlives a 0.35 s lock-time stamp.
		float planAge = HasReleasedBranchCatch || branchReleasing ? Time.time - branchReleaseTime : Time.time - branchSwingStartTime;
		if (!HasReleasedBranchCatch && planAge > 0.35f) return false;
		Transform headT = GorillaTagger.Instance.headCollider.transform;
		Vector3 head = headT.position;
		// Enforce anatomically natural arm side with center-line crossover tolerance for branches right in front of face.
		float sideDot = Vector3.Dot(plannedBranchCatch.point - head, headT.right);
		if ((isRight && sideDot < -0.30f * scale) || (!isRight && sideDot > 0.30f * scale)) return false;
		Vector3 staging = ContactStroke.BranchStagingTarget(head, plannedBranchCatch.point, plannedBranchCatch.normal,
			PalmRadius(scale), GetHandReach(isRight, scale), scale);
		// Only commit to extending the arm when the branch is solidly inside reachable commit range (<= 90% reach)
		// so the arm NEVER does an inhuman half-reach toward a branch it can't actually grab!
		if (Vector3.Distance(head, staging) > GetHandReach(isRight, scale) * 0.90f) return false;
		Vector3 from = hand.GetLastPosition();
		Vector3 flightNow = departureSampleValid ? observedDepartureVelocity
			: GTPlayer.Instance.GetComponent<Rigidbody>().linearVelocity;
		float catchTime = ContactStroke.FirstCatchTime(head, flightNow, Physics.gravity, plannedBranchCatch.palm,
			plannedBranchCatch.normal, GetHandReach(isRight, scale), PalmRadius(scale));
		bool inArmReachNow = Vector3.Distance(head, plannedBranchCatch.palm) <= GetHandReach(isRight, scale) * 0.88f;
		bool stageAllowed = ContactStroke.ShouldStageCatchHand(catchTime, Vector3.Distance(from, staging), scale);
		if (!inArmReachNow && !stageAllowed)
		{
			// Pre-release the body is still support-locked (native contact zeroes rigidbody velocity),
			// so FirstCatchTime cannot see the flight yet. Let the receiving palm stage toward the
			// committed plan while the push is fresh and the reach is coverable; once released, the
			// imminence rule above is the only gate.
			bool preRelease = !branchReleasing && !HasReleasedBranchCatch;
			bool freshPlan = preRelease && Time.time - branchSwingStartTime <= 0.30f;
			float coverable = 9.2f * scale * 0.32f + 0.16f * scale;
			if (!freshPlan || Vector3.Distance(from, staging) > coverable) return false;
		}
		if (!IsPalmPathClear(from, staging, PalmRadius(scale))) return false;
		SetHandPlacement(isRight, Vector3.MoveTowards(from, staging, 15.5f * scale * Mathf.Min(Time.deltaTime, 0.04f)),
			SurfaceRotation(branchLaunchDirection, plannedBranchCatch.normal), GetHandReach(isRight, scale) / scale, true);
		return true;
	}

	private static bool TryCatchCommittedBranch(bool isRight, float scale)
	{
		if (lockedBranchTarget == Vector3.zero) return false;
		Transform head = GorillaTagger.Instance.headCollider.transform;
		BranchCatchPlan plan = plannedBranchCatch;
		if (plan.collider == null || Vector3.Distance(plan.node, lockedBranchTarget) > 0.15f * scale)
		{
			if (!TryResolveBranchSurface(lockedBranchTarget, head.position, scale, out plan)) return false;
			plannedBranchCatch = plan;
		}
		// Project the committed face first: curved bark / whole-tree colliders can pick a
		// different face when re-resolved against the current head position. Only fall back
		// to a fresh resolve when the stored face no longer projects; drift tolerance is the
		// palm radius + 0.10x scale, and the updated point/normal are written back.
		float driftTolerance = PalmRadius(scale) + 0.10f * scale;
		if (!TryProjectContact(plan.collider, plan.point, plan.normal, scale, out var point, out var normal)
			|| Vector3.Distance(point, plan.point) > driftTolerance)
		{
			if (!TryResolveBranchSurface(lockedBranchTarget, head.position, scale, out plan)) return false;
			plannedBranchCatch = plan;
			if (!TryProjectContact(plan.collider, plan.point, plan.normal, scale, out point, out normal)
				|| Vector3.Distance(point, plan.point) > 0.35f * scale) return false;
		}
		plan.point = point;
		plan.normal = normal.normalized;
		plan.palm = point + plan.normal * ContactStroke.PalmStandoff(PalmRadius(scale));
		plannedBranchCatch = plan;
		Vector3 to = point - head.position;
		Vector3 catchNormal = normal.normalized;
		branchCatchPoint = point;
		branchCatchNormal = catchNormal;
		branchCatchCollider = plan.collider;
		var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Vector3 targetPos = point + catchNormal * ContactStroke.PalmStandoff(PalmRadius(scale));
		if (Vector3.Distance(head.position, targetPos) > GetHandReach(isRight, scale)) return false;
		if ((hand.isColliding || hand.wasColliding) && (hand.lastHitInfo.collider != plan.collider
			|| Vector3.Distance(hand.lastHitInfo.point, point) > 0.45f * scale))
		{
			// A whole tree can be one collider. Old wood contact must release before the
			// same palm reaches forward/up to another limb on that collider.
			ReleaseWallHand(isRight, contactTravelIntent, scale);
			return false;
		}
		Vector3 incoming = departureSampleValid ? observedDepartureVelocity : observedContactVelocity;
		if (!hand.isColliding && !ContactStroke.IsForwardCatch(incoming, catchNormal, scale)) return false;
		if (hand.isColliding)
		{
			// Only bounded cast entry, never a lateral correction at the destination.
			contactTravelIntent = Vector3.zero;
			targetPos = ContactStroke.HoldContactTarget(hand.GetLastPosition(), hand.lastHitInfo.normal, PalmRadius(scale), scale);
		}
		if (!hand.isColliding)
		{
			// Enforce anatomically natural arm side with center-line crossover tolerance for branches right in front of face.
			float sideDot = Vector3.Dot(point - head.position, head.right);
			if ((isRight && sideDot < -0.30f * scale) || (!isRight && sideDot > 0.30f * scale)) return false;
			// Stage close to the bark surface, then plant directly onto it so the hand reliably touches the branch instead of hovering short!
			Vector3 staging = point + catchNormal * (PalmRadius(scale) + 0.025f * scale);
			Vector3 from = hand.GetLastPosition();
			if (Vector3.Distance(from, staging) > 0.045f * scale)
			{
				if (Vector3.Distance(head.position, staging) > GetHandReach(isRight, scale)
					|| !IsPalmPathClear(from, staging, PalmRadius(scale))) return false;
				// The same imminence rule as the staging helper: never send a palm out
				// toward a limb the body is not about to reach — unless it's already within arm reach right now!
				Vector3 flightNow = departureSampleValid ? observedDepartureVelocity
					: GTPlayer.Instance.GetComponent<Rigidbody>().linearVelocity;
				float catchTime = ContactStroke.FirstCatchTime(head.position, flightNow, Physics.gravity, point,
					catchNormal, GetHandReach(isRight, scale), PalmRadius(scale));
				bool inArmReachNow = Vector3.Distance(head.position, targetPos) <= GetHandReach(isRight, scale) * 0.95f;
				if (!inArmReachNow && !ContactStroke.ShouldStageCatchHand(catchTime, Vector3.Distance(from, staging), scale)) return false;
				targetPos = Vector3.MoveTowards(from, staging, 14.5f * scale * Mathf.Min(Time.deltaTime, 0.04f));
			}
			else
			{
				if (Physics.SphereCast(from, PalmRadius(scale), (targetPos - from).normalized, out var plant,
					Vector3.Distance(from, targetPos) + 0.06f * scale, ContactMask, QueryTriggerInteraction.Ignore)
					&& plant.collider == plan.collider && Vector3.Distance(plant.point, point) <= 0.45f * scale)
					targetPos = plant.point - plant.normal.normalized * ContactStroke.ContactCompression(PalmRadius(scale), scale);
				else
					targetPos = point - catchNormal * ContactStroke.ContactCompression(PalmRadius(scale), scale);
			}
		}
		if (!hand.isColliding)
			return TryPlaceBranchAcquisition(isRight, targetPos, plan.collider, point, to, scale);
		SetHandPlacement(isRight, targetPos,
			SurfaceRotation(to, catchNormal), GetHandReach(isRight, scale) / scale, true);
		currentLocomotionState = "Committed Branch Catch";
		return true;
	}

	private static bool HasUpcomingBranchCatch(float scale)
	{
		if (!departureSampleValid || plannedBranchCatch.collider == null) return false;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		for (float t = 0.04f; t <= 1.4f; t += 0.04f)
			if (ContactStroke.IsCatchTimingWindow(head, observedDepartureVelocity, Physics.gravity, plannedBranchCatch.palm,
				plannedBranchCatch.normal, Mathf.Min(GetHandReach(true, scale), GetHandReach(false, scale)), PalmRadius(scale), t, 0.06f)) return true;
		return false;
	}

	private static void UpdateCommittedCatch(float scale)
	{
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		if (lockedBranchTarget == Vector3.zero && targetedNextBranch != Vector3.zero)
		{
			lockedBranchTarget = targetedNextBranch;
			lockedTargetTime = Time.time;
		}
		// An unreleased acquisition is only a look-ahead. Give it 0.55 s, not 1.65 s, before
		// dropping the reach: a target nobody can arrive at must not hold an arm out.
		float acquisitionWindow = HasReleasedBranchCatch ? 1.65f : 0.55f;
		if (lockedBranchTarget != Vector3.zero && Time.time > (branchCatchDeadline > 0f ? branchCatchDeadline : lockedTargetTime + acquisitionWindow))
		{
			// A planning/acquisition expiry is not a failed airborne branch catch.
			if (branchCatchDeadline > 0f) NoteMovementCatchMiss();
			else NoteMovementGeometry("unreleased catch acquisition expired");
			contactMotionNotice = "Transfer missed: reacquiring a reachable branch";
			lockedBranchTarget = targetedNextBranch = Vector3.zero;
			plannedBranchCatch = default;
			branchCatchCollider = null;
			branchCatchDeadline = 0f;
		}
		// Still airborne and still not released: re-check that the current trajectory can
		// actually intersect the branch. Skip while the release frame can still be support-locked
		// (native contact zeroes rigidbody velocity) or the body is too slow to have left; on
		// failure clear only the stale lock and fall through to the rescue scan in the same call.
		if (!HasReleasedBranchCatch && lockedBranchTarget != Vector3.zero && Time.time - lockedTargetTime > 0.18f
			&& Time.time - branchReleaseTime > 0.12f)
		{
			Rigidbody body = GTPlayer.Instance.GetComponent<Rigidbody>();
			Vector3 flight = body != null ? body.linearVelocity : Vector3.zero;
			if (flight.sqrMagnitude > 1f)
			{
				float reachNow = Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale));
				if (!ContactStroke.TryPlanAirborneBranchReach(head, flight, Physics.gravity, lockedBranchTarget,
					reachNow, PalmRadius(scale), scale))
				{
					NoteMovementGeometry("airborne branch outside reachable flight: abandoning reach");
					contactMotionNotice = "Branch out of reach: reacquiring a reachable branch";
					lockedBranchTarget = targetedNextBranch = Vector3.zero;
					plannedBranchCatch = default;
					branchCatchCollider = null;
					branchCatchDeadline = 0f;
				}
			}
		}
		// Select anatomically matching hand side (right arm for right branch, left arm for left branch)
		Transform headTrans = GorillaTagger.Instance.headCollider.transform;
		bool preferredCatchRight = ContactStroke.SelectBranchArmSide(head, headTrans.right, lockedBranchTarget, !lastBranchHandRight, scale);
		if (TryCatchCommittedBranch(preferredCatchRight, scale))
		{
			ReleaseWallHand(!preferredCatchRight, contactTravelIntent, scale);
			return;
		}
		// If the preferred hand can't reach the surface, use the other real hand.
		if (TryCatchCommittedBranch(!preferredCatchRight, scale))
		{
			ReleaseWallHand(preferredCatchRight, contactTravelIntent, scale);
			return;
		}
		if (HasUpcomingBranchCatch(scale))
		{
			bool catcher = preferredCatchRight;
			bool staged = PrepareBranchCatchHand(catcher, scale);
			if (!staged) { catcher = !preferredCatchRight; staged = PrepareBranchCatchHand(catcher, scale); }
			if (staged)
			{
				ReleaseWallHand(!catcher, contactTravelIntent, scale);
				currentLocomotionState = "Committed flight: staging receiving palm";
				return;
			}
		}
		// A shortfall or passing branch is handled with another REAL reachable branch, not mid-air steering.
		// Scan proactively while rising, cresting, or falling (as long as we are past the immediate push-off window)
		// so we reliably catch branches along the flight path and stay up in the trees!
		Vector3 observed = GTPlayer.Instance.GetComponent<Rigidbody>().linearVelocity;
		bool pastPushOff = Time.time - branchReleaseTime > 0.08f;
		// A release without a solved plan (direct hit, stalled stroke, cleared target) is
		// still airborne: the rescue scan runs through the whole rescue window, not only
		// once the player is already falling with no plan.
		bool planlessRescue = Time.time < airborneRescueUntil && !HasReleasedBranchCatch;
		if (pastPushOff && (observed.y < 4.5f * scale || planlessRescue) && Time.time >= nextRescueScan)
		{
			nextRescueScan = Time.time + 0.04f;
			Vector3 oldTarget = lockedBranchTarget;
			BranchCatchPlan oldPlan = plannedBranchCatch;
			Collider? oldCatchCollider = branchCatchCollider;
			Vector3 oldCatchPoint = branchCatchPoint, oldCatchNormal = branchCatchNormal;
			float rescueRange = GetHandReach(!lastBranchHandRight, scale) + (planlessRescue ? 2.4f : 0.65f) * scale;
			foreach (Vector3 branch in allBranches)
			{
				if (Vector3.Distance(branch, head) > rescueRange
					|| (Time.time - lastSwungTimestamp < 0.35f && Vector3.Distance(branch, lastSwungTarget) < 0.65f * scale)) continue;
				lockedBranchTarget = branch;
				bool rescueHandRight = ContactStroke.SelectBranchArmSide(head, headTrans.right, branch, !lastBranchHandRight, scale);
				if (TryCatchCommittedBranch(rescueHandRight, scale) || TryCatchCommittedBranch(!rescueHandRight, scale))
				{
					targetedNextBranch = branch;
					lockedTargetTime = Time.time;
					contactMotionNotice = "Mid-air branch chain: reachable real branch catch";
					return;
				}
			}
			lockedBranchTarget = oldTarget;
			plannedBranchCatch = oldPlan;
			branchCatchCollider = oldCatchCollider;
			branchCatchPoint = oldCatchPoint;
			branchCatchNormal = oldCatchNormal;
		}
		if (automaticWoodCollider != null)
		{
			if (TryAutomaticWoodContact(GorillaTagger.Instance.headCollider.transform, contactTravelIntent, scale)) return;
		}
		if (pastPushOff && (observed.y < 4.2f * scale || (Time.time < airborneRescueUntil && !HasReleasedBranchCatch)) && Time.time >= nextBranchSupportScan)
		{
			nextBranchSupportScan = Time.time + 0.04f;
			// Proactively catch any real wood/branch passing within arm reach during flight so we stay on branches!
			if (TryAutomaticWoodContact(GorillaTagger.Instance.headCollider.transform, contactTravelIntent, scale)) return;
		}
		// Between branch hits, keep both arms in the active wide athletic mid-air posture (never stiff idle hands!)
		Transform airHead = GorillaTagger.Instance.headCollider.transform;
		Vector3 airPoseR = ContactStroke.HumanAirborneCounterBalancePose(airHead.position, airHead.forward, airHead.right,
			airHead.up, observed, true, Time.time, GetHandReach(true, scale), scale);
		Vector3 airPoseL = ContactStroke.HumanAirborneCounterBalancePose(airHead.position, airHead.forward, airHead.right,
			airHead.up, observed, false, Time.time, GetHandReach(false, scale), scale);
		// Lead slightly forward with the next catching hand so arms flow continuously from hit to hit!
		Vector3 leadOffset = airHead.forward * (0.10f * scale) + Vector3.up * (0.06f * scale);
		if (!lastBranchHandRight) airPoseR = ContactStroke.ClampReach(airPoseR + leadOffset, airHead.position, GetHandReach(true, scale) * 0.86f);
		else airPoseL = ContactStroke.ClampReach(airPoseL + leadOffset, airHead.position, GetHandReach(false, scale) * 0.86f);
		SetHandPlacement(true, airPoseR, SurfaceRotation(airHead.forward, Vector3.up, true, false, 0.7f), GetHandReach(true, scale) / scale, false);
		SetHandPlacement(false, airPoseL, SurfaceRotation(airHead.forward, Vector3.up, false, false, 0.7f), GetHandReach(false, scale) / scale, false);
	}

	private static readonly float[] nextWallPlantScan = new float[2];
	private static readonly RaycastHit[] cachedWallPlant = new RaycastHit[2];

	private static void ProbeWallObstacle(Collider collider, Vector3 contact, Vector3 normal, Vector3 travel, float scale)
	{
		if (Time.time < nextWallObstacleScan) return;
		nextWallObstacleScan = Time.time + 0.06f;
		wallObstaclePace = 1f;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		float radius = GTPlayer.Instance.headCollider.radius * scale + 0.03f * scale;
		bool obstructed = Physics.SphereCast(head, radius, travel, out var obstruction, 0.65f * scale,
			ContactMask, QueryTriggerInteraction.Ignore) && !IsPlayerCollider(obstruction.collider);
		if (obstructed) wallObstaclePace = ContactStroke.WallObstaclePace(obstruction.distance, scale);
		bool seam = !TryProjectContact(collider, contact + travel * (0.30f * scale), normal, scale,
			out _, out var nextNormal) || ContactStroke.ShouldReplantFacet(normal, nextNormal);
		if (seam) wallObstaclePace = Mathf.Min(wallObstaclePace, 0.55f);
		if ((!obstructed && !seam) || wallManeuverSource != null || Time.time < nextWallManeuverRetry) return;
		bool supportRight = wallActiveRight;
		var support = supportRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (!support.isColliding || support.lastHitInfo.collider != collider) return;
		bool receiverRight = !supportRight;
		Vector3 from = (receiverRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand).GetLastPosition();
		Vector3 seed = contact + travel * (0.35f * scale);
		Vector3 across = Vector3.Cross(normal, Vector3.up).normalized;
		float bestScore = float.PositiveInfinity;
		RaycastHit best = default;
		// Bounded fan around the point, plus downward top probes for box/ledge
		// support. Every proposal is actual mesh, arm-reachable and route checked.
		for (int i = 0; i < 15; i++)
		{
			Vector3 sample = seed + across * ((i % 3 - 1) * 0.18f * scale)
				+ Vector3.up * ((i / 3) * 0.12f * scale);
			RaycastHit hit;
			if (i < 12)
			{
				Vector3 ray = sample - head;
				if (!Physics.Raycast(head, ray.normalized, out hit, Mathf.Min(ray.magnitude + 0.25f * scale, GetHandReach(receiverRight, scale)),
					ContactMask, QueryTriggerInteraction.Ignore)) continue;
			}
			else if (!Physics.Raycast(sample + normal * (0.20f * scale) + Vector3.up * (0.25f * scale), Vector3.down,
				out hit, 0.7f * scale, ContactMask, QueryTriggerInteraction.Ignore)) continue;
			if (hit.collider == null || IsPlayerCollider(hit.collider) || IsBranchTravelSurface(hit.collider, hit.point, scale)
				|| !ContactStroke.IsWallManeuverPatch(contact, hit.point, hit.normal, travel, scale)
				|| Vector3.Dot(head - hit.point, hit.normal) < PalmRadius(scale)) continue;
			Vector3 staging = ContactStroke.SurfaceStagingTarget(from, hit.point, hit.normal, PalmRadius(scale) + 0.05f * scale);
			if (Vector3.Distance(head, staging) > GetHandReach(receiverRight, scale)
				|| !IsPalmPathClear(staging, hit.point + hit.normal * (PalmRadius(scale) + 0.005f * scale), PalmRadius(scale))) continue;
			// Withdrawal can need a separate waypoint around a convex point.
			Vector3 outside = from + normal * RecoveryClearance(scale);
			if (!IsPalmPathClear(from, staging, PalmRadius(scale))
				&& (!IsPalmPathClear(outside, staging, PalmRadius(scale)) || Vector3.Distance(head, outside) > GetHandReach(receiverRight, scale))) continue;
			float score = Vector3.Distance(hit.point, seed) + Vector3.Distance(from, staging) * 0.2f;
			if (score >= bestScore) continue;
			bestScore = score;
			best = hit;
		}
		nextWallManeuverRetry = Time.time + 0.15f;
		if (best.collider == null)
		{
			NoteMovementGeometry("wall point: no reachable clear receiving patch");
			return;
		}
		wallManeuverSource = collider;
		wallManeuverPlant = best;
		wallManeuverSupportRight = supportRight;
		wallManeuverStarted = Time.time;
		wallManeuverPushing = false;
		wallManeuverTravel = travel;
		contactMotionNotice = "Wall point: slowing / reaching around real geometry";
	}

	private static bool ContinueWallManeuver(Vector3 gaze, float scale)
	{
		if (wallManeuverSource == null) return false;
		bool active = wallManeuverSupportRight;
		var support = active ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		var receiver = active ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		RaycastHit plant = wallManeuverPlant;
		bool received = receiver.isColliding && receiver.wasColliding && receiver.lastHitInfo.collider == plant.collider
			&& Vector3.Distance(receiver.lastHitInfo.point, plant.point) < 0.18f * scale
			&& Vector3.Dot(receiver.lastHitInfo.normal.normalized, plant.normal.normalized) > 0.5f;
		contactTravelIntent = Vector3.zero;
		if (!enableWalls || plant.collider == null || Vector3.Dot(gaze, wallManeuverTravel) < -0.2f
			|| (!received && ContactStroke.WallManeuverExpired(Time.time - wallManeuverStarted)))
		{
			if (enableWalls && plant.collider != null && Vector3.Dot(gaze, wallManeuverTravel) >= -0.2f)
				NoteMovementGeometry("corner/ledge receiver acquisition timed out");
			wallManeuverSource = null;
			nextWallManeuverRetry = Time.time + 0.20f;
			ReleaseWallHand(!active, gaze, scale);
			if (support.isColliding) SetHandPlacement(active, support.GetLastPosition(), SurfaceRotation(gaze, support.lastHitInfo.normal), GetHandReach(active, scale) / scale, true);
			else ReleaseWallHand(active, gaze, scale);
			currentLocomotionState = contactMotionNotice = "Wall maneuver unavailable: returning to real support";
			return true;
		}
		if (received)
		{
			ReleaseWallHand(active, gaze, scale);
			wallActiveRight = !active;
			if (plant.normal.y < 0.35f)
			{
				// A corner hug/pinch is a handoff to the new plane, never a snap
				// of the old planted palm across the edge.
				SetHandPlacement(!active, receiver.GetLastPosition(), SurfaceRotation(gaze, receiver.lastHitInfo.normal), GetHandReach(!active, scale) / scale, true);
				wallStrokeCollider = plant.collider;
				wallManeuverSource = null;
				ResetWallStroke();
				currentLocomotionState = contactMotionNotice = "Corner pinch/hug: confirmed next wall face";
				return true;
			}
			if (!wallManeuverPushing)
			{
				wallManeuverPushing = true;
				wallManeuverPushStarted = Time.time;
				wallManeuverHeadStart = head;
				branchStrokeVelocity = Vector3.zero;
			}
			Vector3 launch = (Vector3.ProjectOnPlane(wallManeuverTravel, receiver.lastHitInfo.normal) + Vector3.up * 0.8f).normalized
				* Mathf.Min(wallRunSpeed * scale * 0.55f, GTPlayer.Instance.maxJumpSpeed * scale * 0.65f);
			bool done = Time.time - wallManeuverPushStarted >= 0.16f
				|| Vector3.Dot(head - wallManeuverHeadStart, launch.normalized) >= 0.20f * scale
				|| ContactStroke.NeedsBranchReplant(receiver.GetLastPosition(), head, launch, GetHandReach(!active, scale));
			if (done || !ContactStroke.IsUsefulBranchContact(receiver.lastHitInfo.normal, launch)
				|| !IsFlightCorridorClear(head, launch, 0.12f, scale))
			{
				SetHandPlacement(!active, receiver.GetLastPosition(), SurfaceRotation(gaze, receiver.lastHitInfo.normal), GetHandReach(!active, scale) / scale, true);
				wallManeuverSource = wallStrokeCollider = null;
				branchStrokeVelocity = Vector3.zero;
				currentLocomotionState = contactMotionNotice = "Box/ledge pull complete: retaining real top support";
				return true;
			}
			// A short hit down/back from native top contact lifts over the lip.
			// No body-force write and no timer-only airborne push or blind release.
			contactTravelIntent = launch;
			contactTransferPush = true;
			float dt = Mathf.Min(Time.deltaTime, 0.04f);
			branchStrokeVelocity = ContactStroke.BranchStrokeVelocity(launch, branchStrokeVelocity, NativeBranchLaunchGain(), Time.time - wallManeuverPushStarted, scale, dt);
			Vector3 from = receiver.GetLastPosition();
			Vector3 candidate = ContactStroke.BranchPushCandidate(from, branchStrokeVelocity, receiver.lastHitInfo.normal, scale, dt, 0f);
			Vector3 surfaceProbe = from + Vector3.ProjectOnPlane(candidate - from, receiver.lastHitInfo.normal);
			if (TryVerifiedStrokeStep(plant.collider, from, surfaceProbe, receiver.lastHitInfo.normal, scale, out var verified, out _, out _))
			{
				Vector3 target = ContactStroke.BranchPushTarget(from, verified, receiver.lastHitInfo.normal, branchStrokeVelocity, dt);
				target = ContactStroke.BranchContactTarget(from, target, receiver.lastHitInfo.normal, launch, PalmRadius(scale), scale);
				SetHandPlacement(!active, ContactStroke.ReachLimitedStroke(from, target, head, GetHandReach(!active, scale)), SurfaceRotation(launch, receiver.lastHitInfo.normal), GetHandReach(!active, scale) / scale, true);
				strokeCommanded = true;
			}
			else SetHandPlacement(!active, from, SurfaceRotation(gaze, receiver.lastHitInfo.normal), GetHandReach(!active, scale) / scale, true);
			currentLocomotionState = contactMotionNotice = "Box/ledge: confirmed top contact / bounded hit over lip";
			return true;
		}
		// Keep only the original support; free hand withdraws, routes outside,
		// then enters the next real patch. No simultaneous forced pulls.
		if (support.isColliding && support.lastHitInfo.collider == wallManeuverSource)
			SetHandPlacement(active, support.GetLastPosition(), SurfaceRotation(gaze, support.lastHitInfo.normal), GetHandReach(active, scale) / scale, true);
		else ReleaseWallHand(active, gaze, scale);
		if ((receiver.isColliding || receiver.wasColliding) && receiver.lastHitInfo.collider == plant.collider
			&& Vector3.Distance(receiver.lastHitInfo.point, plant.point) < 0.18f * scale
			&& Vector3.Dot(receiver.lastHitInfo.normal.normalized, plant.normal.normalized) > 0.5f)
			SetHandPlacement(!active, receiver.GetLastPosition(), SurfaceRotation(gaze, receiver.lastHitInfo.normal), GetHandReach(!active, scale) / scale, true);
		else if (receiver.isColliding || receiver.wasColliding) ReleaseWallHand(!active, gaze, scale);
		else
		{
			Vector3 from = receiver.GetLastPosition();
			Vector3 staging = ContactStroke.SurfaceStagingTarget(from, plant.point, plant.normal, PalmRadius(scale) + 0.05f * scale);
			if (!IsPalmPathClear(from, staging, PalmRadius(scale)))
			{
				Vector3 outside = from + ContactStroke.FaceNormal(support.lastHitInfo.normal, head - support.lastHitInfo.point) * RecoveryClearance(scale);
				if (Vector3.Distance(head, outside) <= GetHandReach(!active, scale) && IsPalmPathClear(from, outside, PalmRadius(scale)))
					SetHandPlacement(!active, Vector3.MoveTowards(from, outside, 6f * scale * Mathf.Min(Time.deltaTime, 0.04f)), SurfaceRotation(gaze, plant.normal), GetHandReach(!active, scale) / scale, true);
				else ReleaseWallHand(!active, gaze, scale);
			}
			else StageWallPlant(!active, plant, gaze, scale, true);
		}
		currentLocomotionState = contactMotionNotice = "Wall point: holding/pinching support / reaching around or onto ledge";
		return true;
	}

	private static bool IsAdjacentWallContact(GTPlayer.HandState hand, Collider expected, Vector3 contact, Vector3 normal, float scale)
	{
		return hand.isColliding && hand.lastHitInfo.collider != null
			&& !IsPlayerCollider(hand.lastHitInfo.collider) && !hand.lastHitInfo.collider.isTrigger
			&& Mathf.Abs(hand.lastHitInfo.normal.y) < 0.7f
			&& ContactStroke.IsCompatibleWallContact(hand.lastHitInfo.collider == expected,
				hand.lastHitInfo.point - contact, hand.lastHitInfo.normal, normal, scale);
	}

	private static bool TryFindWallPlant(bool right, Collider collider, Vector3 contact, Vector3 normal,
		Vector3 travel, float scale, out RaycastHit best)
	{
		best = default;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 from = (right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand).GetLastPosition();
		int index = right ? 1 : 0;
		RaycastHit cached = cachedWallPlant[index];
		if (Time.time < nextWallPlantScan[index] && cached.collider != null)
		{
			Vector3 goal = ContactStroke.SurfaceStagingTarget(from, cached.point, cached.normal, PalmRadius(scale) + 0.04f * scale);
			if (Vector3.Distance(head, goal) <= GetHandReach(right, scale)
				&& Vector3.Distance(cached.point, contact) <= 1.2f * scale
				&& Vector3.Dot(cached.normal.normalized, normal.normalized) > 0.3f
				&& IsPalmPathClear(from, goal, PalmRadius(scale))) { best = cached; return true; }
			return false;
		}
		if (Time.time < nextWallPlantScan[index]) return false;
		nextWallPlantScan[index] = Time.time + 0.03f;
		Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
		Vector3 along = Vector3.ProjectOnPlane(travel, normal).normalized;
		Vector3 across = Vector3.Cross(normal, up).normalized;
		// Reset at stomach/rib height (-0.15m below head) and close to the body (0.14m across)
		// so arms never sit up by the top of the head while still having a long downward stroke!
		float sideSign = right ? 1f : -1f;
		Vector3 desired = head - up * (0.15f * scale) + across * (sideSign * 0.14f * scale);
		Vector3 patch = desired - normal * Vector3.Dot(desired - contact, normal);
		float score = float.PositiveInfinity;
		float maxCloseWallReach = GetHandReach(right, scale) * 0.90f;
		// Search a small real patch around the next stroke, including neighboring
		// colliders/facets. No collider-center or fabricated support positions.
		for (int i = 0; i < 15; i++)
		{
			Vector3 seed = patch + up * (((i / 3) - 2) * 0.07f * scale)
				+ across * ((i % 3 - 1) * 0.08f * scale) + along * (0.14f * scale);
			Vector3 ray = seed - head;
			if (!Physics.Raycast(head, ray.normalized, out var hit, Mathf.Min(ray.magnitude + 0.25f * scale, maxCloseWallReach),
				ContactMask, QueryTriggerInteraction.Ignore) || hit.collider == null || IsPlayerCollider(hit.collider)
				|| Mathf.Abs(hit.normal.y) >= 0.7f || Vector3.Dot(hit.normal.normalized, normal.normalized) < 0.25f) continue;
			Vector3 staging = ContactStroke.SurfaceStagingTarget(from, hit.point, hit.normal, PalmRadius(scale) + 0.03f * scale);
			if (Vector3.Distance(head, staging) > maxCloseWallReach
				|| !IsPalmPathClear(from, staging, PalmRadius(scale))) continue;
			float candidate = Vector3.Distance(hit.point, patch + along * (0.14f * scale))
				+ Vector3.Distance(from, staging) * 0.12f;
			if (candidate >= score) continue;
			score = candidate;
			best = hit;
		}
		cachedWallPlant[index] = best;
		return best.collider != null;
	}

	private static bool BuildWallStrokePose(bool isRight, Collider collider, Vector3 contact, Vector3 normal,
		Vector3 travelDir, float speed, float scale, bool pushing, bool stageRecovery = false, bool climbing = false)
	{
		if (collider == null || collider.isTrigger || IsPlayerCollider(collider))
		{
			ReleaseWallHand(isRight, travelDir, scale);
			return false;
		}
		var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 shoulder = head + (isRight ? GorillaTagger.Instance.headCollider.transform.right : -GorillaTagger.Instance.headCollider.transform.right) * (0.14f * scale);
		// Roll back ordinary wall resets to the pre-adaptive direct projected path.
		// Staged search/shortened-facet recovery is reserved for climbing callers.
		bool confirmed = climbing ? IsAdjacentWallContact(hand, collider, contact, normal, scale)
			: hand.isColliding && hand.lastHitInfo.collider == collider;
		if (confirmed)
		{
			collider = hand.lastHitInfo.collider;
			// A trunk can curve between palms; the active palm owns its local contact plane.
			contact = hand.lastHitInfo.point;
			normal = hand.lastHitInfo.normal;
		}
		normal = ContactStroke.FaceNormal(normal, head - contact);
		if (!pushing && (hand.isColliding || hand.wasColliding))
		{
			// Release straight out by a compact clearance so the arm stays close to the body and wall
			// instead of kicking way out to the side.
			Vector3 releaseNormal = ContactStroke.FaceNormal(hand.lastHitInfo.normal, head - hand.lastHitInfo.point);
			SetHandPlacement(isRight, ContactStroke.WallReleaseTarget(hand.GetLastPosition(), releaseNormal, RecoveryClearance(scale) * 0.55f),
				SurfaceRotation(travelDir, releaseNormal), GetHandReach(isRight, scale) / scale, true);
			return false;
		}
		if (!pushing && stageRecovery && TryFindWallPlant(isRight, collider, contact, normal, travelDir, scale, out var recoveryPlant))
		{
			StageWallPlant(isRight, recoveryPlant, travelDir, scale, climbing);
			return false;
		}
		Vector3 candidate;
		if (pushing && confirmed)
		{
			// Sweep the resolved palm opposite travel (straight down along the wall plane) in world space!
			candidate = ContactStroke.WallPushIntoCandidate(hand.GetLastPosition(), normal, travelDir,
				speed, scale, Time.deltaTime, 0f);
		}
		else
		{
			if (climbing && pushing && !hand.isColliding && !hand.wasColliding
				&& TryFindWallPlant(isRight, collider, contact, normal, travelDir, scale, out var plant))
			{
				StageWallPlant(isRight, plant, travelDir, scale, true);
				return false;
			}
			Vector3 resetTravel = Vector3.ProjectOnPlane(travelDir, normal).normalized;
			Vector3 headFwdFlat = Vector3.ProjectOnPlane(GorillaTagger.Instance.headCollider.transform.forward, normal).normalized;
			bool wallOnRight = Vector3.Dot(contact - head, GorillaTagger.Instance.headCollider.transform.right) >= 0f;
			bool isWallSideArm = isRight == wallOnRight;
			float forwardLead = (!climbing && !isWallSideArm) ? 0.14f * scale : 0.08f * scale;
			if (doubleWallLeft != null && doubleWallRight != null)
			{
				// For double walls, keep the circular downward-pushing target intact on the wall plane!
				float handCycle = (wallActiveRight == isRight) ? doubleWallCycleTimer : (doubleWallCycleTimer + 0.5f);
				Vector3 circOff = ContactStroke.DoubleWallCircularArmOffset(handCycle, isRight, normal,
					GorillaTagger.Instance.headCollider.transform.forward, scale);
				candidate = shoulder - normal * Vector3.Dot(shoulder - contact, normal) + circOff;
			}
			else
			{
				Vector3 wallUpVec = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
				// Tight, human-sized D-shape circular return up the wall: compact vertical lift & small circular arc!
				float ribDrop = climbing ? -0.15f * scale : -0.22f * scale;
				float dLoopArc = !climbing ? Mathf.Sin(Mathf.Clamp01((Time.time - wallPhaseTime) / 0.14f) * Mathf.PI) * 0.06f * scale : 0f;
				candidate = shoulder - normal * Vector3.Dot(shoulder - contact, normal)
					+ wallUpVec * ribDrop
					+ resetTravel * ((climbing ? 0.12f : 0.09f) * scale)
					+ headFwdFlat * (forwardLead * (climbing ? 1f : 0.65f))
					+ normal * dLoopArc;
			}
			candidate = ContactStroke.ClampHumanWallHandEnvelope(candidate, head,
				GorillaTagger.Instance.headCollider.transform.forward, normal, isWallSideArm, GetHandReach(isRight, scale), scale);
			if (climbing && pushing && !hand.isColliding && !hand.wasColliding)
			{
				Vector3 directRay = candidate - head;
				if (directRay.sqrMagnitude > 0.0001f && Physics.Raycast(head, directRay.normalized, out var directHit,
					Mathf.Min(directRay.magnitude + 0.22f * scale, GetHandReach(isRight, scale) * 0.90f), ContactMask, QueryTriggerInteraction.Ignore)
					&& directHit.collider != null && !IsPlayerCollider(directHit.collider) && Mathf.Abs(directHit.normal.y) < 0.7f)
				{
					Vector3 directGoal = directHit.point + ContactStroke.FaceNormal(directHit.normal, head - directHit.point) * ContactStroke.PalmStandoff(PalmRadius(scale));
					if (TryPlaceBranchAcquisition(isRight, directGoal, directHit.collider, directHit.point, travelDir, scale))
						return false;
				}
			}
		}
		Vector3 verifiedStep = candidate;
		Vector3 point, hitNormal;
		bool projected = climbing && pushing && confirmed
			? TryVerifiedStrokeStep(collider, hand.GetLastPosition(), candidate, normal, scale, out verifiedStep, out point, out hitNormal)
			: TryProjectContact(collider, candidate, normal, scale, out point, out hitNormal);
		if (!projected)
		{
			if (climbing && confirmed)
			{
				// Never leave the palm frozen on a patch the stroke cannot continue across: peel away
				// along the normal so the arm keeps moving and the recovery path can re-plant.
				Vector3 releaseNormal = ContactStroke.FaceNormal(normal, head - hand.GetLastPosition());
				contactTravelIntent = Vector3.zero;
				SetHandPlacement(isRight,
					ContactStroke.WallReleaseTarget(hand.GetLastPosition(), releaseNormal, RecoveryClearance(scale) * 0.30f),
					SurfaceRotation(travelDir, releaseNormal), GetHandReach(isRight, scale) / scale, true);
				contactTravelIntent = travelDir;
			}
			else ReleaseWallHand(isRight, travelDir, scale);
			return false;
		}
		hitNormal = ContactStroke.FaceNormal(hitNormal, head - point);
		Vector3 target = pushing && confirmed
			? ContactStroke.WallPushTarget(hand.GetLastPosition(), point, hitNormal, PalmRadius(scale), scale)
			: point + hitNormal * ContactStroke.PalmStandoff(PalmRadius(scale));
		if (!pushing) target += hitNormal * (RecoveryClearance(scale) * 0.45f);
		if (pushing && confirmed)
		{
			// Do not continue an old-facet stroke across a sharp seam. Reacquire on
			// the new plane first instead of converting its normal into an ejection.
			if (ContactStroke.ShouldReplantFacet(normal, hitNormal))
			{
				Vector3 savedIntent = contactTravelIntent;
				contactTravelIntent = Vector3.zero;
				SetHandPlacement(isRight, hand.GetLastPosition(), SurfaceRotation(travelDir, normal), GetHandReach(isRight, scale) / scale, true);
				contactTravelIntent = savedIntent;
				contactMotionNotice = "Wall seam: acquiring the next facet before pushing";
				return false;
			}
			Vector3 from = hand.GetLastPosition();
			Vector3 verifiedPoint = from + Vector3.ProjectOnPlane(verifiedStep - from, normal);
			target = ContactStroke.WallPushTarget(from, verifiedPoint, normal, PalmRadius(scale), scale);
			// Keep wall/scaling arms visibly BENT (72% reach for wall-run D-circles, 80% for vertical scaling)
			// so arms NEVER lock out straight and unnatural on walls!
			float naturalWallReach = GetHandReach(isRight, scale) * (climbing ? 0.80f : 0.72f);
			target = ContactStroke.ReachLimitedStroke(from, target, head, naturalWallReach);
			// Ensure the active wall/tree stroke never pulls the hand behind the player's back!
			Vector3 headFwd = GorillaTagger.Instance.headCollider.transform.forward;
			Vector3 flatFwd = Vector3.ProjectOnPlane(headFwd, Vector3.up);
			if (flatFwd.sqrMagnitude > 0.001f) flatFwd.Normalize();
			else flatFwd = Vector3.forward;
			bool wallRightSide = Vector3.Dot(contact - head, GorillaTagger.Instance.headCollider.transform.right) >= 0f;
			bool wallSideArm = isRight == wallRightSide;
			float minAllowedFwd = climbing ? -0.10f * scale : (wallSideArm ? -0.10f * scale : 0.01f * scale);
			float startFwd = Vector3.Dot(from - head, flatFwd);
			float endFwd = Vector3.Dot(target - head, flatFwd);
			if (endFwd < minAllowedFwd && endFwd < startFwd)
			{
				// Shorten along the exact stroke line before the hand crosses behind the torso
				float denom = startFwd - endFwd;
				float allowedFrac = denom > 0.0001f ? Mathf.Clamp01((startFwd - minAllowedFwd) / denom) : 0f;
				target = Vector3.Lerp(from, target, allowedFrac);
			}
			if ((from - target).sqrMagnitude < 0.000001f * scale * scale)
			{
				Vector3 savedIntent = contactTravelIntent;
				contactTravelIntent = Vector3.zero;
				SetHandPlacement(isRight, from, SurfaceRotation(travelDir, normal), GetHandReach(isRight, scale) / scale, true);
				contactTravelIntent = savedIntent;
				return false;
			}
		}
		else if (Vector3.Distance(head, target) > GetHandReach(isRight, scale) * 0.90f)
		{
			ReleaseWallHand(isRight, travelDir, scale);
			return false;
		}
		else if (!pushing)
		{
			bool wallRightSide = Vector3.Dot(contact - head, GorillaTagger.Instance.headCollider.transform.right) >= 0f;
			target = ContactStroke.ClampHumanWallHandEnvelope(target, head,
				GorillaTagger.Instance.headCollider.transform.forward, hitNormal, isRight == wallRightSide, GetHandReach(isRight, scale), scale);
		}
		if (pushing && confirmed) strokeCommanded = true;
		if (pushing && !confirmed)
		{
			// A palm that has to reach at full stretch for a wall that is still far away is exactly what
			// made the arm lock straight and shove the body backwards instead of climbing. Stop the reach
			// at a comfortable plant range and let the body close the remaining gap.
			float plantRange = GetHandReach(isRight, scale) * 0.62f;
			if (Vector3.Distance(head, target) > plantRange)
			{
				Vector3 toward = target - head;
				if (toward.sqrMagnitude > 0.0001f) target = head + toward.normalized * plantRange;
			}
			// Acquisition must stop at the first sphere hit, not jump to a point
			// deep in the mesh. Such first-frame corrections look like vibration/ejection.
			TryPlaceBranchAcquisition(isRight, target, collider, point, travelDir, scale);
			return false;
		}
		// Wall push carries a pronating wrist that rolls through the stroke and whips over on release.
		SetHandPlacement(isRight, target, SurfaceRotation(travelDir, hitNormal, isRight, pushing && confirmed,
			Mathf.Clamp01(wallPushElapsed / 0.35f)), GetHandReach(isRight, scale) / scale, true);
		return confirmed;
	}

	private static void StageWallPlant(bool right, RaycastHit plant, Vector3 travel, float scale, bool allowPlant)
	{
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Vector3 from = hand.GetLastPosition();
		Vector3 staging = ContactStroke.SurfaceStagingTarget(from, plant.point, plant.normal, PalmRadius(scale) + 0.03f * scale);
		if (Vector3.ProjectOnPlane(from - staging, plant.normal).magnitude > 0.08f * scale || !allowPlant)
		{
			if (IsPalmPathClear(from, staging, PalmRadius(scale)))
				// 32 m/s was a teleporting reach; match the human hand-speed ceiling used everywhere else.
				SetHandPlacement(right, Vector3.MoveTowards(from, staging, 9.5f * scale * Mathf.Min(Time.deltaTime, 0.04f)),
					SurfaceRotation(travel, plant.normal), GetHandReach(right, scale) / scale, true);
			else ReleaseWallHand(right, travel, scale);
			return;
		}
		TryPlaceBranchAcquisition(right, plant.point + plant.normal * ContactStroke.PalmStandoff(PalmRadius(scale)),
			plant.collider, plant.point, travel, scale);
	}

	private static void ReleaseWallHand(bool isRight, Vector3 direction, float scale)
	{
		var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Transform headT = GorillaTagger.Instance.headCollider.transform;
		bool solverContact = (hand.isColliding || hand.wasColliding) && hand.lastHitInfo.collider != null;
		// Never flip the native SphereCast normal with FaceNormal when releasing a contacted hand:
		// SetHandPlacement & ApplySolverHandCommand check IsWithdrawal against hand.lastHitInfo.normal!
		Vector3 normal = solverContact && hand.lastHitInfo.normal.sqrMagnitude > 0.001f
			? hand.lastHitInfo.normal.normalized
			: ContactStroke.FaceNormal(hand.lastHitInfo.normal, headT.position - hand.lastHitInfo.point);
		Vector3 target = solverContact
			? ContactStroke.SafeRelease(hand.GetLastPosition(), normal, headT.position,
				GetHandReach(isRight, scale), RecoveryClearance(scale))
			: ContactStroke.QuickRearHandReturnTarget(hand.GetLastPosition(), GetRealControllerWorldPos(isRight),
				headT.position, headT.forward, headT.right, isRight, GetHandReach(isRight, scale), scale);
		SetHandPlacement(isRight, target, solverContact ? SurfaceRotation(direction, normal) : GetRealControllerWorldRot(isRight),
			GetHandReach(isRight, scale) / scale, solverContact);
	}

	private static bool IsGroundSupport(Collider collider, Vector3 point, Vector3 normal, float scale)
	{
		if (collider == null || normal.y < 0.35f || IsBranchSurface(collider, point, scale)
			|| IsRedWallSurface(collider, point)) return false;
		return Physics.Raycast(point + normal * (0.08f * scale), -normal, out var hit,
			0.18f * scale, ContactMask, QueryTriggerInteraction.Ignore) && hit.collider == collider;
	}

	private static void RunWallContactStroke(Collider leftCollider, Vector3 leftContact, Vector3 leftNormal,
		Collider rightCollider, Vector3 rightContact, Vector3 rightNormal, Vector3 direction, float speed, float scale, bool climbing = false)
	{
		float dt = Mathf.Min(Time.deltaTime, 0.04f);
		bool active = wallActiveRight;
		var hand = active ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Collider activeCollider = active ? rightCollider : leftCollider;
		Vector3 activeContact = active ? rightContact : leftContact;
		Vector3 activeNormal = active ? rightNormal : leftNormal;
		if (climbing ? IsAdjacentWallContact(hand, activeCollider, activeContact, activeNormal, scale)
			: hand.isColliding && hand.lastHitInfo.collider == activeCollider)
		{
			activeCollider = hand.lastHitInfo.collider;
			activeContact = hand.lastHitInfo.point;
			activeNormal = hand.lastHitInfo.normal;
		}
		activeNormal = ContactStroke.FaceNormal(activeNormal, GorillaTagger.Instance.headCollider.transform.position - activeContact);
		if (!wallRecovering)
		{
			bool redWallSurface = IsRedWallSurface(activeCollider, activeContact, hand.lastHitInfo);
			bool skim = hand.isColliding && hand.isSliding && redWallSurface;
			Transform wallHead = GorillaTagger.Instance.headCollider.transform;
			bool wallOnRight = Vector3.Dot(activeContact - wallHead.position, wallHead.right) >= 0f;
			// Walls (!climbing): STRICTLY single-hand compact D-circle up the wall — remove all other/second-hand wall motions!
			bool needSecondWallHand = climbing;
			if (!climbing && active != wallOnRight)
			{
				wallActiveRight = wallOnRight;
				active = wallOnRight;
				hand = active ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			}
			bool colliding = BuildWallStrokePose(active, activeCollider, activeContact, activeNormal, direction, speed, scale, true, false, climbing);
			var skimReceiver = active ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
			bool skimReady = IsAdjacentWallContact(skimReceiver, active ? leftCollider : rightCollider,
				active ? leftContact : rightContact, active ? leftNormal : rightNormal, scale);
			if (skim && skimReady)
				SetHandPlacement(!active, skimReceiver.GetLastPosition(), SurfaceRotation(direction, skimReceiver.lastHitInfo.normal), GetHandReach(!active, scale) / scale, true);
			else if (!needSecondWallHand)
			{
				// Keep off-wall hand relaxed in natural counter-balance while the wall-side arm does compact D-motion circles!
				Vector3 relaxedOffWall = ContactStroke.HumanAirborneCounterBalancePose(
					wallHead.position, wallHead.forward, wallHead.right, wallHead.up,
					observedContactVelocity, !active, Time.time, GetHandReach(!active, scale), scale);
				SetHandPlacement(!active, relaxedOffWall,
					SurfaceRotation(wallHead.forward, Vector3.up, !active, false, 0.5f), GetHandReach(!active, scale) / scale, true);
			}
			else if (climbing)
			{
				// Strict 1-2-1-2 alternating scaling: while Hand 1 is pushing down on the trunk, Hand 2 stays off
				// the trunk in its released ready position instead of moving simultaneously!
				if (skimReceiver.isColliding || skimReceiver.wasColliding)
					ReleaseWallHand(!active, direction, scale);
				else
					SetHandPlacement(!active, skimReceiver.GetLastPosition(),
						SurfaceRotation(direction, activeNormal, !active, false, 0.25f), GetHandReach(!active, scale) / scale, true);
			}
			else BuildWallStrokePose(!active, active ? leftCollider : rightCollider, active ? leftContact : rightContact,
				active ? leftNormal : rightNormal, direction, speed, scale, false, skim, climbing);
			if (skim && !skimReceiver.isColliding && !skimReceiver.wasColliding
				&& TryFindWallPlant(!active, active ? leftCollider : rightCollider, active ? leftContact : rightContact,
					active ? leftNormal : rightNormal, direction, scale, out var skimPlant))
				StageWallPlant(!active, skimPlant, direction, scale, true);
			if (ContactStroke.CanHandoffWallSkim(skim, hand.isSliding, wallPushElapsed, skimReady, skimReceiver.wasColliding))
			{
				ReleaseWallHand(active, direction, scale);
				wallActiveRight = !active;
				wallHadContact = true;
				wallPushStart = GorillaTagger.Instance.headCollider.transform.position;
				wallPushElapsed = wallNoTravelTime = 0f;
				wallPhaseTime = Time.time;
				contactMotionNotice = "Slip-slap: staged palm confirmed / alternating skim";
				return;
			}
			bool nativeContact = climbing ? IsAdjacentWallContact(hand, activeCollider, activeContact, activeNormal, scale)
				: hand.isColliding && hand.lastHitInfo.collider == activeCollider;
			if (nativeContact)
			{
				if (!wallHadContact) wallPushStart = GorillaTagger.Instance.headCollider.transform.position;
				wallHadContact = true;
			}
			if (colliding) wallPushElapsed += dt;
			wallNoTravelTime = nativeContact && Vector3.Dot(observedContactVelocity, direction) < 0.1f * scale
				? wallNoTravelTime + dt : 0f;
			if (!wallHadContact && Time.time - wallPhaseTime >= 0.25f)
			{
				// Try the other hand if this palm cannot acquire the wall; never wait forever.
				wallActiveRight = !active;
				wallPhaseTime = Time.time;
			}
			float realTravel = Vector3.Dot(GorillaTagger.Instance.headCollider.transform.position - wallPushStart, direction);
			bool supportIsGround = activeCollider != null && IsGroundSupport(activeCollider, activeContact, activeNormal, scale);
			if (supportIsGround && wallHadContact)
			{
				wallRecovering = true;
				wallPhaseTime = Time.time;
				wallRecoveryStart = hand.GetLastPosition();
				wallRecoveryNormal = activeNormal;
			}
			bool redWall = nativeContact && IsRedWallSurface(activeCollider, activeContact, hand.lastHitInfo);
			bool slipperyContact = nativeContact && hand.isSliding;
			bool activeSlipSlap = redWall || (enableSlipSlap && slipperyContact);
			if (redWall && wallPushElapsed >= 0.045f)
			{
				// Red wall slip-slap: hit very hard ONCE off the red wall to launch far, then cleanly release!
				releasedWoodCollider = activeCollider;
				releasedWoodPoint = activeContact;
				releasedWoodUntil = Time.time + 0.32f;
				ReleaseWallHand(active, direction, scale);
				ReleaseWallHand(!active, direction, scale);
				wallRecovering = true;
				wallPhaseTime = Time.time;
				contactMotionNotice = "Red-wall slip-slap: hard single hit-off launch!";
				return;
			}
			if (ContactStroke.ShouldSlipSlap(redWall, wallPushElapsed) || (activeSlipSlap && wallPushElapsed >= 0.08f))
			{
				// A sliding contact is not a static latch. Use a short native glancing
				// touch, then reacquire; do not wait for an invented friction timer.
				wallRecovering = true;
				wallPhaseTime = Time.time;
				contactMotionNotice = "Slip-slap: rapid alternating slap / next real contact";
			}
			if (climbing && nativeContact && ContactStroke.NeedsClimbingHandoff(hand.GetLastPosition(),
				GorillaTagger.Instance.headCollider.transform.position, direction, GetHandReach(active, scale) * 0.88f))
			{
				wallRecovering = true;
				wallPhaseTime = Time.time;
			}
			// Scaling holds its stroke until the arm truly runs out of travel. The old timer release
			// ended every push early, so the body rose in bursts and sagged between them.
			bool climbingExhausted = climbing && ContactStroke.NeedsClimbingHandoff(hand.GetLastPosition(),
				GorillaTagger.Instance.headCollider.transform.position, direction, GetHandReach(active, scale));
			// Compact D-motion travel on normal wall runs (smaller, bent-elbow circles — release before arm ever straightens!)
			float wantedWallTravel = ContactStroke.WallTravel(speed) * (needSecondWallHand ? 0.85f : 0.50f) * scale;
			bool dCircleCycleDone = !climbing && wallHadContact
				&& (wallPushElapsed >= 0.095f
					|| Vector3.Distance(GorillaTagger.Instance.headCollider.transform.position, hand.GetLastPosition()) >= GetHandReach(active, scale) * 0.68f);
			bool recoverWall = climbing
				? ContactStroke.ShouldRecoverClimb(wallHadContact, colliding, climbingExhausted, wallNoTravelTime)
				: (dCircleCycleDone || ContactStroke.ShouldRecoverWall(wallHadContact, colliding, realTravel,
					wantedWallTravel, wallNoTravelTime, Time.time - wallPhaseTime));
			if (recoverWall)
			{
				wallRecovering = true;
				wallPhaseTime = Time.time;
				wallRecoveryStart = hand.GetLastPosition();
				wallRecoveryNormal = activeNormal;
			}
			if (!redWall) contactMotionNotice = colliding ? (slipperyContact ? "Slippery traversal (native traction): " : "Wall push: ")
				+ (realTravel / scale).ToString("F2") + "m actual travel" : "Waiting for native wall contact/reach reset";
		}
		else
		{
			// Climbing never idles both palms. If the working palm has slipped off, the arm already
			// reaching for the next patch owns the stroke on this frame instead of a dead beat.
			if (climbing && !hand.isColliding && !hand.wasColliding)
			{
				wallActiveRight = !active;
				wallRecovering = false;
				wallHadContact = false;
				wallPushStart = GorillaTagger.Instance.headCollider.transform.position;
				wallPushElapsed = wallNoTravelTime = 0f;
				wallPhaseTime = Time.time;
				contactMotionNotice = "Scaling: slipped palm / opposite palm continues the climb";
				return;
			}
			// Walls (!climbing): ALWAYS use single-hand compact D-circle recovery — no second-hand wall motions!
			Transform recHead = GorillaTagger.Instance.headCollider.transform;
			bool recWallOnRight = Vector3.Dot(activeContact - recHead.position, recHead.right) >= 0f;
			bool recRed = IsRedWallSurface(activeCollider, activeContact, hand.lastHitInfo);
			bool recNeedSecond = climbing;
			if (!climbing && !recNeedSecond)
			{
				// Keep off-wall hand relaxed while the wall-side arm draws the curved back of the "D" and replants cleanly!
				Vector3 relaxedOff = ContactStroke.HumanAirborneCounterBalancePose(
					recHead.position, recHead.forward, recHead.right, recHead.up,
					observedContactVelocity, !recWallOnRight, Time.time, GetHandReach(!recWallOnRight, scale), scale);
				SetHandPlacement(!recWallOnRight, relaxedOff,
					SurfaceRotation(recHead.forward, Vector3.up, !recWallOnRight, false, 0.5f), GetHandReach(!recWallOnRight, scale) / scale, true);
				if (Time.time - wallPhaseTime < 0.055f && (hand.isColliding || hand.wasColliding))
				{
					ReleaseWallHand(recWallOnRight, direction, scale);
				}
				else
				{
					BuildWallStrokePose(recWallOnRight, activeCollider, activeContact, activeNormal, direction, speed, scale, true, false, false);
					if (hand.isColliding && hand.lastHitInfo.collider == activeCollider && Time.time - wallPhaseTime >= 0.055f)
					{
						wallActiveRight = recWallOnRight;
						wallRecovering = false;
						wallHadContact = true;
						wallPushStart = recHead.position;
						wallPushElapsed = wallNoTravelTime = 0f;
						wallPhaseTime = Time.time;
						contactMotionNotice = "Wall D-circle: replanted cleanly";
					}
					else if (Time.time - wallPhaseTime > 0.15f)
					{
						wallActiveRight = recWallOnRight;
						wallRecovering = false;
						wallHadContact = false;
						wallPushStart = recHead.position;
						wallPushElapsed = wallNoTravelTime = 0f;
						wallPhaseTime = Time.time;
					}
				}
				return;
			}
			// Acquire the next support BEFORE withdrawing the old one (or release immediately during strict 1-2-1-2 scaling!).
			bool redSkimRecovery = recRed && hand.isSliding;
			if (climbing)
			{
				// Strict 1-2-1-2 alternating scaling: release Hand 1 immediately so ONLY Hand 2 moves to plant and pull!
				ReleaseWallHand(active, direction, scale);
			}
			BuildWallStrokePose(!active, active ? leftCollider : rightCollider, active ? leftContact : rightContact,
				active ? leftNormal : rightNormal, direction, speed, scale, true, false, climbing || redSkimRecovery);
			var plantHand = !active ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			Collider plantCollider = active ? leftCollider : rightCollider;
			bool skimRecovery = IsRedWallSurface(activeCollider, activeContact, hand.lastHitInfo) && hand.isSliding;
			bool plantReady = climbing || skimRecovery ? IsAdjacentWallContact(plantHand, plantCollider,
				active ? leftContact : rightContact, active ? leftNormal : rightNormal, scale)
				: plantHand.isColliding && plantHand.lastHitInfo.collider == plantCollider;
			if (ContactStroke.ShouldSwitchWallHand(Time.time - wallPhaseTime, plantReady))
			{
				ReleaseWallHand(active, direction, scale);
				wallActiveRight = !active;
				wallRecovering = false;
				wallHadContact = true;
				wallPushStart = GorillaTagger.Instance.headCollider.transform.position;
				wallPushElapsed = wallNoTravelTime = 0f;
				wallPhaseTime = Time.time;
				contactMotionNotice = "Confirmed support handoff";
			}
			else
			{
				bool redWall = IsRedWallSurface(activeCollider, activeContact, hand.lastHitInfo);
				if (!ContactStroke.CanRetainWallSupport(hand.isColliding, hand.isSliding, redWall)) ReleaseWallHand(active, direction, scale);
				else if (climbing)
				{
					// Strict 1-2-1-2 alternating scaling: keep Hand 1 released off the trunk while Hand 2 plants and takes over!
					ReleaseWallHand(active, direction, scale);
				}
				else BuildWallStrokePose(active, activeCollider, activeContact, activeNormal, direction, speed, scale, true, false, climbing);
				contactMotionNotice = redWall && hand.isSliding ? "Red-wall skim release / acquiring next facet" : "Retaining support / acquiring next palm";
				if (Time.time - wallPhaseTime > (climbing ? 0.11f : 0.18f))
				{
					// Retry the reachable palm without another full stationary handoff loop.
					wallRecovering = false;
					bool retained = climbing ? IsAdjacentWallContact(hand, activeCollider, activeContact, activeNormal, scale)
						: hand.isColliding && hand.lastHitInfo.collider == activeCollider;
					// Only a failed climbing recovery may change ownership here. An
					// unsupported old palm must not monopolize repeated reset attempts.
					if (climbing && !retained) wallActiveRight = !active;
					wallHadContact = retained;
					wallPushStart = GorillaTagger.Instance.headCollider.transform.position;
					wallPushElapsed = wallNoTravelTime = 0f;
					wallPhaseTime = Time.time;
					stalledContactTime = 0f;
					contactMotionNotice = "Retrying reachable wall stroke";
				}
			}
		}
	}

	private static void ClearBranchCommitment()
	{
		directBranchHit = false;
		nextDirectBranchRetry = 0f;
		idleBranchCollider = null;
		branchIdleReleasing = false;
		branchIdleElapsed = branchIdleReleaseUntil = 0f;
		lockedBranchTarget = Vector3.zero;
		plannedBranchCatch = default;
		branchCatchDeadline = 0f;
		airborneRescueUntil = 0f;
		automaticWoodCollider = null;
		branchNeedsReplant = false;
		branchCatchCollider = null;
		branchSwingCollider = null;
		branchWrapCollider = null;
		isBranchSwinging = false;
		groundBranchLaunchPending = false;
		transitionContactCollider = null;
		transitionContactIsWall = false;
		transitionSupportCollider = null;
		transitionLostContactTime = 0f;
		nextBranchLaunchSolve = 0f;
		ResetHumanBranchFilters();
	}

	public static bool IsGroundTransitionActive => groundBranchLaunchPending || transitionContactCollider != null && !transitionContactIsWall;
	public static bool IsWallTransitionActive => transitionContactCollider != null && transitionContactIsWall;

	public static bool ContinueGroundTransition(Transform head, Vector3 gaze, float scale)
	{
		return ContinueGroundTransitionCore(head, gaze, scale);
	}

	private static bool ContinueGroundTransitionCore(Transform head, Vector3 gaze, float scale)
	{
		if (groundBranchLaunchPending) return ContinueGroundBranchLaunch(head, gaze, scale);
		if (transitionContactCollider == null) return false;
		var hand = transitionContactRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		bool confirmed = hand.isColliding && hand.lastHitInfo.collider == transitionContactCollider;
		if (!confirmed)
		{
			transitionLostContactTime += Mathf.Min(Time.deltaTime, 0.04f);
			if (transitionLostContactTime > 0.22f)
			{
				ClearGroundTransition();
				ReleaseWallHand(transitionContactRight, gaze, scale);
				return false;
			}
			if (transitionContactIsWall)
				return ReachTowardSurface(false, head, gaze, scale);
			Vector3 target = transitionContactPoint + transitionContactNormal * ContactStroke.PalmStandoff(PalmRadius(scale));
			if (!TryPlaceBranchAcquisition(transitionContactRight, target, transitionContactCollider, transitionContactPoint, gaze, scale))
			{
				ClearGroundTransition();
				ReleaseWallHand(transitionContactRight, gaze, scale);
				return false;
			}
			if (transitionSupportCollider != null && TryProjectContact(transitionSupportCollider, transitionSupportPoint,
				transitionSupportNormal, scale, out var supportPoint, out var supportNormal))
			{
				transitionSupportPoint = supportPoint;
				transitionSupportNormal = supportNormal;
				var supporting = transitionContactRight ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
				if (supporting.isColliding && supporting.lastHitInfo.collider == transitionSupportCollider)
				{
					contactTravelIntent = Vector3.zero;
					SetHandPlacement(!transitionContactRight, supporting.GetLastPosition(),
						SurfaceRotation(transitionTravel, supportNormal), GetHandReach(!transitionContactRight, scale) / scale, true);
					contactTravelIntent = gaze;
				}
				else
				{
					ReleaseWallHand(!transitionContactRight, gaze, scale);
				}
			}
			currentLocomotionState = transitionContactIsWall ? "Ground-to-Wall Contact Reach" : "Ground-to-Branch Contact Reach";
			return true;
		}

		transitionLostContactTime = 0f;
		transitionContactPoint = hand.lastHitInfo.point;
		transitionContactNormal = hand.lastHitInfo.normal;
		if (transitionContactIsWall)
		{
			Collider wallCollider = transitionContactCollider;
			Vector3 wallContact = transitionContactPoint;
			Vector3 wallNormal = transitionContactNormal;
			ClearGroundTransition();
			ExecuteWallStroke(wallCollider, wallContact, wallNormal, gaze, scale);
			return true;
		}
		if (transitionSupportCollider != null && TryProjectContact(transitionSupportCollider, transitionSupportPoint,
			transitionSupportNormal, scale, out var groundedPoint, out var groundedNormal))
		{
			transitionSupportPoint = groundedPoint;
			transitionSupportNormal = groundedNormal;
			var supporting = transitionContactRight ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
			Vector3 supportPose = supporting.isColliding && supporting.lastHitInfo.collider == transitionSupportCollider
				? supporting.GetLastPosition() : groundedPoint + groundedNormal * ContactStroke.PalmStandoff(PalmRadius(scale));
			SetHandPlacement(!transitionContactRight, supportPose,
				SurfaceRotation(transitionTravel, groundedNormal), GetHandReach(!transitionContactRight, scale) / scale, true);
		}

		branchSwingCollider = transitionContactCollider;
		Vector3 branchContact = transitionContactPoint;
		Vector3 branchNormal = transitionContactNormal;
		bool branchHandRight = transitionContactRight;
		ClearGroundTransition();
		BeginBranchStroke(branchContact, branchNormal, branchHandRight, gaze, scale);
		if (isBranchSwinging) ExecuteBranchStroke(scale);
		// BeginBranchStroke already owns the support/reaching commands, including
		// underside wraps and direct handoffs. Never overwrite them with a new plant.
		return true;
	}

	public static void ClearGroundTransition()
	{
		groundBranchLaunchPending = false;
		transitionContactCollider = null;
		transitionContactIsWall = false;
		transitionSupportCollider = null;
		transitionLostContactTime = 0f;
	}

	private static void ResetWallStroke()
	{
		wallPushElapsed = wallNoTravelTime = 0f;
		wallPhaseTime = Time.time;
		wallRecovering = false;
		wallHadContact = false;
	}

	private static void ResetWallStroke(Collider supportCollider)
	{
		ResetWallStroke();
		if (supportCollider == null ||
			!Physics.Raycast(GorillaTagger.Instance.headCollider.transform.position, -Vector3.up,
				out var support, GetHandReach(true, GTPlayer.Instance.scale) + GetHandReach(false, GTPlayer.Instance.scale),
				ContactMask, QueryTriggerInteraction.Ignore) || support.collider != supportCollider) return;
		wallRecovering = true;
		wallPhaseTime = Time.time - 0.06f;
	}

	private static void ExecuteWallStroke(Collider collider, Vector3 contact, Vector3 normal, Vector3 forward, float scale)
	{
		doubleWallLeft = doubleWallRight = null;
		if (Vector3.Dot(normal, GorillaTagger.Instance.headCollider.transform.position - contact) < 0f) normal = -normal;
		Vector3 wallUp = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
		Vector3 along = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(forward, Vector3.up), normal).normalized;
		bool tree = IsBranchSurface(collider, contact, scale);
		bool structuralCanopy = IsStructuralCanopySurface(collider, contact, scale);
		// Non-tree walls ALWAYS use the single-hand compact D-circle motion (scaling = false) regardless of
		// whether you are looking directly at the wall, up, or along it! Only tree trunks use 1-2-1-2 scaling.
		bool scaling = tree && !structuralCanopy
			&& (ContactStroke.WantsTreeScaling(forward) || ContactStroke.WantsTreeTrunkScaling(forward, normal));
		if (tree && enableBranches && !scaling)
		{
			if (enableBranches && forward.y >= 0.20f)
			{
				Transform headT = GorillaTagger.Instance.headCollider.transform;
				Vector3 branchTarget = GetGazeTargetedBranch(headT.position, forward, scale, contact);
				if (branchTarget != Vector3.zero && Vector3.Distance(headT.position, branchTarget) <= GetHandReach(true, scale) * 0.98f)
				{
					bool right = GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider == collider;
					var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
					if (hand.isColliding && hand.lastHitInfo.collider == collider)
					{
						branchSwingCollider = collider;
						BeginBranchStroke(hand.lastHitInfo.point, hand.lastHitInfo.normal, right, forward, scale);
						if (isBranchSwinging) ExecuteBranchStroke(scale);
						currentLocomotionState = "Tree-to-Branch hit-off: " + contactMotionNotice;
						return;
					}
				}
			}
			bool rightHand = GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider == collider;
			var activeTreeHand = rightHand ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			if (activeTreeHand.isColliding && activeTreeHand.lastHitInfo.collider == collider)
			{
				branchSwingCollider = collider;
				BeginBranchStroke(activeTreeHand.lastHitInfo.point, activeTreeHand.lastHitInfo.normal, rightHand, forward, scale);
				if (isBranchSwinging) ExecuteBranchStroke(scale);
			}
			else TryAutomaticWoodContact(GorillaTagger.Instance.headCollider.transform, forward, scale);
			currentLocomotionState = "Tree hit-off (not automatic scaling): " + contactMotionNotice;
			return;
		}
		if (tree && scaling && enableBranches)
		{
			// During tree scaling, only switch to a branch hit-off if the player deliberately lowers
			// their gaze (< 0.78f) toward a branch in front of them, so high tree scaling never
			// accidentally pushes off the trunk when passing canopy branches!
			Transform headT = GorillaTagger.Instance.headCollider.transform;
			if (forward.y < 0.78f
				&& TryFindReachableBranchSurface(headT, forward, scale, out var nearBranchCol, out var nearBranchPt, out var nearBranchNorm, out _)
				&& nearBranchCol != null && nearBranchCol != collider && nearBranchNorm.y >= 0.40f
				&& nearBranchPt.y > headT.position.y + 0.15f * scale
				&& Vector3.Dot((nearBranchPt - headT.position).normalized, forward.normalized) > 0.75f)
			{
				bool right = GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider == collider;
				var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
				if (hand.isColliding && hand.lastHitInfo.collider == collider)
				{
					branchSwingCollider = collider;
					wallStrokeCollider = null;
					BeginBranchStroke(hand.lastHitInfo.point, hand.lastHitInfo.normal, right, forward, scale);
					if (isBranchSwinging) ExecuteBranchStroke(scale);
					currentLocomotionState = "Tree Scale -> Branch Hit-Off: " + contactMotionNotice;
					return;
				}
			}
		}
		Vector3 direction;
		bool redWallSurface = IsRedWallSurface(collider, contact);
		Transform wallHeadT = GorillaTagger.Instance.headCollider.transform;
		bool wallIsOnRight = Vector3.Dot(contact - wallHeadT.position, wallHeadT.right) >= 0f;
		if (redWallSurface) direction = ContactStroke.RedWallSlipSlapDirection(forward, normal);
		else if (scaling) direction = ContactStroke.ScalingDirection(forward, normal);
		else direction = ContactStroke.LucioWallHandDirection(wallActiveRight, wallIsOnRight, forward, normal);
		if (direction.sqrMagnitude < 0.01f) direction = wallUp;
		// Red walls: hit very hard once off red walls to launch far!
		// Ordinary walls/trunks: strong pace so the player climbs and Lucio-runs up walls and scales trees effortlessly!
		float speed = redWallSurface
			? Mathf.Clamp(Mathf.Max(wallRunSpeed, wallScaleSpeed) * 1.65f + redWallReboundForce * 0.5f, 8.8f, 13.5f) * Mathf.Clamp(armSpeed, 0.8f, 1.5f)
			: scaling
			? Mathf.Clamp(wallScaleSpeed * 1.15f, 7.2f, 10.6f) * Mathf.Clamp(armSpeed, 0.85f, 1.45f)
			: Mathf.Clamp(wallRunSpeed * 1.12f, 7.0f, 10.2f) * Mathf.Clamp(armSpeed, 0.85f, 1.45f);
		bool continuingWall = tree && scaling && wallStrokeCollider != null
			&& (IsAdjacentWallContact(GTPlayer.Instance.RightHand, wallStrokeCollider, contact, normal, scale)
				|| IsAdjacentWallContact(GTPlayer.Instance.LeftHand, wallStrokeCollider, contact, normal, scale));
		if (wallStrokeCollider != collider && !continuingWall)
		{
			wallStrokeCollider = collider;
			bool rightContact = GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider == collider;
			bool leftContact = GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider == collider;
			wallActiveRight = rightContact || (!leftContact && Vector3.Distance(GTPlayer.Instance.RightHand.GetCurrentHandPosition(), contact)
				<= Vector3.Distance(GTPlayer.Instance.LeftHand.GetCurrentHandPosition(), contact));
			ResetWallStroke();
			nextWallObstacleScan = 0f;
			wallObstaclePace = 1f;
		}
		wallStrokeCollider = collider;
		normal = ContactStroke.FaceNormal(normal, GorillaTagger.Instance.headCollider.transform.position - contact);
		bool wallGroundTransition = transitionContactCollider != null && transitionContactIsWall;
		if (wallGroundTransition)
		{
			transitionContactCollider = collider;
			transitionContactPoint = contact;
			transitionContactNormal = normal;
			transitionContactRight = wallActiveRight;
			transitionLostContactTime = 0f;
		}
		if (!tree && !scaling)
		{
			// Initialize actual support ownership before proposing an around-edge handoff.
			ProbeWallObstacle(collider, contact, normal, direction, scale);
			if (ContinueWallManeuver(forward, scale)) return;
			speed *= wallObstaclePace;
		}
		contactTravelIntent = direction;
		RunWallContactStroke(collider, contact, normal, collider, contact, normal, direction, speed, scale, scaling);
		if (wallGroundTransition && !wallHadContact)
		{
			var hand = wallActiveRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			if (!hand.isColliding || hand.lastHitInfo.collider != collider) return;
			transitionContactCollider = null;
			transitionSupportCollider = null;
		}
		currentLocomotionState = (scaling ? "Wall / Tree Scaling: " : "Wall Run: ") + contactMotionNotice;
		isGroundRunning = false;
		DisableWallPlatforms();
	}

	private static void ExecuteDoubleWallStroke(RaycastHit left, RaycastHit right, Vector3 forward, float scale)
	{
		wallStrokeCollider = null;
		if (doubleWallLeft != left.collider || doubleWallRight != right.collider)
		{
			doubleWallLeft = left.collider;
			doubleWallRight = right.collider;
			bool rightContact = GTPlayer.Instance.RightHand.isColliding && GTPlayer.Instance.RightHand.lastHitInfo.collider == right.collider;
			bool leftContact = GTPlayer.Instance.LeftHand.isColliding && GTPlayer.Instance.LeftHand.lastHitInfo.collider == left.collider;
			if (rightContact || leftContact) wallActiveRight = rightContact;
			else wallActiveRight = Vector3.Distance(GorillaTagger.Instance.headCollider.transform.position, right.point)
				<= Vector3.Distance(GorillaTagger.Instance.headCollider.transform.position, left.point);
			ResetWallStroke();
			doubleWallCycleTimer = 0f;
		}
		Vector3 center = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 leftNormal = ContactStroke.FaceNormal(left.normal, center - left.point);
		doubleWallAxis = Vector3.ProjectOnPlane(leftNormal, Vector3.up).normalized;
		Vector3 rightNormal = ContactStroke.FaceNormal(right.normal, center - right.point);
		float corridorWidth = Vector3.Distance(left.point, right.point);
		float verticalSpeed = observedContactVelocity.y;
		// Fast ~2.0s human Elevator / Pinch climb (matching videoplayback (3).mp4 0:32-0:34 & videoplayback (5).mp4 0:01-0:03)
		activeDoubleWallStyle = ContactStroke.SelectDoubleWallStyle(ContactStroke.DoubleWallStyle.Elevator, verticalSpeed, corridorWidth, scale);
		float effectiveSpeed = Mathf.Clamp(wallScaleSpeed * 1.24f, 9.2f, 12.2f) * Mathf.Clamp(armSpeed, 0.85f, 1.45f);
		doubleWallCycleTimer += Mathf.Min(Time.deltaTime, 0.04f)
			* ContactStroke.HumanCadenceModulation(ContactStroke.WallCadence(effectiveSpeed) * 1.15f, Time.time,
				0.20f * ContactStroke.HumanMotionVariance);

		// Stick to one consistent way of going up:
		// 1) If BOTH walls are within arm reach -> Pinch / Spider climb directly up the corridor!
		// 2) If ONLY ONE wall is within reach (entering from one side or wide gap) -> Elevator / Wall-Bounce climb:
		//    push UP + ACROSS into the corridor toward the opposing wall so you bounce cleanly between the two walls
		//    instead of getting stuck with both hands frozen on the same wall!
		float reachR = GetHandReach(true, scale) * 0.96f;
		float reachL = GetHandReach(false, scale) * 0.96f;
		bool rightReachable = Vector3.Distance(center, right.point) <= reachR;
		bool leftReachable = Vector3.Distance(center, left.point) <= reachL;
		bool singleSideEntry = rightReachable ^ leftReachable;
		Collider leftTargetCol = left.collider;
		Vector3 leftTargetPt = left.point;
		Vector3 leftTargetNorm = leftNormal;
		Collider rightTargetCol = right.collider;
		Vector3 rightTargetPt = right.point;
		Vector3 rightTargetNorm = rightNormal;
		if (rightReachable && !leftReachable)
		{
			leftTargetCol = right.collider;
			leftTargetPt = right.point;
			leftTargetNorm = rightNormal;
		}
		else if (leftReachable && !rightReachable)
		{
			rightTargetCol = left.collider;
			rightTargetPt = left.point;
			rightTargetNorm = leftNormal;
		}

		// Smooth circular hand target modulation along the wall plane (hitting down and doing a circular motion)
		float activeCycle = wallActiveRight ? doubleWallCycleTimer : (doubleWallCycleTimer + 0.5f);
		Vector3 leftCircleOffset = ContactStroke.DoubleWallCircularArmOffset(activeCycle + 0.5f, false, leftTargetNorm, forward, scale);
		Vector3 rightCircleOffset = ContactStroke.DoubleWallCircularArmOffset(activeCycle, true, rightTargetNorm, forward, scale);
		if (leftTargetCol != null && TryProjectContact(leftTargetCol, leftTargetPt + leftCircleOffset * 0.85f, leftTargetNorm, scale, out var lCircPt, out _))
			leftTargetPt = lCircPt;
		if (rightTargetCol != null && TryProjectContact(rightTargetCol, rightTargetPt + rightCircleOffset * 0.85f, rightTargetNorm, scale, out var rCircPt, out _))
			rightTargetPt = rCircPt;

		// Climbing a corridor is vertical work regardless of where you happen to be looking.
		// When entering from one wall, bias climb direction UP + INWARD toward the opposing wall (Elevator/Bounce)
		// so you enter the center of the double wall and alternate cleanly up!
		Vector3 lateralLook = Vector3.ProjectOnPlane(forward, Vector3.up);
		if (lateralLook.sqrMagnitude < 0.01f) lateralLook = Vector3.forward;
		Vector3 inwardBias = singleSideEntry
			? ((rightReachable ? rightNormal : leftNormal) * 0.42f)
			: Vector3.zero;
		Vector3 climbGaze = (lateralLook.normalized * 0.12f + inwardBias + Vector3.up * 0.96f).normalized;
		Vector3 leftTravel = ContactStroke.DoubleWallStrokeDirection(ContactStroke.DoubleWallStyle.Elevator, activeCycle + 0.5f, false, climbGaze, leftTargetNorm, effectiveSpeed);
		Vector3 rightTravel = ContactStroke.DoubleWallStrokeDirection(ContactStroke.DoubleWallStyle.Elevator, activeCycle, true, climbGaze, rightTargetNorm, effectiveSpeed);
		Vector3 baseLeft = ContactStroke.ScalingDirection(climbGaze, leftTargetNorm);
		Vector3 baseRight = ContactStroke.ScalingDirection(climbGaze, rightTargetNorm);
		Vector3 direction = wallActiveRight
			? (rightTravel * 0.72f + baseRight * 0.28f + inwardBias * 0.55f).normalized
			: (leftTravel * 0.72f + baseLeft * 0.28f + inwardBias * 0.55f).normalized;
		if (direction.sqrMagnitude < 0.01f) direction = Vector3.up;
		float climbSpeed = singleSideEntry ? Mathf.Max(effectiveSpeed * 1.12f, 10.4f) : Mathf.Max(effectiveSpeed, 9.6f);
		contactTravelIntent = direction;
		RunWallContactStroke(leftTargetCol, leftTargetPt, leftTargetNorm, rightTargetCol, rightTargetPt, rightTargetNorm,
			direction, climbSpeed, scale, true);
		isGroundRunning = false;
		currentLocomotionState = singleSideEntry
			? ("Double Walls (Elevator Bounce-In): " + contactMotionNotice)
			: ("Double Walls (Pinch / Spider Climb): " + contactMotionNotice);
		DisableWallPlatforms();
	}

	public static void ResetContactStrokes()
	{
		ResetMovementOverlaySignals();
		branchSwingCollider = null;
		directBranchHit = false;
		nextDirectBranchRetry = 0f;
		idleBranchCollider = null;
		branchIdleReleasing = false;
		branchIdleElapsed = branchIdleReleaseUntil = 0f;
		branchWrapCollider = automaticWoodCollider = failedWoodCollider = releasedWoodCollider = landedBranchCollider = null;
		nextBranchSupportScan = 0f;
		reachableHandoffCollider = failedHandoffCollider = null;
		failedHandoffUntil = 0f;
		wallManeuverSource = null;
		wallManeuverPlant = default;
		nextWallObstacleScan = nextWallManeuverRetry = 0f;
		wallObstaclePace = 1f;
		branchNeedsReplant = false;
		nextBranchReplantScan = 0f;
		branchReplantTargetValid = false;
		nextAutomaticWoodScan = failedWoodUntil = releasedWoodUntil = 0f;
		branchReleasing = false;
		branchSteerScanTime = nextBranchPlanRetry = nextBranchLaunchSolve = 0f;
		plannedBranchCatch = default;
		lockedBranchTarget = Vector3.zero;
		nextRescueScan = 0f;
		rightSolverCommand.valid = leftSolverCommand.valid = false;
		observedContactVelocity = observedDepartureVelocity = branchStrokeVelocity = Vector3.zero;
		departureSampleValid = solvedRigValid = false;
		supportRigDrift = Vector3.zero;
		settlingBranchCollider = null;
		branchSupportElapsed = 0f;
		stalledContactTime = 0f;
		strokeCommanded = false;
		contactTravelIntent = Vector3.zero;
		contactTransferPush = false;
		wallStrokeCollider = null;
		nextWallPlantScan[0] = nextWallPlantScan[1] = 0f;
		cachedWallPlant[0] = cachedWallPlant[1] = default;
		branchCatchDeadline = 0f;
		airborneRescueUntil = 0f;
		doubleWallAxis = Vector3.zero;
		doubleWallCycleTimer = 0f;
		doubleWallLeft = doubleWallRight = null;
		dcLeftHandActive = dcRightHandActive = false;
		dcLeftPhase = dcRightPhase = ContactStroke.DcBranchPhase.Idle;
		dcPrevLeftInRearCone = dcPrevRightInRearCone = false;
		dcLeftArmedAfterHit = dcRightArmedAfterHit = false;
		dcSmoothedLeftPalm = dcSmoothedRightPalm = Vector3.zero;
		dcLeftSpringVel = dcRightSpringVel = Vector3.zero;
		dcRigDelta = Vector3.zero;
		dcHasLastRig = false;
		dcTrackingInitialized = false;
		ResetHumanBranchFilters();
		ClearGroundTransition();
		branchCatchPoint = branchCatchNormal = Vector3.zero;
		branchCatchCollider = null;
		groundSampleValid[0] = groundSampleValid[1] = false;
		ResetWallStroke();
		isGroundRunning = false;
		contactMotionNotice = "Contact controller ready";
	}

	public static IReadOnlyList<Vector3> GetKnownBranchNodes()
	{
		EnsureBranchesLoaded();
		return allBranches;
	}

	public static bool IsWoodOrBranchCollider(Collider collider, Vector3 point, float scale)
	{
		return IsBranchSurface(collider, point, scale);
	}
}
