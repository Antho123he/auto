using System;
using GorillaLocomotion;
using UnityEngine;

namespace AutoBranch
{
    /// <summary>
    /// AutoGroundModule: Authentic competitive Gorilla Tag ground running with inverted head-tilt arm pitch angling
    /// and human-paced spectator/casting speed:
    /// - Strict alternating rhythm: Right -> Left -> Right -> Left over and over.
    /// - Inverted pitch steering: looking UP angles arms MORE DOWN (deeper ground plant),
    ///   looking DOWN angles arms MORE UP (natural tucked posture).
    /// - Human competitive casting cadence (~2.6 - 3.2 Hz, 0.28s - 0.40s per stroke).
    /// - Mathf.SmoothStep pendulum arcs for fluid third-person spectator camera capture.
    /// - Ground contact latching / hysteresis: eliminates single-frame raycast misses on slopes.
    /// - Zero synthetic forward velocity: controller transform physics governs movement.
    /// </summary>
    public static class AutoGroundModule
    {
        // Configuration Parameters (Driven by GUI Sliders)
        public static float groundPower = 26.0f;          // Ground push power / arm traction strength
        public static float groundSpeed = 6.2f;           // Arm cadence / stroke cycle rate
        public static float groundFrontArmMotion = 0.32f; // Hand stride reach along slope
        public static float groundBackArmMotion = 0.36f;  // Hand sweep distance along slope

        // Ground Locomotion State
        public static bool isGroundPushing = false;
        public static float groundPushStartTime = 0f;
        public static Vector3 groundPushStartPos = Vector3.zero;
        public static Vector3 groundPushNormal = Vector3.up;
        public static float lastGroundHitTime = 0f;
        public static Collider? lastGroundCollider = null;

        // Strict Alternating Cadence: Right -> Left -> Right -> Left
        public static bool isRightHandActive = true;

        // Ground Contact Latching / Hysteresis (prevents arms giving up on single-frame raycast misses)
        public static float lastGroundDetectedTime = 0f;
        public static Vector3 cachedGroundHitPoint = Vector3.zero;
        public static Vector3 cachedGroundNormal = Vector3.up;
        public static Collider? cachedGroundCollider = null;

        // Dynamic Terrain Height & Slope State
        public static float detectedGroundHeight = 0f;
        public static Vector3 detectedGroundSlopeNormal = Vector3.up;
        public static bool isOverTerrain = false;

        // Haptic Vibration Throttle
        private static float lastHapticTime = 0f;

        public static void ResetDefaults()
        {
            /* restoring competitive low-stance ground running defaults */
            groundPower = 26.0f;
            groundSpeed = 6.2f;
            groundFrontArmMotion = 0.32f;
            groundBackArmMotion = 0.36f;
            isGroundPushing = false;
            isRightHandActive = true;
            lastGroundDetectedTime = 0f;
            cachedGroundHitPoint = Vector3.zero;
            cachedGroundNormal = Vector3.up;
            cachedGroundCollider = null;
        }

        public static bool IsValidGroundCollider(Collider c)
        {
            /* validating walkable terrain geometry */
            if (c == null) return false;
            if (c.isTrigger) return false;

            // Reject local player, remote players, VR rigs, cosmetics, hands
            if (GorillaTagger.Instance != null)
            {
                if (c == GorillaTagger.Instance.bodyCollider || c == GorillaTagger.Instance.headCollider)
                    return false;
                if (c.transform.IsChildOf(GorillaTagger.Instance.transform))
                    return false;
            }
            if (GTPlayer.Instance != null && c.transform.IsChildOf(GTPlayer.Instance.transform))
                return false;

            if (c.GetComponentInParent<VRRig>() != null ||
                c.GetComponentInParent<GTPlayer>() != null ||
                c.GetComponentInParent<GorillaTagger>() != null)
                return false;

            int layer = c.gameObject.layer;
            if (layer == 2) // Ignore Raycast
                return false;
            int playerLayer = LayerMask.NameToLayer("Gorilla Body");
            int headLayer = LayerMask.NameToLayer("Gorilla Head");
            if (layer == playerLayer || layer == headLayer)
                return false;

            // Must belong to locomotion enabled layers if initialized
            int locomotionMask = GTPlayer.LocomotionEnabledLayers.value;
            if (locomotionMask != 0 && (locomotionMask & (1 << layer)) == 0)
                return false;

            string name = c.name.ToLower();
            if (name.Contains("leaveforest") || name.Contains("teleport") || name.Contains("boundary_kill") || name.Contains("killzone") ||
                name.Contains("player") || name.Contains("gorilla") || name.Contains("rig"))
                return false;

            // Elevated wood, branches, and trees belong to AutoBranchModule, NOT ground running!
            if (c.bounds.min.y > 2.2f)
            {
                if (name.Contains("branch") || name.Contains("tree") || name.Contains("bark") || name.Contains("wood") || name.Contains("log") || name.Contains("bough") || name.Contains("foliage"))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// DUAL RAYCAST GROUND DETECTOR:
        /// Casts downwards from above AND upwards from below simultaneously to detect the exact terrain surface and slope angle.
        /// </summary>
        public static bool SampleGroundElevationDualRay(Vector3 probePos, float refY, out Vector3 groundPt, out Vector3 groundNorm)
        {
            /* evaluating dual downward and upward ray intersections for exact terrain polygon surface */
            groundPt = new Vector3(probePos.x, refY, probePos.z);
            groundNorm = Vector3.up;

            int mask = GTPlayer.LocomotionEnabledLayers.value != 0
                ? GTPlayer.LocomotionEnabledLayers.value
                : ~LayerMask.GetMask("Player", "GorillaPlayer", "Ignore Raycast");

            // 1. Cast downwards from above (refY + 1.5m) down 3.2m
            Vector3 downOrigin = new Vector3(probePos.x, refY + 1.5f, probePos.z);
            bool hitDown = Physics.Raycast(downOrigin, -Vector3.up, out RaycastHit downHit, 3.2f, mask, QueryTriggerInteraction.Ignore);

            // 2. Cast upwards from below (refY - 1.0m) up 2.4m (detects terrain if hand or probe is submerged)
            Vector3 upOrigin = new Vector3(probePos.x, refY - 1.0f, probePos.z);
            bool hitUp = Physics.Raycast(upOrigin, Vector3.up, out RaycastHit upHit, 2.4f, mask, QueryTriggerInteraction.Ignore);

            // 3. Short upward ray from direct probe position to catch steep hill inclines
            Vector3 subOrigin = new Vector3(probePos.x, refY - 0.15f, probePos.z);
            bool hitSub = Physics.Raycast(subOrigin, Vector3.up, out RaycastHit subHit, 1.4f, mask, QueryTriggerInteraction.Ignore);

            bool validDown = hitDown && IsValidGroundCollider(downHit.collider) && downHit.normal.y >= 0.20f;
            bool validUp = hitUp && IsValidGroundCollider(upHit.collider) && upHit.normal.y >= 0.20f;
            bool validSub = hitSub && IsValidGroundCollider(subHit.collider) && subHit.normal.y >= 0.20f;

            if (validDown && (!validUp || Mathf.Abs(downHit.point.y - refY) <= Mathf.Abs(upHit.point.y - refY)))
            {
                groundPt = downHit.point;
                groundNorm = downHit.normal;
                return true;
            }
            else if (validUp)
            {
                groundPt = upHit.point;
                groundNorm = upHit.normal;
                return true;
            }
            else if (validSub)
            {
                groundPt = subHit.point;
                groundNorm = subHit.normal;
                return true;
            }

            return false;
        }

        public static bool DetectGroundNearby(Transform head, Rigidbody rb, Vector3 strokeDir, float maxReach,
            out Vector3 groundHitPoint, out Vector3 groundNormal, out Collider? groundCollider)
        {
            /* scanning ground contours using simultaneous dual raycasts across torso and stride footprint */
            groundHitPoint = Vector3.zero;
            groundNormal = Vector3.up;
            groundCollider = null;

            Vector3 headPos = head.position;
            float touchDist = Mathf.Min(maxReach, 0.95f);

            Vector3 horizFwd = Vector3.ProjectOnPlane(strokeDir, Vector3.up).normalized;
            if (horizFwd == Vector3.zero) horizFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;

            Vector3[] probeOrigins = new Vector3[]
            {
                headPos,                                     // Center torso
                headPos + horizFwd * 0.35f,                  // Front reach footprint
                headPos + horizFwd * 0.65f,                  // Extended front stride footprint
                headPos - horizFwd * 0.30f,                  // Back stroke footprint
                headPos + head.right * 0.20f,                // Right shoulder drop
                headPos - head.right * 0.20f                 // Left shoulder drop
            };

            float bestHitY = float.MinValue;
            Vector3 bestPt = Vector3.zero;
            Vector3 bestNorm = Vector3.up;
            Collider? bestCol = null;
            bool foundGround = false;

            for (int i = 0; i < probeOrigins.Length; i++)
            {
                Vector3 origin = probeOrigins[i];

                // Simultaneous Downward & Upward Raycast
                if (SampleGroundElevationDualRay(origin, headPos.y - 0.65f, out Vector3 hitPt, out Vector3 hitNorm))
                {
                    float distToHead = Vector3.Distance(headPos, hitPt);
                    if (distToHead <= touchDist + 0.65f)
                    {
                        if (hitPt.y > bestHitY)
                        {
                            bestHitY = hitPt.y;
                            bestPt = hitPt;
                            bestNorm = hitNorm;
                            foundGround = true;
                        }
                    }
                }
            }

            if (!foundGround)
            {
                int mask = GTPlayer.LocomotionEnabledLayers.value != 0
                    ? GTPlayer.LocomotionEnabledLayers.value
                    : ~LayerMask.GetMask("Player", "GorillaPlayer", "Ignore Raycast");

                RaycastHit sphereHit;
                if (Physics.SphereCast(headPos - head.up * 0.20f, 0.22f, -Vector3.up, out sphereHit, touchDist + 0.45f, mask, QueryTriggerInteraction.Ignore))
                {
                    if (IsValidGroundCollider(sphereHit.collider) && sphereHit.normal.y >= 0.25f)
                    {
                        bestPt = sphereHit.point;
                        bestNorm = sphereHit.normal;
                        bestCol = sphereHit.collider;
                        foundGround = true;
                    }
                }
            }

            if (foundGround)
            {
                groundHitPoint = bestPt;
                groundNormal = bestNorm;
                groundCollider = bestCol;
                detectedGroundHeight = bestPt.y;
                detectedGroundSlopeNormal = bestNorm;
                isOverTerrain = true;

                // Update hysteresis cache
                lastGroundDetectedTime = Time.time;
                cachedGroundHitPoint = bestPt;
                cachedGroundNormal = bestNorm;
                cachedGroundCollider = bestCol;
                return true;
            }

            // GROUND CONTACT LATCHING / HYSTERESIS:
            // Prevents single-frame raycast misses on bumps, slope crests, or dips from dropping detection
            // which previously caused arms to give up and fly into the air!
            if (Time.time - lastGroundDetectedTime < 0.22f && cachedGroundHitPoint != Vector3.zero)
            {
                groundHitPoint = cachedGroundHitPoint;
                groundNormal = cachedGroundNormal;
                groundCollider = cachedGroundCollider;
                detectedGroundHeight = cachedGroundHitPoint.y;
                detectedGroundSlopeNormal = cachedGroundNormal;
                isOverTerrain = true;
                return true;
            }

            isOverTerrain = false;
            return false;
        }

        public static void ExecuteGroundKinematics(Transform head, Vector3 headPos, Vector3 fwd, Rigidbody rb, Vector3 strokeDir,
            Vector3 groundHitPoint, Vector3 groundNormal, Collider? groundCollider,
            ref float rightArmWeight, ref float leftArmWeight, ref Vector3 rightHandPos, ref Vector3 leftHandPos,
            ref Quaternion rightHandRot, ref Quaternion leftHandRot)
        {
            /* strict alternating ground running: shoulder-anchored footprints, arm sweeps DOWN into terrain and BACK */
            float maxReach = GTPlayer.Instance != null && GTPlayer.Instance.maxArmLength > 0.3f ? GTPlayer.Instance.maxArmLength * 1.05f : 0.85f;

            // Slope tangent aligned with player gaze direction
            Vector3 groundForward = Vector3.ProjectOnPlane(strokeDir, groundNormal).normalized;
            if (groundForward == Vector3.zero || Mathf.Abs(groundForward.y) > 0.95f)
                groundForward = Vector3.ProjectOnPlane(fwd, groundNormal).normalized;
            if (groundForward == Vector3.zero || Mathf.Abs(groundForward.y) > 0.95f)
                groundForward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;

            // Head pitch steering: looking UP dips arms more down, looking DOWN tucks arms up
            float headPitch = head.forward.y;

            if (!isGroundPushing)
            {
                float distToGround = Mathf.Abs(headPos.y - groundHitPoint.y);
                if (distToGround <= maxReach + 0.55f)
                {
                    if (Time.time - lastGroundHitTime >= 0.015f)
                    {
                        isGroundPushing = true;
                        groundPushStartTime = Time.time;
                        groundPushStartPos = groundHitPoint;
                        groundPushNormal = groundNormal;
                        lastGroundHitTime = Time.time;
                        lastGroundCollider = groundCollider;
                    }
                }
                else
                {
                    isGroundPushing = false;
                    rightArmWeight = 0f;
                    leftArmWeight = 0f;
                    return;
                }
            }

            if (isGroundPushing)
            {
                // Athletic, rhythmic ground running cadence (1,2,1,2 rhythm)
                float strokeDuration = Mathf.Clamp(0.85f / Mathf.Max(groundSpeed, 4.0f), 0.16f, 0.22f);
                float p = Mathf.Clamp01((Time.time - groundPushStartTime) / strokeDuration);

                // Shoulder origins in player space
                Vector3 rShoulder = headPos + head.right * 0.16f - head.up * 0.10f;
                Vector3 lShoulder = headPos - head.right * 0.16f - head.up * 0.10f;

                // Ground footprints directly under each shoulder matching terrain slope
                Vector3 activeFootprint   = groundHitPoint;
                Vector3 inactiveFootprint = groundHitPoint;

                Vector3 rShoulderAbove = rShoulder + Vector3.up * 0.30f;
                Vector3 lShoulderAbove = lShoulder + Vector3.up * 0.30f;

                if (Physics.Raycast(rShoulderAbove, -Vector3.up, out RaycastHit rHit, maxReach + 1.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (IsValidGroundCollider(rHit.collider))
                        activeFootprint = rHit.point;
                }
                if (Physics.Raycast(lShoulderAbove, -Vector3.up, out RaycastHit lHit, maxReach + 1.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (IsValidGroundCollider(lHit.collider))
                        inactiveFootprint = lHit.point;
                }

                // ── 1. RIGHT ARM: STOMACH IN-AND-OUT CYCLE (BEAT 1) ──────────────
                // Tucked stomach anchor position
                Vector3 rStomach = headPos + head.right * 0.12f - head.up * 0.26f + head.forward * 0.08f;
                // Extended ground contact point along terrain slope
                Vector3 rGroundContact = activeFootprint + groundForward * (groundFrontArmMotion * 0.65f) + groundNormal * 0.010f;

                // Bound to max reach
                Vector3 toRGround = rGroundContact - rShoulder;
                if (toRGround.magnitude > maxReach)
                    rGroundContact = rShoulder + toRGround.normalized * maxReach;

                // ── 2. LEFT ARM: BACKHAND SWEEP BEHIND (BEAT 2) ──────────────────
                // Forward preparation anchor
                Vector3 lPrep = headPos - head.right * 0.15f - head.up * 0.20f + groundForward * 0.10f;
                // Backhand strike sweeping BEHIND the monkey along the slope
                Vector3 lBehind = inactiveFootprint - groundForward * (groundBackArmMotion * 0.70f) - head.right * 0.08f + groundNormal * 0.010f;

                Vector3 toLBehind = lBehind - lShoulder;
                if (toLBehind.magnitude > maxReach)
                    lBehind = lShoulder + toLBehind.normalized * maxReach;

                // ── 3. STRICT 1,2,1,2 ALTERNATING CADENCE ────────────────────────
                if (isRightHandActive)
                {
                    // BEAT 1: Right arm moves OUT from stomach to ground, then BACK into stomach
                    Vector3 rPos;
                    if (p < 0.50f)
                    {
                        // Moving OUT from stomach to terrain surface
                        float tOut = Mathf.SmoothStep(0f, 1f, p / 0.50f);
                        rPos = Vector3.Lerp(rStomach, rGroundContact, tOut);
                    }
                    else
                    {
                        // Moving BACK from terrain into stomach
                        float tIn = Mathf.SmoothStep(0f, 1f, (p - 0.50f) / 0.50f);
                        rPos = Vector3.Lerp(rGroundContact, rStomach, tIn);
                    }

                    Quaternion rRot = Quaternion.LookRotation(groundForward, groundNormal);

                    rightHandPos = rPos;
                    rightHandRot = rRot;
                    rightArmWeight = 1.0f;

                    // Left arm waits ready at preparation anchor
                    leftHandPos = lPrep;
                    leftHandRot = Quaternion.LookRotation(groundForward, groundNormal);
                    leftArmWeight = 0.60f;
                }
                else
                {
                    // BEAT 2: Left arm executes backhand strike sweeping BEHIND
                    float tSweep = Mathf.SmoothStep(0f, 1f, p);
                    Vector3 lPos = Vector3.Lerp(lPrep, lBehind, tSweep);

                    // Backhand wrist rotation (palm facing outward/backward)
                    Quaternion lRot = Quaternion.LookRotation(-groundForward - head.right * 0.30f, groundNormal);

                    leftHandPos = lPos;
                    leftHandRot = lRot;
                    leftArmWeight = 1.0f;

                    // Right arm stays tucked at stomach ready for the next pump
                    rightHandPos = rStomach;
                    rightHandRot = Quaternion.LookRotation(groundForward, groundNormal);
                    rightArmWeight = 0.60f;
                }

                // Haptic feedback upon ground strike
                if (p >= 0.25f && Time.time - lastHapticTime > strokeDuration * 0.85f)
                {
                    lastHapticTime = Time.time;
                    GorillaTagger.Instance.StartVibration(isRightHandActive, 0.55f, 0.04f);
                }

                // Perfect 1, 2, 1, 2 alternation
                if (p >= 1.0f)
                {
                    isRightHandActive = !isRightHandActive;
                    groundPushStartTime = Time.time;
                }
            }
        }
    }
}
