using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StupidTemplate.Patches;

/// <summary>
/// Autonomous AI Branching Bot that plays strictly through the AutoBranch mod:
/// it only steers DesktopControl head yaw/pitch smoothly and holds the mod's Auto button.
/// Zero velocity hacks, zero teleportation — a pure live benchmark of how well auto-branching
/// stays in the trees and chains from branch to branch.
/// </summary>
public static class AIBranchBot
{
	public static bool Enabled { get; private set; }
	public static string Status { get; private set; } = "Off";
	public static Vector3 CurrentTarget { get; private set; }
	public static Vector3 NextScoutTarget => nextScoutTarget;
	public static float CurrentStreakSec { get; private set; }
	public static float BestStreakSec { get; private set; }
	public static int CurrentChainHits { get; private set; }
	public static int BestChainHits { get; private set; }
	public static int TotalGroundFalls { get; private set; }

	private static float streakStartTime;
	private static bool inBranchStreak;
	private static bool wasLeftWood;
	private static bool wasRightWood;
	private static float lastHitCountTime;
	private static float targetPickedTime;
	private static Vector3 nextScoutTarget;
	private static float yawSmoothVel;
	private static float pitchSmoothVel;
	private static readonly List<Vector3> recentBranches = new List<Vector3>(32);
	private static float stuckTimer;
	private static Vector3 lastStuckCheckPos;
	private static float lastStuckCheckTime;
	// Forest-wide roaming sector goals (Unity Forest coordinates) so the bot continuously tours new areas & new branches!
	private static readonly Vector3[] RoamSectors = new Vector3[]
	{
		new Vector3(-68f, 9f, -45f), // Stump / North-West canopy
		new Vector3(-48f, 9f, -42f), // Treehouse / North canopy
		new Vector3(-34f, 9f, -58f), // East canopy
		new Vector3(-42f, 9f, -76f), // South-East canopy
		new Vector3(-60f, 9f, -76f), // South-West / Slide canopy
		new Vector3(-70f, 9f, -58f), // Double-wall / West canopy
	};
	private static int currentRoamSector;
	private static float roamSectorStartTime;
	// While the mod's branch stroke/direct hit/release owns the body, the bot keeps
	// steering at one captured aim target instead of swapping targets mid-push.
	private static Vector3 lockedAimTarget;
	// Human gaze layer: target lead (human yaw follows heading with ~.10-.14 s lead),
	// per-turn smoothTime/rate jitter, held micro-saccade offsets and breath pitch.
	private static float headPrevTargetYaw, headPrevTargetPitch;
	private static bool headTargetValid;
	private static int headTurnSeed = 1;
	private static int saccadeSeed = 7;
	private static float saccadeNextTime;
	private static float saccadeStartTime = -10f;
	private static float saccadeDuration = 0.045f;
	private static float saccadeYawFrom, saccadeYawTo, saccadePitchFrom, saccadePitchTo;
	private static float saccadeYawOffset, saccadePitchOffset;
	private const float HeadLeadSeconds = 0.15f;
	private static float headLeadYawRate, headLeadPitchRate;

	public static void SetEnabled(bool on)
	{
		if (on == Enabled) return;
		Enabled = on;
		if (on)
		{
			DesktopControl.SetEnabled(true);
			DesktopControl.AutoLatched = true;
			HarmonyPatches.enableBranches = true;
			HarmonyPatches.enableGround = true;
			HarmonyPatches.enableWalls = true;
			CurrentTarget = Vector3.zero;
			inBranchStreak = false;
			CurrentStreakSec = 0f;
			CurrentChainHits = 0;
			stuckTimer = 0f;
			lastStuckCheckTime = Time.time;
			headTargetValid = false;
			headTurnSeed = 1;
			saccadeSeed = 7;
			saccadeNextTime = Time.time + 0.2f;
			saccadeYawOffset = saccadePitchOffset = 0f;
			saccadeYawFrom = saccadeYawTo = saccadePitchFrom = saccadePitchTo = 0f;
			headPrevTargetYaw = headPrevTargetPitch = 0f;
			Status = "Starting AI Bot...";
		}
		else
		{
			DesktopControl.AutoLatched = false;
			CurrentTarget = Vector3.zero;
			headTargetValid = false;
			Status = "Off";
		}
	}

	public static void ResetStats()
	{
		CurrentStreakSec = 0f;
		BestStreakSec = 0f;
		CurrentChainHits = 0;
		BestChainHits = 0;
		TotalGroundFalls = 0;
		inBranchStreak = false;
		recentBranches.Clear();
	}

	public static void CheckHotkey()
	{
		var kb = Keyboard.current;
		if (kb != null && kb.f6Key.wasPressedThisFrame)
			SetEnabled(!Enabled);
	}

	/// <summary>
	/// Called every frame from DesktopControl.Tick() when Enabled is true.
	/// Computes the next optimal branch/tree gaze direction and smoothly steers yaw &amp; pitch.
	/// </summary>
	public static void Tick(Transform head, float dt, float scale, ref float yaw, ref float pitch)
	{
		if (!Enabled || head == null || GTPlayer.Instance == null) return;
		DesktopControl.AutoLatched = true;

		Vector3 headPos = head.position;
		Rigidbody body = GTPlayer.Instance.GetComponent<Rigidbody>();
		Vector3 vel = body != null ? body.linearVelocity : Vector3.zero;

		// 1. Track wood contact & branch streak stats
		bool leftWood = GTPlayer.Instance.LeftHand.isColliding
			&& GTPlayer.Instance.LeftHand.lastHitInfo.collider != null
			&& HarmonyPatches.IsWoodOrBranchCollider(GTPlayer.Instance.LeftHand.lastHitInfo.collider, GTPlayer.Instance.LeftHand.lastHitInfo.point, scale);
		bool rightWood = GTPlayer.Instance.RightHand.isColliding
			&& GTPlayer.Instance.RightHand.lastHitInfo.collider != null
			&& HarmonyPatches.IsWoodOrBranchCollider(GTPlayer.Instance.RightHand.lastHitInfo.collider, GTPlayer.Instance.RightHand.lastHitInfo.point, scale);

		bool newWoodHit = (leftWood && !wasLeftWood) || (rightWood && !wasRightWood);
		wasLeftWood = leftWood;
		wasRightWood = rightWood;

		float groundHeight = SampleGroundHeight(headPos, scale);
		float heightAboveGround = headPos.y - groundHeight;
		bool onGround = !leftWood && !rightWood && heightAboveGround < 1.35f * scale && Mathf.Abs(vel.y) < 1.2f * scale;

		if (newWoodHit && Time.time - lastHitCountTime > 0.16f)
		{
			lastHitCountTime = Time.time;
			Vector3 hitPt = leftWood ? GTPlayer.Instance.LeftHand.lastHitInfo.point : GTPlayer.Instance.RightHand.lastHitInfo.point;
			RememberBranch(hitPt, scale);
			if (!inBranchStreak)
			{
				inBranchStreak = true;
				streakStartTime = Time.time;
				CurrentChainHits = 1;
			}
			else
			{
				CurrentChainHits++;
			}
			if (CurrentChainHits > BestChainHits) BestChainHits = CurrentChainHits;
			// Promote the pre-scouted NEXT branch immediately so we never stare at the branch we just hit.
			// While an action owns the body, defer promotion: swapping CurrentTarget mid-push
			// makes the head sweep across the committed launch line and cancels the stroke.
			bool actionOwnsBody = HarmonyPatches.IsBranchRecoveryLocked;
			if (!actionOwnsBody && nextScoutTarget != Vector3.zero && Vector3.Distance(nextScoutTarget, hitPt) > 1.5f * scale)
			{
				CurrentTarget = nextScoutTarget;
				nextScoutTarget = Vector3.zero;
				targetPickedTime = Time.time;
			}
			else if (!actionOwnsBody)
			{
				CurrentTarget = Vector3.zero;
			}
		}

		if (inBranchStreak)
		{
			if (onGround)
			{
				inBranchStreak = false;
				TotalGroundFalls++;
				CurrentStreakSec = 0f;
				CurrentChainHits = 0;
			}
			else
			{
				CurrentStreakSec = Time.time - streakStartTime;
				if (CurrentStreakSec > BestStreakSec) BestStreakSec = CurrentStreakSec;
			}
		}

		// Stuck detector: if barely moved in 1.2s, clear target and pick a fresh direction
		if (Time.time - lastStuckCheckTime > 0.4f)
		{
			if (Vector3.Distance(headPos, lastStuckCheckPos) < 0.45f * scale)
				stuckTimer += Time.time - lastStuckCheckTime;
			else
				stuckTimer = 0f;
			lastStuckCheckPos = headPos;
			lastStuckCheckTime = Time.time;
		}
		if (stuckTimer > 1.2f)
		{
			recentBranches.Clear();
			CurrentTarget = Vector3.zero;
			stuckTimer = 0f;
		}

		// Advance Forest-wide roaming sector whenever we reach it or spend > 7s heading there
		Vector3 roamGoal = RoamSectors[currentRoamSector];
		if (Vector2.Distance(new Vector2(headPos.x, headPos.z), new Vector2(roamGoal.x, roamGoal.z)) < 9.5f * scale
			|| Time.time - roamSectorStartTime > 7.5f)
		{
			currentRoamSector = (currentRoamSector + 1) % RoamSectors.Length;
			roamSectorStartTime = Time.time;
		}

		// 2. Pick or refresh branch target (react immediately when falling so it never drops to the ground!)
		IReadOnlyList<Vector3> branches = HarmonyPatches.GetKnownBranchNodes();
		bool fallingNow = !onGround && !leftWood && !rightWood && vel.y < -1.1f * scale;
		bool actionLocked = HarmonyPatches.IsBranchRecoveryLocked;
		if (!actionLocked) lockedAimTarget = Vector3.zero;
		bool needNewTarget = CurrentTarget == Vector3.zero
			|| Time.time - targetPickedTime > (fallingNow ? 0.25f : 0.95f)
			|| Vector3.Distance(headPos, CurrentTarget) < 1.05f * scale
			|| Vector3.Distance(headPos, CurrentTarget) > 14f * scale;

		if (needNewTarget)
		{
			Vector3 previousTarget = CurrentTarget;
			Vector3 picked = PickBestBranchTarget(headPos, head.forward, vel, onGround, heightAboveGround, branches, scale);
			// Mid-action the committed target is frozen; a timed refresh may not pull the
			// aim off the branch the stroke is already flying toward.
			if (!actionLocked || CurrentTarget == Vector3.zero) CurrentTarget = picked;
			if (CurrentTarget != previousTarget) nextScoutTarget = Vector3.zero;
			targetPickedTime = Time.time;
		}

		// Pre-scout the NEXT branch (Branch B) from CurrentTarget (Branch A) so the bot looks ahead BEFORE landing!
		if (!onGround && CurrentTarget != Vector3.zero && nextScoutTarget == Vector3.zero)
		{
			Vector3 arriveDir = (CurrentTarget - headPos).sqrMagnitude > 0.01f ? (CurrentTarget - headPos).normalized : head.forward;
			nextScoutTarget = PickBestBranchTarget(CurrentTarget, arriveDir, arriveDir * 6.5f * scale, false, heightAboveGround, branches, scale);
			if (lockedAimTarget == Vector3.zero) lockedAimTarget = nextScoutTarget;
		}

		// 3. Compute desired look direction:
		//    - When approaching within 2.2m of Branch A (or touching wood), ALREADY look at the scouted NEXT branch (Branch B)
		//      so the instant our hand lands on Branch A, the mod launches us straight to Branch B instead of staring at Branch A!
		Vector3 activeAimBranch = CurrentTarget;
		bool scoutingAhead = false;
		if (!onGround && CurrentTarget != Vector3.zero && nextScoutTarget != Vector3.zero
			&& (leftWood || rightWood || Vector3.Distance(headPos, CurrentTarget) < 2.25f * scale))
		{
			activeAimBranch = nextScoutTarget;
			scoutingAhead = true;
		}
		// Hold one aim target for the whole stroke/direct-hit/release: no mid-push target
		// swap, so the head keeps converging on the same line the push was planned along.
		if (actionLocked && lockedAimTarget != Vector3.zero)
		{
			activeAimBranch = lockedAimTarget;
			scoutingAhead = false;
		}

		Vector3 desiredDir;
		if (activeAimBranch != Vector3.zero)
		{
			Vector3 delta = activeAimBranch - headPos;
			float horizDist = Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
			if (onGround)
			{
				if (horizDist > 3.6f * scale)
				{
					Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
					desiredDir = (flat + Vector3.up * 0.06f).normalized;
					Status = $"Ground sprint to tree ({horizDist:F1}m)";
				}
				else
				{
					Vector3 aimPt = activeAimBranch + Vector3.up * (0.30f * scale);
					desiredDir = (aimPt - headPos).normalized;
					Status = $"Ground -> Branch jump ({horizDist:F1}m)";
				}
			}
			else
			{
				float arcLead = Mathf.Clamp(horizDist * 0.14f, 0.22f * scale, 1.0f * scale);
				if (vel.y < -2.0f * scale && !scoutingAhead) arcLead *= 0.45f;
				Vector3 aimPt = activeAimBranch + Vector3.up * arcLead;
				desiredDir = (aimPt - headPos).normalized;
				Status = scoutingAhead
					? $"Scouting next branch ({horizDist:F1}m)"
					: $"Flying to branch ({horizDist:F1}m)";
			}
		}
		else
		{
			Vector3 flatFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
			desiredDir = (flatFwd.normalized + Vector3.up * 0.22f).normalized;
			Status = "Scanning for branches";
		}

		// 4. Human gaze: lead the target, jitter each turn, hold micro-saccades, breathe.
		Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
		Vector3 euler = targetRot.eulerAngles;
		float targetYaw = euler.y;
		float targetPitch = euler.x > 180f ? euler.x - 360f : euler.x;
		targetPitch = Mathf.Clamp(targetPitch, -58f, 68f);

		float gazeDt = Mathf.Clamp(dt, 0.0005f, 0.05f);
		if (!headTargetValid)
		{
			headPrevTargetYaw = targetYaw;
			headPrevTargetPitch = targetPitch;
			headTargetValid = true;
		}
		float deltaTargetYaw = Mathf.DeltaAngle(headPrevTargetYaw, targetYaw);
		float deltaTargetPitch = targetPitch - headPrevTargetPitch;
		// A fresh target change starts a new "turn": re-roll smoothTime/rate jitter, and add a
		// small 1-2 degree catch-up saccade in the turn direction like a human glance.
		if (Mathf.Abs(deltaTargetYaw) > 2.5f || Mathf.Abs(deltaTargetPitch) > 2.5f)
		{
			headTurnSeed = unchecked(headTurnSeed * 1664525 + 1013904223 + (int)(Time.time * 1000f));
			if (Mathf.Abs(deltaTargetYaw) > 8f)
			{
				float catchAmt = Mathf.Lerp(1f, 2f, HumanBranchMotion.Unit(headTurnSeed, 9));
				saccadeYawFrom = saccadeYawOffset;
				saccadeYawTo = Mathf.Clamp(saccadeYawOffset + Mathf.Sign(deltaTargetYaw) * catchAmt, -1.6f, 1.6f);
				saccadeStartTime = Time.time;
				saccadeDuration = Mathf.Lerp(0.03f, 0.06f, HumanBranchMotion.Unit(headTurnSeed, 10));
			}
		}
		// Anticipatory lead: extrapolate the target's own angular velocity by HeadLeadSeconds so
		// the head arrives with the heading. The rate is EMA'd (~4 frames) so a one-frame target
		// swap cannot manufacture a whip, zeroed while a stroke/direct-hit owns the body, and the
		// lead term is clamped to +/-1.0 deg yaw (0.073 m at 4.2 m, inside the 0.06*scale corridor).
		float rawLeadYawRate = Mathf.Clamp(deltaTargetYaw / gazeDt, -220f, 220f);
		float rawLeadPitchRate = Mathf.Clamp(deltaTargetPitch / gazeDt, -140f, 140f);
		float leadRateBlend = 1f - Mathf.Exp(-gazeDt / 0.045f);
		headLeadYawRate += (rawLeadYawRate - headLeadYawRate) * leadRateBlend;
		headLeadPitchRate += (rawLeadPitchRate - headLeadPitchRate) * leadRateBlend;
		float leadGain = actionLocked ? 0f : 1f;
		float yawLead = Mathf.Clamp(headLeadYawRate * HeadLeadSeconds * leadGain, -1.0f, 1.0f);
		float pitchLead = Mathf.Clamp(headLeadPitchRate * HeadLeadSeconds * leadGain, -0.7f, 0.7f);
		float ledYaw = targetYaw + yawLead;
		float ledPitch = targetPitch + pitchLead;
		headPrevTargetYaw = targetYaw;
		headPrevTargetPitch = targetPitch;

		// Micro-saccade scheduler: every .15-.60 s shift gaze .3-1.0 deg yaw / .2-.7 deg pitch
		// over 30-60 ms and hold it; totals stay bounded like real fixational eye motion.
		if (Time.time >= saccadeNextTime)
		{
			saccadeSeed = unchecked(saccadeSeed * 1103515245 + 12345 + (int)(Time.time * 977f));
			saccadeYawFrom = saccadeYawOffset;
			saccadePitchFrom = saccadePitchOffset;
			float yawMag = Mathf.Lerp(0.3f, 1.0f, HumanBranchMotion.Unit(saccadeSeed, 1));
			float pitchMag = Mathf.Lerp(0.2f, 0.7f, HumanBranchMotion.Unit(saccadeSeed, 2));
			float yawSign = HumanBranchMotion.Unit(saccadeSeed, 3) < 0.5f ? -1f : 1f;
			float pitchSign = HumanBranchMotion.Unit(saccadeSeed, 4) < 0.5f ? -1f : 1f;
			saccadeYawTo = Mathf.Clamp(saccadeYawFrom + yawSign * yawMag, -1.2f, 1.2f);
			saccadePitchTo = Mathf.Clamp(saccadePitchFrom + pitchSign * pitchMag, -0.8f, 0.8f);
			saccadeStartTime = Time.time;
			saccadeDuration = Mathf.Lerp(0.03f, 0.06f, HumanBranchMotion.Unit(saccadeSeed, 5));
			saccadeNextTime = Time.time + Mathf.Lerp(0.15f, 0.60f, HumanBranchMotion.Unit(saccadeSeed, 6));
		}
		float saccadeT = Mathf.Clamp01((Time.time - saccadeStartTime) / Mathf.Max(0.01f, saccadeDuration));
		float saccadeEase = saccadeT * saccadeT * (3f - 2f * saccadeT);
		saccadeYawOffset = Mathf.Lerp(saccadeYawFrom, saccadeYawTo, saccadeEase);
		saccadePitchOffset = Mathf.Lerp(saccadePitchFrom, saccadePitchTo, saccadeEase);
		float breathPhase = Time.time * 2f * Mathf.PI * 0.24f + 0.7f;
		float breathPitch = Mathf.Sin(breathPhase) * 0.35f;

		float smoothTime, maxDegPerSec;
		if (actionLocked)
		{
			// Steady committed heading while the body is being launched: no head whip.
			smoothTime = 0.14f;
			maxDegPerSec = 150f;
		}
		else
		{
			smoothTime = (leftWood || rightWood || scoutingAhead) ? 0.10f : 0.16f;
			maxDegPerSec = (leftWood || rightWood) ? 340f : 240f;
		}
		// Per-turn motor jitter: +/-15% smoothTime, +/-10% peak rate, re-rolled on each target change.
		smoothTime = Mathf.Clamp(smoothTime * (1f + (HumanBranchMotion.Unit(headTurnSeed, 1) * 2f - 1f) * 0.15f), 0.075f, 0.22f);
		maxDegPerSec *= 1f + (HumanBranchMotion.Unit(headTurnSeed, 2) * 2f - 1f) * 0.10f;
		float finalTargetYaw = ledYaw + saccadeYawOffset * (actionLocked ? 0.35f : 1f);
		float finalTargetPitch = Mathf.Clamp(ledPitch + saccadePitchOffset * (actionLocked ? 0.35f : 1f) + breathPitch, -58f, 68f);
		yaw = Mathf.SmoothDampAngle(yaw, finalTargetYaw, ref yawSmoothVel, smoothTime, maxDegPerSec, gazeDt);
		pitch = Mathf.SmoothDampAngle(pitch, finalTargetPitch, ref pitchSmoothVel,
			smoothTime * Mathf.Lerp(1.10f, 1.20f, HumanBranchMotion.Unit(headTurnSeed, 3)),
			maxDegPerSec * Mathf.Lerp(0.80f, 0.90f, HumanBranchMotion.Unit(headTurnSeed, 4)), gazeDt);
	}

	private static Vector3 PickBestBranchTarget(Vector3 headPos, Vector3 forward, Vector3 vel,
		bool onGround, float heightAboveGround, IReadOnlyList<Vector3> branches, float scale)
	{
		if (branches == null || branches.Count == 0) return Vector3.zero;
		Vector3 moveDir = vel.sqrMagnitude > 1.5f ? vel.normalized : forward.normalized;
		Vector3 flatMove = Vector3.ProjectOnPlane(moveDir, Vector3.up);
		if (flatMove.sqrMagnitude < 0.01f) flatMove = Vector3.ProjectOnPlane(forward, Vector3.up);
		if (flatMove.sqrMagnitude < 0.01f) flatMove = Vector3.forward;
		else flatMove.Normalize();

		float bestScore = float.NegativeInfinity;
		Vector3 best = Vector3.zero;
		bool fallingFast = !onGround && vel.y < -1.1f * scale;
		Vector3 roamTarget = RoamSectors[currentRoamSector];
		Vector3 toRoam = Vector3.ProjectOnPlane(roamTarget - headPos, Vector3.up);
		Vector3 roamDir = toRoam.sqrMagnitude > 0.01f ? toRoam.normalized : flatMove;

		for (int i = 0; i < branches.Count; i++)
		{
			Vector3 bp = branches[i];
			Vector3 delta = bp - headPos;
			float dist = delta.magnitude;
			if (onGround)
			{
				// From ground, pick a low-to-mid branch toward our roaming sector so we re-enter the canopy fast!
				if (dist < 1.5f * scale || dist > 15.0f * scale) continue;
				if (bp.y < headPos.y + 0.4f * scale || bp.y > headPos.y + 3.8f * scale) continue;
				Vector3 flatDelta = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
				float score = -dist * 1.1f + Vector3.Dot(flatDelta, roamDir) * 4.0f + Vector3.Dot(flatDelta, flatMove) * 2.0f
					- Mathf.Abs((bp.y - headPos.y) - 1.9f * scale) * 1.4f;
				if (IsRecentlyVisited(bp, scale)) score -= 10.0f;
				if (score > bestScore) { bestScore = score; best = bp; }
			}
			else
			{
				// Reliable fast-branching jump band (1.8m-4.8m, <= 1.8m climb) so it chains fast WITHOUT falling!
				float minD = fallingFast ? 0.8f * scale : 1.8f * scale;
				float maxD = fallingFast ? 4.4f * scale : 4.9f * scale;
				if (dist < minD || dist > maxD) continue;
				if (delta.y > (fallingFast ? 1.0f : 1.85f) * scale || delta.y < -2.4f * scale) continue;
				Vector3 dir = delta / dist;
				Vector3 flatDelta = Vector3.ProjectOnPlane(delta, Vector3.up);
				Vector3 flatDir = flatDelta.sqrMagnitude > 0.01f ? flatDelta.normalized : flatMove;
				float forwardDot = Vector3.Dot(dir, moveDir);
				float flatDot = Vector3.Dot(flatDir, flatMove);
				float roamDot = Vector3.Dot(flatDir, roamDir);
				if (!fallingFast && flatDot < -0.20f) continue;

				// Clear flight path check: skip branches blocked by a tree trunk right in front of us!
				if (!fallingFast && dist > 1.6f * scale
					&& Physics.Raycast(headPos, dir, out var blockHit, dist - 0.55f * scale, ~0, QueryTriggerInteraction.Ignore)
					&& blockHit.collider != null && blockHit.collider.GetComponentInParent<GTPlayer>() == null
					&& Mathf.Abs(blockHit.normal.y) < 0.45f)
					continue;

				// Connectivity check: prefer canopy highways with multiple follow-up branches
				int neighbors = 0;
				for (int j = 0; j < branches.Count; j++)
				{
					if (j == i) continue;
					float nd = Vector3.Distance(bp, branches[j]);
					if (nd >= 1.8f * scale && nd <= 5.0f * scale)
					{
						neighbors++;
						if (neighbors >= 4) break;
					}
				}

				float score = 0f;
				// Strongly drive toward new Forest sectors + preserve forward momentum for fast, non-stop branching!
				score += roamDot * (fallingFast ? 1.2f : 5.4f);
				score += forwardDot * (fallingFast ? 1.8f : 3.6f) + flatDot * 2.4f;
				float idealDist = fallingFast ? 1.6f * scale : 3.5f * scale;
				score -= Mathf.Abs(dist - idealDist) * (fallingFast ? 2.6f : 1.2f);
				score += neighbors * 1.4f;
				// Stay high in the canopy and strongly avoid recently visited branches so we never loop in one area!
				if (bp.y > 4.0f * scale) score += 2.8f;
				if (bp.y < 2.4f * scale && !fallingFast) score -= 5.5f;
				if (heightAboveGround < 4.5f * scale && delta.y > 0.25f * scale) score += 3.2f;
				if (IsRecentlyVisited(bp, scale)) score -= 14.0f;

				if (score > bestScore)
				{
					bestScore = score;
					best = bp;
				}
			}
		}
		return best;
	}

	private static void RememberBranch(Vector3 pt, float scale)
	{
		for (int i = 0; i < recentBranches.Count; i++)
		{
			if (Vector3.Distance(recentBranches[i], pt) < 1.2f * scale)
			{
				recentBranches.RemoveAt(i);
				break;
			}
		}
		recentBranches.Add(pt);
		if (recentBranches.Count > 28) recentBranches.RemoveAt(0);
	}

	private static bool IsRecentlyVisited(Vector3 pt, float scale)
	{
		for (int i = 0; i < recentBranches.Count; i++)
			if (Vector3.Distance(recentBranches[i], pt) < 2.6f * scale) return true;
		return false;
	}

	private static float SampleGroundHeight(Vector3 headPos, float scale)
	{
		if (Physics.Raycast(headPos, Vector3.down, out var hit, 20f * scale, ~0, QueryTriggerInteraction.Ignore))
		{
			if (hit.collider != null && hit.collider.GetComponentInParent<GTPlayer>() == null)
				return hit.point.y;
		}
		return headPos.y - 5f * scale;
	}
}
