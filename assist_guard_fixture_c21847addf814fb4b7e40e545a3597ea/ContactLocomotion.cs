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
	private static Collider? wallManeuverSource;
	private static RaycastHit wallManeuverPlant;
	private static bool wallManeuverSupportRight, wallManeuverPushing;
	private static float wallManeuverStarted, wallManeuverPushStarted;
	private static Vector3 wallManeuverTravel, wallManeuverHeadStart;
	private static readonly MethodInfo? NativeScaleAdjustment = typeof(GTPlayer).GetMethod("ApplyNativeScaleAdjustment", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
	private static readonly MethodInfo? NativeExtraVelocity = typeof(GTPlayer).GetMethod("ExtraVelMultiplier", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
	private static readonly System.Type? NativeControllerTracking = typeof(GTPlayer).Assembly.GetType("ConnectedControllerHandler");
	private static readonly PropertyInfo? NativeControllerInstance = NativeControllerTracking?.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
	private static readonly PropertyInfo? NativeRightTracked = NativeControllerTracking?.GetProperty("RightValid", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
	private static readonly PropertyInfo? NativeLeftTracked = NativeControllerTracking?.GetProperty("LeftValid", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
	private static readonly MethodInfo? NativeStuckHandsCheck = typeof(GTPlayer).GetMethod("stuckHandsCheckFixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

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
		SampleMovementOverlay(active);
		CaptureLocomotionDiagnostics(active);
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
		if (!enableBranches || !enableBranchAssist || !branchAssistLatch.Armed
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
			if (!ContactStroke.TryBranchAssistVelocity(active, enableBranches && enableBranchAssist, tracked,
				hand.isColliding, wood, branchAssistLatch.Armed, head.forward, hand.lastHitInfo.normal,
				body.linearVelocity, branchSpeed, player.maxJumpSpeed * scale, scale, out var assisted)) continue;
			// Prepare normal hand withdrawal first. Keep every world collider enabled;
			// do not teleport visible hands or send remote sound RPCs.
			BeginAssistedBranchRelease(right, head.forward, scale);
			branchAssistLatch.Consume(Time.unscaledTime);
			body.linearVelocity = assisted;
			NaturalMotion.RecordBranchAssist(assisted);
			currentLocomotionState = contactMotionNotice = "Branch assist: real hand contact / one-shot gaze launch";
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

	private static void BeginAssistedBranchRelease(bool right, Vector3 gaze, float scale)
	{
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		branchSwingCollider = hand.lastHitInfo.collider;
		branchSwingContact = hand.lastHitInfo.point;
		branchSwingPush = hand.lastHitInfo.normal.normalized;
		branchSwingHandRight = lastBranchHandRight = right;
		branchPushGaze = gaze;
		branchLaunchDirection = gaze.normalized * Mathf.Min(Mathf.Clamp(branchSpeed, 2f, 14f) * scale, GTPlayer.Instance.maxJumpSpeed * scale);
		branchReleaseTime = Time.time;
		branchReleasing = directBranchHit = isBranchSwinging = true;
		strokeCommanded = false;
		stalledContactTime = 0f;
		branchStrokeVelocity = contactTravelIntent = Vector3.zero;
		contactTransferPush = false;
		branchNeedsReplant = branchReplantTargetValid = branchIdleReleasing = false;
		branchWrapCollider = automaticWoodCollider = branchCatchCollider = null;
		plannedBranchCatch = default;
		branchCatchDeadline = 0f;
		lockedBranchTarget = targetedNextBranch = Vector3.zero;
		releasedWoodCollider = branchSwingCollider;
		releasedWoodPoint = branchSwingContact;
		releasedWoodUntil = Time.time + 0.22f;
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
		if (!ContactStroke.BranchIdleExpired(branchIdleElapsed)) return false;
		// Infeasible geometry is not permission for a blind hit, but neither may
		// it pin the same palm forever. Withdraw normally, then reacquire elsewhere.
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
		Vector3 delta = goal - from;
		float hitDistance = -1f;
		if (Physics.CheckSphere(from, PalmRadius(scale) * 0.98f, ContactMask, QueryTriggerInteraction.Ignore)) return false;
		if (delta.sqrMagnitude > 0.000001f && Physics.SphereCast(from, PalmRadius(scale), delta.normalized, out var hit,
			delta.magnitude, ContactMask, QueryTriggerInteraction.Ignore))
		{
			if (hit.collider != collider || Vector3.Distance(hit.point, point) > 0.18f * scale) return false;
			hitDistance = hit.distance;
		}
		Vector3 target = ContactStroke.AcquisitionTarget(from, goal, 12f * scale, Time.deltaTime,
			hitDistance, ContactStroke.ContactCompression(PalmRadius(scale), scale));
		SetHandPlacement(right, target, SurfaceRotation(gaze, goal - point), GetHandReach(right, scale) / scale, true);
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
		return ContactStroke.AcquisitionTarget(from, goal, 12f * scale, Time.deltaTime,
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
			|| hit.normal.y < 0.35f || IsBranchSurface(hit.collider, hit.point, scale)) return false;
		point = hit.point;
		normal = hit.normal.normalized;
		return true;
	}

	private static void BuildGroundStrokePose(bool isRight, float cycle, Transform head, Vector3 headPos,
		Vector3 groundForward, float scale, float reachScale, int surfaceMask, out Vector3 handPos, out Quaternion handRot)
	{
		bool dominantFront = isRight;
		float travel = ContactStroke.GroundTravel(groundSpeed) * reachScale;
		float clearance = RecoveryClearance(scale) / scale;
		Vector2 baseSample = ContactStroke.Sample(cycle, travel, clearance, 0.010f * Mathf.Clamp(groundSpeed / 8f, 0.65f, 1.5f));
		Vector2 stroke = ContactStroke.SampleHumanGroundRun(cycle, travel, Mathf.Min(baseSample.y > 0f ? baseSample.y : clearance, 0.09f), dominantFront);
		float lateralOffset = ContactStroke.GroundScoopLateralOffset(cycle, isRight, dominantFront);
		Vector3 footprint = headPos + head.right * (lateralOffset * scale)
			+ groundForward * (stroke.x * scale);
		var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		bool groundedPalm = hand.isColliding && hand.lastHitInfo.collider != null
			&& IsGroundSupport(hand.lastHitInfo.collider, hand.lastHitInfo.point, hand.lastHitInfo.normal, scale);
		if (groundedPalm && cycle >= ContactStroke.PushEnd)
		{
			// Never move forward on recovery until the native collision actually clears.
			handPos = ContactStroke.SafeRelease(hand.GetLastPosition(), hand.lastHitInfo.normal,
				headPos, GetHandReach(isRight, scale), RecoveryClearance(scale) * 0.65f);
			handRot = SurfaceRotation(groundForward, hand.lastHitInfo.normal);
		}
		else if (groundedPalm && cycle < ContactStroke.PushEnd && hand.lastHitInfo.collider != null)
		{
			float effectiveSpeed = groundSpeed * Mathf.Clamp(armSpeed, 0.4f, 1.5f);
			Vector3 basePush = ContactStroke.GroundPushTarget(hand.GetLastPosition(), groundForward,
				hand.lastHitInfo.normal, effectiveSpeed, scale, Time.deltaTime);
			Vector3 candidate = ContactStroke.HumanGroundPushTarget(hand.GetLastPosition(), groundForward, head.right,
				hand.lastHitInfo.normal, cycle, isRight, dominantFront, effectiveSpeed, scale, Time.deltaTime);
			if ((candidate - basePush).sqrMagnitude > 0.04f * scale * scale) candidate = basePush;
			if (TryProjectContact(hand.lastHitInfo.collider, candidate, hand.lastHitInfo.normal, scale, out var pushPoint, out var pushNormal)
				&& Vector3.Distance(headPos, candidate) <= GetHandReach(isRight, scale))
			{
				handPos = candidate;
				handRot = SurfaceRotation(groundForward, pushNormal);
				strokeCommanded = true;
			}
			else
			{
				handPos = ContactStroke.SafeRelease(hand.GetLastPosition(), hand.lastHitInfo.normal,
					headPos, GetHandReach(isRight, scale), RecoveryClearance(scale) * 0.65f);
				handRot = SurfaceRotation(groundForward, hand.lastHitInfo.normal);
			}
		}
		else if (TrySamplePracticeGround(footprint, scale, surfaceMask, out var point, out var normal))
		{
			Vector3 tangent = Vector3.ProjectOnPlane(groundForward, normal).normalized;
			// Free-hand recovery follows terrain closely (staying low to the ground without bouncing).
			handPos = point + normal * (PalmRadius(scale) + stroke.y * scale);
			handRot = Quaternion.LookRotation(tangent, normal);
		}
		else
		{
			handPos = GetRealControllerWorldPos(isRight);
			handRot = GetRealControllerWorldRot(isRight);
		}
	}

	private static bool IsBranchSurface(Collider collider, Vector3 point, float scale)
	{
		if (collider == null || collider.isTrigger || IsPlayerCollider(collider)) return false;
		string name = collider.name.ToLowerInvariant();
		bool structural = name.Contains("platform") || name.Contains("stump") || name.Contains("bridge")
			|| name.Contains("house") || name.Contains("plank");
		if (structural) return false;
		return name.Contains("branch") || name.Contains("tree") || name.Contains("wood")
			|| name.Contains("bark") || name.Contains("log") || name.Contains("pine")
			|| IsNearKnownBranch(point, 0.55f * scale);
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
			if (Time.time - automaticWoodStarted < 0.28f && Vector3.Distance(head.position, palm) <= GetHandReach(automaticWoodRight, scale)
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
		// Probe real nearby surfaces in all directions, including below/behind gaze.
		// This avoids collider-center guesses on trees with many limbs in one mesh.
		for (int i = 0; i < 26; i++)
		{
			Vector3 direction = i == 24 ? Vector3.up : i == 25 ? Vector3.down
				: (Quaternion.AngleAxis((i % 8) * 45f, Vector3.up) * horizontal + Vector3.up * ((i / 8 - 1) * 0.65f)).normalized;
			if (!Physics.Raycast(head.position, direction, out var hit, Mathf.Max(GetHandReach(true, scale), GetHandReach(false, scale)),
				ContactMask, QueryTriggerInteraction.Ignore) || !IsBranchSurface(hit.collider, hit.point, scale)) continue;
			if (IsIdleBranchCoolingDown(hit.collider, hit.point, scale)) continue;
			if (hit.collider == failedWoodCollider && Time.time < failedWoodUntil
				&& Vector3.Distance(hit.point, failedWoodPoint) < 0.2f * scale) continue;
			if (hit.collider == releasedWoodCollider && Time.time < releasedWoodUntil
				&& Vector3.Distance(hit.point, releasedWoodPoint) < 0.35f * scale) continue;
			Vector3 incoming = departureSampleValid ? observedDepartureVelocity : Vector3.zero;
			if (!ContactStroke.IsForwardCatch(incoming, hit.normal, scale)) continue;
			bool trunk = Mathf.Abs(hit.normal.y) < 0.7f;
			bool canPush = ContactStroke.TryBranchLaunchDirection(gaze, hit.normal, out _)
				|| ContactStroke.TryDirectionalLaunch(gaze, hit.normal, 1f, out _);
			bool wrap = ContactStroke.ShouldWrapBranch(hit.normal, gaze);
			bool drop = hit.normal.y > 0.35f && gaze.y < -0.25f;
			if (!canPush && !wrap && !drop && !(trunk && enableWalls && (ContactStroke.WantsTreeScaling(gaze) || ContactStroke.WantsTreeTrunkScaling(gaze, hit.normal)))) continue;
			for (int h = 0; h < 2; h++)
			{
				bool right = h == 0;
				var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
				if (hand.isColliding || hand.wasColliding) continue;
				Vector3 palm = hit.point + hit.normal * ContactStroke.PalmStandoff(PalmRadius(scale));
				Vector3 staging = hit.point + hit.normal * (PalmRadius(scale) + 0.04f * scale);
				if (Vector3.Distance(head.position, palm) > GetHandReach(right, scale)
					|| !IsPalmPathClear(hand.GetLastPosition(), staging, PalmRadius(scale))) continue;
				float score = (canPush ? 3f : 0f) + (hit.normal.y > 0.35f ? 1f : 0f)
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
			if (branchOnly ? !IsBranchSurface(collider, hitPoint, scale) : Mathf.Abs(normal.y) >= 0.35f) continue;
			bool isRight = Vector3.Dot(hitPoint - origin, head.right) >= 0f;
			float handReach = GetHandReach(isRight, scale);
			Vector3 palm = hitPoint + normal * ContactStroke.PalmStandoff(PalmRadius(scale));
			float distance = Vector3.Distance(origin, palm);
			if (distance > handReach || Mathf.Abs(palm.y - origin.y) > handReach * 0.72f) continue;
			var reachHand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
			if (!reachHand.isColliding && !reachHand.wasColliding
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
		if (groundCollider == null || gaze.y <= 0.15f || delta.magnitude > 2.85f * scale || horizontalDist > 2.25f * scale || delta.y > 2.4f * scale
			|| !IsGroundSupport(groundCollider, point, normal, scale)
			|| !TryPlanBranchCatch(head.position, destination, normal, gaze,
				GTPlayer.Instance.maxJumpSpeed * scale * 0.85f, scale, out var launch, out _)) return false;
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
		if (!enableBranches || !enableGround || Time.time - groundBranchLaunchStarted > 0.65f
			|| !ContactStroke.IsGazeAligned(branchLaunchDirection, gaze)
			|| transitionSupportCollider == null)
		{
			ClearGroundTransition();
			plannedBranchCatch = default;
			return false;
		}
		bool confirmed = hand.isColliding && hand.lastHitInfo.collider == transitionSupportCollider;
		float dt = Mathf.Min(Time.deltaTime, 0.04f);
		contactTransferPush = true;
		contactTravelIntent = branchLaunchDirection;
		if (!PrepareBranchCatchHand(!right, scale)) ReleaseWallHand(!right, gaze, scale); // One propelling arm; other stages in free space.
		if (confirmed && departureSampleValid && ContactStroke.IsTransferVelocityReady(observedDepartureVelocity, branchLaunchDirection, scale)
			&& ContactStroke.IsForwardCatch(observedDepartureVelocity, plannedBranchCatch.normal, scale)
			&& IsReceivingHandPathClear(!right, scale)
			&& ContactStroke.IsDirectedDeparture(observedDepartureVelocity, plannedBranchCatch.palm - head.position, gaze, scale))
		{
			lockedBranchTarget = targetedNextBranch = groundBranchDestination;
			lockedTargetTime = Time.time;
			branchCatchDeadline = ContactStroke.BranchCatchDeadline(Time.time, plannedBranchCatch.flight);
			lastBranchHandRight = right;
			ReleaseWallHand(right, gaze, scale);
			ClearGroundTransition();
			currentLocomotionState = "Single-arm ground launch / branch catch";
			return true;
		}
		if (!confirmed)
		{
			if (branchPushElapsed > 0f)
			{
				// A lost contact is not a successful launch. Let the airborne catch
				// try the real destination without resuming a planted air stroke.
				lockedBranchTarget = targetedNextBranch = groundBranchDestination;
				lockedTargetTime = Time.time;
				branchCatchDeadline = ContactStroke.BranchCatchDeadline(Time.time, plannedBranchCatch.flight);
				ClearGroundTransition();
				UpdateCommittedCatch(scale);
				return true;
			}
			contactTravelIntent = Vector3.zero;
			TryPlaceBranchAcquisition(right, transitionSupportPoint + transitionSupportNormal * ContactStroke.PalmStandoff(PalmRadius(scale)),
				transitionSupportCollider, transitionSupportPoint, gaze, scale);
			currentLocomotionState = "Single-arm ground launch / planting palm";
			return true;
		}
		branchPushElapsed += dt;
		Vector3 from = hand.GetLastPosition();
		Vector3 normal = hand.lastHitInfo.normal.normalized;
		if (!ContactStroke.IsUsefulBranchContact(normal, branchLaunchDirection))
		{
			ClearGroundTransition();
			plannedBranchCatch = default;
			return false;
		}
		branchStrokeVelocity = ContactStroke.BranchStrokeVelocity(branchLaunchDirection, branchStrokeVelocity,
			NativeBranchLaunchGain(), branchPushElapsed, scale, dt);
		Vector3 candidate = ContactStroke.BranchPushCandidate(from, branchStrokeVelocity, normal, scale, dt, 0f);
		if (!TryProjectContact(transitionSupportCollider, candidate, normal, scale, out _, out var nextNormal)
			|| ContactStroke.ShouldReplantFacet(normal, nextNormal))
		{
			ClearGroundTransition();
			plannedBranchCatch = default;
			return false;
		}
		Vector3 target = ContactStroke.BranchContactTarget(from, candidate, normal, branchLaunchDirection, PalmRadius(scale), scale);
		target = ContactStroke.ReachLimitedStroke(from, target, head.position, GetHandReach(right, scale));
		strokeCommanded = true;
		SetHandPlacement(right, target, SurfaceRotation(branchLaunchDirection, normal), GetHandReach(right, scale) / scale, true);
		currentLocomotionState = "Single-arm ground-to-branch downward/diagonal push";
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
			if (hand.lastHitInfo.collider == releasedWoodCollider && Time.time < releasedWoodUntil
				&& Vector3.Distance(hand.lastHitInfo.point, releasedWoodPoint) < 0.35f * scale) continue;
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
			if (Mathf.Abs(normal.y) < 0.7f && enableWalls && (ContactStroke.WantsTreeScaling(head.forward) || ContactStroke.WantsTreeTrunkScaling(head.forward, normal))) continue;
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
				// Prefer the near-side face the head can approach. A top-only bias
				// made catches below/along a limb depend on one specific part of the branch.
				if (Vector3.Dot(approach - hit.point, hit.normal) < PalmRadius(scale)
					|| !ContactStroke.IsForwardCatch(node - approach, hit.normal, scale)) continue;
				float score = Vector3.Distance(hit.point, node) + Vector3.Distance(hit.point, approach) * 0.15f;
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
		float preferredSpeed = Mathf.Min(Mathf.Clamp(branchSpeed, 2f, 14f) * scale, limit);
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
		if (bestTime <= 0f) return false;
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
					GTPlayer.Instance.maxJumpSpeed * scale * 0.92f, scale, out var launch, out var flight))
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
		plannedBranchCatch = default;
		lockedBranchTarget = Vector3.zero;
		branchCatchCollider = null;
		targetedNextBranch = Vector3.zero;
		// A gaze reversal is not permission to drop the supporting branch.
		if (isBranchSwinging)
		{
			isBranchSwinging = false;
			branchStrokeVelocity = Vector3.zero;
			nextBranchPlanRetry = Time.time + 0.06f;
			lastBranchPlanGaze = gaze;
		}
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
		if (gaze.y <= 0.15f || Time.time - branchWrapStart > 1.2f
			|| Vector3.Distance(head.position, branchWrapTop) > GetHandReach(branchWrapRight, scale))
		{
			ReleaseWallHand(branchWrapRight, gaze, scale);
			if (support.isColliding) SetHandPlacement(branchWrapSupportRight, support.GetLastPosition(),
				SurfaceRotation(gaze, support.lastHitInfo.normal), GetHandReach(branchWrapSupportRight, scale) / scale, true);
			if (gaze.y > 0.15f) NoteMovementGeometry("top reach timed out or left arm envelope");
			branchWrapCollider = null;
			contactMotionNotice = "Top reach canceled/unreachable: retaining real support";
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
		Vector3 target = Vector3.MoveTowards(from, waypoint, Mathf.Clamp(armSpeed, 0.4f, 2f) * 14f * scale * Mathf.Min(Time.deltaTime, 0.04f));
		SetHandPlacement(branchWrapRight, target, SurfaceRotation(gaze, branchWrapNormal), GetHandReach(branchWrapRight, scale) / scale, true);
		if (branchWrapPhase < 3 && Vector3.Distance(from, waypoint) < 0.04f * scale) branchWrapPhase++;
		currentLocomotionState = "Under-branch top reach: " + branchWrapPhase + " / waiting for top collision";
		return true;
	}

	private static void BeginBranchStroke(Vector3 contact, Vector3 normal, bool handRight, Vector3 forward, float scale)
	{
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
		Vector3 launch = Vector3.zero;
		float flightTime = 0f;
		bool planned = proposed != Vector3.zero && TryPlanBranchCatch(head, proposed, normal, forward,
			nativeLimit * 0.92f, scale, out launch, out flightTime);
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
					nativeLimit * 0.85f, scale, out var candidate, out var time)) continue;
				float score = ContactStroke.BranchTransferScore(candidate.magnitude, time, Mathf.Min(branchSpeed * scale, nativeLimit * 0.85f)) + delta.magnitude * 0.3f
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

	private static bool TryStartDirectBranchHit(Vector3 contact, Vector3 normal, bool right, Vector3 gaze, float scale)
	{
		var hand = right ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		if (Time.time < nextDirectBranchRetry && ContactStroke.IsCurrentBranchGaze(failedDirectGaze, gaze)) return false;
		float speed = Mathf.Min(Mathf.Clamp(branchSpeed, 2f, 14f) * scale, GTPlayer.Instance.maxJumpSpeed * scale * 0.92f);
		if (hand.lastHitInfo.collider == null || !ContactStroke.TryDirectBranchLaunch(hand.isColliding, gaze, normal, speed, out var launch)) return false;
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
		lockedBranchTarget = targetedNextBranch = Vector3.zero;
		plannedBranchCatch = default;
		branchCatchCollider = automaticWoodCollider = branchWrapCollider = null;
		branchCatchDeadline = 0f;
		activePathNodes.Clear();
		if (branchPathLine != null) branchPathLine.enabled = false;
		if (branchHitMarkerLine != null) branchHitMarkerLine.enabled = false;
		ClearGroundTransition();
		wallStrokeCollider = doubleWallLeft = doubleWallRight = wallManeuverSource = null;
		ReleaseWallHand(!right, gaze, scale);
		branchReleasing = false;
		directBranchHit = isBranchSwinging = true;
		contactMotionNotice = "Direct gaze hit-off: no catch required";
		return true;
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
		if (!branchReleasing && !confirmed)
		{
			// The native solver already let go. Do not swipe or steer in air.
			branchReleasing = true;
			branchReleaseTime = Time.time;
		}
		if (!branchReleasing)
		{
			Vector3 normal = hand.lastHitInfo.normal.normalized;
			float speed = Mathf.Min(Mathf.Clamp(branchSpeed, 2f, 14f) * scale, GTPlayer.Instance.maxJumpSpeed * scale * 0.92f);
			if (!ContactStroke.TryDirectBranchLaunch(confirmed, gaze, normal, speed, out var launch))
			{
				directBranchHit = isBranchSwinging = false;
				branchStrokeVelocity = contactTravelIntent = Vector3.zero;
				contactTransferPush = false;
				SetHandPlacement(right, hand.GetLastPosition(), SurfaceRotation(gaze, normal), GetHandReach(right, scale) / scale, true);
				ReleaseWallHand(!right, gaze, scale);
				contactMotionNotice = "Gaze enters supporting wood: holding / repositioning";
				return;
			}
			branchSwingPush = normal;
			branchPushGaze = gaze;
			branchLaunchDirection = contactTravelIntent = launch;
			contactTransferPush = true;
			branchPushElapsed += dt;
			float gain = NativeBranchLaunchGain();
			bool ready = ContactStroke.DirectBranchReleaseReady(observedContactVelocity,
				departureSampleValid ? observedDepartureVelocity : Vector3.zero, launch, gain, branchPushElapsed, scale);
			if (ready)
			{
				branchReleasing = true;
				branchReleaseTime = Time.time;
			}
			else
			{
				Vector3 from = hand.GetLastPosition();
				branchStrokeVelocity = ContactStroke.DirectBranchStrokeVelocity(launch, branchStrokeVelocity, gain, branchPushElapsed, scale, dt);
				Vector3 probe = from - Vector3.ProjectOnPlane(branchStrokeVelocity, normal) * dt;
				Vector3 shortened = from, nextNormal = normal;
				bool verified = source != null && TryVerifiedStrokeStep(source, from, probe, normal, scale,
					out shortened, out var point, out nextNormal);
				float fraction = probe == from ? 1f : Mathf.Clamp01((shortened - from).magnitude / (probe - from).magnitude);
				Vector3 target = ContactStroke.BranchPushTarget(from, shortened, normal, branchStrokeVelocity * fraction, dt);
				target = ContactStroke.BranchContactTarget(from, target, normal, launch, PalmRadius(scale), scale);
				target = ContactStroke.ReachLimitedStroke(from, target, head, GetHandReach(right, scale));
				if (!verified || ContactStroke.ShouldReplantFacet(normal, nextNormal)
					|| (from - target).sqrMagnitude < 0.00000001f || stalledContactTime > 0.18f || Time.time - branchSwingStartTime > 0.35f)
				{
					// Failed traction/edge is NOT a successful launch or permission to
					// drop. Retain actual support and let the local replant recover.
					directBranchHit = isBranchSwinging = false;
					branchStrokeVelocity = contactTravelIntent = Vector3.zero;
					contactTransferPush = false;
					SetHandPlacement(right, from, SurfaceRotation(gaze, normal), GetHandReach(right, scale) / scale, true);
					ReleaseWallHand(!right, gaze, scale);
					nextDirectBranchRetry = Time.time + 0.15f;
					failedDirectGaze = gaze;
					branchNeedsReplant = true;
					branchReplantSupportRight = right;
					branchReplantStarted = Time.time;
					branchReplantTargetValid = false;
					NoteMovementGeometry("direct hit blocked by bark/reach/traction");
					contactMotionNotice = "Direct hit blocked: retaining real support";
					return;
				}
				strokeCommanded = true;
				SetHandPlacement(right, target, SurfaceRotation(gaze, normal), GetHandReach(right, scale) / scale, true);
				// Only the supporting palm owns propulsion. A free XR return is
				// passive acquisition, not permission for a second accidental push.
				contactTravelIntent = Vector3.zero;
				contactTransferPush = false;
				ReleaseWallHand(!right, gaze, scale);
				contactTravelIntent = launch;
				contactTransferPush = true;
				currentLocomotionState = contactMotionNotice = "Direct gaze hit-off / physical push";
				return;
			}
		}
		contactTravelIntent = Vector3.zero;
		contactTransferPush = false;
		branchStrokeVelocity = Vector3.zero;
		releasedWoodCollider = branchSwingCollider;
		releasedWoodPoint = branchSwingContact;
		releasedWoodUntil = Time.time + 0.18f;
		ReleaseWallHand(right, gaze, scale);
		ReleaseWallHand(!right, gaze, scale);
		currentLocomotionState = contactMotionNotice = "Direct gaze hit-off / release (native momentum)";
		if ((!hand.isColliding && !hand.wasColliding) || Time.time - branchReleaseTime > 0.15f)
		{
			directBranchHit = isBranchSwinging = branchReleasing = false;
			branchSwingCollider = null;
		}
	}

	private static Quaternion SurfaceRotation(Vector3 direction, Vector3 normal)
	{
		Vector3 tangent = Vector3.ProjectOnPlane(direction, normal).normalized;
		if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(normal, Vector3.right).normalized;
		if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(normal, Vector3.up).normalized;
		return Quaternion.LookRotation(tangent, normal);
	}

	private static void ExecuteBranchStroke(float scale)
	{
		if (directBranchHit) { ExecuteDirectBranchHit(scale); return; }
		bool active = branchSwingHandRight;
		var hand = active ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		float dt = Mathf.Min(Time.deltaTime, 0.04f);
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 observed = observedContactVelocity;
		Vector3 departure = departureSampleValid ? observedDepartureVelocity : Vector3.zero;
		Vector3 currentGaze = GorillaTagger.Instance.headCollider.transform.forward;
		if (!branchReleasing && !ContactStroke.IsCurrentBranchGaze(branchPushGaze, currentGaze))
		{
			isBranchSwinging = false;
			branchStrokeVelocity = contactTravelIntent = Vector3.zero;
			contactTransferPush = false;
			SetHandPlacement(active, hand.GetLastPosition(), SurfaceRotation(currentGaze, hand.lastHitInfo.normal), GetHandReach(active, scale) / scale, true);
			ReleaseWallHand(!active, currentGaze, scale);
			contactMotionNotice = "Gaze changed: stopped old hit / checking new route";
			return;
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
			if (branchLostContactTime > 0.12f)
			{
				branchReleasing = true;
				branchReleaseTime = Time.time;
				branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime, plannedBranchCatch.flight);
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
				nextBranchLaunchSolve = Time.time + 0.08f;
				if (TryPlanBranchCatch(head, lockedBranchTarget, hand.lastHitInfo.normal, branchPushGaze,
					GTPlayer.Instance.maxJumpSpeed * scale * 0.92f, scale, out var corrected, out var flight))
					branchLaunchDirection = corrected;
			}
			contactTravelIntent = branchLaunchDirection;
			branchLostContactTime = confirmed ? 0f : branchLostContactTime + dt;
			float pushDuration = Mathf.Clamp(BranchStrokeReach * scale / Mathf.Max(1f, branchLaunchDirection.magnitude), 0.16f, 0.32f);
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
				nextBranchPlanRetry = Time.time + 0.08f;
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
			if (!velocityReady && confirmed && (stalledContactTime > 0.18f || Time.time - branchSwingStartTime > 0.65f
				|| ContactStroke.NeedsBranchReplant(hand.GetLastPosition(), head, branchLaunchDirection, GetHandReach(active, scale))))
			{
				// A stall is NOT permission to launch/fall. Retain the resolved support
				// and replan at a bounded rate; no speed is fabricated for the rig.
				contactTravelIntent = Vector3.zero;
				contactTransferPush = false;
				isBranchSwinging = false;
				branchStrokeVelocity = Vector3.zero;
				stalledContactTime = 0f;
				nextBranchReplantScan = 0f;
				branchNeedsReplant = true;
				branchReplantStarted = Time.time;
				branchReplantTargetValid = false;
				branchReplantSupportRight = active;
				lockedBranchTarget = targetedNextBranch = Vector3.zero;
				plannedBranchCatch = default;
				nextBranchPlanRetry = Time.time + 0.15f;
				lastBranchPlanGaze = branchPushGaze;
				SetHandPlacement(active, hand.GetLastPosition(), SurfaceRotation(branchLaunchDirection, branchSwingPush),
					GetHandReach(active, scale) / scale, true);
				ReleaseWallHand(!active, branchLaunchDirection, scale);
				currentLocomotionState = contactMotionNotice = "Transfer short of catch corridor: holding / replanning";
				return;
			}
			if (ContactStroke.ShouldReleaseBranch(velocityReady, branchPushElapsed, pushDuration,
				Vector3.Dot(observed, branchLaunchDirection.normalized), branchLostContactTime,
				Time.time - branchSwingStartTime, scale))
			{
				branchReleasing = true;
				branchReleaseTime = Time.time;
				branchCatchDeadline = ContactStroke.BranchCatchDeadline(branchReleaseTime, plannedBranchCatch.flight);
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
				branchStrokeVelocity = ContactStroke.BranchStrokeVelocity(branchLaunchDirection, branchStrokeVelocity,
					NativeBranchLaunchGain(), branchPushElapsed, scale, dt);
				if (!ContactStroke.IsGazeAligned(branchStrokeVelocity, branchPushGaze)) branchStrokeVelocity = Vector3.zero;
				Vector3 candidate = ContactStroke.BranchPushCandidate(from, branchStrokeVelocity, localNormal,
					scale, dt, 0f);
				Vector3 surfaceProbe = from + Vector3.ProjectOnPlane(candidate - from, localNormal);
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
					Vector3 intendedSurface = from + Vector3.ProjectOnPlane(verifiedProbe - from, localNormal);
					float fraction = surfaceProbe == from ? 1f : Mathf.Clamp01((verifiedProbe - from).magnitude / (surfaceProbe - from).magnitude);
					Vector3 target = ContactStroke.BranchPushTarget(from, intendedSurface, localNormal, branchStrokeVelocity * fraction, dt);
					target = ContactStroke.BranchContactTarget(from, target, localNormal, branchLaunchDirection, PalmRadius(scale), scale);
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
					SetHandPlacement(active, target, SurfaceRotation(branchLaunchDirection, normal), GetHandReach(active, scale) / scale, true);
					currentLocomotionState = contactMotionNotice + " / physical push";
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
			// the planned catch rather than returning the free hand to an XR pose.
			releasedWoodCollider = branchSwingCollider;
			releasedWoodPoint = branchSwingContact;
			releasedWoodUntil = Time.time + 0.12f;
			contactTransferPush = false;
			SetHandPlacement(active, ContactStroke.WallReleaseTarget(hand.GetLastPosition(), branchSwingPush, RecoveryClearance(scale)),
				SurfaceRotation(branchLaunchDirection, branchSwingPush), GetHandReach(active, scale) / scale, true);
			currentLocomotionState = "Committed Branch Release / Catch";
			if (!hand.isColliding && !hand.wasColliding)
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
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 staging = ContactStroke.BranchStagingTarget(head, plannedBranchCatch.point, plannedBranchCatch.normal,
			PalmRadius(scale), GetHandReach(isRight, scale), scale);
		Vector3 from = hand.GetLastPosition();
		if (!IsPalmPathClear(from, staging, PalmRadius(scale))) return false;
		SetHandPlacement(isRight, Vector3.MoveTowards(from, staging, 12f * scale * Mathf.Min(Time.deltaTime, 0.04f)),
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
		if (!TryProjectContact(plan.collider, plan.point, plan.normal, scale, out var point, out var normal)
			|| Vector3.Distance(point, plan.point) > 0.1f * scale) return false;
		Vector3 to = point - head.position;
		Vector3 catchNormal = normal.normalized;
		branchCatchPoint = point;
		branchCatchNormal = catchNormal;
		branchCatchCollider = plan.collider;
		var hand = isRight ? GTPlayer.Instance.RightHand : GTPlayer.Instance.LeftHand;
		Vector3 targetPos = point + catchNormal * ContactStroke.PalmStandoff(PalmRadius(scale));
		if (Vector3.Distance(head.position, targetPos) > GetHandReach(isRight, scale)) return false;
		if ((hand.isColliding || hand.wasColliding) && (hand.lastHitInfo.collider != plan.collider
			|| Vector3.Distance(hand.lastHitInfo.point, point) > 0.3f * scale))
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
			// Stage outside the exact contact, then plant along its normal. Neither a
			// top ray nor a shared tree collider licenses sweeping through the wood.
			Vector3 staging = point + catchNormal * (PalmRadius(scale) + 0.06f * scale);
			Vector3 from = hand.GetLastPosition();
			if (Vector3.Distance(from, staging) > 0.025f * scale)
			{
				if (Vector3.Distance(head.position, staging) > GetHandReach(isRight, scale)
					|| !IsPalmPathClear(from, staging, PalmRadius(scale))) return false;
				targetPos = Vector3.MoveTowards(from, staging, 10f * scale * Mathf.Min(Time.deltaTime, 0.04f));
			}
			else
			{
				if (!Physics.SphereCast(from, PalmRadius(scale), (targetPos - from).normalized, out var plant,
					Vector3.Distance(from, targetPos) + 0.01f * scale, ContactMask, QueryTriggerInteraction.Ignore)
					|| plant.collider != plan.collider || Vector3.Distance(plant.point, point) > 0.15f * scale) return false;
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
		float reach = Mathf.Min(GetHandReach(true, scale), GetHandReach(false, scale));
		if (Vector3.Distance(head, plannedBranchCatch.palm) > reach * 1.85f) return false;
		for (float t = 0.04f; t <= 0.38f; t += 0.04f)
			if (ContactStroke.IsCatchTimingWindow(head, observedDepartureVelocity, Physics.gravity, plannedBranchCatch.palm,
				plannedBranchCatch.normal, reach, PalmRadius(scale), t, 0.06f)) return true;
		return false;
	}

	private static void UpdateCommittedCatch(float scale)
	{
		if (lockedBranchTarget == Vector3.zero && targetedNextBranch != Vector3.zero)
		{
			lockedBranchTarget = targetedNextBranch;
			lockedTargetTime = Time.time;
		}
		if (lockedBranchTarget != Vector3.zero && Time.time > (branchCatchDeadline > 0f ? branchCatchDeadline : lockedTargetTime + 1.65f))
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
		if (TryCatchCommittedBranch(!lastBranchHandRight, scale))
		{
			ReleaseWallHand(lastBranchHandRight, contactTravelIntent, scale);
			return;
		}
		// If the preferred hand can't reach the surface, use the other real hand.
		if (TryCatchCommittedBranch(lastBranchHandRight, scale))
		{
			ReleaseWallHand(!lastBranchHandRight, contactTravelIntent, scale);
			return;
		}
		if (HasUpcomingBranchCatch(scale))
		{
			bool catcher = !lastBranchHandRight;
			bool staged = PrepareBranchCatchHand(catcher, scale);
			if (!staged) { catcher = lastBranchHandRight; staged = PrepareBranchCatchHand(catcher, scale); }
			if (staged)
			{
				ReleaseWallHand(!catcher, contactTravelIntent, scale);
				currentLocomotionState = "Committed flight: staging receiving palm";
				return;
			}
		}
		// A shortfall is handled with another REAL reachable branch, not mid-air steering.
		Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 observed = GTPlayer.Instance.GetComponent<Rigidbody>().linearVelocity;
		if (observed.y < -0.5f * scale && Time.time >= nextRescueScan)
		{
			nextRescueScan = Time.time + 0.1f;
			Vector3 oldTarget = lockedBranchTarget;
			BranchCatchPlan oldPlan = plannedBranchCatch;
			Collider? oldCatchCollider = branchCatchCollider;
			Vector3 oldCatchPoint = branchCatchPoint, oldCatchNormal = branchCatchNormal;
			foreach (Vector3 branch in allBranches)
			{
				if (Vector3.Distance(branch, head) > GetHandReach(!lastBranchHandRight, scale) + 0.4f * scale
					|| !ContactStroke.IsBranchTargetCandidate(head, branch, lastSwungTarget, contactTravelIntent, scale)
					|| (Time.time - lastSwungTimestamp < 0.4f && Vector3.Distance(branch, lastSwungTarget) < 0.7f * scale)) continue;
				lockedBranchTarget = branch;
				if (TryCatchCommittedBranch(!lastBranchHandRight, scale))
				{
					targetedNextBranch = branch;
					lockedTargetTime = Time.time;
					contactMotionNotice = "Shortfall rescue: reachable real branch catch";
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
		if (observed.y < -0.1f * scale && Time.time >= nextBranchSupportScan)
		{
			nextBranchSupportScan = Time.time + 0.06f;
			// Missing the marker must not suppress every reachable rescue for two seconds.
			// Real nearby wood may arrest the fall even when it is below/behind gaze.
			if (TryAutomaticWoodContact(GorillaTagger.Instance.headCollider.transform, contactTravelIntent, scale)) return;
		}
		ReleaseWallHand(true, contactTravelIntent, scale);
		ReleaseWallHand(false, contactTravelIntent, scale);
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
		nextWallPlantScan[index] = Time.time + 0.06f;
		Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
		Vector3 along = Vector3.ProjectOnPlane(travel, normal).normalized;
		Vector3 across = Vector3.Cross(normal, up).normalized;
		// Reset slightly above chest/shoulder height so each scaling plant has a full
		// downward stroke range instead of starting low and immediately exhausting reach.
		Vector3 desired = head + up * (0.08f * scale);
		Vector3 patch = desired - normal * Vector3.Dot(desired - contact, normal);
		float score = float.PositiveInfinity;
		// Search a small real patch around the next stroke, including neighboring
		// colliders/facets. No collider-center or fabricated support positions.
		for (int i = 0; i < 15; i++)
		{
			Vector3 seed = patch + up * (((i / 3) - 1) * 0.11f * scale)
				+ across * ((i % 3 - 1) * 0.10f * scale) + along * (0.14f * scale);
			Vector3 ray = seed - head;
			if (!Physics.Raycast(head, ray.normalized, out var hit, Mathf.Min(ray.magnitude + 0.30f * scale, GetHandReach(right, scale)),
				ContactMask, QueryTriggerInteraction.Ignore) || hit.collider == null || IsPlayerCollider(hit.collider)
				|| Mathf.Abs(hit.normal.y) >= 0.7f || Vector3.Dot(hit.normal.normalized, normal.normalized) < 0.25f) continue;
			Vector3 staging = ContactStroke.SurfaceStagingTarget(from, hit.point, hit.normal, PalmRadius(scale) + 0.04f * scale);
			if (Vector3.Distance(head, staging) > GetHandReach(right, scale)
				|| !IsPalmPathClear(from, staging, PalmRadius(scale))) continue;
			float candidate = Vector3.Distance(hit.point, patch + along * (0.18f * scale))
				+ Vector3.Distance(from, staging) * 0.15f;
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
		Vector3 shoulder = head + (isRight ? GorillaTagger.Instance.headCollider.transform.right : -GorillaTagger.Instance.headCollider.transform.right) * (0.18f * scale);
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
			// Release straight out before resetting up the wall. A diagonal/upward reset
			// while native contact persists moves the rig in the opposite direction.
			Vector3 releaseNormal = ContactStroke.FaceNormal(hand.lastHitInfo.normal, head - hand.lastHitInfo.point);
			SetHandPlacement(isRight, ContactStroke.WallReleaseTarget(hand.GetLastPosition(), releaseNormal, RecoveryClearance(scale)),
				SurfaceRotation(travelDir, releaseNormal), GetHandReach(isRight, scale) / scale, true);
			return false;
		}
		if (!pushing && stageRecovery && TryFindWallPlant(isRight, collider, contact, normal, travelDir, scale, out var recoveryPlant))
		{
			StageWallPlant(isRight, recoveryPlant, travelDir, scale, false);
			return false;
		}
		Vector3 candidate;
		if (pushing && confirmed)
		{
			// Sweep the resolved palm opposite travel, only while its collision remains real.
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
			candidate = shoulder - normal * Vector3.Dot(shoulder - contact, normal) + resetTravel * (0.22f * scale);
			if (climbing && pushing && !hand.isColliding && !hand.wasColliding)
			{
				Vector3 directRay = candidate - head;
				if (directRay.sqrMagnitude > 0.0001f && Physics.Raycast(head, directRay.normalized, out var directHit,
					Mathf.Min(directRay.magnitude + 0.35f * scale, GetHandReach(isRight, scale)), ContactMask, QueryTriggerInteraction.Ignore)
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
				contactTravelIntent = Vector3.zero;
				SetHandPlacement(isRight, hand.GetLastPosition(), SurfaceRotation(travelDir, normal), GetHandReach(isRight, scale) / scale, true);
				contactTravelIntent = travelDir;
			}
			else ReleaseWallHand(isRight, travelDir, scale);
			return false;
		}
		hitNormal = ContactStroke.FaceNormal(hitNormal, head - point);
		Vector3 target = pushing && confirmed
			? ContactStroke.WallPushTarget(hand.GetLastPosition(), point, hitNormal, PalmRadius(scale), scale)
			: point + hitNormal * ContactStroke.PalmStandoff(PalmRadius(scale));
		if (!pushing) target += hitNormal * RecoveryClearance(scale);
		if (pushing && confirmed)
		{
			// Do not continue an old-facet stroke across a sharp seam. Reacquire on
			// the new plane first instead of converting its normal into an ejection.
			if (ContactStroke.ShouldReplantFacet(normal, hitNormal))
			{
				SetHandPlacement(isRight, hand.GetLastPosition(), SurfaceRotation(travelDir, normal), GetHandReach(isRight, scale) / scale, true);
				contactMotionNotice = "Wall seam: acquiring the next facet before pushing";
				return false;
			}
			Vector3 from = hand.GetLastPosition();
			Vector3 verifiedPoint = from + Vector3.ProjectOnPlane(verifiedStep - from, normal);
			target = ContactStroke.WallPushTarget(from, verifiedPoint, normal, PalmRadius(scale), scale);
			target = ContactStroke.ReachLimitedStroke(from, target, head, GetHandReach(isRight, scale));
			if ((from - target).sqrMagnitude < 0.000001f * scale * scale)
			{
				SetHandPlacement(isRight, from, SurfaceRotation(travelDir, normal), GetHandReach(isRight, scale) / scale, true);
				return false;
			}
		}
		else if (Vector3.Distance(head, target) > GetHandReach(isRight, scale))
		{
			ReleaseWallHand(isRight, travelDir, scale);
			return false;
		}
		if (pushing && confirmed) strokeCommanded = true;
		if (pushing && !confirmed)
		{
			// Acquisition must stop at the first sphere hit, not jump to a point
			// deep in the mesh. Such first-frame corrections look like vibration/ejection.
			TryPlaceBranchAcquisition(isRight, target, collider, point, travelDir, scale);
			return false;
		}
		SetHandPlacement(isRight, target, SurfaceRotation(travelDir, hitNormal), GetHandReach(isRight, scale) / scale, true);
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
				SetHandPlacement(right, Vector3.MoveTowards(from, staging, 24f * scale * Mathf.Min(Time.deltaTime, 0.04f)),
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
		bool solverContact = (hand.isColliding || hand.wasColliding) && hand.lastHitInfo.collider != null;
		Vector3 normal = ContactStroke.FaceNormal(hand.lastHitInfo.normal,
			GorillaTagger.Instance.headCollider.transform.position - hand.lastHitInfo.point);
		Vector3 target = solverContact
			? ContactStroke.SafeRelease(hand.GetLastPosition(), normal, GorillaTagger.Instance.headCollider.transform.position,
				GetHandReach(isRight, scale), RecoveryClearance(scale))
			: GetRealControllerWorldPos(isRight);
		SetHandPlacement(isRight, target, solverContact ? SurfaceRotation(direction, normal) : GetRealControllerWorldRot(isRight),
			GetHandReach(isRight, scale) / scale, solverContact);
	}

	private static bool IsGroundSupport(Collider collider, Vector3 point, Vector3 normal, float scale)
	{
		if (collider == null || normal.y < 0.35f || IsBranchSurface(collider, point, scale)) return false;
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
			bool skim = hand.isColliding && hand.isSliding && IsRedWallSurface(activeCollider, activeContact, hand.lastHitInfo);
			bool colliding = BuildWallStrokePose(active, activeCollider, activeContact, activeNormal, direction, speed, scale, true, false, climbing);
			var skimReceiver = active ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
			bool skimReady = IsAdjacentWallContact(skimReceiver, active ? leftCollider : rightCollider,
				active ? leftContact : rightContact, active ? leftNormal : rightNormal, scale);
			if (skim && skimReady)
				SetHandPlacement(!active, skimReceiver.GetLastPosition(), SurfaceRotation(direction, skimReceiver.lastHitInfo.normal), GetHandReach(!active, scale) / scale, true);
			else BuildWallStrokePose(!active, active ? leftCollider : rightCollider, active ? leftContact : rightContact,
				active ? leftNormal : rightNormal, direction, speed, scale, false, climbing || skim, climbing);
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
			if (ContactStroke.ShouldSlipSlap(redWall, wallPushElapsed))
			{
				// A sliding contact is not a static latch. Use a short native glancing
				// touch, then reacquire; do not wait for an invented friction timer.
				wallRecovering = true;
				wallPhaseTime = Time.time;
				contactMotionNotice = "Red wall: slip-slap / next real contact";
			}
			if (climbing && nativeContact && ContactStroke.NeedsClimbingHandoff(hand.GetLastPosition(),
				GorillaTagger.Instance.headCollider.transform.position, direction, GetHandReach(active, scale)))
			{
				wallRecovering = true;
				wallPhaseTime = Time.time;
			}
			if (ContactStroke.ShouldRecoverWall(wallHadContact, colliding, realTravel,
				ContactStroke.WallTravel(speed) * scale, wallNoTravelTime, Time.time - wallPhaseTime))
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
			// Acquire the next support BEFORE withdrawing the old one. The previous
			// recovery lifted both palms and switched on timeout even with no wall contact.
			bool redSkimRecovery = IsRedWallSurface(activeCollider, activeContact, hand.lastHitInfo) && hand.isSliding;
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
					// Continue a modest downward stroke on the active palm while the other hand
					// stages high, unless the active palm is near reach exhaustion.
					bool nearExhaustion = ContactStroke.NeedsClimbingHandoff(hand.GetLastPosition(),
						GorillaTagger.Instance.headCollider.transform.position, direction, GetHandReach(active, scale) * 1.08f);
					if (nearExhaustion)
					{
						contactTravelIntent = Vector3.zero;
						SetHandPlacement(active, hand.GetLastPosition(), SurfaceRotation(direction, activeNormal), GetHandReach(active, scale) / scale, true);
						contactTravelIntent = direction;
					}
					else
					{
						BuildWallStrokePose(active, activeCollider, activeContact, activeNormal, direction, speed * 0.7f, scale, true, false, climbing);
					}
				}
				else BuildWallStrokePose(active, activeCollider, activeContact, activeNormal, direction, speed, scale, true, false, climbing);
				contactMotionNotice = redWall && hand.isSliding ? "Red-wall skim release / acquiring next facet" : "Retaining support / acquiring next palm";
				if (Time.time - wallPhaseTime > (climbing ? 0.14f : 0.18f))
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
		bool lookingIntoWall = Vector3.Dot(forward, -normal) > 0.65f;
		bool tree = IsBranchSurface(collider, contact, scale);
		bool scaling = tree ? (ContactStroke.WantsTreeScaling(forward) || ContactStroke.WantsTreeTrunkScaling(forward, normal))
			: Mathf.Abs(forward.y) > 0.42f || lookingIntoWall;
		if (tree && enableBranches && !scaling)
		{
			if (enableBranches && forward.y >= 0.20f)
			{
				Transform headT = GorillaTagger.Instance.headCollider.transform;
				Vector3 branchTarget = GetGazeTargetedBranch(headT.position, forward, scale, contact);
				if (branchTarget != Vector3.zero && Vector3.Distance(headT.position, branchTarget) <= GetHandReach(true, scale) * 1.45f)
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
			// During tree scaling, if a branch above comes within close reach along gaze,
			// allow hitting off the trunk to catch that branch, then continue up the trunk.
			Transform headT = GorillaTagger.Instance.headCollider.transform;
			if (TryFindReachableBranchSurface(headT, forward, scale, out var nearBranchCol, out var nearBranchPt, out var nearBranchNorm, out _)
				&& nearBranchCol != null && nearBranchCol != collider && nearBranchNorm.y >= 0.25f
				&& nearBranchPt.y > headT.position.y + 0.15f * scale)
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
		if (scaling) direction = ContactStroke.ScalingDirection(forward, normal);
		else direction = (along + wallUp * 0.5f).normalized;
		if (direction.sqrMagnitude < 0.01f) direction = wallUp;
		float speed = scaling ? wallScaleSpeed : wallRunSpeed;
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
		RunWallContactStroke(collider, contact, normal, collider, contact, normal, direction, speed * Mathf.Clamp(armSpeed, 0.5f, 1.5f), scale, scaling);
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
			ResetWallStroke();
		}
		Vector3 center = GorillaTagger.Instance.headCollider.transform.position;
		Vector3 leftNormal = ContactStroke.FaceNormal(left.normal, center - left.point);
		doubleWallAxis = Vector3.ProjectOnPlane(leftNormal, Vector3.up).normalized;
		Vector3 rightNormal = ContactStroke.FaceNormal(right.normal, center - right.point);
		// Opposing normals cancel; their sum is not a stable climbing plane.
		Vector3 leftTravel = ContactStroke.ScalingDirection(forward, leftNormal);
		Vector3 rightTravel = ContactStroke.ScalingDirection(forward, rightNormal);
		Vector3 direction = (leftTravel + rightTravel).normalized;
		if (direction.sqrMagnitude < 0.01f) direction = Vector3.up;
		contactTravelIntent = direction;
		RunWallContactStroke(left.collider, left.point, leftNormal, right.collider, right.point, rightNormal,
			direction, wallScaleSpeed * Mathf.Clamp(armSpeed, 0.5f, 1.5f), scale, true);
		isGroundRunning = false;
		currentLocomotionState = "Double Walls: " + contactMotionNotice;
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
		doubleWallAxis = Vector3.zero;
		doubleWallLeft = doubleWallRight = null;
		ClearGroundTransition();
		branchCatchPoint = branchCatchNormal = Vector3.zero;
		branchCatchCollider = null;
		ResetWallStroke();
		isGroundRunning = false;
		contactMotionNotice = "Contact controller ready";
	}
}

