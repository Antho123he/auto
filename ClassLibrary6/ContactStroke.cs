using UnityEngine;

namespace StupidTemplate.Patches
{
	/// <summary>Hand trajectories only. The game's contact solver still owns body movement.</summary>
	public static class ContactStroke
	{
		public const float PushEnd = 0.55f;
		public const float ReleaseEnd = 0.68f;
		public const float RecoveryEnd = 0.90f;

		// x: travel along the surface; y: clearance away from the surface.
		// Release before returning forward/up, otherwise the reset undoes the push.
		public static Vector2 Sample(float cycle, float travel, float clearance)
		{
			return Sample(cycle, travel, clearance, 0.008f);
		}

		/// <summary>Contact-ground stroke: sweeps back while increasing real downward palm pressure, then releases before recovery.</summary>
		public static Vector2 Sample(float cycle, float travel, float clearance, float pressDepth)
		{
			cycle = Mathf.Repeat(cycle, 1f);
			float front = travel * 0.5f;
			float back = -front;
			float contactDepth = -Mathf.Max(0.008f, pressDepth);
			if (cycle < PushEnd)
				return new Vector2(Mathf.Lerp(front, back, Ease(cycle / PushEnd)),
					Mathf.Lerp(-0.008f, contactDepth, Ease(cycle / PushEnd)));
			if (cycle < ReleaseEnd)
				return new Vector2(back, Mathf.Lerp(contactDepth, clearance, Ease((cycle - PushEnd) / (ReleaseEnd - PushEnd))));
			if (cycle < RecoveryEnd)
				return new Vector2(Mathf.Lerp(back, front, Ease((cycle - ReleaseEnd) / (RecoveryEnd - ReleaseEnd))), clearance);
			return new Vector2(front, Mathf.Lerp(clearance, -0.008f, Ease((cycle - RecoveryEnd) / (1f - RecoveryEnd))));
		}

		public static bool IsUpwardTargetCandidate(Vector3 origin, Vector3 candidate, Vector3 exclude, float scale)
			=> IsVerticalTargetCandidate(origin, candidate, exclude, scale, true);

		public static bool IsVerticalTargetCandidate(Vector3 origin, Vector3 candidate, Vector3 exclude, float scale, bool upward)
		{
			if (scale <= 0.01f) return false;
			Vector3 delta = candidate - origin;
			Vector2 horizontal = new Vector2(delta.x, delta.z);
			float signedHeight = (upward ? delta.y : -delta.y);
			return signedHeight >= 0.30f * scale && signedHeight <= 5.5f * scale
				&& horizontal.sqrMagnitude <= 3.8f * 3.8f * scale * scale
				&& delta.sqrMagnitude <= 6.5f * 6.5f * scale * scale
				&& (exclude == Vector3.zero || (candidate - exclude).sqrMagnitude >= 0.65f * 0.65f * scale * scale);
		}

		public static float UpwardTargetScore(Vector3 origin, Vector3 candidate)
			=> VerticalTargetScore(origin, candidate, true);

		public static float VerticalTargetScore(Vector3 origin, Vector3 candidate, bool upward)
		{
			Vector3 delta = candidate - origin;
			return new Vector2(delta.x, delta.z).magnitude + delta.magnitude * 0.14f - (upward ? delta.y : -delta.y) * 0.32f;
		}

		public static bool IsBetterVerticalTarget(Vector3 origin, Vector3 candidate, Vector3 currentBest, bool upward)
			=> currentBest == Vector3.zero || VerticalTargetScore(origin, candidate, upward)
				< VerticalTargetScore(origin, currentBest, upward);

		public static float GroundTravel(float speed) => Mathf.Lerp(0.38f, 0.70f, Mathf.InverseLerp(2f, 14f, speed));
		public static float GroundCadence(float speed) => Mathf.Lerp(3.0f, 5.0f, Mathf.InverseLerp(2f, 14f, speed));
		public static float WallTravel(float speed) => Mathf.Lerp(0.38f, 0.68f, Mathf.InverseLerp(2f, 14f, speed));
		public static float WallCadence(float speed) => Mathf.Lerp(3.0f, 5.0f, Mathf.InverseLerp(2f, 14f, speed));
		/// <summary>Predict a reachable transfer; this returns intent, never writes body velocity.</summary>
		public static bool TryPlanTransfer(Vector3 from, Vector3 to, Vector3 gravity, float speedLimit,
			Vector3 surfaceNormal, out Vector3 launch, out float flightTime)
		{
			launch = Vector3.zero;
			flightTime = 0f;
			float bestSpeed = float.PositiveInfinity;
			for (int i = 0; i <= 60; i++)
			{
				float time = 0.18f + i * 0.02f;
				Vector3 needed = (to - from - gravity * (0.5f * time * time)) / time;
				// A push cannot launch through the supporting surface, including an underside.
				if (Vector3.Dot(needed, surfaceNormal) < -0.05f || needed.magnitude > speedLimit) continue;
				if (needed.sqrMagnitude < bestSpeed)
				{
					bestSpeed = needed.sqrMagnitude;
					launch = needed;
					flightTime = time;
				}
			}
			return flightTime > 0f;
		}

		public static Vector3 PredictPosition(Vector3 from, Vector3 motion, Vector3 gravity, float time)
			=> from + motion * time + gravity * (0.5f * time * time);

		// Finite collision-radius standoff: putting a hand center on the mesh adds an unwanted
		// full-radius outward kick. A small compression is enough to keep the cast in contact.
		public static float PalmStandoff(float radius) => Mathf.Max(0f, radius - 0.003f);

		public static Vector3 WallPushCandidate(Vector3 resolvedPalm, Vector3 direction, float speed, float scale, float deltaTime)
			=> resolvedPalm - direction.normalized
				* (Mathf.Clamp(speed, 2f, 14f) * 0.92f * scale * Mathf.Min(deltaTime, 0.04f));

		public static Vector3 WallPushCandidate(Vector3 resolvedPalm, Vector3 normal, Vector3 travel,
			float speed, float scale, float deltaTime, float pressure)
		{
			float dt = Mathf.Min(deltaTime, 0.04f);
			Vector3 tangent = Vector3.ProjectOnPlane(travel, normal).normalized;
			if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
			return resolvedPalm - tangent * (Mathf.Clamp(speed, 2f, 14f) * 0.92f * scale * dt)
				- normal.normalized * Mathf.Max(0f, pressure) * scale * dt;
		}

		public static Vector3 WallPushIntoCandidate(Vector3 resolvedPalm, Vector3 normal, Vector3 travel, float speed, float scale, float deltaTime, float pressure)
			=> WallPushCandidate(resolvedPalm, normal, travel, speed, scale, deltaTime, pressure);

		public static Vector3 BranchPushCandidate(Vector3 resolvedPalm, Vector3 launch, Vector3 normal,
			float scale, float deltaTime, float pressure)
		{
			float dt = Mathf.Min(deltaTime, 0.04f);
			Vector3 tangentStep = Vector3.ProjectOnPlane(launch, normal) * dt;
			float normalLaunch = Vector3.Dot(launch, normal.normalized);
			float intoSurface = (normalLaunch > 0f ? normalLaunch : 0f) + (Vector3.Dot(launch.normalized, normal.normalized) > 0f ? Mathf.Max(0f, pressure) * scale : 0f);
			return resolvedPalm - tangentStep - normal.normalized * intoSurface * dt;
		}

		// Projection verifies the bark but must not erase the inward part of the stroke.
		public static Vector3 BranchPushTarget(Vector3 surfacePoint, Vector3 normal, Vector3 launch,
			float radius, float deltaTime)
		{
			Vector3 n = normal.normalized;
			float compression = Mathf.Max(0f, Vector3.Dot(launch, n)) * Mathf.Clamp(deltaTime, 0f, 0.04f);
			return surfacePoint + n * (PalmStandoff(radius) - compression);
		}

		// Preserve the resolved offset, with only a sub-millimeter cast-entry tolerance.
		// No radius restoration, speed-based adhesion or deep wall pressure.
		public static Vector3 WallPushTarget(Vector3 resolvedPalm, Vector3 surfacePoint, Vector3 normal,
			float radius, float scale)
		{
			Vector3 n = normal.normalized;
			return resolvedPalm + Vector3.ProjectOnPlane(surfacePoint - resolvedPalm, n)
				- n * ContactCompression(radius, scale);
		}

		// The native no-overlap search shrinks its cast sphere (0.995 plus overlap
		// retries). Cross that small gap without speed-based/deep adhesion pressure.
		public static float ContactCompression(float radius, float scale)
			=> Mathf.Min(Mathf.Max(0f, radius) * 0.025f + 0.00025f * Mathf.Max(0f, scale),
				0.002f * Mathf.Max(0f, scale));

		/// <summary>Human-like low-bounce ground run: both hands stay in a natural human stride in front/side of the body (right arm extends out in front of stomach/chest and scoops back into stomach; left arm sweeps in a smooth circular motion at the side without staying stuck behind).</summary>
		public static Vector2 SampleHumanGroundRun(float cycle, float travel, float clearance, bool dominantFront)
		{
			cycle = Mathf.Repeat(cycle, 1f);
			// Keep vertical lift low so the body stays close to the ground without bouncing.
			float lowClearance = Mathf.Min(clearance, dominantFront ? 0.045f : 0.042f);
			// Front hand: stays strictly in front of the rig (0.64 * travel -> +0.10 * travel, never < 0).
			// Back/secondary hand: sweeps from +0.26 * travel to -0.36 * travel and immediately circles forward,
			// never staying stuck far behind the back.
			float frontReach = dominantFront ? travel * 0.64f : travel * 0.26f;
			float backPush = dominantFront ? travel * 0.10f : -travel * 0.36f;
			float scoopDepth = dominantFront ? -0.015f : -0.020f;
			if (cycle < PushEnd)
			{
				float t = Ease(cycle / PushEnd);
				float arcDepth = Mathf.Lerp(-0.008f, scoopDepth, Mathf.Sin(t * Mathf.PI));
				return new Vector2(Mathf.Lerp(frontReach, backPush, t), arcDepth);
			}
			if (cycle < ReleaseEnd)
				return new Vector2(backPush, Mathf.Lerp(scoopDepth, lowClearance, Ease((cycle - PushEnd) / (ReleaseEnd - PushEnd))));
			if (cycle < RecoveryEnd)
				return new Vector2(Mathf.Lerp(backPush, frontReach, Ease((cycle - ReleaseEnd) / (RecoveryEnd - ReleaseEnd))), lowClearance);
			return new Vector2(frontReach, Mathf.Lerp(lowClearance, -0.008f, Ease((cycle - RecoveryEnd) / (1f - RecoveryEnd))));
		}

		/// <summary>Lateral inward scoop offset (meters before scale): front hand pumps in and out slightly more to the left of centerline in front of head/stomach; back hand stays tucked close beside the hip/body.</summary>
		public static float GroundScoopLateralOffset(float cycle, bool isRight, bool dominantFront)
		{
			cycle = Mathf.Repeat(cycle, 1f);
			float sideSign = isRight ? 1f : -1f;
			// Dominant front hand is shifted more to the left of the chest/stomach (0.01m -> -0.09m for right hand);
			// Back hand stays tucked close to the body (0.14m -> 0.12m) and pushes straight back.
			float outerReach = dominantFront ? (isRight ? 0.01f : -0.18f) : 0.14f;
			float innerScoop = dominantFront ? (isRight ? -0.09f : -0.24f) : 0.12f;
			if (cycle < PushEnd)
			{
				float t = Ease(cycle / PushEnd);
				return dominantFront ? Mathf.Lerp(outerReach, innerScoop, t) : sideSign * Mathf.Lerp(outerReach, innerScoop, t);
			}
			if (cycle < ReleaseEnd)
				return dominantFront ? innerScoop : sideSign * innerScoop;
			if (cycle < RecoveryEnd)
			{
				float r = Ease((cycle - ReleaseEnd) / (RecoveryEnd - ReleaseEnd));
				return dominantFront ? Mathf.Lerp(innerScoop, outerReach, r) : sideSign * Mathf.Lerp(innerScoop, outerReach, r);
			}
			return dominantFront ? outerReach : sideSign * outerReach;
		}

		public static Vector3 HoldContactTarget(Vector3 resolved, Vector3 normal, float radius, float scale)
			=> resolved - normal.normalized * ContactCompression(radius, scale);

		public static bool TryTransferAtTime(Vector3 from, Vector3 to, Vector3 gravity, float time,
			float speedLimit, Vector3 normal, out Vector3 launch)
		{
			launch = Vector3.zero;
			if (time < 0.08f || speedLimit <= 0f || normal.sqrMagnitude < 0.5f) return false;
			Vector3 needed = (to - from - gravity * (0.5f * time * time)) / time;
			if (Vector3.Dot(needed, normal.normalized) < -0.00001f || needed.magnitude > speedLimit) return false;
			launch = needed;
			return true;
		}

		public static bool IsCatchWindow(Vector3 head, Vector3 palm, Vector3 normal, float reach, float radius)
			=> (head - palm).sqrMagnitude <= reach * reach * 0.64f
				&& Vector3.Dot(head - palm, normal.normalized) >= radius;

		public static bool TryGazeTransferAtTime(Vector3 head, Vector3 palm, Vector3 catchNormal, float reach,
			float radius, Vector3 gravity, float time, float speedLimit, Vector3 supportNormal, Vector3 gaze, out Vector3 launch)
		{
			launch = Vector3.zero;
			if (time < 0.08f || gaze.sqrMagnitude < 0.5f || supportNormal.sqrMagnitude < 0.5f) return false;
			Vector3 direction = gaze.normalized;
			// Aim the HEAD to the free side of the palm, not at the bark itself.
			// A center-on-palm solution fails the catch-side clearance for pure up gaze.
			Vector3 arrival = palm + catchNormal.normalized * (reach * 0.35f);
			float speed = Vector3.Dot(arrival - head - gravity * (0.5f * time * time), direction) / time;
			if (speed <= 0f || speed > speedLimit || Vector3.Dot(direction, supportNormal.normalized) < -0.00001f) return false;
			Vector3 candidate = direction * speed;
			if (!IsCatchWindow(PredictPosition(head, candidate, gravity, time), palm, catchNormal, reach, radius)) return false;
			launch = candidate;
			return true;
		}

		public static bool IsTransferVelocityReady(Vector3 motion, Vector3 desired, float scale)
		{
			if (desired.sqrMagnitude < 0.0001f) return false;
			float along = Vector3.Dot(motion, desired.normalized);
			Vector3 error = motion - desired;
			return along >= desired.magnitude * 0.78f
				&& error.magnitude <= Mathf.Max(0.55f * scale, desired.magnitude * 0.28f);
		}

		// Acquisition is not a launch: stop just inside the cast hit, not at a
		// distant mesh point beyond it. This also bounds first-contact body correction.
		public static Vector3 AcquisitionTarget(Vector3 from, Vector3 goal, float speed, float dt,
			float hitDistance, float compression)
		{
			Vector3 delta = goal - from;
			float step = Mathf.Min(delta.magnitude, Mathf.Max(0f, speed) * Mathf.Clamp(dt, 0f, 0.04f));
			if (hitDistance >= 0f) step = Mathf.Min(step, hitDistance + Mathf.Max(0f, compression));
			return from + delta.normalized * step;
		}

		// A hit-off does not require a destination. Preserve yaw AND pitch when
		// gaze leaves the support; project glancing/side-bark touches along the
		// bark plane only when that tangent keeps the requested gaze alignment.
		public static bool TryDirectBranchLaunch(bool contact, Vector3 gaze, Vector3 normal,
			float speed, out Vector3 launch)
		{
			launch = Vector3.zero;
			if (!contact || speed <= 0f || !TryBranchLaunchDirection(gaze, normal, out var direction)) return false;
			launch = direction * speed;
			return true;
		}

		/// <summary>Branch hit power: every hit lands at the same solid power, then ramps up with how far the
		/// receiving branch is. Power no longer depends on gaze pitch or on how the swing happened to start,
		/// which is what made the same branch hit hard one second and soft the next.</summary>
		public static float BranchHitSpeed(float baseSpeed, float targetDistance, float nativeLimit, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			float cap = nativeLimit > 0f ? Mathf.Min(14f * scale, nativeLimit) : 14f * scale;
			cap = Mathf.Max(2.2f * scale, cap);
			float gauge = Mathf.Clamp(baseSpeed, 2f, 14f) * scale;
			// Consistent baseline: the same hand power on every branch hit, never a love-tap.
			float baseline = Mathf.Min(cap, Mathf.Max(0.90f * cap, gauge * 0.94f));
			// Then add power for distance: near limbs keep the baseline, far limbs get the full cap.
			float reach = targetDistance > 0.01f ? targetDistance / scale : 1.4f;
			float far = Mathf.Clamp01((reach - 1.15f) / 3.6f);
			return Mathf.Lerp(baseline, cap, far);
		}

		public static float DistanceBoostedBranchSpeed(float baseSpeed, float targetDistance, float gazeY, float nativeLimit, float scale)
			=> BranchHitSpeed(baseSpeed, targetDistance, nativeLimit, scale);

		/// <summary>Solves a ballistic launch vector that reaches a distant branch arrival point within native speed limits when pure gaze projection would fall short due to gravity.</summary>
		public static bool TryBallisticBranchLaunch(Vector3 head, Vector3 palm, Vector3 catchNormal, float reach,
			float radius, Vector3 gravity, float speedLimit, Vector3 supportNormal, Vector3 gaze, out Vector3 launch, out float flightTime)
		{
			launch = Vector3.zero;
			flightTime = 0f;
			if (speedLimit <= 0f || gaze.sqrMagnitude < 0.25f || supportNormal.sqrMagnitude < 0.25f) return false;
			Vector3 arrival = palm + catchNormal.normalized * (reach * 0.30f);
			Vector3 look = gaze.normalized;
			Vector3 heading = Vector3.ProjectOnPlane(look, Vector3.up);
			float bestScore = float.PositiveInfinity;
			for (int i = 0; i <= 40; i++)
			{
				float time = 0.14f + i * 0.032f;
				Vector3 needed = (arrival - head - gravity * (0.5f * time * time)) / time;
				float mag = needed.magnitude;
				if (mag <= 0.1f || mag > speedLimit) continue;
				if (Vector3.Dot(needed, supportNormal.normalized) < -0.18f * mag)
				{
					needed = Vector3.ProjectOnPlane(needed, supportNormal.normalized);
					mag = needed.magnitude;
					if (mag <= 0.1f || mag > speedLimit) continue;
				}
				Vector3 horiz = Vector3.ProjectOnPlane(needed, Vector3.up);
				if (heading.sqrMagnitude > 0.04f && horiz.sqrMagnitude > 0.04f
					&& Vector3.Dot(heading.normalized, horiz.normalized) < 0.82f) continue;
				if (Vector3.Dot(needed.normalized, look) < 0.35f) continue;
				if (!IsCatchWindow(PredictPosition(head, needed, gravity, time), palm, catchNormal, reach, radius)) continue;
				float score = time * 0.45f + (1f - Vector3.Dot(needed.normalized, look)) * 1.8f;
				if (score >= bestScore) continue;
				bestScore = score;
				launch = needed;
				flightTime = time;
			}
			return flightTime > 0f;
		}

		public static bool TryBranchLaunchDirection(Vector3 gaze, Vector3 normal, out Vector3 direction)
		{
			direction = Vector3.zero;
			if (!FiniteVector(gaze) || !FiniteVector(normal) || gaze.sqrMagnitude < 0.5f || normal.sqrMagnitude < 0.5f) return false;
			Vector3 look = gaze.normalized;
			Vector3 n = normal.normalized;
			if (IsUsefulBranchContact(n, look))
			{
				direction = look;
				return true;
			}
			// A glancing or sticky under/side touch on a branch/trunk can still launch
			// along the bark without pushing through it, as long as heading is not deflected sideways.
			if (Vector3.Dot(look, n) < -0.95f) return false;
			Vector3 tangent = Vector3.ProjectOnPlane(look, n);
			if (n.y < -0.5f && look.y > 0f)
			{
				Vector3 forwardFlat = Vector3.ProjectOnPlane(look, Vector3.up);
				if (forwardFlat.sqrMagnitude > 0.04f)
				{
					Vector3 underTangent = Vector3.ProjectOnPlane(forwardFlat.normalized, n);
					if (underTangent.y < 0f) underTangent = forwardFlat;
					tangent = (underTangent.normalized + Vector3.up * Mathf.Clamp(look.y * 0.65f, 0f, 0.5f)).normalized;
				}
			}
			if (tangent.sqrMagnitude < 0.04f) return false;
			tangent.Normalize();
			Vector3 heading = Vector3.ProjectOnPlane(look, Vector3.up);
			Vector3 horizontal = Vector3.ProjectOnPlane(tangent, Vector3.up);
			if (heading.sqrMagnitude > 0.04f && (horizontal.sqrMagnitude < 0.01f
				|| Vector3.Dot(heading.normalized, horizontal.normalized) < 0.85f)) return false;
			if (Vector3.Dot(tangent, look) < 0.25f || !IsGazeAligned(tangent, look)) return false;
			if (n.y >= -0.5f)
			{
				if (heading.sqrMagnitude < 0.04f || Vector3.Dot(heading.normalized, horizontal.normalized) < 0.96f) return false;
				// A gaze that points into the bark may only be projected when that facet
				// lifts it over/along the surface. A projection that DROPS the launch is a
				// sideways/downward deflection, not the requested hit-off, so refuse it
				// rather than silently turning inward gaze into a weaker push.
				if (Vector3.Dot(look, n) < 0f && tangent.y < look.y - 0.02f) return false;
			}
			direction = tangent;
			return true;
		}

		public struct BranchAssistLatch
		{
			private bool used;
			private int clearFrames;
			private float nextLaunch;
			public bool Armed => !used;

			public void Observe(bool branchContact, float now)
			{
				clearFrames = branchContact ? 0 : Mathf.Min(clearFrames + 1, 2);
				if (clearFrames >= 2 && now >= nextLaunch) used = false;
			}

			public void Consume(float now)
			{
				used = true;
				clearFrames = 0;
				nextLaunch = now + 0.06f;
			}
		}

		public static bool TryBranchAssistVelocity(bool active, bool enabled, bool tracked,
			bool contact, bool wood, bool armed, Vector3 gaze, Vector3 normal, Vector3 current,
			float speed, float nativeLimit, float scale, out Vector3 assisted)
		{
			assisted = current;
			if (!active || !enabled || !tracked || !contact || !wood || !armed
				|| !FiniteVector(gaze) || !FiniteVector(normal) || !FiniteVector(current)
				|| !FinitePositive(speed) || !FinitePositive(nativeLimit) || !FinitePositive(scale)
				|| scale <= 0.01f || !TryBranchLaunchDirection(gaze, normal, out var launchDir)) return false;
			float cap = Mathf.Min(14f * scale, nativeLimit);
			// The caller already resolved this hit's power (consistent baseline + distance ramp). Do not
			// re-weight it by gaze pitch here: that second, pitch-driven curve was the source of the same
			// branch hitting hard one second and soft the next.
			float wantedSpeed = Mathf.Min(Mathf.Clamp(speed, 2f, 14f) * scale, cap);
			Vector3 desired = launchDir * wantedSpeed;
			// Exact heading for ordinary incoming speeds; cap extreme collision/other
			// mod corrections rather than applying an unbounded velocity change.
			assisted = current + Vector3.ClampMagnitude(desired - current, cap * 2f);
			return FiniteVector(assisted);
		}

		private static bool FinitePositive(float value)
			=> !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;

		private static bool FiniteVector(Vector3 value)
			=> !float.IsNaN(value.x) && !float.IsInfinity(value.x)
				&& !float.IsNaN(value.y) && !float.IsInfinity(value.y)
				&& !float.IsNaN(value.z) && !float.IsInfinity(value.z);

		public static Vector3 DirectBranchStrokeVelocity(Vector3 desired, Vector3 previous,
			float gain, float elapsed, float scale, float dt)
		{
			// Reorient existing pace, not old-direction momentum; this changes HAND
			// input only. Airborne body momentum is still entirely native physics.
			Vector3 aligned = desired.normalized * Mathf.Max(0f, Vector3.Dot(previous, desired.normalized));
			return BranchStrokeVelocity(desired, aligned, gain, elapsed, scale, dt);
		}

		/// <summary>Critically damped low-pass for a hand request. Contact poses are rebuilt from raycasts and
		/// native contact each frame, so a few millimetres of geometry noise used to reach the controller as
		/// visible vibration. Short-range requests are filtered; a long deliberate move passes straight through.</summary>
		public static Vector3 DampTarget(Vector3 current, Vector3 target, float rate, float dt, float passThroughDistance)
		{
			Vector3 delta = target - current;
			if (delta.sqrMagnitude > passThroughDistance * passThroughDistance) return target;
			float k = 1f - Mathf.Exp(-Mathf.Max(1f, rate) * Mathf.Clamp(dt, 0.001f, 0.05f));
			return current + delta * k;
		}

		/// <summary>Bounds a single-frame branch push target so the hand moves across the wood at a consistent, crisp, human speed (never erratic fast/slow jumps or tiny invisible micro-taps).</summary>
		public static Vector3 BoundHumanBranchStep(Vector3 fromPalm, Vector3 targetPalm, float maxSpeed, float scale, float dt)
		{
			if (scale <= 0.01f) scale = 1f;
			float clampedDt = Mathf.Clamp(dt, 0.001f, 0.04f);
			// Callers pass the 14 m/s branch sweep speed (x armSpeed up to 1.5); cap that at 15.5 so the
			// native solver receives the full physical sweep instead of a silently flattened 11.4 m/s step.
			float maxStep = Mathf.Clamp(maxSpeed, 7.5f, 15.5f) * scale * clampedDt;
			Vector3 delta = targetPalm - fromPalm;
			if (delta.sqrMagnitude <= maxStep * maxStep) return targetPalm;
			return fromPalm + delta.normalized * maxStep;
		}

		/// <summary>True when a branch support or reach pose has drifted too far behind the player's back or been held behind/underneath past the quick human recovery budget, requiring an immediate release and return to the front/side ready posture.</summary>
		public static bool ShouldReleaseRearOrUnderBranchHold(Vector3 headPos, Vector3 forward, Vector3 palmPos,
			Vector3 surfaceNormal, float holdElapsed, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
			else flatFwd.Normalize();
			Vector3 rel = palmPos - headPos;
			float forwardOffset = Vector3.Dot(rel, flatFwd);
			// Arm deeply behind the back (> 0.20 m behind head plane) cannot stay pinned there.
			if (forwardOffset < -0.20f * scale) return true;
			// Slightly behind the back (> 0.08 m behind) or an under-branch hang (normal.y < -0.35)
			// must be a quick touch-and-return, never held behind the torso for a long time.
			if (forwardOffset < -0.08f * scale && holdElapsed >= 0.11f) return true;
			if (surfaceNormal.sqrMagnitude > 0.25f && surfaceNormal.normalized.y < -0.35f && holdElapsed >= 0.17f) return true;
			// Front-facing planted support is a real anchor, not a behind-the-back hold:
			// only a long idle timeout (near 1 s) retires it, never a 0.24 s twitch.
			if (holdElapsed >= 0.9f) return true;
			return false;
		}

		/// <summary>Returns a natural front-side ready target when a hand that was behind the back or under a branch is released, so the arm quickly swings back in front of the torso instead of lingering behind.</summary>
		public static Vector3 QuickRearHandReturnTarget(Vector3 currentPalm, Vector3 realControllerPalm,
			Vector3 headPos, Vector3 forward, Vector3 right, bool isRight, float maxArmReach, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
			else flatFwd.Normalize();
			Vector3 flatRight = Vector3.ProjectOnPlane(right, Vector3.up);
			if (flatRight.sqrMagnitude < 0.01f) flatRight = Vector3.right;
			else flatRight.Normalize();
			float sideSign = isRight ? 1f : -1f;
			// If either the current virtual palm or the physical controller is behind the front chest plane,
			// return decisively to a natural athletic front-side ready posture in front of the torso.
			Vector3 goal = realControllerPalm;
			if (Vector3.Dot(goal - headPos, flatFwd) < 0.08f * scale || Vector3.Dot(currentPalm - headPos, flatFwd) < -0.02f * scale)
			{
				goal = headPos + flatFwd * (0.24f * scale) + flatRight * (sideSign * 0.20f * scale) - Vector3.up * (0.28f * scale);
			}
			return ClampReach(goal, headPos, Mathf.Max(0.2f * scale, maxArmReach * 0.90f));
		}

		/// <summary>Computes a smooth, full human follow-through swing target as a hand finishes hitting off a branch: sweeps down and back through a visible full-arm arc at the side of the hip/ribcage before curving back in front of the chest, so every branch hit is a visible full swing and never a tiny micro-tap.</summary>
		public static Vector3 BranchFollowThroughPose(Vector3 releaseStartPalm, Vector3 headPos, Vector3 forward,
			Vector3 right, Vector3 launchDirection, bool isRight, float elapsedSinceRelease, float maxArmReach, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
			else flatFwd.Normalize();
			Vector3 flatRight = Vector3.ProjectOnPlane(right, Vector3.up);
			if (flatRight.sqrMagnitude < 0.001f) flatRight = Vector3.right;
			else flatRight.Normalize();
			float sideSign = isRight ? 1f : -1f;
			bool varied = HumanBranchMotion.FollowVariationEnabled && HumanBranchMotion.FollowIsRight == isRight;
			float tOut = varied ? HumanBranchMotion.FollowOut : 0.14f;
			float tBack = varied ? HumanBranchMotion.FollowBack : 0.14f;
			float tSettle = varied ? HumanBranchMotion.FollowSettle : 0f;
			float reachCap = maxArmReach * (varied ? Mathf.Clamp(HumanBranchMotion.FollowReachCap, 0.80f, 0.94f) : 0.94f);
			float backDist = varied ? HumanBranchMotion.FollowBackDist : 0.86f;
			float sideDist = varied ? HumanBranchMotion.FollowSideDist : 0.34f;
			float upDist = varied ? HumanBranchMotion.FollowUpDist : 0.24f;
			float arcSide = varied ? HumanBranchMotion.FollowArcSide : 0.05f;
			float arcUp = varied ? HumanBranchMotion.FollowArcUp : 0.05f;
			Vector3 pushBackDir = launchDirection.sqrMagnitude > 0.01f ? -launchDirection.normalized : (-flatFwd - Vector3.up * 0.55f).normalized;
			if (pushBackDir.y > -0.28f) pushBackDir = (pushBackDir - Vector3.up * 0.48f).normalized;
			// Full swing extension target: whips down and back past the hip/thigh at a per-stroke arm reach
			// (dominant hand reaches further; non-dominant stops shorter via the sampled cap/back distance).
			Vector3 fullExtension = headPos
				+ pushBackDir * (backDist * scale)
				+ flatRight * (sideSign * sideDist * scale)
				- Vector3.up * (upDist * scale);
			float fwdCheck = Vector3.Dot(fullExtension - headPos, flatFwd);
			if (fwdCheck < -0.40f * scale)
				fullExtension += flatFwd * (-0.40f * scale - fwdCheck);
			fullExtension = ClampReach(fullExtension, headPos, Mathf.Max(0.35f * scale, reachCap));
			// Flow directly into the wide athletic branching stance (like videoplayback.mp4) — never tuck idle at chest!
			Vector3 readyFront = headPos
				+ flatFwd * (0.38f * scale)
				+ flatRight * (sideSign * 0.34f * scale)
				- Vector3.up * (0.18f * scale);
			readyFront = ClampReach(readyFront, headPos, Mathf.Max(0.28f * scale, maxArmReach * 0.82f));
			if (elapsedSinceRelease <= tOut)
			{
				float t = MinimumJerk(Mathf.Clamp01(elapsedSinceRelease / tOut));
				Vector3 swept = Vector3.Lerp(releaseStartPalm, fullExtension, t)
					+ flatRight * (sideSign * Mathf.Sin(t * Mathf.PI) * arcSide * scale);
				return ClampReach(swept, headPos, reachCap);
			}
			float retElapsed = elapsedSinceRelease - tOut;
			if (retElapsed <= tBack)
			{
				float retT = MinimumJerk(Mathf.Clamp01(retElapsed / tBack));
				Vector3 returnArc = Vector3.Lerp(fullExtension, readyFront, retT)
					+ flatRight * (sideSign * Mathf.Sin(retT * Mathf.PI) * (arcSide + 0.01f) * scale)
					+ Vector3.up * (Mathf.Sin(retT * Mathf.PI) * arcUp * scale);
				return ClampReach(returnArc, headPos, reachCap);
			}
			if (varied && tSettle > 0.001f && retElapsed <= tBack + tSettle)
			{
				// Overshoot-and-settle: the return carries 4-8% past the ready pose for 45-65 ms
				// and decays back like a relaxed limb instead of stopping dead on a keyframe.
				float settleT = Mathf.Clamp01((retElapsed - tBack) / tSettle);
				Vector3 returnDir = (readyFront - fullExtension).sqrMagnitude > 0.0001f
					? (readyFront - fullExtension).normalized : -flatFwd;
				float over = Mathf.Sin(settleT * Mathf.PI) * Mathf.Exp(-1.8f * settleT) * 1.9f
					* HumanBranchMotion.FollowOvershoot * scale;
				return ClampReach(readyFront + returnDir * over, headPos, Mathf.Max(0.28f * scale, maxArmReach * 0.86f));
			}
			return ClampReach(readyFront, headPos, Mathf.Max(0.28f * scale, maxArmReach * 0.82f));
		}

		public static bool DirectBranchReleaseReady(Vector3 observed, Vector3 departure, Vector3 desired,
			float gain, float contactTime, float scale)
			=> contactTime >= (HumanBranchMotion.StrokeVariationEnabled ? HumanBranchMotion.ReleaseMinContact : 0.075f)
				&& (IsTransferVelocityReady(observed * Mathf.Max(1f, gain), desired, scale)
				|| IsTransferVelocityReady(departure, desired, scale));

		public static bool IsSupportSettled(bool contact, bool previousContact, float elapsed)
			=> contact && previousContact && elapsed >= 0.035f;

		public static bool IsCurrentBranchGaze(Vector3 plannedGaze, Vector3 currentGaze)
			=> plannedGaze.sqrMagnitude > 0.5f && currentGaze.sqrMagnitude > 0.5f
				&& Vector3.Dot(plannedGaze.normalized, currentGaze.normalized) >= 0.95f;

		public static bool BranchIdleExpired(float elapsed) => elapsed >= 0.65f;

		public static bool HasBranchIdleProgress(Vector3 startRig, Vector3 currentRig, Vector3 gaze, float scale)
			=> scale > 0.01f && gaze.sqrMagnitude > 0.5f
				&& Vector3.Dot(currentRig - startRig, gaze.normalized) >= 0.04f * scale;

		public static Vector3 SolverControllerPosition(Vector3 worldPalm, Quaternion rotation, Vector3 handOffset, float scale)
			=> worldPalm - rotation * (handOffset * scale);

		// An idle planted controller must still follow the rig's real inter-frame
		// motion, just like native child-controller input. Pinning it in world space
		// removes the counter-motion that arrests an incoming fall. This is input
		// compensation only, never a body/velocity write; discard teleport-sized drift.
		public static Vector3 SupportTrackingOffset(Vector3 rigDrift, float scale, float dt)
		{
			if (scale <= 0.01f || rigDrift.sqrMagnitude > scale * scale) return Vector3.zero;
			return Vector3.ClampMagnitude(rigDrift, 14f * scale * Mathf.Clamp(dt, 0f, 0.04f));
		}

		// Preserve rig-follow along/into the support, but never let an idle hold
		// withdraw from it. Outward normal drift otherwise defeats cast entry.
		public static Vector3 SupportContactTarget(Vector3 palm, Vector3 normal, Vector3 rigDrift,
			float radius, float scale, float dt)
		{
			Vector3 n = normal.normalized;
			Vector3 offset = SupportTrackingOffset(rigDrift, scale, dt);
			offset -= n * Mathf.Max(0f, Vector3.Dot(offset, n));
			return HoldContactTarget(palm, n, radius, scale) + offset;
		}

		// Prefer the requested pace rather than the minimum-energy (often crawling)
		// catch. Feasibility and the measured release corridor remain mandatory.
		public static float BranchTransferScore(float speed, float flight, float preferredSpeed)
			=> Mathf.Abs(speed - Mathf.Max(0f, preferredSpeed)) + Mathf.Max(0f, flight) * 0.65f;

		public static bool BranchHandoffAvailable(float elapsed, bool confirmed)
			=> confirmed || elapsed < 0.32f;

		public static bool NeedsBranchReplant(Vector3 palm, Vector3 head, Vector3 launch, float reach)
			=> reach > 0f && launch.sqrMagnitude > 0.01f
				&& (palm - head).sqrMagnitude >= reach * reach * 0.81f
				&& Vector3.Dot(head - palm, launch.normalized) > reach * 0.35f;

		public static float WallObstaclePace(float clearance, float scale)
			=> scale > 0.01f ? Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.12f * scale, 0.65f * scale, clearance)) : 1f;

		public static bool IsWallManeuverPatch(Vector3 source, Vector3 point, Vector3 normal, Vector3 travel, float scale)
		{
			Vector3 delta = point - source;
			return scale > 0.01f && normal.sqrMagnitude > 0.5f && normal.normalized.y > -0.25f
				&& delta.magnitude >= 0.10f * scale && delta.magnitude <= 1.1f * scale
				&& Vector3.Dot(delta, travel.normalized) >= 0.06f * scale;
		}

		public static bool WallManeuverExpired(float elapsed) => elapsed >= 0.45f;

		public static bool CanHandoffWallSkim(bool redWall, bool sliding, float contactTime,
			bool receiverCurrent, bool receiverPrevious)
			=> redWall && sliding && ShouldSlipSlap(redWall, contactTime) && receiverCurrent && receiverPrevious;

		public static bool IsUsefulReplant(Vector3 from, Vector3 to, Vector3 gaze, float scale)
			=> scale > 0.01f && (to - from).magnitude >= 0.08f * scale
				&& Vector3.Dot(to - from, gaze.normalized) >= 0.04f * scale;

		public static bool IsCompatibleWallContact(bool sameCollider, Vector3 pointDelta,
			Vector3 actualNormal, Vector3 expectedNormal, float scale)
			=> actualNormal.sqrMagnitude > 0.5f && expectedNormal.sqrMagnitude > 0.5f
				&& Mathf.Abs(actualNormal.normalized.y) < 0.7f
				&& Vector3.Dot(actualNormal.normalized, expectedNormal.normalized) > 0.3f
				&& (sameCollider || pointDelta.magnitude < 0.65f * scale);

		public static Vector3 BranchStrokeVelocity(Vector3 desiredLaunch, Vector3 previousStroke,
			float launchGain, float elapsed, float scale, float dt)
		{
			Vector3 wanted = desiredLaunch * (1.30f / Mathf.Max(1f, launchGain));
			// Decisive ramp from 65% baseline on frame 1 to 100% by 25ms so the arm hits immediately with full power instead of love-tapping.
			wanted *= Mathf.Lerp(0.65f, 1f, MinimumJerk(Mathf.Clamp01(elapsed / 0.025f)));
			// The stroke target ramps decisively (a real swing must be at full pace inside ~0.12 s);
			// the visible hand speed is capped separately by BoundHumanBranchStep and SetHandPlacement.
			return Vector3.MoveTowards(previousStroke, wanted, 65f * Mathf.Max(0f, scale) * Mathf.Clamp(dt, 0f, 0.04f));
		}

		public static bool IsCatchTimingWindow(Vector3 head, Vector3 motion, Vector3 gravity,
			Vector3 palm, Vector3 normal, float reach, float radius, float time, float requiredWindow)
		{
			if (time < requiredWindow * 0.5f) return false;
			return IsCatchWindow(PredictPosition(head, motion, gravity, time - requiredWindow * 0.5f), palm, normal, reach, radius)
				&& IsCatchWindow(PredictPosition(head, motion, gravity, time), palm, normal, reach, radius)
				&& IsCatchWindow(PredictPosition(head, motion, gravity, time + requiredWindow * 0.5f), palm, normal, reach, radius);
		}

		public static bool IsDirectedDeparture(Vector3 motion, Vector3 destinationDelta, Vector3 gaze, float scale)
		{
			// A near-vertical gaze may catch a limb slightly off-center with arm reach;
			// requiring horizontal velocity toward that limb blocked genuine straight-up hits.
			if (Vector3.ProjectOnPlane(gaze.normalized, Vector3.up).sqrMagnitude < 0.04f)
				return IsGazeAligned(motion, gaze)
					&& Vector3.ProjectOnPlane(motion, Vector3.up).magnitude <= 0.35f * scale;
			Vector3 heading = Vector3.ProjectOnPlane(destinationDelta, Vector3.up);
			Vector3 horizontal = Vector3.ProjectOnPlane(motion, Vector3.up);
			if (heading.magnitude > 0.25f * scale && (Vector3.Dot(horizontal, heading.normalized) < 0.2f * scale
				|| Vector3.Dot(horizontal.normalized, heading.normalized) < 0.98f)) return false;
			return IsGazeAligned(motion, gaze);
		}

		public static bool IsRedWallName(string name)
		{
			string value = (name ?? string.Empty).ToLowerInvariant().Replace("_", " ").Replace("-", " ");
			if (value.Length == 0) return false;
			// Gorilla Tag Forest red slippery wall is named "pit upper slippery wall".
			if (value.Contains("upper slippery") || value.Contains("red slippery") || value.Contains("crimson slippery")) return true;
			// Ordinary slippery/ice is a traction property, NOT a red-wall identity, so it is rejected
			// before the red-tint family check below (a plain "red wall slippery" label is only traction).
			if (value.Contains("slip") || value.Contains("ice") || value.Contains("glacier")) return false;
			if (value.Contains("redwall") || value.Contains("red wall")
				|| value.Contains("crimsonwall") || value.Contains("crimson wall")) return true;
			// Red/crimson rock, moss and pit walls are the same slap surface under different level names.
			bool redTint = value.Contains("red") || value.Contains("crimson") || value.Contains("carmine");
			if (redTint && (value.Contains("rock") || value.Contains("moss")
				|| value.Contains("pit") || value.Contains("climb"))) return true;
			return value == "red" || value == "crimson";
		}

		/// <summary>Colour fallback so a red wall whose collider carries a generic name is still recognised by its material tint.</summary>
		public static bool IsRedWallTint(Color color)
		{
			float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
			float min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
			return color.r >= 0.30f && color.r >= color.g * 1.55f && color.r >= color.b * 1.30f && max - min >= 0.10f;
		}

		public static bool ShouldSlipSlap(bool redWall, float usefulContactTime)
			=> redWall && usefulContactTime >= 0.06f;

		/// <summary>Slip-slap push direction on red walls: hits hard once off red walls to launch far and high along gaze instead of tiny repeated steps.</summary>
		public static Vector3 RedWallSlipSlapDirection(Vector3 gaze, Vector3 normal)
		{
			Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
			if (up.sqrMagnitude < 0.01f) up = Vector3.up;
			Vector3 along = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(gaze, Vector3.up), normal).normalized;
			float upBias = Mathf.Clamp(Mathf.Max(0.78f, gaze.normalized.y + 0.52f), 0.78f, 1.25f);
			Vector3 combined = along * 0.85f + up * upBias;
			return combined.sqrMagnitude > 0.001f ? combined.normalized : up;
		}

		public static bool CanRetainWallSupport(bool confirmed, bool sliding, bool redWall)
			=> confirmed && (!sliding || !redWall);

		public static bool IsForwardCatch(Vector3 incoming, Vector3 contactNormal, float scale)
		{
			// A palm planted on a front-facing obstacle cancels forward velocity and
			// feels like a backwards shove. Do not catch such faces at speed.
			Vector3 heading = Vector3.ProjectOnPlane(incoming, Vector3.up);
			Vector3 normal = Vector3.ProjectOnPlane(contactNormal, Vector3.up);
			return heading.magnitude < 0.5f * scale || normal.sqrMagnitude < 0.25f
				|| Vector3.Dot(heading.normalized, normal.normalized) >= -0.35f;
		}

		public static bool WantsTreeScaling(Vector3 gaze) => gaze.normalized.y >= 0.94f;

		public static bool WantsTreeTrunkScaling(Vector3 gaze, Vector3 normal)
			=> normal.sqrMagnitude > 0.5f && Mathf.Abs(normal.normalized.y) < 0.7f
				&& (WantsTreeScaling(gaze)
					|| (gaze.normalized.y >= 0.42f && Vector3.Dot(gaze.normalized, -normal.normalized) >= 0.25f));

		/// <summary>Distinguishes structural canopy pieces (supports, bridges, platforms, ramps, beams, planks, roofs) from natural tree trunks so structural wood near branches always branches/hits off instead of scaling.</summary>
		public static bool IsStructuralCanopyName(string name)
		{
			string text = (name ?? string.Empty).ToLowerInvariant();
			return text.Contains("support") || text.Contains("platform") || text.Contains("bridge")
				|| text.Contains("plank") || text.Contains("beam") || text.Contains("ramp")
				|| text.Contains("roof") || text.Contains("house") || text.Contains("gazebo")
				|| text.Contains("post") || text.Contains("pillar") || text.Contains("ladder")
				|| text.Contains("board") || text.Contains("dock") || text.Contains("railing")
				|| text.Contains("stairs") || text.Contains("step") || text.Contains("scaffold");
		}

		public static bool ShouldReplantFacet(Vector3 currentNormal, Vector3 nextNormal)
			=> currentNormal.sqrMagnitude < 0.5f || nextNormal.sqrMagnitude < 0.5f
				|| Vector3.Dot(currentNormal.normalized, nextNormal.normalized) < 0.85f;

		// The contact supplies support, gaze supplies travel. No branch marker is
		// required, but wood cannot propel the rig through its supporting surface.
		public static bool TryDirectionalLaunch(Vector3 gaze, Vector3 normal, float speed, out Vector3 launch)
		{
			launch = Vector3.zero;
			if (gaze.sqrMagnitude < 0.5f || normal.sqrMagnitude < 0.5f || speed <= 0f) return false;
			Vector3 direction = gaze.normalized;
			if (Mathf.Abs(direction.y) < 0.25f) direction = (direction + Vector3.up * 0.25f).normalized;
			float inward = Vector3.Dot(direction, normal.normalized);
			if (inward < 0f) direction -= normal.normalized * inward;
			if (direction.sqrMagnitude < 0.01f || Vector3.Dot(direction.normalized, gaze.normalized) < 0.75f
				|| !IsGazeAligned(direction, gaze)) return false;
			Vector3 heading = Vector3.ProjectOnPlane(gaze, Vector3.up);
			Vector3 horizontal = Vector3.ProjectOnPlane(direction, Vector3.up);
			if (heading.sqrMagnitude > 0.04f && (horizontal.sqrMagnitude < 0.001f
				|| Vector3.Dot(heading.normalized, horizontal.normalized) < 0.98f)) return false;
			launch = direction.normalized * speed;
			return true;
		}

		public static Vector3 ClampReach(Vector3 target, Vector3 head, float reach)
			=> head + Vector3.ClampMagnitude(target - head, Mathf.Max(0f, reach));

		public static bool IsWithdrawal(Vector3 resolved, Vector3 target, Vector3 normal, float scale)
		{
			Vector3 delta = target - resolved;
			return Vector3.Dot(delta, normal.normalized) > 0.01f * scale
				&& Vector3.ProjectOnPlane(delta, normal).sqrMagnitude < 0.000001f * scale * scale;
		}

		public static Vector3 SafeRelease(Vector3 resolved, Vector3 normal, Vector3 head, float reach, float clearance)
		{
			Vector3 n = normal.normalized;
			Vector3 offset = resolved - head;
			float along = Vector3.Dot(offset, n);
			float discriminant = along * along + reach * reach - offset.sqrMagnitude;
			if (discriminant >= 0f)
			{
				float distance = -along + Mathf.Sqrt(discriminant);
				if (distance > 0f) return resolved + n * Mathf.Min(clearance, distance);
			}
			// No normal withdrawal intersects reach. Return a legal pose, not a stale
			// controller command; the consumption-time guard will never skip its write.
			return ClampReach(resolved + n * clearance, head, reach);
		}

		public static Vector3 GroundPushTarget(Vector3 resolved, Vector3 forward, Vector3 normal,
			float speed, float scale, float dt)
		{
			Vector3 tangent = Vector3.ProjectOnPlane(forward, normal).normalized;
			// Pure horizontal sweep parallel to the ground plane (only 1.2mm cast-entry compression, no downward chop).
			return resolved - tangent * (Mathf.Clamp(speed, 2f, 14f) * scale * Mathf.Clamp(dt, 0f, 0.04f))
				- normal.normalized * (0.0012f * scale);
		}

		/// <summary>Low-bounce human ground push: front hand extends out in front of the head from stomach out and back into the stomach; back hand stays close to the body and pushes strongly backward along the slope angle.</summary>
		public static Vector3 HumanGroundPushTarget(Vector3 resolved, Vector3 forward, Vector3 right, Vector3 normal,
			float cycle, bool isRight, bool dominantFront, float speed, float scale, float dt)
		{
			Vector3 tangent = Vector3.ProjectOnPlane(forward, normal).normalized;
			Vector3 lateral = Vector3.ProjectOnPlane(right, normal).normalized;
			float step = Mathf.Clamp(speed, 2f, 14f) * (dominantFront ? 1.12f : 1.34f) * scale * Mathf.Clamp(dt, 0f, 0.04f);
			// Front hand pulls straight back into the stomach shifted slightly left; back hand stays close and drives further backward.
			float inwardRate = dominantFront ? (isRight ? -0.13f : 0.10f) : (isRight ? -0.02f : 0.02f);
			float phase = Mathf.Clamp01(Mathf.Repeat(cycle, 1f) / PushEnd);
			Vector3 scoopStep = lateral * (inwardRate * Mathf.Sin(phase * Mathf.PI) * step);
			float downPress = dominantFront ? 0.0015f : 0.0020f;
			return resolved - tangent * step + scoopStep - normal.normalized * (downPress * scale);
		}

		/// <summary>Computes the 3D relative hand offset from head for human ground running: front arm pumps out and back into the stomach in front of the head (never crossing behind the rig); secondary arm stays close by hip/ribs and sweeps down and back in a smooth human circular ground push before immediately returning forward so neither arm ever stays behind.</summary>
		public static Vector3 HumanGroundArmPose(float cycle, float travel, bool isRight, bool dominantFront, float scale)
		{
			cycle = Mathf.Repeat(cycle, 1f);
			float sideSign = isRight ? 1f : -1f;
			float lat = GroundScoopLateralOffset(cycle, isRight, dominantFront);
			// Reference frames: the ground run in the footage is a low, compact, quick scrabble next to the
			// hips, not a long punch out in front of the face. Keep the amplitude small so the arms stay
			// inside a believable stride and never need to be shoved back by the reach clamp.
			float hipLateral = (isRight ? 0.17f : 0.20f);
			if (dominantFront)
			{
				// Visible full horizontal pull from out in front (+0.56*travel) smoothly into stomach (+0.06*travel)!
				float forwardReach = travel * 0.56f;
				float pullIn = travel * 0.06f;
				float z;
				float y;
				if (cycle < PushEnd)
				{
					float t = Ease(cycle / PushEnd);
					z = Mathf.Lerp(forwardReach, pullIn, t);
					// Stay strictly parallel to the ground during the horizontal pull (no downward chop!).
					y = -0.53f;
				}
				else if (cycle < ReleaseEnd)
				{
					float t = Ease((cycle - PushEnd) / (ReleaseEnd - PushEnd));
					z = Mathf.Lerp(pullIn, pullIn + travel * 0.10f, t);
					y = Mathf.Lerp(-0.53f, -0.50f, t);
				}
				else
				{
					float t = Ease((cycle - ReleaseEnd) / (1f - ReleaseEnd));
					z = Mathf.Lerp(pullIn + travel * 0.10f, forwardReach, t);
					y = Mathf.Lerp(-0.50f, -0.53f, t);
				}
				return new Vector3(lat * scale, y * scale, z * scale);
			}
			else
			{
				// Secondary hand: horizontal ground-parallel glide beside the hip (minimal 1cm vertical variance, no chopping!).
				float startClose = travel * 0.10f;
				float backDrive = -travel * 0.32f;
				float z;
				float y;
				if (cycle < PushEnd)
				{
					float t = Ease(cycle / PushEnd);
					z = Mathf.Lerp(startClose, backDrive, t);
					y = Mathf.Lerp(-0.535f, -0.545f, t);
				}
				else if (cycle < ReleaseEnd)
				{
					float t = Ease((cycle - PushEnd) / (ReleaseEnd - PushEnd));
					z = Mathf.Lerp(backDrive, -travel * 0.02f, t);
					y = Mathf.Lerp(-0.545f, -0.515f, t);
				}
				else
				{
					float t = Ease((cycle - ReleaseEnd) / (1f - ReleaseEnd));
					z = Mathf.Lerp(-travel * 0.02f, startClose, t);
					y = Mathf.Lerp(-0.515f, -0.535f, t);
				}
				return new Vector3(sideSign * hipLateral * scale, y * scale, z * scale);
			}
		}

		/// <summary>Clamps any ground-running hand pose so the front hand can never cross behind the player's rig and neither arm can ever stay behind the back or hyper-extend, while still allowing the palms to reach down to touch the actual floor surface beneath the player.</summary>
		public static Vector3 ClampHumanGroundHandEnvelope(Vector3 worldPalm, Vector3 headPos, Vector3 forward, Vector3 right,
			bool isRight, bool dominantFront, float maxArmReach, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
			else flatFwd.Normalize();
			Vector3 flatRight = Vector3.ProjectOnPlane(right, Vector3.up);
			if (flatRight.sqrMagnitude < 0.001f) flatRight = Vector3.right;
			else flatRight.Normalize();
			Vector3 rel = worldPalm - headPos;
			float fwdDist = Vector3.Dot(rel, flatFwd);
			float latDist = Vector3.Dot(rel, flatRight);
			float vertDist = rel.y;
			// Front hand stays in front of chest/stomach (>= +0.06m); secondary hand gets a real horizontal hip pull (-0.24m).
			if (dominantFront && fwdDist < 0.06f * scale)
				fwdDist = 0.06f * scale;
			else if (!dominantFront && fwdDist < -0.24f * scale)
				fwdDist = -0.24f * scale;
			// Allow reaching down to the floor with a bent elbow (never hyper-extending straight down to full arm lock!).
			float maxDownDepth = -Mathf.Min(maxArmReach * 0.80f, 0.76f * scale);
			if (vertDist < maxDownDepth)
				vertDist = maxDownDepth;
			Vector3 reconstructed = headPos + flatFwd * fwdDist + flatRight * latDist + Vector3.up * vertDist;
			// Keep elbows visibly bent (~80% max reach) so arms never lock out straight downward during ground running.
			float bentCap = Mathf.Min(maxArmReach * 0.80f, 0.78f * scale);
			return ClampReach(reconstructed, headPos, Mathf.Max(0.22f * scale, bentCap));
		}

		// A standing player's head sits well above the floor: the old 0.78 m ceiling only ever
		// matched while a real controller was pressed into the ground, which is why ground
		// running felt like it required reaching down with your actual arms. The probe has
		// already found real ground; these bounds only reject a floor that is not standing
		// support (a limb far below the canopy, a ledge well above the player's feet).
		public const float StandingGroundLow = 0.30f;
		public const float StandingGroundHigh = 2.35f;

		/// <summary>True when the player is genuinely on the ground: jumping and falling are excluded by
		/// vertical speed, never by whether a real controller happens to be touching the floor.</summary>
		public static bool CanRunOnGround(bool hasGroundRay, float headToGroundDist, float verticalSpeed,
			bool anyHandCollidingGround, bool branchesEnabled, bool hasAirborneBranchIntent, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			if (!hasGroundRay && !anyHandCollidingGround) return false;
			if (branchesEnabled && hasAirborneBranchIntent) return false;
			// Jumping or falling is excluded by vertical speed, not by whether a controller is
			// touching the floor. A hand on the ground only widens the tolerance a push-off needs.
			float settledSpeed = anyHandCollidingGround ? 2.2f : 1.15f;
			if (Mathf.Abs(verticalSpeed) > settledSpeed * scale) return false;
			if (!anyHandCollidingGround
				&& (headToGroundDist < StandingGroundLow * scale || headToGroundDist > StandingGroundHigh * scale)) return false;
			return true;
		}

		public enum DoubleWallStyle
		{
			Adaptive = 0,
			Elevator = 1,
			Spider = 2,
			Tux = 3,
			BoxJump = 4
		}

		/// <summary>Selects the active double-wall technique: always uses the unified circular downward-pushing climb motion so all other double-wall motions are eliminated.</summary>
		public static DoubleWallStyle SelectDoubleWallStyle(DoubleWallStyle configured, float verticalSpeed, float corridorWidth, float scale)
		{
			return DoubleWallStyle.Elevator;
		}

		/// <summary>Computes the travel direction on a double-wall face: strictly one consistent downward-pushing circular climb motion so both hands drive the player fast, smoothly, and consistently upward in a circle.</summary>
		public static Vector3 DoubleWallStrokeDirection(DoubleWallStyle style, float cycle, bool isRight,
			Vector3 gaze, Vector3 wallNormal, float speed)
		{
			Vector3 up = Vector3.ProjectOnPlane(Vector3.up, wallNormal).normalized;
			if (up.sqrMagnitude < 0.01f) up = Vector3.up;
			Vector3 forwardTangent = Vector3.ProjectOnPlane(gaze, wallNormal);
			forwardTangent = Vector3.ProjectOnPlane(forwardTangent, up).normalized;
			if (forwardTangent.sqrMagnitude < 0.01f)
				forwardTangent = Vector3.Cross(wallNormal.normalized, up).normalized;
			float sideSign = isRight ? 1f : -1f;
			float phase = Mathf.Repeat(cycle, 1f) * Mathf.PI * 2f;
			float speedFactor = Mathf.InverseLerp(2f, 14f, Mathf.Clamp(speed, 2f, 14f));
			// Unified circular downward-pushing double-wall climb: hands trace smooth circles while
			// pushing strongly down (propelling body up) so it climbs fast and never hesitates or switches mid-climb.
			float circleRadius = Mathf.Lerp(0.18f, 0.28f, speedFactor);
			float tangentSweep = Mathf.Sin(phase) * circleRadius * sideSign;
			float upDrive = Mathf.Lerp(1.42f, 1.72f, speedFactor) + Mathf.Cos(phase) * 0.14f;
			return (up * upDrive + forwardTangent * tangentSweep).normalized;
		}

		/// <summary>Computes a smooth, jitter-free circular hand offset on the double-wall plane: hits straight down through the stomach/rib contact arc and circles back up in front of the chest without ever going behind the back.</summary>
		public static Vector3 DoubleWallCircularArmOffset(float cycle, bool isRight, Vector3 wallNormal, Vector3 forward, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			float c = Mathf.Repeat(cycle, 1f);
			float angle = c * Mathf.PI * 2f;
			Vector3 up = Vector3.ProjectOnPlane(Vector3.up, wallNormal).normalized;
			if (up.sqrMagnitude < 0.01f) up = Vector3.up;
			Vector3 along = Vector3.ProjectOnPlane(forward, wallNormal);
			along = Vector3.ProjectOnPlane(along, up).normalized;
			if (along.sqrMagnitude < 0.01f) along = Vector3.Cross(wallNormal.normalized, up).normalized;
			// Tight, compact circular Lucio/Elevator stroke right against the wall (matching videoplayback.mp4 00:34-00:42).
			float vertOffset = Mathf.Cos(angle) * 0.18f * scale - 0.10f * scale;
			float fwdOffset = (0.14f + Mathf.Sin(angle) * 0.09f) * scale;
			return up * vertOffset + along * fwdOffset;
		}

		public static Vector3 WallReleaseTarget(Vector3 resolvedPalm, Vector3 normal, float clearance)
			=> resolvedPalm + normal.normalized * Mathf.Max(0f, clearance);

		public static Vector3 ScalingDirection(Vector3 gaze, Vector3 normal)
		{
			Vector3 look = gaze.normalized;
			// Looking 75 degrees or more up (sin(75 deg) ~ 0.966, use >= 0.85f) drives purely straight up
			// so the player never has to crane their neck 90 degrees straight up at the sky.
			if (look.y >= 0.85f)
				return Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
			Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
			Vector3 lateral = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(gaze, normal), up).normalized;
			float intoWall = Mathf.Clamp01(Vector3.Dot(look, -normal.normalized));
			float vertical = Mathf.Clamp01(Mathf.Max(Mathf.Abs(look.y) * 1.15f, intoWall * 0.95f));
			float lateralWeight = Vector3.ProjectOnPlane(look, normal).magnitude;
			float sign = look.y < -0.15f ? -1f : 1f;
			// Strong upward climb bias when scaling a wall or tree trunk while still allowing lateral steering.
			return (up * (sign * Mathf.Max(0.72f, vertical)) + lateral * (lateralWeight * (1f - vertical * 0.82f))).normalized;
		}

		/// <summary>Computes the Lucio wall-run travel direction for each hand: pushes strongly DOWN along the wall plane (so the hand drives down and propels the player UP the wall) while the outer arm pulls forward and down in front of the torso.</summary>
		public static Vector3 LucioWallHandDirection(bool isRightHand, bool wallIsOnRightSide, Vector3 gaze, Vector3 wallNormal)
		{
			Vector3 n = wallNormal.sqrMagnitude > 0.01f ? wallNormal.normalized : Vector3.right;
			Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
			if (up.sqrMagnitude < 0.01f) up = Vector3.up;
			Vector3 fwd = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(gaze, Vector3.up), n).normalized;
			if (fwd.sqrMagnitude < 0.01f)
				fwd = Vector3.ProjectOnPlane(gaze, n).normalized;
			if (fwd.sqrMagnitude < 0.01f)
				fwd = Vector3.Cross(n, up).normalized;
			float pitchUp = Mathf.Clamp(gaze.normalized.y, -0.05f, 0.85f);
			bool isWallSideArm = isRightHand == wallIsOnRightSide;
			if (isWallSideArm)
			{
				// Wall-side arm (e.g. right arm when wall is on the right): pushes straight down and only a teeny bit back -> strong upward climb + slight forward travel.
				float upWeight = Mathf.Clamp(1.32f + Mathf.Max(0f, pitchUp) * 0.45f, 1.24f, 1.72f);
				float fwdWeight = 0.22f;
				return (up * upWeight + fwd * fwdWeight).normalized;
			}
			else
			{
				// Outer/front arm (e.g. left arm when wall is on the right): stays in front of the chest and pulls forward and down on the wall to make the player go faster and climb up.
				float upWeight = Mathf.Clamp(1.06f + Mathf.Max(0f, pitchUp) * 0.45f, 0.98f, 1.48f);
				float fwdWeight = 0.58f;
				return (up * upWeight + fwd * fwdWeight).normalized;
			}
		}

		/// <summary>Clamps any wall/tree-scaling palm target so the arms stay at stomach/rib height (never high at top-of-head level), never go behind the player's back, and stay on the actual wall surface without pulling the palm off the wall before GTPlayer's collision sphere can touch it.</summary>
		public static Vector3 ClampHumanWallHandEnvelope(Vector3 worldPalm, Vector3 headPos, Vector3 forward,
			Vector3 wallNormal, bool isWallSideArm, float maxArmReach, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
			else flatFwd.Normalize();
			Vector3 wallAlong = Vector3.ProjectOnPlane(flatFwd, wallNormal);
			if (wallAlong.sqrMagnitude < 0.001f) wallAlong = flatFwd;
			else wallAlong.Normalize();

			Vector3 rel = worldPalm - headPos;
			float alongDist = Vector3.Dot(rel, wallAlong);
			// Wall-side arm can only swing a teeny bit back (-0.05m max); outer Lucio arm always stays in front (+0.04m min).
			float minForward = isWallSideArm ? -0.05f * scale : 0.04f * scale;
			if (alongDist < minForward)
			{
				worldPalm += wallAlong * (minForward - alongDist);
			}
			// Ensure it never goes behind the player's head forward plane by more than a tiny margin.
			float headFwdDist = Vector3.Dot(worldPalm - headPos, flatFwd);
			float minHeadFwd = isWallSideArm ? -0.05f * scale : 0.03f * scale;
			if (headFwdDist < minHeadFwd)
			{
				Vector3 correction = Vector3.ProjectOnPlane(flatFwd, wallNormal);
				if (correction.sqrMagnitude > 0.01f)
					worldPalm += correction.normalized * (minHeadFwd - headFwdDist);
			}
			// Keep arms bent at chest/rib/stomach level (-0.12m to -0.46m below head), NEVER fully extended straight out or down!
			float relY = worldPalm.y - headPos.y;
			float maxRibHeight = -0.12f * scale;
			float minWaistHeight = -0.46f * scale;
			if (relY > maxRibHeight)
				worldPalm.y = headPos.y + maxRibHeight;
			else if (relY < minWaistHeight)
				worldPalm.y = headPos.y + minWaistHeight;

			return ClampReach(worldPalm, headPos, Mathf.Max(0.22f * scale, Mathf.Min(maxArmReach * 0.72f, 0.68f * scale)));
		}

		public static bool IsOpposingWallPair(Vector3 leftNormal, Vector3 rightNormal)
		{
			if (leftNormal.sqrMagnitude < 0.5f || rightNormal.sqrMagnitude < 0.5f) return false;
			Vector3 left = leftNormal.normalized;
			Vector3 right = rightNormal.normalized;
			return Mathf.Abs(left.y) < 0.45f && Mathf.Abs(right.y) < 0.45f && Vector3.Dot(left, right) < -0.45f;
		}

		public static bool CanCatchOnDrop(Vector3 head, Vector3 target, Vector3 motion, Vector3 gravity, float reach)
		{
			for (float t = 0f; t <= 1.4f; t += 0.02f)
				if ((PredictPosition(head, motion, gravity, t) - target).sqrMagnitude <= reach * reach * 0.81f) return true;
			return false;
		}

		public static bool ShouldDropToBranch(Vector3 contact, Vector3 target, Vector3 gaze, float scale)
			=> gaze.normalized.y < -0.25f && target.y < contact.y - 0.15f * scale
				&& IsBranchTargetCandidate(contact, target, contact, gaze, scale);

		public static bool ShouldReleaseBranch(bool destinationReachable, float contactTime, float plannedDuration,
			float observedForwardSpeed, float lostContactTime, float elapsed, float scale)
		{
			// Per-stroke grip timing (t_min .055-.105 s with early-slip/late-hold strokes, lost-contact
			// grace .08-.16 s) when a sampled branch stroke is active; exact legacy thresholds otherwise
			// so the deterministic release matrix stays intact.
			float minContact = HumanBranchMotion.StrokeVariationEnabled
				? Mathf.Min(HumanBranchMotion.ReleaseMinContact, plannedDuration * 0.48f)
				: Mathf.Min(0.075f, plannedDuration * 0.48f);
			float grace = HumanBranchMotion.StrokeVariationEnabled ? HumanBranchMotion.LostContactGrace : 0.12f;
			return (destinationReachable && contactTime >= minContact) || lostContactTime > grace;
		}

		/// <summary>Rotates a planned launch by small perpendicular yaw/pitch angles and scales speed: used only
		/// when the predicted endpoint stays inside the nominal catch corridor, otherwise the caller keeps the
		/// unjittered launch.</summary>
		public static Vector3 JitteredBranchLaunch(Vector3 launch, float yawDegrees, float pitchDegrees, float speedFactor)
		{
			if (launch.sqrMagnitude < 0.0001f) return launch;
			float speed = launch.magnitude * Mathf.Clamp(speedFactor, 0.90f, 1.10f);
			Vector3 dir = launch / launch.magnitude;
			Vector3 flatFwd = Vector3.ProjectOnPlane(dir, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
			flatFwd.Normalize();
			Vector3 rightAxis = Vector3.Cross(Vector3.up, flatFwd).normalized;
			Vector3 turned = Quaternion.AngleAxis(pitchDegrees, rightAxis) * Quaternion.AngleAxis(yawDegrees, Vector3.up) * dir;
			return turned.normalized * speed;
		}

		public static bool CanReleaseToCatch(bool hasPlan, bool catchPathClear, bool directedDeparture, bool catchWindow)
			=> hasPlan && catchPathClear && directedDeparture && catchWindow;

		public static bool ShouldRecoverWall(bool hadContact, bool usefulStep, float travel, float wantedTravel,
			float stalledTime, float elapsed)
			=> hadContact && (!usefulStep || travel >= wantedTravel || stalledTime > 0.18f || elapsed > 0.4f);

		/// <summary>Climbing recovery: give up a planted palm only when the contact is gone, the arm
		/// has run out of useful travel, or the rig is making no progress. A fixed timer release is
		/// what made scaling climb in lurches and sag between strokes instead of climbing like a player.</summary>
		public static bool ShouldRecoverClimb(bool hadContact, bool usefulStep, bool reachExhausted, float stalledTime)
			=> hadContact && (!usefulStep || reachExhausted || stalledTime > 0.16f);

		public static bool ShouldSwitchWallHand(float recoveryElapsed, bool confirmedPlant)
			=> confirmedPlant && recoveryElapsed >= 0.03f;

		// Leave enough arm travel to acquire the next high palm before the low palm
		// reaches its limit. This is only used for climbing, not the working wall run.
		public static bool NeedsClimbingHandoff(Vector3 palm, Vector3 head, Vector3 travel, float reach)
			=> reach > 0f && Vector3.Dot(head - palm, travel.normalized) > reach * 0.45f
				&& (palm - head).sqrMagnitude >= reach * reach * 0.64f;

		public static Vector3 SurfaceStagingTarget(Vector3 from, Vector3 point, Vector3 normal, float clearance)
		{
			Vector3 n = normal.normalized;
			// Lift/reset parallel to the surface BEFORE moving back into it. A diagonal
			// approach hits the old low patch first and repeatedly reacquires that patch.
			return point + n * Mathf.Max(clearance, Vector3.Dot(from - point, n));
		}

		public static Vector3 BranchStagingTarget(Vector3 head, Vector3 point, Vector3 normal, float radius, float reach, float scale)
			=> ClampReach(point + normal.normalized * (radius + 0.06f * scale), head, reach * 0.9f);

		public static float BranchCatchDeadline(float releasedAt, float flight)
			=> releasedAt + Mathf.Clamp(flight, 0.18f, 1.4f) + 0.25f;

		public static int InsertBranchCandidate(Vector3[] candidates, float[] scores, int count, Vector3 candidate, float score)
		{
			int capacity = Mathf.Min(candidates.Length, scores.Length);
			count = Mathf.Clamp(count, 0, capacity);
			if (float.IsNaN(score) || float.IsInfinity(score)) return count;
			for (int i = 0; i < count; i++) if (candidates[i] == candidate) return count;
			int position = 0;
			while (position < count && scores[position] <= score) position++;
			if (position >= capacity) return count;
			for (int i = Mathf.Min(count, capacity - 1); i > position; i--)
			{
				candidates[i] = candidates[i - 1];
				scores[i] = scores[i - 1];
			}
			candidates[position] = candidate;
			scores[position] = score;
			return Mathf.Min(count + 1, capacity);
		}

		public static float BranchCandidateScore(Vector3 head, Vector3 candidate, Vector3 gaze, float scale)
		{
			Vector3 delta = (candidate - head) / Mathf.Max(scale, 0.01f);
			return delta.magnitude + (1f - Vector3.Dot(delta.normalized, gaze.normalized)) * 4f;
		}

		public static Vector3 FaceNormal(Vector3 normal, Vector3 surfaceToPlayer)
		{
			Vector3 n = normal.normalized;
			if (n.sqrMagnitude < 0.5f) return Vector3.up;
			return Vector3.Dot(n, surfaceToPlayer) < 0f ? -n : n;
		}

		public static bool ShouldUseGroundStroke(bool hasGround, bool confirmedBranchContact)
			=> hasGround && !confirmedBranchContact;

		public static bool ShouldUseGroundStroke(bool hasGround, bool confirmedBranchContact, bool confirmedWallContact)
			=> hasGround && !confirmedBranchContact && !confirmedWallContact;

		public static bool IsContactTransitionCandidate(Vector3 gaze, bool hasBranchTarget, bool hasWallTarget)
			=> gaze.y > 0.10f && (hasBranchTarget || hasWallTarget);

		public static bool IsBranchTargetCandidate(Vector3 origin, Vector3 candidate, Vector3 exclude, Vector3 gaze, float scale)
		{
			if (scale <= 0.01f) return false;
			Vector3 delta = candidate - origin;
			float distance = delta.magnitude;
			if (distance < 0.45f * scale || distance > 9.5f * scale
				|| delta.y > 5.5f * scale || delta.y < -8.5f * scale
				|| (exclude != Vector3.zero && (candidate - exclude).sqrMagnitude < 0.45f * 0.45f * scale * scale)) return false;
			// At canopy height, a level gaze means traverse across the branches.
			// Keep a lower limb available when the player deliberately looks down,
			// but don't let a horizontal route silently dump them several meters.
			if (exclude != Vector3.zero && exclude.y >= 5f * scale && Mathf.Abs(gaze.y) <= 0.25f
				&& candidate.y < exclude.y - 1.5f * scale) return false;
			if (Mathf.Abs(gaze.y) > 0.25f && delta.y * Mathf.Sign(gaze.y) < 0.15f * scale) return false;
			return MatchesBranchIntent(delta, gaze);
		}

		public static bool MatchesBranchIntent(Vector3 delta, Vector3 gaze)
		{
			if (delta.sqrMagnitude < 0.0001f || gaze.sqrMagnitude < 0.0001f) return false;
			Vector3 horizontal = Vector3.ProjectOnPlane(delta, Vector3.up);
			Vector3 heading = Vector3.ProjectOnPlane(gaze, Vector3.up);
			// Pitch alone must not authorize a branch behind the player's requested heading.
			if (heading.sqrMagnitude > 0.04f && horizontal.sqrMagnitude > 0.04f
				&& Vector3.Dot(horizontal.normalized, heading.normalized) < 0f) return false;
			return Vector3.Dot(delta.normalized, gaze.normalized) >= 0.05f && IsGazeAligned(delta, gaze);
		}

		public static bool IsGazeAligned(Vector3 motion, Vector3 gaze)
		{
			Vector3 look = gaze.normalized;
			// Horizontal agreement alone must never approve a down-hit while looking up.
			if (look.y > 0.25f && motion.y < -0.00001f
				|| look.y < -0.25f && motion.y > 0.00001f) return false;
			Vector3 horizontal = Vector3.ProjectOnPlane(motion, Vector3.up);
			Vector3 heading = Vector3.ProjectOnPlane(gaze, Vector3.up);
			if (horizontal.sqrMagnitude > 0.000001f && heading.sqrMagnitude > 0.04f
				&& Vector3.Dot(horizontal.normalized, heading.normalized) < 0.85f) return false;
			return Vector3.Dot(motion, look) >= -0.00001f;
		}

		// Shorten a contact stroke at the native reach edge instead of repeatedly lifting
		// off the wall. The shortened step preserves its direction, never a radial drag.
		public static Vector3 ReachLimitedStroke(Vector3 resolved, Vector3 target, Vector3 head, float reach)
		{
			Vector3 step = target - resolved;
			if ((target - head).sqrMagnitude <= reach * reach) return target;
			Vector3 start = resolved - head;
			float a = step.sqrMagnitude;
			float b = Vector3.Dot(start, step);
			float c = start.sqrMagnitude - reach * reach;
			float disc = b * b - a * c;
			if (a < 0.00000001f || disc < 0f) return resolved;
			float fraction = Mathf.Clamp01((-b + Mathf.Sqrt(disc)) / a);
			return resolved + step * fraction;
		}

		public static bool ShouldWrapBranch(Vector3 normal, Vector3 gaze)
			=> normal.normalized.y < -0.20f && gaze.normalized.y > -0.05f;

		public static bool IsTopBranchContact(Vector3 actualPoint, Vector3 normal, Vector3 topPoint, float scale)
			=> normal.normalized.y >= 0.35f && Vector3.Distance(actualPoint, topPoint) <= 0.3f * scale;

		public static bool ShouldRetargetBranch(Vector3 origin, Vector3 target, Vector3 gaze)
		{
			if (target == Vector3.zero) return false;
			Vector3 delta = target - origin;
			return !IsGazeAligned(delta, gaze)
				|| (Mathf.Abs(gaze.normalized.y) > 0.25f && delta.y * Mathf.Sign(gaze.y) < -0.15f);
		}

		// A tangent wood stroke needs the same cast-entry gap as a wall. Put that
		// tolerance ALONG intent, not along an unrelated facet normal (which kicks sideways).
		public static Vector3 BranchContactTarget(Vector3 resolved, Vector3 target, Vector3 normal,
			Vector3 intent, float radius, float scale)
		{
			Vector3 direction = intent.normalized;
			float outward = Vector3.Dot(direction, normal.normalized);
			float compression = ContactCompression(radius, scale);
			return outward > 0.02f ? target - direction * (compression / outward) : target - normal.normalized * compression;
		}

		public static bool IsUsefulBranchContact(Vector3 normal, Vector3 gaze)
			=> normal.sqrMagnitude > 0.5f && gaze.sqrMagnitude > 0.5f
				&& Vector3.Dot(normal.normalized, gaze.normalized) >= -0.00001f;

		public static bool IsSafeContactTarget(Vector3 resolvedPalm, Vector3 target, Vector3 normal,
			Vector3 intent, bool wall, float normalTolerance = 0f)
		{
			Vector3 bodyStep = resolvedPalm - target;
			if (intent.sqrMagnitude < 0.0001f)
			{
				// A zero sweep does not reacquire native contact. Idle support may enter
				// by ONLY the bounded cast tolerance, with no tangential propulsion.
				float inward = Vector3.Dot(bodyStep, normal.normalized);
				return inward >= -0.00001f && inward <= normalTolerance + 0.00001f
					&& Vector3.ProjectOnPlane(bodyStep, normal).sqrMagnitude <= 0.0000000001f;
			}
			if (wall)
			{
				if (Vector3.Dot(bodyStep, normal.normalized) > normalTolerance + 0.00001f) return false;
				// Judge direction on the contact plane, excluding the bounded cast-entry tolerance.
				bodyStep = Vector3.ProjectOnPlane(bodyStep, normal);
				Vector3 wallIntent = Vector3.ProjectOnPlane(intent, normal);
				if (wallIntent.sqrMagnitude > 0.0001f)
					return Vector3.Dot(bodyStep, wallIntent.normalized) >= -0.00001f;
			}
			if (intent.sqrMagnitude < 0.0001f && bodyStep.sqrMagnitude > 0.0000000001f) return false;
			if (Vector3.Dot(bodyStep, intent.normalized) < -0.00001f) return false;
			if (!wall && !IsGazeAligned(bodyStep, intent))
			{
				// Exclude ONLY the bounded normal cast-entry tolerance and dominant-hand lateral scoop, never a backward or upward-bouncing kick.
				float entry = Vector3.Dot(bodyStep, normal.normalized);
				Vector3 tangentStep = Vector3.ProjectOnPlane(bodyStep, normal);
				Vector3 tangentIntent = Vector3.ProjectOnPlane(intent, normal);
				if (entry < 0f || entry > normalTolerance + 0.002f
					|| tangentIntent.sqrMagnitude < 0.0001f
					|| Vector3.Dot(tangentStep.normalized, tangentIntent.normalized) < 0.78f) return false;
			}
			Vector3 horizontalNormal = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
			// Holding/scaling never commands a horizontal kick away from the support.
			if (!wall && intent.sqrMagnitude < 0.0001f && Vector3.Dot(bodyStep, horizontalNormal) > 0.00001f) return false;
			return true;
		}

		public static Vector3 BranchPushTarget(Vector3 resolvedPalm, Vector3 surfacePoint, Vector3 normal,
			Vector3 launch, float deltaTime)
		{
			Vector3 n = normal.normalized;
			return resolvedPalm + Vector3.ProjectOnPlane(surfacePoint - resolvedPalm, n)
				- n * Mathf.Max(0f, Vector3.Dot(launch, n)) * Mathf.Clamp(deltaTime, 0f, 0.04f);
		}

		public static Vector3 CatchApproach(Vector3 from, Vector3 surfacePoint, float reach)
			=> surfacePoint + (from - surfacePoint).normalized * Mathf.Max(0f, reach) * 0.65f;

		public static Vector3 CommittedTarget(Vector3 locked, Vector3 proposed)
			=> locked != Vector3.zero ? locked : proposed;

		// ── LOBBY TRACKING, PREDICTION, CHASE/TAG FLICK, EVASION, CHILL SPOT & CUT-OFF PREDICTION ──

		/// <summary>Predicts a remote player's future position using current velocity and acceleration, damped against sudden jitter.</summary>
		public static Vector3 PredictPlayerFuturePosition(Vector3 position, Vector3 velocity, Vector3 acceleration, float leadTime)
		{
			float t = Mathf.Clamp(leadTime, 0f, 1.5f);
			Vector3 clampedVel = Vector3.ClampMagnitude(velocity, 16f);
			Vector3 clampedAcc = Vector3.ClampMagnitude(acceleration, 18f);
			return position + clampedVel * t + clampedAcc * (0.25f * t * t);
		}

		/// <summary>Detects whether a remote hand stroke is actively hitting/pushing off a surface (downward/backward relative to player travel).</summary>
		public static bool IsPlayerHandHitting(Vector3 handVelocity, Vector3 bodyVelocity, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 relHandVel = handVelocity - bodyVelocity;
			return relHandVel.magnitude >= 2.2f * scale && (relHandVel.y <= -0.8f * scale || Vector3.Dot(relHandVel, bodyVelocity) < -0.5f * scale * scale);
		}

		/// <summary>Determines if a tagged player is actively chasing our position based on distance, closing speed, and heading alignment.</summary>
		public static bool IsBeingChased(Vector3 myPos, Vector3 myVel, Vector3 threatPos, Vector3 threatVel, Vector3 threatLook, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 toMe = myPos - threatPos;
			float dist = toMe.magnitude;
			if (dist > 18f * scale) return false;
			if (dist <= 5.5f * scale) return true;
			Vector3 dirToMe = toMe / Mathf.Max(0.001f, dist);
			float closingSpeed = Vector3.Dot(threatVel - myVel * 0.35f, dirToMe);
			float velAlign = threatVel.sqrMagnitude > 0.25f ? Vector3.Dot(threatVel.normalized, dirToMe) : 0f;
			float lookAlign = threatLook.sqrMagnitude > 0.25f ? Vector3.Dot(threatLook.normalized, dirToMe) : 0f;
			return closingSpeed > 1.2f * scale || (velAlign > 0.55f && threatVel.magnitude > 1.8f * scale) || (dist < 10f * scale && lookAlign > 0.65f);
		}

		/// <summary>Detects a multi-tagger cut-off pinch where one chaser trails behind while a second chaser moves to intercept our predicted path ahead, returning the best escape heading.</summary>
		public static bool TryDetectCutOffPinch(Vector3 myPos, Vector3 myVel, Vector3 chaserA_Pos, Vector3 chaserA_Vel,
			Vector3 chaserB_Pos, Vector3 chaserB_Vel, float scale, out Vector3 escapeDirection)
		{
			escapeDirection = Vector3.zero;
			if (scale <= 0.01f) scale = 1f;
			Vector3 myFuture = PredictPlayerFuturePosition(myPos, myVel, Vector3.zero, 0.55f);
			Vector3 aFuture = PredictPlayerFuturePosition(chaserA_Pos, chaserA_Vel, Vector3.zero, 0.55f);
			Vector3 bFuture = PredictPlayerFuturePosition(chaserB_Pos, chaserB_Vel, Vector3.zero, 0.55f);

			Vector3 fromA = myPos - chaserA_Pos;
			Vector3 fromB = myPos - chaserB_Pos;
			if (fromA.magnitude > 18f * scale || fromB.magnitude > 18f * scale) return false;

			Vector3 travelDir = myVel.sqrMagnitude > 0.25f ? myVel.normalized : fromA.normalized;
			// Check if one is trailing behind/chasing and the other is cutting off ahead or flanking at a pincer angle
			float dotA = Vector3.Dot((chaserA_Pos - myPos).normalized, travelDir);
			float dotB = Vector3.Dot((chaserB_Pos - myPos).normalized, travelDir);
			float pincerAngle = Vector3.Dot(fromA.normalized, fromB.normalized);
			bool bIntercepting = Vector3.Distance(bFuture, myFuture) < Vector3.Distance(chaserB_Pos, myPos) - 0.3f * scale && dotB > -0.15f;
			bool aIntercepting = Vector3.Distance(aFuture, myFuture) < Vector3.Distance(chaserA_Pos, myPos) - 0.3f * scale && dotA > -0.15f;

			if (!bIntercepting && !aIntercepting && pincerAngle > 0.35f) return false;

			// Compute escape direction: perpendicular/away from both predicted intercept vectors with strong upward canopy bias
			Vector3 threatSum = (myFuture - aFuture).normalized * (1f / Mathf.Max(0.8f, Vector3.Distance(myFuture, aFuture) / scale))
				+ (myFuture - bFuture).normalized * (1f / Mathf.Max(0.8f, Vector3.Distance(myFuture, bFuture) / scale));
			Vector3 crossEscape = Vector3.Cross(Vector3.up, (bFuture - aFuture).normalized);
			if (Vector3.Dot(crossEscape, threatSum) < 0f) crossEscape = -crossEscape;
			Vector3 combined = (threatSum.normalized * 0.65f + crossEscape * 0.55f + Vector3.up * 0.45f).normalized;
			escapeDirection = combined.sqrMagnitude > 0.01f ? combined : Vector3.up;
			return true;
		}

		/// <summary>Scores a candidate branch/perch as a safe "chill spot" when not actively chased (prefers high canopy elevation and distance from threats).</summary>
		public static float ChillSpotScore(Vector3 myPos, Vector3 candidateBranch, Vector3 nearestThreatPos, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 delta = candidateBranch - myPos;
			float dist = delta.magnitude / scale;
			if (dist < 0.4f || dist > 11f) return float.NegativeInfinity;
			float heightGain = delta.y / scale;
			float threatDist = nearestThreatPos != Vector3.zero
				? Vector3.Distance(candidateBranch, nearestThreatPos) / scale
				: 15f;
			return heightGain * 3.2f + Mathf.Min(threatDist, 22f) * 1.4f - Mathf.Abs(dist - 3.5f) * 0.65f;
		}

		/// <summary>Computes a one-arm tag flick target within legal arm reach to tag/flick a nearby survivor without affecting the supporting locomotion hand.</summary>
		public static bool TryComputeTagFlick(Vector3 headPos, Vector3 headRight, Vector3 targetPos, Vector3 targetVel,
			float reachRight, float reachLeft, float cycle, float scale, out bool useRightArm, out Vector3 flickWorldPos, out Vector3 flickAimDir)
		{
			useRightArm = true;
			flickWorldPos = headPos;
			flickAimDir = Vector3.forward;
			if (scale <= 0.01f) scale = 1f;
			Vector3 predictedTarget = PredictPlayerFuturePosition(targetPos, targetVel, Vector3.zero, 0.09f);
			Vector3 toTarget = predictedTarget - headPos;
			float dist = toTarget.magnitude;
			useRightArm = Vector3.Dot(toTarget, headRight) >= 0f;
			float maxReach = useRightArm ? reachRight : reachLeft;
			// Reach out to flick when within extended tag range (arm reach + tag sphere radius margin)
			if (dist > maxReach + 0.68f * scale || dist < 0.02f) return false;
			Vector3 dir = toTarget / dist;
			// Rapid wrist flick extension pulse (reaches out to max reach toward predicted torso/head and snaps)
			float pulse = Mathf.Sin(Mathf.Repeat(cycle, 1f) * Mathf.PI);
			float ext = Mathf.Min(dist, maxReach * Mathf.Lerp(0.84f, 0.99f, pulse));
			flickWorldPos = headPos + dir * ext;
			flickAimDir = dir;
			return true;
		}

		// ── UNKNOWN'S DC BRANCH MOD: HIT-OFF -> THRESHOLD -> EXTEND OUT -> FREEZE -> SMOOTH RETURN -> RE-DC ──

		public enum DcBranchPhase
		{
			Idle = 0,
			Extending = 1,
			Frozen = 2,
			Returning = 3
		}

		/// <summary>Checks whether a hand is within the rear cone behind the player's horizontal forward heading (Unknown's DC Branch Mod logic).</summary>
		public static bool IsHandInDcRearCone(Vector3 handPos, Vector3 headPos, Vector3 forward, float rearAngleDegrees)
		{
			Vector3 flatFwd = new Vector3(forward.x, 0f, forward.z);
			if (flatFwd.sqrMagnitude < 0.0001f) return false;
			flatFwd.Normalize();
			Vector3 toHand = handPos - headPos;
			toHand.y = 0f;
			if (toHand.sqrMagnitude < 0.0001f) return false;
			toHand.Normalize();
			float angle = Vector3.Angle(-flatFwd, toHand);
			return angle <= Mathf.Clamp(rearAngleDegrees, 10f, 180f) * 0.5f;
		}

		/// <summary>Computes the rig-local DC drift lock target when a hand hits off a branch and crosses the speed/acceleration threshold, aligned with the opposite of the branch hit/launch direction so DC branching controllably propels the player fast in the exact direction they are hitting the branch instead of drifting randomly.</summary>
		public static bool TryComputeDcBranchDriftTarget(Vector3 handPos, Vector3 headPos, Vector3 rigPos,
			Vector3 handVelocity, Vector3 handAcceleration, float speedThreshold, bool useAcceleration,
			float accelerationThreshold, float driftIntensity, float maxArmReach, float scale, out Vector3 rigLocalTarget,
			Vector3 branchHitTravelDir = default)
		{
			rigLocalTarget = handPos - rigPos;
			if (scale <= 0.01f) scale = 1f;
			if (handVelocity.magnitude < Mathf.Max(0.2f, speedThreshold) * scale) return false;
			if (useAcceleration && handAcceleration.magnitude < Mathf.Max(0f, accelerationThreshold) * scale) return false;
			Vector3 fromHead = handPos - headPos;
			if (fromHead.sqrMagnitude < 0.0001f)
				fromHead = handVelocity.sqrMagnitude > 0.0001f ? handVelocity.normalized * (0.25f * scale) : Vector3.back * (0.25f * scale);
			// Direct the DC extension opposite the desired branch launch/hit direction so the hand
			// whips back along the exact hit line and launches the player fast in the hit direction,
			// never in a random direction!
			Vector3 dir;
			if (branchHitTravelDir.sqrMagnitude > 0.01f)
			{
				Vector3 hitPushBack = -branchHitTravelDir.normalized;
				dir = (hitPushBack * 0.82f + fromHead.normalized * 0.18f).normalized;
			}
			else
			{
				dir = fromHead.normalized;
				if (handVelocity.sqrMagnitude > 0.04f)
					dir = (dir * 0.45f + handVelocity.normalized * 0.55f).normalized;
			}
			if (dir.sqrMagnitude < 0.001f) dir = Vector3.back;
			Vector3 driftedFromHead = fromHead + dir * (Mathf.Clamp(driftIntensity, 0.4f, 4f) * scale);
			// Stay inside a shoulder-friendly extension. 0.94 of max reach puts the elbow at full
			// lock and reads as a dislocated arm; 0.88 keeps a powerful swing within legal reach.
			float legalCap = Mathf.Max(0.3f * scale, maxArmReach * 0.88f);
			if (driftedFromHead.magnitude > legalCap)
				driftedFromHead = dir * legalCap;
			// Never drive the hand overhead during a drift: that is the one direction a bent human
			// arm cannot take without shrugging, and it is what looked impossible in-headset.
			float maxRise = 0.10f * scale;
			if (driftedFromHead.y > maxRise) driftedFromHead.y = maxRise;
			rigLocalTarget = driftedFromHead + (headPos - rigPos);
			return true;
		}

		/// <summary>Evaluates the smooth, human-looking DC Branch cycle for a controllerTransform: extends out smoothly when threshold is hit, freezes at the extended pose, smoothly returns to the natural arm pose, and is then ready to DC again.</summary>
		public static Vector3 EvaluateDcBranchCyclePose(float elapsedSinceTrigger, float extendDuration, float freezeDuration,
			float returnDuration, Vector3 startWorldPos, Vector3 extendedWorldPos, Vector3 currentNaturalWorldPos,
			Vector3 headPos, float maxArmReach, out DcBranchPhase phase)
		{
			float extDur = Mathf.Max(0.025f, extendDuration);
			float frzDur = Mathf.Max(0.02f, freezeDuration);
			float retDur = Mathf.Max(0.04f, returnDuration);
			float legalReach = Mathf.Max(0.1f, maxArmReach * 0.94f);
			Vector3 clampedExtended = ClampReach(extendedWorldPos, headPos, legalReach);
			Vector3 clampedStart = ClampReach(startWorldPos, headPos, legalReach);
			Vector3 clampedNatural = ClampReach(currentNaturalWorldPos, headPos, legalReach);

			if (elapsedSinceTrigger < 0f)
			{
				phase = DcBranchPhase.Idle;
				return clampedNatural;
			}
			if (elapsedSinceTrigger < extDur)
			{
				phase = DcBranchPhase.Extending;
				float t = MinimumJerk(Mathf.Clamp01(elapsedSinceTrigger / extDur));
				return ClampReach(Vector3.Lerp(clampedStart, clampedExtended, t), headPos, legalReach);
			}
			if (elapsedSinceTrigger < extDur + frzDur)
			{
				phase = DcBranchPhase.Frozen;
				return clampedExtended;
			}
			if (elapsedSinceTrigger < extDur + frzDur + retDur)
			{
				phase = DcBranchPhase.Returning;
				float t = MinimumJerk(Mathf.Clamp01((elapsedSinceTrigger - extDur - frzDur) / retDur));
				return ClampReach(Vector3.Lerp(clampedExtended, clampedNatural, t), headPos, legalReach);
			}
			phase = DcBranchPhase.Idle;
			return clampedNatural;
		}

		/// <summary>Applies critically-damped human smoothing to controllerTransform positions and rotations so DC transitions and returns never look robotic or jittery.</summary>
		public static Vector3 SmoothHumanControllerPosition(Vector3 currentPos, Vector3 targetPos, Vector3 headPos, float maxArmReach, float smoothingRate, float dt)
		{
			float clampedDt = Mathf.Clamp(dt, 0.001f, 0.05f);
			float alpha = 1f - Mathf.Exp(-Mathf.Clamp(smoothingRate, 4f, 40f) * clampedDt);
			Vector3 blended = Vector3.Lerp(currentPos, targetPos, alpha);
			return ClampReach(blended, headPos, Mathf.Max(0.1f, maxArmReach));
		}

		// ── BIOMECHANICAL HUMAN REALISM ENGINE (FLASH-HOGAN MINIMUM JERK, 2ND-ORDER MUSCLE SPRING-DAMPER, WRIST SUPINATION, MICRO-TREMOR, SHOULDER IK ARC) ──

		/// <summary>Master switch for anatomical wrist pronation/supination and follow-through rotation.</summary>
		public static bool HumanWristBiomechanics = true;

		/// <summary>Scales physiological tremor, cadence variance and limb-inertia flavour. 0 = clinical/synthetic, 1 = natural human.</summary>
		public static float HumanMotionVariance = 1f;

		/// <summary>Flash &amp; Hogan (1985) 5th-order minimum-jerk polynomial (10t^3 - 15t^4 + 6t^5) with zero velocity and zero acceleration at endpoints, matching real human motor cortex trajectories.</summary>
		public static float MinimumJerk(float t)
		{
			float u = Mathf.Clamp01(t);
			return u * u * u * (10f + u * (-15f + 6f * u));
		}

		/// <summary>Critically damped 2nd-order spring-damper solver that models real human arm mass and tendon elasticity, eliminating infinite acceleration spikes at direction reversals.</summary>
		public static Vector3 StepHumanMuscleSpring(Vector3 currentPos, ref Vector3 currentVel, Vector3 targetPos,
			Vector3 headPos, float maxArmReach, float omega, float dt)
		{
			float h = Mathf.Clamp(dt, 0.001f, 0.05f);
			float w = Mathf.Clamp(omega, 6f, 48f);
			float exp = Mathf.Exp(-w * h);
			Vector3 delta = currentPos - targetPos;
			Vector3 temp = currentVel + w * delta;
			Vector3 nextPos = targetPos + (delta + temp * h) * exp;
			currentVel = (currentVel - temp * (w * h)) * exp;
			float reach = Mathf.Max(0.1f, maxArmReach);
			Vector3 fromHead = nextPos - headPos;
			if (fromHead.magnitude > reach)
			{
				nextPos = headPos + fromHead.normalized * reach;
			}
			return nextPos;
		}

		/// <summary>Adds non-repeating multi-frequency physiological micro-tremor (7-11 Hz motor unit firing + 1.8 Hz postural sway) and subtle stride cadence variance so two strokes are never mathematically identical.</summary>
		public static Vector3 HumanPhysiologicalTremorOffset(float time, bool isRight, float intensity, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			float amp = Mathf.Clamp(intensity, 0f, 2f) * 0.0028f * scale;
			float phase = isRight ? 0f : 2.094395f;
			float x = Mathf.Sin(time * 47.12f + phase) * 0.55f + Mathf.Sin(time * 11.31f + phase * 1.7f) * 0.45f;
			float y = Mathf.Cos(time * 53.41f + phase * 0.8f) * 0.50f + Mathf.Sin(time * 8.79f + phase * 2.3f) * 0.50f;
			float z = Mathf.Sin(time * 61.26f + phase * 1.3f) * 0.55f + Mathf.Cos(time * 14.45f + phase * 0.5f) * 0.45f;
			return new Vector3(x * amp, y * amp, z * amp);
		}

		/// <summary>Modulates stride cadence with a subtle natural human rhythm variance (+/- 3.5%) so footsteps and wall slaps don't fire at a robotic crystal-oscillator interval.</summary>
		public static float HumanCadenceModulation(float baseCadence, float time, float variance = 1f)
		{
			float mod = 1f + (Mathf.Sin(time * 1.93f) * 0.022f + Mathf.Sin(time * 4.67f + 1.1f) * 0.014f) * Mathf.Clamp(variance, 0f, 2f);
			return Mathf.Max(0.1f, baseCadence * mod);
		}

		/// <summary>Applies natural human shoulder-to-elbow arc curvature so the hand bows slightly outward around the ribcage/shoulder joint instead of slicing along a robotic straight line through the chest.</summary>
		public static Vector3 ApplyShoulderElbowArc(Vector3 worldPalm, Vector3 headPos, Vector3 forward, Vector3 right,
			bool isRight, float maxArmReach, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			float sideSign = isRight ? 1f : -1f;
			Vector3 shoulder = headPos + right * (sideSign * 0.16f * scale) - Vector3.up * (0.16f * scale);
			Vector3 fromShoulder = worldPalm - shoulder;
			float dist = fromShoulder.magnitude;
			float maxShoulderSpan = Mathf.Max(0.2f * scale, maxArmReach * 0.90f);
			// A real elbow only bows outward while the palm is on that arm's side of the body's
			// MIDLINE. Bowing a hand that has already crossed over produces the "broken shoulder"
			// poses: the bow pushes it further across instead of around the ribs. Measuring against
			// the shoulder instead wrongly suppressed the bow for a hand hanging straight below it.
			float midlineSide = Vector3.Dot(worldPalm - headPos, right * sideSign);
			if (midlineSide < 0.02f * scale) return ClampReach(worldPalm, headPos, maxArmReach);
			float midFactor = Mathf.Sin(Mathf.Clamp01(dist / maxShoulderSpan) * Mathf.PI);
			Vector3 adjusted = worldPalm + right * (sideSign * 0.016f * scale * midFactor);
			Vector3 bowed = ClampReach(adjusted, headPos, maxArmReach);
			// The cosmetic bow must not become extra reach. If the outward offset left the palm
			// further from the head than it already was, pull it back along its own direction so
			// the elbow bend stays a shape change rather than a longer arm.
			float originalDistance = (worldPalm - headPos).magnitude;
			Vector3 fromHead = bowed - headPos;
			if (fromHead.magnitude > originalDistance)
				bowed = headPos + fromHead.normalized * originalDistance;
			return bowed;
		}

		/// <summary>True when two wall normals face each other across a corridor a monkey can actually climb (the double-wall / elevator / spider geometry). Faces may splay up to about 20 degrees and the gap may be anything from a palm's width to a wide lobby corridor: a too-tight test is what let real double walls fall through to single-wall scaling.</summary>
		public static bool IsDoubleWallCorridor(Vector3 leftNormal, Vector3 rightNormal, float corridorWidth, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			if (leftNormal.sqrMagnitude < 0.25f || rightNormal.sqrMagnitude < 0.25f) return false;
			Vector3 l = leftNormal.normalized;
			Vector3 r = rightNormal.normalized;
			if (Mathf.Abs(l.y) >= 0.66f || Mathf.Abs(r.y) >= 0.66f) return false;
			// Slightly splayed faces (rock corridors, tapered gaps) still count as double walls.
			if (Vector3.Dot(l, r) > -0.22f) return false;
			return corridorWidth >= 0.25f * scale && corridorWidth <= 4.60f * scale;
		}

		/// <summary>Checks whether a world position is near any known Double Wall Offset entry, returning the matching left/right opposing wall pair indices and corridor axis so double walls are immediately recognized instead of falling through to single-wall scaling.</summary>
		public static bool TryMatchDoubleWallOffsets(Vector3 position, Vector3[] doubleWallOffsets, Vector3[] doubleWallNormals,
			float detectionRadius, float scale, out int wallIndexA, out int wallIndexB, out Vector3 pointA, out Vector3 normalA,
			out Vector3 pointB, out Vector3 normalB)
		{
			wallIndexA = -1;
			wallIndexB = -1;
			pointA = Vector3.zero;
			normalA = Vector3.forward;
			pointB = Vector3.zero;
			normalB = Vector3.back;
			if (doubleWallOffsets == null || doubleWallNormals == null || doubleWallOffsets.Length < 2
				|| doubleWallNormals.Length < doubleWallOffsets.Length) return false;
			if (scale <= 0.01f) scale = 1f;
			float maxRadius = Mathf.Max(4.2f, detectionRadius) * scale;
			float bestScore = float.PositiveInfinity;
			for (int i = 0; i < doubleWallOffsets.Length; i++)
			{
				Vector3 pA = doubleWallOffsets[i];
				Vector3 nA = doubleWallNormals[i];
				if (Mathf.Abs(position.y - pA.y) > 4.2f * scale) continue;
				for (int j = i + 1; j < doubleWallOffsets.Length; j++)
				{
					Vector3 pB = doubleWallOffsets[j];
					Vector3 nB = doubleWallNormals[j];
					if (Mathf.Abs(pA.y - pB.y) > 2.5f * scale) continue;
					if (Vector3.Dot(nA.normalized, nB.normalized) > -0.35f) continue;
					float pairWidth = Vector2.Distance(new Vector2(pA.x, pA.z), new Vector2(pB.x, pB.z));
					if (pairWidth < 0.25f * scale || pairWidth > 9.0f * scale) continue;
					Vector3 mid = (pA + pB) * 0.5f;
					float horizDist = Vector2.Distance(new Vector2(position.x, position.z), new Vector2(mid.x, mid.z));
					if (horizDist > maxRadius) continue;
					float score = horizDist + Mathf.Abs(position.y - mid.y) * 0.35f;
					if (score >= bestScore) continue;
					bestScore = score;
					wallIndexA = i;
					wallIndexB = j;
					pointA = new Vector3(pA.x, Mathf.Clamp(position.y, pA.y - 2.0f * scale, pA.y + 2.0f * scale), pA.z);
					normalA = nA.normalized;
					pointB = new Vector3(pB.x, Mathf.Clamp(position.y, pB.y - 2.0f * scale, pB.y + 2.0f * scale), pB.z);
					normalB = nB.normalized;
				}
			}
			return wallIndexA >= 0 && wallIndexB >= 0;
		}

		/// <summary>Time until this flight first enters a catch window on the palm, or -1 when it never does. Used to stop an arm from extending toward a limb the body is not about to arrive at.</summary>
		public static float FirstCatchTime(Vector3 head, Vector3 velocity, Vector3 gravity, Vector3 palm,
			Vector3 normal, float reach, float radius)
		{
			for (float t = 0f; t <= 1.4f; t += 0.02f)
				if (IsCatchWindow(PredictPosition(head, velocity, gravity, t), palm, normal, reach, radius)) return t;
			return -1f;
		}

		/// <summary>True when a receiving palm should already be leaving the body: the catch is imminent, and the hand can physically travel to the staging point before it.</summary>
		public static bool ShouldStageCatchHand(float catchTime, float stagingDistance, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			if (catchTime < 0f || catchTime > 0.38f) return false;
			// Staged reach travels at about 9.2 m/s; leave a frame of margin for the solver.
			float handTravel = 9.2f * scale * Mathf.Max(0f, catchTime - 0.02f);
			return stagingDistance <= handTravel + 0.16f * scale;
		}

		/// <summary>True only when the current flight actually intersects a catch window on that branch, so a far/high limb is never reached for and abandoned.</summary>
		public static bool TryPlanAirborneBranchReach(Vector3 head, Vector3 velocity, Vector3 gravity, Vector3 branchPoint,
			float reach, float radius, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			if (branchPoint == Vector3.zero || reach <= 0.01f) return false;
			Vector3 toBranch = branchPoint - head;
			if (toBranch.magnitude > reach * 1.85f + 0.55f * scale) return false;
			Vector3 normal = toBranch.sqrMagnitude > 0.0001f ? -toBranch.normalized : Vector3.up;
			for (float t = 0.04f; t <= 0.85f; t += 0.03f)
			{
				if (IsCatchWindow(PredictPosition(head, velocity, gravity, t), branchPoint, normal, reach, radius)) return true;
			}
			return false;
		}

		/// <summary>Forearm pronation/supination angle in degrees: palms roll flat into the surface on the strike, then whip over through the release and settle back in recovery. Mirrored per hand.</summary>
		public static float HumanWristRollDegrees(float strokePhase, bool isRight, bool isContacting)
		{
			bool varied = HumanBranchMotion.WristVariationEnabled;
			float p = Mathf.Repeat(strokePhase - (varied ? HumanBranchMotion.WristLagCycles : 0f), 1f);
			float sideSign = isRight ? 1f : -1f;
			float roll;
			if (isContacting || p < PushEnd)
				roll = sideSign * Mathf.Lerp(4f, -3f, MinimumJerk(Mathf.Clamp01(p / PushEnd)));
			else
			{
				float recT = MinimumJerk(Mathf.Clamp01((p - PushEnd) / (1f - PushEnd)));
				roll = sideSign * (Mathf.Sin(recT * Mathf.PI) * 15f);
			}
			if (!varied) return roll;
			roll *= HumanBranchMotion.WristAmplitude;
			float phase = HumanBranchMotion.Unit(HumanBranchMotion.ActiveSeed, isRight ? 41 : 42) * Mathf.PI * 2f;
			float t = strokePhase * 0.24f;
			roll += HumanBranchMotion.WristTremorDegrees * Mathf.Sin(t * 2f * Mathf.PI * 9f + phase)
				+ HumanBranchMotion.WristBreathingDegrees * Mathf.Sin(t * 2f * Mathf.PI * 0.8f + phase * 0.5f);
			return Mathf.Clamp(roll, -20f, 20f);
		}

		/// <summary>Wrist pitch in degrees: presses into the push direction on contact, then flips into an extended follow-through as the hand leaves the surface.</summary>
		public static float HumanWristPitchDegrees(float strokePhase, bool isContacting)
		{
			bool varied = HumanBranchMotion.WristVariationEnabled;
			float p = Mathf.Repeat(strokePhase - (varied ? HumanBranchMotion.WristLagCycles : 0f), 1f);
			float pitch;
			if (isContacting || p < PushEnd)
				pitch = Mathf.Lerp(-8f, 14f, MinimumJerk(Mathf.Clamp01(p / PushEnd)));
			else
			{
				float recT = MinimumJerk(Mathf.Clamp01((p - PushEnd) / (1f - PushEnd)));
				pitch = Mathf.Lerp(14f, -8f, recT) + Mathf.Sin(recT * Mathf.PI) * 11f;
			}
			if (!varied) return pitch;
			pitch *= HumanBranchMotion.WristAmplitude;
			float phase = HumanBranchMotion.Unit(HumanBranchMotion.ActiveSeed, 43) * Mathf.PI * 2f;
			pitch += HumanBranchMotion.WristTremorDegrees * 0.6f * Mathf.Sin(strokePhase * 0.24f * 2f * Mathf.PI * 9f + phase);
			return Mathf.Clamp(pitch, -12f, 18f);
		}

		/// <summary>Computes anatomically natural wrist rotation with pronation on surface strike, follow-through wrist whip on release, and slight supination during recovery.</summary>
		public static Quaternion HumanBiomechanicalWristRotation(Vector3 travelDir, Vector3 surfaceNormal,
			bool isRight, float strokePhase, bool isContacting)
		{
			Vector3 n = surfaceNormal.sqrMagnitude > 0.01f ? surfaceNormal.normalized : Vector3.up;
			Vector3 tangent = Vector3.ProjectOnPlane(travelDir, n).normalized;
			if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(n, Vector3.right).normalized;
			if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(n, Vector3.up).normalized;
			Quaternion baseSurfaceRot = Quaternion.LookRotation(tangent, n);
			return baseSurfaceRot * Quaternion.Euler(HumanWristPitchDegrees(strokePhase, isContacting), 0f,
				HumanWristRollDegrees(strokePhase, isRight, isContacting));
		}

		/// <summary>Computes natural athletic mid-air branching arm posture modeled on real human Gorilla Tag gameplay: arms stay wide, loose, and active between branch hits (never tucked in a stiff idle chest pose), dynamically tracking gaze pitch and flight velocity.</summary>
		public static Vector3 HumanAirborneCounterBalancePose(Vector3 headPos, Vector3 forward, Vector3 right, Vector3 up,
			Vector3 bodyVelocity, bool isRight, float time, float maxReach, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			float sideSign = isRight ? 1f : -1f;
			Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
			if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
			else flatFwd.Normalize();
			Vector3 flatRight = Vector3.ProjectOnPlane(right, Vector3.up);
			if (flatRight.sqrMagnitude < 0.01f) flatRight = Vector3.right;
			else flatRight.Normalize();
			// Asymmetric human flow: arms open wide at the sides/front (like videoplayback.mp4),
			// pitching naturally with look direction and flight arc so they never look idle or frozen.
			float phase = time * 4.2f + (isRight ? 0f : 2.35f);
			float lookLift = Mathf.Clamp(forward.y * 0.24f, -0.14f, 0.22f);
			Vector3 clampedVel = Vector3.ClampMagnitude(bodyVelocity, 12f * scale);
			float velSpread = Mathf.Clamp(clampedVel.magnitude / (10f * scale), 0f, 1f);
			float lateralOut = (0.34f + velSpread * 0.10f) * scale;
			float forwardOut = (0.36f + Mathf.Sin(phase) * 0.08f) * scale;
			float verticalBase = (-0.18f + lookLift + Mathf.Clamp(-clampedVel.y * 0.024f, -0.10f, 0.14f)) * scale;
			Vector3 baseAthletic = headPos
				+ flatFwd * forwardOut
				+ flatRight * (sideSign * lateralOut)
				+ Vector3.up * verticalBase;
			Vector3 inertiaTrail = -clampedVel * 0.016f;
			float swayX = Mathf.Sin(phase * 0.85f) * 0.045f * scale;
			float swayY = Mathf.Cos(phase * 0.70f) * 0.042f * scale;
			Vector3 total = baseAthletic + inertiaTrail + flatRight * (sideSign * swayX) + Vector3.up * swayY;
			return ClampReach(total, headPos, Mathf.Max(0.28f * scale, maxReach * 0.82f));
		}

		/// <summary>Computes a smooth, natural bent-elbow in-view arm reach and swing trajectory toward an upcoming branch in the player's FOV, keeping the inactive arm relaxed at the side instead of stiffly extending both arms.</summary>
		public static Vector3 SmoothBranchSwingPose(Vector3 headPos, Vector3 forward, Vector3 right, Vector3 up,
			Vector3 branchPoint, bool isRight, bool isActiveHand, float approachFactor, float maxReach, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			float sideSign = isRight ? 1f : -1f;
			if (!isActiveHand)
			{
				// Wide athletic ready pose (never tucked stiffly idle at chest) so the free arm flows into the next branch
				Vector3 athleticReady = headPos
					+ forward * (0.34f * scale)
					+ right * (sideSign * 0.32f * scale)
					- up * (0.20f * scale);
				return ClampReach(athleticReady, headPos, maxReach * 0.74f);
			}
			// Smoothly arc from a natural bent-elbow ready pose in front of the chest/view out toward the branch
			float t = Ease(Mathf.Clamp01(approachFactor));
			Vector3 viewReady = headPos
				+ forward * (0.38f * scale)
				+ right * (sideSign * 0.14f * scale)
				- up * (0.20f * scale);
			Vector3 toBranch = branchPoint - headPos;
			float dist = toBranch.magnitude;
			Vector3 branchDir = dist > 0.001f ? toBranch / dist : forward;
			float reachAmt = Mathf.Min(dist, maxReach * Mathf.Lerp(0.55f, 0.84f, t));
			// Add a subtle upward human arc as the hand swings out in front of the view toward the branch
			float arcLift = Mathf.Sin(t * Mathf.PI) * 0.08f * scale;
			Vector3 reaching = headPos + branchDir * reachAmt + up * arcLift;
			Vector3 blended = Vector3.Lerp(viewReady, reaching, t);
			return ClampReach(blended, headPos, maxReach * 0.86f);
		}

		/// <summary>Computes a head-relative single-arm smooth reach and swing arc in the player's field of view toward an upcoming branch while keeping the trailing arm relaxed near the chest.</summary>
		public static Vector3 HumanAirborneBranchSwingPose(float phase, bool isActiveArm, bool isRightArm,
			Vector3 branchOffsetFromHead, Vector3 forward, Vector3 right, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 up = Vector3.up;
			float sideSign = isRightArm ? 1f : -1f;
			if (!isActiveArm)
			{
				Vector3 relaxed = forward * (0.26f * scale)
					+ right * (sideSign * 0.18f * scale)
					- up * (0.30f * scale);
				return ClampReach(relaxed, Vector3.zero, 0.52f * scale);
			}
			float p = Mathf.Clamp01(phase);
			Vector3 branchDir = branchOffsetFromHead.sqrMagnitude > 0.001f ? branchOffsetFromHead.normalized : forward;
			Vector3 inViewDir = (branchDir * 0.72f + forward * 0.28f).normalized;
			if (p < 0.65f)
			{
				float reachT = Ease(p / 0.65f);
				Vector3 startChest = forward * (0.32f * scale) + right * (sideSign * 0.14f * scale) - up * (0.22f * scale);
				Vector3 endBranch = inViewDir * (Mathf.Min(branchOffsetFromHead.magnitude, 0.76f * scale))
					+ right * (sideSign * 0.08f * scale)
					+ up * (Mathf.Sin(reachT * Mathf.PI) * 0.08f * scale - 0.06f * scale);
				return ClampReach(Vector3.Lerp(startChest, endBranch, reachT), Vector3.zero, 0.78f * scale);
			}
			else
			{
				float pullT = Ease((p - 0.65f) / 0.35f);
				Vector3 endBranch = inViewDir * (Mathf.Min(branchOffsetFromHead.magnitude, 0.76f * scale))
					+ right * (sideSign * 0.08f * scale) - up * (0.06f * scale);
				Vector3 sweptBack = -forward * (0.24f * scale) + right * (sideSign * 0.16f * scale) - up * (0.32f * scale);
				return ClampReach(Vector3.Lerp(endBranch, sweptBack, pullT), Vector3.zero, 0.78f * scale);
			}
		}

		/// <summary>Returns the anatomically appropriate hand side (true = right arm, false = left arm) for a target point relative to the player's head, so a branch to the right always uses the right arm and a branch to the left always uses the left arm.</summary>
		public static bool SelectBranchArmSide(Vector3 headPos, Vector3 headRight, Vector3 targetPoint, bool fallbackRight, float scale)
		{
			if (scale <= 0.01f) scale = 1f;
			Vector3 flatRight = Vector3.ProjectOnPlane(headRight, Vector3.up);
			if (flatRight.sqrMagnitude < 0.001f) flatRight = headRight.sqrMagnitude > 0.001f ? headRight.normalized : Vector3.right;
			else flatRight.Normalize();
			float lateral = Vector3.Dot(targetPoint - headPos, flatRight);
			if (lateral > 0.03f * scale) return true;
			if (lateral < -0.03f * scale) return false;
			return fallbackRight;
		}

		public static float Ease(float t) => MinimumJerk(t);
	}
}
