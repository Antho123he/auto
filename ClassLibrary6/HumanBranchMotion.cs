using UnityEngine;

namespace StupidTemplate.Patches
{
	/// <summary>
	/// Per-stroke human motor variation and limb-drive filters for live branch mode.
	/// Every value is a deterministic function of the stroke seed or of Time.time - never
	/// per-frame Random - so a stroke keeps one consistent human motor plan from plant to
	/// follow-through and a recorded frame can be replayed identically.
	/// </summary>
	public static class HumanBranchMotion
	{
		// Reference numbers from scratch/branch_audit_20261220/HUMAN_AUDIT.md:
		// burst cadence CV .10-.20, 5-12% pause strokes, dominant side left in the principal
		// human telemetry session (60 L vs 39 R), release hold .075 s +/- .012, lost-contact
		// grace .12 +/- .025, forced timeout .24 +/- .02, stall .14 +/- .015.
		public const bool DefaultDominantRight = false;

		public static bool DominantRight = DefaultDominantRight;

		// Wrist variation is active only while a sampled branch stroke owns the hand.
		public static bool WristVariationEnabled;
		public static float WristAmplitude = 1f;
		public static float WristLagCycles;
		public static float WristTremorDegrees;
		public static float WristBreathingDegrees;

		// Stroke release / follow-through variation mirrored for ContactStroke's pure helpers.
		// All of it is inactive until ActivateStroke samples a real branch stroke, so every
		// reflection fixture that calls ContactStroke directly sees the original baseline curves.
		public static bool StrokeVariationEnabled;
		public static int ActiveSeed;
		public static float ReleaseMinContact = 0.075f;
		public static float LostContactGrace = 0.12f;
		public static float ForcedReleaseTimeout = 0.24f;
		public static float StallTimeout = 0.14f;
		public static float DirectSwingMinTime = 0.125f;
		public static float SolveInterval = 0.08f;
		public static float PlanRetryInterval = 0.08f;
		public static bool FollowVariationEnabled;
		public static bool FollowIsRight;
		public static float FollowOut = 0.14f;
		public static float FollowBack = 0.14f;
		public static float FollowSettle;
		public static float FollowReachCap = 0.94f;
		public static float FollowBackDist = 0.86f;
		public static float FollowSideDist = 0.34f;
		public static float FollowUpDist = 0.24f;
		public static float FollowOvershoot;
		public static float FollowArcSide = 0.05f;
		public static float FollowArcUp = 0.05f;

		public struct StrokeSample
		{
			public int seed;
			public bool isRight;
			public bool pauseStroke;
			public float durationFactor;
			public float reachFactor;
			public float launchSpeedFactor;
			public float launchYawDeg;
			public float launchPitchDeg;
			public float releaseMinContact;
			public float lostContactGrace;
			public float forcedReleaseTimeout;
			public float stallTimeout;
			public float directSwingMinTime;
			public float followOut;
			public float followBack;
			public float followSettle;
			public float followAmplitude;
			public float followSide;
			public float followOvershoot;
			public float wristAmplitude;
			public float wristLagCycles;
			public float wristTremorDegrees;
			public float wristBreathingDegrees;
			public float solveInterval;
			public float planRetryInterval;
			public float bowLateral;
			public float bowUp;
			public float acqBow;
			public float acqLift;

			public float FollowTotal => followOut + followBack + followSettle;
		}

		/// <summary>Deterministic uniform value in [0,1) for a stroke seed and channel.</summary>
		public static float Unit(int seed, int channel)
		{
			unchecked
			{
				uint h = (uint)seed * 747796405u + 2891336453u + (uint)channel * 0x9E3779B9u;
				h ^= h >> 16;
				h *= 0x7feb352du;
				h ^= h >> 15;
				h *= 0x846ca68bu;
				h ^= h >> 16;
				return (h & 0x00FFFFFFu) / 16777216f;
			}
		}

		/// <summary>Deterministic standard normal (Box-Muller, clamped to +/-2.2 sigma) for a stroke seed and channel.</summary>
		public static float Gaussian(int seed, int channel)
		{
			float u1 = Mathf.Max(1e-5f, Unit(seed, channel));
			float u2 = Unit(seed, channel + 101);
			float g = Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
			return Mathf.Clamp(g, -2.2f, 2.2f);
		}

		/// <summary>Samples one full per-stroke motor plan. cadenceAr is the persistent AR(1) burst deviation
		/// (0.80 * previous + N(0, .06), clamped +/-0.16) so neighboring strokes correlate like human bursts.</summary>
		public static StrokeSample Sample(int seed, bool isRight, float cadenceAr, float baseDuration)
		{
			bool dominant = isRight == DominantRight;
			bool pause = Unit(seed, 2) < 0.10f;
			float duration = Mathf.Clamp(1f + Mathf.Clamp(cadenceAr, -0.16f, 0.16f), 0.84f, 1.16f);
			// Pause strokes: video-ref POV cadence is heavy-tailed (interval p50 .333 s, p90 .733 s,
			// CV .71); a pause stretches one stroke's motor window by 30-55% instead of a flat metronome.
			if (pause) duration = Mathf.Min(1.60f, duration * Mathf.Lerp(1.30f, 1.55f, Unit(seed, 1)));
			float reach = Mathf.Clamp(1f + Gaussian(seed, 3) * 0.06f, 0.84f, 1.12f);
			if (!dominant) reach *= Mathf.Lerp(0.90f, 0.94f, Unit(seed, 4));
			// 7% early-slip (-15..-25 ms) and 7% late-hold (+15..+30 ms) on top of N(0, 12 ms).
			float slip = Unit(seed, 5);
			float release = 0.075f + Gaussian(seed, 6) * 0.012f;
			if (slip < 0.07f) release -= Mathf.Lerp(0.015f, 0.025f, slip / 0.07f);
			else if (slip > 0.93f) release += Mathf.Lerp(0.015f, 0.030f, (slip - 0.93f) / 0.07f);
			float grace = Mathf.Clamp(0.12f + Gaussian(seed, 7) * 0.025f, 0.08f, 0.16f);
			float forced = Mathf.Clamp(0.24f + Gaussian(seed, 8) * 0.02f, 0.24f, 0.28f);
			float stall = Mathf.Clamp(0.14f + Gaussian(seed, 9) * 0.015f, 0.11f, 0.17f);
			float directMin = Mathf.Clamp(0.125f + Gaussian(seed, 10) * 0.012f, 0.105f, 0.15f);
			float followOut = Mathf.Lerp(0.055f, 0.075f, Unit(seed, 11));
			float followBack = Mathf.Lerp(0.055f, 0.085f, Unit(seed, 12));
			float followSettle = Mathf.Lerp(0.045f, 0.065f, Unit(seed, 13));
			float followAmp = Mathf.Lerp(0.80f, 0.94f, Unit(seed, 14));
			float followSide = Mathf.Lerp(0.22f, 0.40f, Unit(seed, 15));
			if (!dominant) followAmp *= Mathf.Lerp(0.85f, 0.92f, Unit(seed, 16));
			// Launch variation that still lands: yaw N(0,3 deg) clamped +/-5, pitch N(0,2 deg) clamped +/-4,
			// dominant arm biased 1.5 deg toward its own side.
			float launchYaw = Mathf.Clamp(Gaussian(seed, 33) * 3f, -5f, 5f);
			if (dominant) launchYaw += (isRight ? 1.5f : -1.5f);
			float launchPitch = Mathf.Clamp(Gaussian(seed, 34) * 2f, -4f, 4f);
			float wristAmp = Mathf.Lerp(0.85f, 1.15f, Unit(seed, 17)) * (dominant ? 1.05f : 0.90f);
			float lagMs = Mathf.Lerp(0f, 35f, Unit(seed, 18));
			float safeBase = Mathf.Max(0.10f, baseDuration);
			float solve = Mathf.Lerp(0.072f, 0.088f, Unit(seed, 21));
			float retry = Mathf.Lerp(0.08f, 0.12f, Unit(seed, 22)) * (pause ? 1.5f : 1f);
			return new StrokeSample
			{
				seed = seed,
				isRight = isRight,
				pauseStroke = pause,
				durationFactor = duration,
				reachFactor = reach,
				launchSpeedFactor = Mathf.Clamp(1f + Gaussian(seed, 23) * 0.05f, 0.90f, 1.10f),
				launchYawDeg = launchYaw,
				launchPitchDeg = launchPitch,
				releaseMinContact = Mathf.Clamp(release, 0.055f, 0.105f),
				lostContactGrace = grace,
				forcedReleaseTimeout = forced,
				stallTimeout = stall,
				directSwingMinTime = directMin,
				followOut = followOut,
				followBack = followBack,
				followSettle = followSettle,
				followAmplitude = followAmp,
				followSide = followSide,
				followOvershoot = Mathf.Lerp(0.04f, 0.08f, Unit(seed, 24)),
				wristAmplitude = wristAmp,
				wristLagCycles = lagMs / 1000f / safeBase,
				wristTremorDegrees = Mathf.Lerp(0.4f, 0.8f, Unit(seed, 19)),
				wristBreathingDegrees = Mathf.Lerp(0.1f, 0.3f, Unit(seed, 20)),
				solveInterval = solve,
				planRetryInterval = retry,
				bowLateral = Mathf.Lerp(0.04f, 0.08f, Unit(seed, 25)) * (dominant ? 1.10f : 0.90f),
				bowUp = Mathf.Lerp(0.03f, 0.07f, Unit(seed, 26)),
				acqBow = Mathf.Lerp(0.02f, 0.04f, Unit(seed, 27)),
				acqLift = Mathf.Lerp(0.015f, 0.03f, Unit(seed, 28)),
			};
		}

		public static void ActivateStroke(StrokeSample sample)
		{
			WristVariationEnabled = true;
			WristAmplitude = sample.wristAmplitude;
			WristLagCycles = sample.wristLagCycles;
			WristTremorDegrees = sample.wristTremorDegrees;
			WristBreathingDegrees = sample.wristBreathingDegrees;
			StrokeVariationEnabled = true;
			ActiveSeed = sample.seed;
			ReleaseMinContact = sample.releaseMinContact;
			LostContactGrace = sample.lostContactGrace;
			ForcedReleaseTimeout = sample.forcedReleaseTimeout;
			StallTimeout = sample.stallTimeout;
			DirectSwingMinTime = sample.directSwingMinTime;
			SolveInterval = sample.solveInterval;
			PlanRetryInterval = sample.planRetryInterval;
			FollowVariationEnabled = true;
			FollowIsRight = sample.isRight;
			float pauseFollow = sample.pauseStroke ? 1.12f : 1f;
			FollowOut = sample.followOut * pauseFollow;
			FollowBack = sample.followBack * pauseFollow;
			FollowSettle = sample.followSettle * pauseFollow;
			FollowReachCap = Mathf.Clamp(sample.followAmplitude, 0.80f, 0.94f);
			FollowBackDist = Mathf.Lerp(0.78f, 0.92f, Unit(sample.seed, 29));
			FollowSideDist = sample.followSide;
			FollowUpDist = Mathf.Lerp(0.20f, 0.28f, Unit(sample.seed, 30));
			FollowOvershoot = sample.followOvershoot;
			FollowArcSide = Mathf.Lerp(0.04f, 0.07f, Unit(sample.seed, 35));
			FollowArcUp = Mathf.Lerp(0.04f, 0.07f, Unit(sample.seed, 36));
		}

		public static void ResetWrist()
		{
			WristVariationEnabled = false;
			WristAmplitude = 1f;
			WristLagCycles = 0f;
			WristTremorDegrees = 0f;
			WristBreathingDegrees = 0f;
			StrokeVariationEnabled = false;
			ActiveSeed = 0;
			ReleaseMinContact = 0.075f;
			LostContactGrace = 0.12f;
			ForcedReleaseTimeout = 0.24f;
			StallTimeout = 0.14f;
			DirectSwingMinTime = 0.125f;
			SolveInterval = 0.08f;
			PlanRetryInterval = 0.08f;
			FollowVariationEnabled = false;
			FollowIsRight = false;
			FollowOut = 0.14f;
			FollowBack = 0.14f;
			FollowSettle = 0f;
			FollowReachCap = 0.94f;
			FollowBackDist = 0.86f;
			FollowSideDist = 0.34f;
			FollowUpDist = 0.24f;
			FollowOvershoot = 0f;
			FollowArcSide = 0.05f;
			FollowArcUp = 0.05f;
		}

		/// <summary>Total follow-through time for the active stroke, or the legacy 0.28 s baseline when idle.</summary>
		public static float ActiveFollowTotal => FollowVariationEnabled ? FollowOut + FollowBack + FollowSettle : 0.28f;

		/// <summary>Critically damped limb drive evaluated in the target's moving frame: a steady ramp tracks
		/// with zero lag (velocity feed-forward), while a jump in the motor command decays as a real arm
		/// instead of teleporting. Acceleration is bounded so a landing palm cannot snap in one frame.</summary>
		public static Vector3 StepHumanHandDrive(Vector3 currentPos, Vector3 previousTarget, ref Vector3 velocity, Vector3 targetPos,
			Vector3 headPos, float maxArmReach, float omega, float maxSpeed, float maxAccel, float dt)
		{
			float h = Mathf.Clamp(dt, 0.0005f, 0.04f);
			float w = Mathf.Clamp(omega, 8f, 32f);
			Vector3 targetVel = (targetPos - previousTarget) / h;
			if (float.IsNaN(targetVel.x) || float.IsNaN(targetVel.y) || float.IsNaN(targetVel.z)) targetVel = Vector3.zero;
			float speedCap = Mathf.Max(1f, maxSpeed);
			if (targetVel.magnitude > speedCap) targetVel = targetVel.normalized * speedCap;
			Vector3 rel = currentPos + targetVel * h - targetPos;
			Vector3 relVel = velocity - targetVel;
			if (rel.sqrMagnitude > 0.2025f) { rel = Vector3.zero; relVel = Vector3.zero; }
			Vector3 accel = -rel * (w * w) - relVel * (2f * w);
			float accelCap = Mathf.Max(1f, maxAccel);
			if (accel.magnitude > accelCap) accel = accel.normalized * accelCap;
			relVel += accel * h;
			rel += relVel * h;
			velocity = targetVel + relVel;
			if (velocity.magnitude > speedCap) velocity = velocity.normalized * speedCap;
			Vector3 nextPos = targetPos + rel;
			float reach = Mathf.Max(0.1f, maxArmReach);
			Vector3 fromHead = nextPos - headPos;
			if (fromHead.magnitude > reach) nextPos = headPos + fromHead.normalized * reach;
			return nextPos;
		}

		/// <summary>Shortest-arc rotation vector (radians, world frame) taking one rotation to another.</summary>
		public static Vector3 RotationVector(Quaternion delta)
		{
			if (delta.w < 0f) { delta.x = -delta.x; delta.y = -delta.y; delta.z = -delta.z; delta.w = -delta.w; }
			delta.ToAngleAxis(out float angleDeg, out Vector3 axis);
			if (float.IsNaN(axis.x)) return Vector3.zero;
			if (angleDeg > 180f) angleDeg -= 360f;
			return axis * (angleDeg * Mathf.Deg2Rad);
		}

		/// <summary>Critically damped wrist spring in rotation-vector space (shortest arc), bounded angular
		/// acceleration and speed so wrist pronation/supination carries inertia instead of a fixed-rate Slerp.</summary>
		public static Quaternion StepHumanWristRotation(Quaternion current, ref Vector3 angularVelocity, Quaternion target,
			float omega, float maxAngularSpeed, float dt)
		{
			float h = Mathf.Clamp(dt, 0.0005f, 0.04f);
			float w = Mathf.Clamp(omega, 8f, 28f);
			Vector3 deltaVec = RotationVector(target * Quaternion.Inverse(current));
			Vector3 accel = deltaVec * (w * w) - angularVelocity * (2f * w);
			const float maxAngularAccel = 1400f;
			if (accel.magnitude > maxAngularAccel) accel = accel.normalized * maxAngularAccel;
			angularVelocity += accel * h;
			float cap = Mathf.Max(1f, maxAngularSpeed);
			if (angularVelocity.magnitude > cap) angularVelocity = angularVelocity.normalized * cap;
			Vector3 stepVec = angularVelocity * h;
			float stepDeg = stepVec.magnitude * Mathf.Rad2Deg;
			if (stepDeg < 0.0001f) return current;
			return Quaternion.AngleAxis(stepDeg, stepVec.normalized) * current;
		}

		/// <summary>Same critically damped wrist spring with rotation-vector velocity feed-forward from the
		/// previous commanded target, so a steady wrist roll tracks with zero lag while a jump decays as a limb.</summary>
		public static Quaternion StepHumanWristRotationTracked(Quaternion current, ref Vector3 angularVelocity,
			Quaternion previousTarget, Quaternion target, float omega, float maxAngularSpeed, float dt)
		{
			float h = Mathf.Clamp(dt, 0.0005f, 0.04f);
			float w = Mathf.Clamp(omega, 8f, 28f);
			float cap = Mathf.Max(1f, maxAngularSpeed);
			Vector3 targetVel = RotationVector(target * Quaternion.Inverse(previousTarget)) / h;
			if (float.IsNaN(targetVel.x) || float.IsNaN(targetVel.y) || float.IsNaN(targetVel.z)) targetVel = Vector3.zero;
			if (targetVel.magnitude > cap) targetVel = targetVel.normalized * cap;
			Vector3 curErr = RotationVector(current * Quaternion.Inverse(target));
			Vector3 rel = curErr + targetVel * h;
			Vector3 relVel = angularVelocity - targetVel;
			if (rel.sqrMagnitude > Mathf.PI * Mathf.PI) { rel = Vector3.zero; relVel = Vector3.zero; }
			Vector3 accel = -rel * (w * w) - relVel * (2f * w);
			const float maxAngularAccel = 2600f;
			if (accel.magnitude > maxAngularAccel) accel = accel.normalized * maxAngularAccel;
			relVel += accel * h;
			rel += relVel * h;
			angularVelocity = targetVel + relVel;
			if (angularVelocity.magnitude > cap) angularVelocity = angularVelocity.normalized * cap;
			float deg = rel.magnitude * Mathf.Rad2Deg;
			if (deg < 0.0001f || float.IsNaN(deg)) return target;
			return Quaternion.AngleAxis(deg, rel.normalized) * target;
		}

		/// <summary>Idle free-hand life: breathing (1.6 cm at 0.26 Hz), postural sway (4-6 mm at 1.75-1.85 Hz)
		/// and 7-11 Hz physiological tremor, out of phase between hands.</summary>
		public static Vector3 HumanIdleHandOffset(float time, bool isRight, float intensity, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			float k = Mathf.Clamp(intensity, 0f, 2f);
			float phase = isRight ? 0f : 1.9f;
			float breath = Mathf.Sin(time * 2f * Mathf.PI * 0.26f + phase * 0.6f) * 0.020f * scale;
			float swayFreq = 2f * Mathf.PI * (isRight ? 1.85f : 1.75f);
			Vector3 sway = new Vector3(
				Mathf.Sin(time * swayFreq + phase) * 0.008f * scale,
				0f,
				Mathf.Cos(time * swayFreq * 1.07f + phase * 1.3f) * 0.007f * scale);
			Vector3 tremor = ContactStroke.HumanPhysiologicalTremorOffset(time, isRight, 0.85f, scale);
			return (Vector3.up * breath + sway + tremor) * k;
		}

		/// <summary>Curved first-contact approach: bends an already speed/hit-bounded AcquisitionTarget step
		/// perpendicular to the line of travel, peaking mid-flight and vanishing at the plant. The bowed
		/// step never exceeds the straight step's length, so it can never outrun the first-hit bound.</summary>
		public static Vector3 BowAcquisitionStep(Vector3 from, Vector3 linearTarget, Vector3 goal, Vector3 bowOffset)
		{
			float total = Vector3.Distance(from, goal);
			float remain = Vector3.Distance(linearTarget, goal);
			float progress = total > 0.0001f ? Mathf.Clamp01(1f - remain / total) : 1f;
			Vector3 forwardStep = linearTarget - from;
			float forwardLength = forwardStep.magnitude;
			if (forwardLength < 0.00001f) return linearTarget;
			Vector3 forwardDir = forwardStep / forwardLength;
			// Only travel-perpendicular bow is an arc; lift along the line of travel is forward bias,
			// not a bow. Cap the lateral bow at a quarter of the step and keep the full forward
			// component so the approach never loses forward progress to the bend.
			Vector3 bow = Vector3.ProjectOnPlane(bowOffset, forwardDir);
			float maxBow = 0.25f * forwardLength;
			if (bow.sqrMagnitude > maxBow * maxBow) bow = bow.normalized * maxBow;
			return linearTarget + bow * Mathf.Sin(progress * Mathf.PI);
		}
	}
}
