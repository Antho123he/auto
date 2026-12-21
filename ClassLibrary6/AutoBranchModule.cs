using System;
using GorillaLocomotion;
using UnityEngine;
using StupidTemplate.Patches;

namespace AutoBranch
{
    /// <summary>
    /// AutoBranchModule:
    /// - Full 3D omnidirectional freedom: soar upwards into high canopy branches,
    ///   descend downwards to lower limbs, or run horizontally in any direction.
    /// - Gaze-driven 3D branch targeting: look wherever you want to go (up, down, forward,
    ///   flanks) and the mod locks onto branches along your full 3D line of sight.
    /// - Upward climbing boost: amplifies vertical downward hand push against gravity so
    ///   looking up propels the monkey high into overhead branches.
    /// - Human-like competitive cadence (0.18s - 0.22s) with SmoothStep power sweeps
    ///   and sinusoidal pendulum recovery arcs.
    /// - Anatomical shoulder isolation: hands never cross over each other across the chest.
    /// </summary>
    public static class AutoBranchModule
    {
        public enum BranchStyle { FlowBranching }

        public enum StrokeAnimationStyle
        {
            FlowTransit,   // Standard horizontal canopy glide
            CanopyPop,     // Upward climbing pop against gravity
            DescentSkim,   // Downward gliding skim onto lower limbs
            LateralHook    // Curved turning wrap around trunks/side boughs
        }

        public struct VisionHit
        {
            public bool hasHit;
            public Vector3 point;
            public Vector3 normal;
            public Collider collider;
            public float distance;
            public bool isPlatform;
            public bool isOverhead;
            public bool isVerticalSurface;
        }

        public struct StructureOffset
        {
            public string name; public Vector3 position; public float radius; public bool isStump;
            public StructureOffset(string n, Vector3 p, float r, bool s)
            { name = n; position = p; radius = r; isStump = s; }
        }

        public static readonly StructureOffset[] StructureRegistry = Array.Empty<StructureOffset>();

        // Configuration Parameters (Synced to GUI Sliders)
        public static float branchTargetSpeed     = 7.5f;
        public static float branchArmMotion       = 0.55f;
        public static float branchUpDownPitchGain = 1.0f;
        public static BranchStyle currentStyle    = BranchStyle.FlowBranching;
        public static StrokeAnimationStyle currentAnimStyle = StrokeAnimationStyle.FlowTransit;

        // Swing execution state
        public static bool isSwingingOff          = false;
        public static float swingStartTime       = 0f;
        public static Vector3 swingBranchPoint   = Vector3.zero;
        public static bool swingIsRightHand      = true;
        public static bool lastHitWasRight       = true;
        public static Vector3 strokeNormal       = Vector3.up;
        public static Vector3 currentStrokeDir   = Vector3.forward;
        public static Collider? lastHitCollider  = null;
        public static float lastHitTime          = 0f;
        public static bool hasTriggeredHaptic    = false;

        // Continuous Chaining & Look-Ahead State
        public static int chainCount             = 0;
        public static Vector3 lastSwungBranchPoint = Vector3.zero;
        public static float lastSwungTime        = 0f;
        public static float branchBlacklistCooldown = 0.32f;
        public static Vector3 targetedNextBranch = Vector3.zero;
        public static float nextBranchDeltaY     = 0f;

        // Continuity tracking: smoothly connects strokes without teleportation
        public static Vector3 strokeStartHandPos = Vector3.zero;
        public static Vector3 currentRightHandPos = Vector3.zero;
        public static Vector3 currentLeftHandPos  = Vector3.zero;

        // Backward compatibility properties for plugin.cs
        public static Vector3 swingStartPos { get => swingBranchPoint; set => swingBranchPoint = value; }
        public static bool isRightHandActive { get => swingIsRightHand; set => swingIsRightHand = value; }

        // Detection hysteresis cache to prevent single-frame dropouts
        public static float lastBranchDetectedTime = 0f;
        public static Vector3 cachedBranchPoint    = Vector3.zero;
        public static Vector3 cachedBranchNormal   = Vector3.up;
        public static Collider? cachedBranchCollider = null;
        public static bool cachedHandIsRight       = true;

        // TreeBranchOffsets points to the complete forest branch array
        public static Vector3[] TreeBranchOffsets => StupidTemplate.Patches.HarmonyPatches.TreeBranchOffsets;

        public static void ResetDefaults()
        {
            branchTargetSpeed = 7.5f;
            branchArmMotion = 0.55f;
            branchUpDownPitchGain = 1.0f;
            isSwingingOff = false;
            hasTriggeredHaptic = false;
            lastBranchDetectedTime = 0f;
            cachedBranchPoint = Vector3.zero;
            strokeStartHandPos = Vector3.zero;
            currentRightHandPos = Vector3.zero;
            currentLeftHandPos = Vector3.zero;
            chainCount = 0;
            lastSwungBranchPoint = Vector3.zero;
            lastSwungTime = 0f;
            targetedNextBranch = Vector3.zero;
            nextBranchDeltaY = 0f;
            currentAnimStyle = StrokeAnimationStyle.FlowTransit;
        }

        public static void UpdateTrajectoryLine(Vector3 start, Vector3 direction, bool isLockedOn) { }
        public static void DisableTrajectoryLine() { }
        public static bool IsValidBranchCollider(Collider c) => c != null && !c.isTrigger;
        public static VisionHit ScanGazeFrustum(Transform head, Vector3 velocity) => default;
        public static BranchStyle DecideBranchStyle(Transform head, Rigidbody rb, VisionHit vision) => BranchStyle.FlowBranching;

        /// <summary>
        /// Precision surface point solver for branch wood.
        /// Uses ForestMeshSketch analytical Hermite splines, tapered boughs, and bark normals
        /// combined with physics collider raycasts for millimeter-exact contact.
        /// </summary>
        public static Vector3 ComputeBranchSurfacePoint(Vector3 branchPos, Vector3 approachFrom, out Vector3 surfaceNorm, out Collider? surfaceCol)
        {
            surfaceNorm = Vector3.up;
            surfaceCol = null;

            // 1. ForestMeshSketch analytical bark surface solver (Hermite splines, limbs, trunk cylinders)
            Vector3 barkPt = ForestMeshSketch.ProjectNearestBarkSurface(branchPos, out Vector3 barkNorm);
            if (Vector3.Distance(barkPt, branchPos) < 1.8f)
            {
                surfaceNorm = barkNorm;
                branchPos = barkPt;
            }

            int surfaceMask = ~LayerMask.GetMask("Player", "GorillaPlayer", "Ignore Raycast");

            // 2. Raycast cluster directly above the branch point down onto the wood
            Vector3[] sampleOffsets = new Vector3[]
            {
                Vector3.zero,
                new Vector3(0.06f, 0f, 0f),
                new Vector3(-0.06f, 0f, 0f),
                new Vector3(0f, 0f, 0.06f),
                new Vector3(0f, 0f, -0.06f)
            };

            for (int r = 0; r < sampleOffsets.Length; r++)
            {
                Vector3 rStart = branchPos + sampleOffsets[r] + Vector3.up * 0.45f;
                if (Physics.Raycast(rStart, Vector3.down, out RaycastHit downHit, 0.95f, surfaceMask, QueryTriggerInteraction.Ignore))
                {
                    if (downHit.collider != null && !downHit.collider.isTrigger)
                    {
                        if (GTPlayer.Instance == null || !downHit.collider.transform.IsChildOf(GTPlayer.Instance.transform))
                        {
                            surfaceNorm = downHit.normal;
                            surfaceCol = downHit.collider;
                            return downHit.point;
                        }
                    }
                }
            }

            // 3. Direct raycast from approachFrom towards branchPos
            Vector3 toTarget = branchPos - approachFrom;
            float dist = toTarget.magnitude;
            if (dist > 0.05f)
            {
                if (Physics.Raycast(approachFrom, toTarget / dist, out RaycastHit directHit, dist + 0.45f, surfaceMask, QueryTriggerInteraction.Ignore))
                {
                    if (directHit.collider != null && !directHit.collider.isTrigger)
                    {
                        if (GTPlayer.Instance == null || !directHit.collider.transform.IsChildOf(GTPlayer.Instance.transform))
                        {
                            surfaceNorm = directHit.normal;
                            surfaceCol = directHit.collider;
                            return directHit.point;
                        }
                    }
                }
            }

            // 4. OverlapSphere around branchPos to find closest collider point
            Collider[] colliders = Physics.OverlapSphere(branchPos, 0.50f, surfaceMask, QueryTriggerInteraction.Ignore);
            if (colliders != null && colliders.Length > 0)
            {
                for (int i = 0; i < colliders.Length; i++)
                {
                    Collider c = colliders[i];
                    if (c == null || c.isTrigger) continue;
                    if (GTPlayer.Instance != null && c.transform.IsChildOf(GTPlayer.Instance.transform)) continue;

                    Vector3 closest = StupidTemplate.Patches.HarmonyPatches.SafeClosestPoint(c, approachFrom);
                    surfaceCol = c;
                    return closest;
                }
            }

            return branchPos;
        }

        /// <summary>
        /// Scans ahead along travel vector in the canopy to find the next target branch (Branch B)
        /// while currently on or approaching Branch A.
        /// </summary>
        public static bool FindNextBranchAhead(Vector3 currentBranchPos, Vector3 exitDir, float minGap, float maxGap,
            out Vector3 nextBranchPos, out int nextBranchIdx)
        {
            nextBranchPos = Vector3.zero;
            nextBranchIdx = -1;

            if (TreeBranchOffsets == null || TreeBranchOffsets.Length == 0)
                return false;

            Vector3 fwd = exitDir.normalized;
            if (fwd == Vector3.zero) fwd = Vector3.forward;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < TreeBranchOffsets.Length; i++)
            {
                Vector3 b = TreeBranchOffsets[i];
                Vector3 toB = b - currentBranchPos;
                float dist = toB.magnitude;

                // Next branch must be ahead in the flight corridor
                if (dist < minGap || dist > maxGap) continue;

                float fwdDot = Vector3.Dot(toB.normalized, fwd);
                if (fwdDot < 0.10f) continue;

                // Score: prioritize alignment with forward gaze & matching vertical slope
                float alignScore = fwdDot * 5.0f;
                float yDiff = Mathf.Abs(toB.normalized.y - fwd.y);
                float yScore = (1f - Mathf.Clamp01(yDiff)) * 2.5f;
                float distPenalty = Mathf.Abs(dist - 4.2f) * 0.28f;

                float score = alignScore + yScore - distPenalty;

                if (score > bestScore)
                {
                    bestScore = score;
                    nextBranchPos = b;
                    nextBranchIdx = i;
                }
            }

            return nextBranchIdx != -1;
        }

        /// <summary>
        /// Aimbot 3D branch detection with refractory blacklist:
        /// Scans along the full 3D gaze vector (up into the canopy, down to lower limbs, or straight ahead).
        /// Prioritizes branches directly in line with player gaze, avoids recently struck branches,
        /// and resolves exact physical surface contact.
        /// </summary>
        public static bool DetectBranchNearby(Transform head, Rigidbody? rb, Vector3 strokeDir, float maxReach,
            VisionHit vision,
            out Vector3 branchHitPoint, out Vector3 branchNormal, out Collider? branchCollider, out bool handIsRight)
        {
            branchHitPoint = Vector3.zero;
            branchNormal   = Vector3.up;
            branchCollider = null;
            handIsRight    = true;

            if (head == null || TreeBranchOffsets == null || TreeBranchOffsets.Length == 0)
                return false;

            Vector3 headPos = head.position;
            Vector3 fwd     = strokeDir.normalized;
            if (fwd == Vector3.zero) fwd = head.forward;
            Vector3 rgt     = head.right;
            Vector3 up      = head.up;

            // Velocity look-ahead origin when travelling fast
            Vector3 evalOrigin = headPos;
            if (rb != null && rb.linearVelocity.sqrMagnitude > 4f)
                evalOrigin += rb.linearVelocity.normalized * Mathf.Min(rb.linearVelocity.magnitude * 0.08f, 0.6f);

            // Avoid trunk collision along monkey path
            evalOrigin = ForestMeshSketch.AvoidTrunkCollision(evalOrigin, 0.35f);

            // Athletic reaching radius in 3D around player
            float reachDist = Mathf.Clamp(maxReach * 1.85f, 1.6f, 2.6f);
            float bestScore = float.PositiveInfinity;
            Vector3 bestPt = Vector3.zero;
            bool found = false;

            // Grounded branch detection: branch directly under feet/waist
            float bestGroundedDist = float.MaxValue;
            Vector3 bestGroundedPt = Vector3.zero;
            bool foundGrounded = false;

            // Desired hand preference based on alternating rhythm
            bool preferRight = !lastHitWasRight;

            for (int i = 0; i < TreeBranchOffsets.Length; i++)
            {
                Vector3 b = TreeBranchOffsets[i];

                Vector3 toB = b - evalOrigin;
                float dist = toB.magnitude;
                if (dist > reachDist) continue;

                // 1. Branch directly under/adjacent to monkey (standing on or touching branch)
                bool isUnderFoot = dist < 0.95f && b.y <= headPos.y + 0.10f;
                if (isUnderFoot)
                {
                    if (dist < bestGroundedDist)
                    {
                        bestGroundedDist = dist;
                        bestGroundedPt = b;
                        foundGrounded = true;
                    }
                    continue;
                }

                // 2. Overhead / ahead branch in flight corridor
                // Directional refractory filter: only blacklist points BEHIND player relative to forward gaze
                if (Time.time - lastSwungTime < branchBlacklistCooldown && lastSwungBranchPoint != Vector3.zero)
                {
                    Vector3 deltaLast = b - lastSwungBranchPoint;
                    if (Vector3.Dot(deltaLast, fwd) < 0.15f && deltaLast.sqrMagnitude < 2.0f)
                        continue;
                }

                // 3D gaze cone: branch must lie in the direction where the player is looking
                float fwdDot = Vector3.Dot(toB.normalized, fwd);
                if (fwdDot < 0.10f) continue;

                // Anatomical side preference: prevent uncomfortable arm crossovers
                float lateral = Vector3.Dot(toB, rgt);
                float crossPenalty = 0f;
                if (preferRight && lateral < -0.22f)
                    crossPenalty = 1.8f;
                else if (!preferRight && lateral > 0.22f)
                    crossPenalty = 1.8f;

                // Aimbot scoring: 6x weight on alignment with gaze direction
                float gazeAngleDiff = 1f - fwdDot;
                float distScore = dist / reachDist;
                float score = gazeAngleDiff * 6.0f + distScore * 1.0f + crossPenalty;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestPt = b;
                    found = true;
                }
            }

            // Prioritize continuous striding along current branch limb underfoot
            if (foundGrounded && (!found || bestGroundedDist < 0.85f || (rb != null && rb.linearVelocity.sqrMagnitude < 12.0f)))
            {
                // Plant on current branch wood slightly ahead in look direction
                Vector3 forwardPlant = bestGroundedPt + fwd * 0.35f;
                Vector3 surfacePt = ForestMeshSketch.ProjectNearestBarkSurface(forwardPlant, out Vector3 surfaceNorm);

                Vector3 toSurface = surfacePt - headPos;
                float lateralDist = Vector3.Dot(toSurface, rgt);
                bool isRight = lateralDist > 0.06f ? true : (lateralDist < -0.06f ? false : preferRight);

                lastBranchDetectedTime = Time.time;
                cachedBranchPoint = surfacePt;
                cachedBranchNormal = surfaceNorm;
                cachedBranchCollider = null;
                cachedHandIsRight = isRight;

                branchHitPoint = surfacePt;
                branchNormal = surfaceNorm;
                branchCollider = null;
                handIsRight = isRight;
                return true;
            }

            if (found)
            {
                Vector3 shoulderEst = headPos + (preferRight ? rgt : -rgt) * 0.18f - up * 0.10f;
                Vector3 surfacePt = ComputeBranchSurfacePoint(bestPt, shoulderEst, out Vector3 surfaceNorm, out Collider? surfaceCol);

                // Determine which hand hits based on lateral position relative to player
                Vector3 toSurface = surfacePt - headPos;
                float lateralDist = Vector3.Dot(toSurface, rgt);
                bool isRight = lateralDist > 0.08f ? true : (lateralDist < -0.08f ? false : preferRight);

                lastBranchDetectedTime = Time.time;
                cachedBranchPoint = surfacePt;
                cachedBranchNormal = surfaceNorm;
                cachedBranchCollider = surfaceCol;
                cachedHandIsRight = isRight;

                branchHitPoint = surfacePt;
                branchNormal = surfaceNorm;
                branchCollider = surfaceCol;
                handIsRight = isRight;
                return true;
            }

            // Hysteresis latching: 0.18s window prevents single-frame detection drops from breaking stride
            if (Time.time - lastBranchDetectedTime < 0.18f && cachedBranchPoint != Vector3.zero)
            {
                // Verify cached point is not the blacklisted branch
                if (!(Time.time - lastSwungTime < branchBlacklistCooldown && Vector3.Distance(cachedBranchPoint, lastSwungBranchPoint) < 1.6f))
                {
                    branchHitPoint = cachedBranchPoint;
                    branchNormal = cachedBranchNormal;
                    branchCollider = cachedBranchCollider;
                    handIsRight = cachedHandIsRight;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Executes continuous multi-branching stroke kinematics:
        /// - Look-ahead trajectory alignment: blends gaze with vector to next branch ahead.
        /// - 4 biomechanical stroke styles (CanopyPop, DescentSkim, LateralHook, FlowTransit).
        /// - Full vertical climbing and diving versatility.
        /// - Hand offset subtraction for 100% accurate physical wood contact.
        /// - Seamless unbroken chaining with alternating arm rhythm.
        /// </summary>
        public static void ExecuteBranchKinematics(Transform head, Vector3 headPos, Vector3 fwd, Rigidbody? rb,
            Vector3 strokeDir, float pitchY, bool branchInRange,
            Vector3 branchHitPoint, Vector3 branchNormal, Collider? branchCollider, bool handIsRight,
            ref float rightArmWeight, ref float leftArmWeight,
            ref Vector3 rightHandPos, ref Vector3 leftHandPos,
            ref Quaternion rightHandRot, ref Quaternion leftHandRot)
        {
            if (head == null) return;

            Transform headTransform = head;
            Vector3 headForward = headTransform.forward;
            Vector3 headUp      = headTransform.up;
            Vector3 headRight   = headTransform.right;

            float maxArmReach = (GTPlayer.Instance != null && GTPlayer.Instance.maxArmLength > 0.3f) ? GTPlayer.Instance.maxArmLength * 1.05f : 0.85f;

            // Start swing if not currently swinging
            if (!isSwingingOff)
            {
                if (branchInRange && branchHitPoint != Vector3.zero)
                {
                    isSwingingOff     = true;
                    swingStartTime    = Time.time;
                    swingBranchPoint  = branchHitPoint;
                    swingIsRightHand  = handIsRight;
                    strokeNormal      = branchNormal;
                    currentStrokeDir  = strokeDir;
                    lastHitCollider   = branchCollider;
                    lastHitTime       = Time.time;
                    hasTriggeredHaptic = false;

                    // Resolve next branch ahead in the canopy along gaze corridor
                    if (FindNextBranchAhead(swingBranchPoint, strokeDir, 2.2f, 8.5f, out Vector3 nextPos, out _))
                    {
                        targetedNextBranch = nextPos;
                        nextBranchDeltaY = nextPos.y - swingBranchPoint.y;
                    }
                    else
                    {
                        targetedNextBranch = Vector3.zero;
                        nextBranchDeltaY = strokeDir.y * 3.0f;
                    }

                    // Dynamically select animation style based on trajectory and geometry
                    float gazeY = strokeDir.normalized.y;
                    float lateralOffset = Vector3.Dot(swingBranchPoint - headPos, headRight);

                    if (nextBranchDeltaY > 0.35f || gazeY > 0.20f)
                        currentAnimStyle = StrokeAnimationStyle.CanopyPop;
                    else if (nextBranchDeltaY < -0.35f || gazeY < -0.20f)
                        currentAnimStyle = StrokeAnimationStyle.DescentSkim;
                    else if (Mathf.Abs(lateralOffset) > 0.35f)
                        currentAnimStyle = StrokeAnimationStyle.LateralHook;
                    else
                        currentAnimStyle = StrokeAnimationStyle.FlowTransit;

                    // Capture where the hand was so the reach phase curves smoothly from its current position
                    Vector3 prevPos = swingIsRightHand ? currentRightHandPos : currentLeftHandPos;
                    if (prevPos == Vector3.zero || Vector3.Distance(prevPos, headPos) > 1.5f)
                    {
                        Vector3 sh = headPos + (swingIsRightHand ? headRight : -headRight) * 0.18f - headUp * 0.10f;
                        prevPos = sh + headForward * 0.35f - headUp * 0.10f;
                    }
                    strokeStartHandPos = prevPos;
                }
                else
                {
                    rightArmWeight = 0f;
                    leftArmWeight  = 0f;
                    return;
                }
            }

            if (isSwingingOff)
            {
                // Cadence scales dynamically with speed
                float strokeDuration = Mathf.Clamp(0.85f / Mathf.Max(branchTargetSpeed, 4.0f), 0.16f, 0.22f);
                float p = Mathf.Clamp01((Time.time - swingStartTime) / strokeDuration);

                // Human natural arm reach (from player mocap clips: bent elbows, max 0.58m reach)
                float humanMaxReach = Mathf.Min(maxArmReach * 0.72f, 0.58f);

                // Travel direction: gaze driven
                Vector3 launchGaze = strokeDir.normalized;
                if (launchGaze == Vector3.zero) launchGaze = headForward;

                // Shoulder anchors in player space
                Vector3 rShoulder = headPos + headRight * 0.18f - headUp * 0.10f;
                Vector3 lShoulder = headPos - headRight * 0.18f - headUp * 0.10f;
                Vector3 activeShoulder   = swingIsRightHand ? rShoulder : lShoulder;
                Vector3 inactiveShoulder = swingIsRightHand ? lShoulder : rShoulder;

                // ── NATURAL HUMAN HIP / LOWER RIB TUCK ANCHORS (from player mocap clips) ──
                // Rests at lower ribs / hip (y = -0.44m, z = 0.10m) with natural elbow bend; NEVER goes behind torso
                Vector3 rTuckAnchor = rShoulder - headUp * 0.34f + headForward * 0.10f + headRight * 0.03f;
                Vector3 lTuckAnchor = lShoulder - headUp * 0.34f + headForward * 0.10f - headRight * 0.03f;
                Vector3 activeTuckAnchor   = swingIsRightHand ? rTuckAnchor : lTuckAnchor;
                Vector3 inactiveTuckAnchor = swingIsRightHand ? lTuckAnchor : rTuckAnchor;

                // Natural contact point on the branch wood (capped to natural human reach with bent elbow)
                Vector3 contactPoint = swingBranchPoint;
                Vector3 toContact = contactPoint - activeShoulder;
                if (toContact.magnitude > humanMaxReach)
                    contactPoint = activeShoulder + toContact.normalized * humanMaxReach;

                // ── SWING KINEMATICS: NATURAL REACH OUT -> PULL TO HIP/RIBS ──
                Vector3 activeHandTarget;

                if (p < 0.30f)
                {
                    // Phase 1 (0% - 30%): Reach forward with Reverse Rag Spin inward curl (elbow bent)
                    float reachT = Mathf.SmoothStep(0f, 1f, p / 0.30f);
                    activeHandTarget = Vector3.Lerp(strokeStartHandPos, contactPoint, reachT);

                    Vector3 inwardDir = swingIsRightHand ? -headRight : headRight;
                    activeHandTarget += inwardDir * (0.05f * Mathf.Sin(reachT * Mathf.PI));
                    activeHandTarget += headUp * (0.025f * Mathf.Sin(reachT * Mathf.PI));
                }
                else
                {
                    // Phase 2 (30% - 100%): Pull down and back into hip/lower rib tuck
                    float pullT = Mathf.SmoothStep(0f, 1f, (p - 0.30f) / 0.70f);
                    activeHandTarget = Vector3.Lerp(contactPoint, activeTuckAnchor, pullT);

                    // ── NATURAL LAUNCH DIRECTION & VELOCITY BLENDING ──
                    if (rb != null && p >= 0.30f && p <= 0.85f)
                    {
                        Vector3 launchDir = launchGaze;
                        if (targetedNextBranch != Vector3.zero)
                        {
                            Vector3 toNext = (targetedNextBranch - headPos).normalized;
                            if (Vector3.Dot(toNext, launchGaze) > 0.12f)
                                launchDir = Vector3.Slerp(launchGaze, toNext, 0.40f).normalized;
                        }

                        Vector3 targetLaunchVel = launchDir * branchTargetSpeed;

                        if (targetedNextBranch != Vector3.zero)
                        {
                            float distToNext = Vector3.Distance(headPos, targetedNextBranch);
                            float deltaY = targetedNextBranch.y - headPos.y;
                            float estFlightTime = Mathf.Clamp(distToNext / Mathf.Max(branchTargetSpeed, 4f), 0.25f, 0.85f);
                            float neededVy = (deltaY + 0.5f * 9.81f * estFlightTime * estFlightTime) / estFlightTime;
                            targetLaunchVel.y = Mathf.Max(targetLaunchVel.y, Mathf.Clamp(neededVy, -2.5f, 8.0f));
                        }
                        else if (launchGaze.y > 0.12f)
                        {
                            targetLaunchVel.y = Mathf.Max(targetLaunchVel.y, branchTargetSpeed * launchGaze.y * 1.25f);
                        }

                        float pushWeight = Mathf.Sin((p - 0.30f) / 0.55f * Mathf.PI);
                        float blendFactor = Mathf.Clamp01(20f * Time.deltaTime * pushWeight);
                        NaturalMotion.RefuseBodyForce("AutoBranch launch blend", targetLaunchVel * blendFactor);
                    }

                    // Subtle haptic vibration upon wood contact
                    if (!hasTriggeredHaptic)
                    {
                        hasTriggeredHaptic = true;
                        try
                        {
                            if (GorillaTagger.Instance != null)
                                GorillaTagger.Instance.StartVibration(swingIsRightHand, 0.70f, 0.04f);
                        }
                        catch { }
                    }
                }

                // Bound active hand to physical extended arm reach
                Vector3 toActive = activeHandTarget - activeShoulder;
                if (toActive.magnitude > humanMaxReach)
                    activeHandTarget = activeShoulder + toActive.normalized * humanMaxReach;

                // Active wrist rotation: palm naturally aligns with branch surface and travel
                float wristPitch = Mathf.Lerp(-8f, 18f, p) - launchGaze.y * 15f;
                Quaternion activeRot = Quaternion.LookRotation(launchGaze, strokeNormal) * Quaternion.Euler(wristPitch, 0f, 0f);

                // ── INACTIVE HAND: Human running rhythm from player mocap clips ──
                // For p in [0.0, 0.50]: inactive hand rests naturally down near hip/lower ribs
                // For p in [0.50, 1.00]: inactive hand smoothly rises from hip up to ready strike position (z ~ 0.30m, y ~ -0.22m)
                Vector3 inactiveReady = inactiveShoulder - headUp * 0.18f + launchGaze * 0.30f;
                Vector3 inactiveHandTarget;
                if (p < 0.50f)
                {
                    float restT = p / 0.50f;
                    inactiveHandTarget = inactiveTuckAnchor + (swingIsRightHand ? -headRight : headRight) * (0.02f * Mathf.Sin(restT * Mathf.PI));
                }
                else
                {
                    float riseT = Mathf.SmoothStep(0f, 1f, (p - 0.50f) / 0.50f);
                    inactiveHandTarget = Vector3.Lerp(inactiveTuckAnchor, inactiveReady, riseT);
                }

                Vector3 toInactive = inactiveHandTarget - inactiveShoulder;
                if (toInactive.magnitude > humanMaxReach)
                    inactiveHandTarget = inactiveShoulder + toInactive.normalized * humanMaxReach;

                Quaternion inactiveRot = Quaternion.LookRotation(launchGaze, headUp) * Quaternion.Euler(8f, 0f, 0f);

                // Set output references
                if (swingIsRightHand)
                {
                    rightHandPos = activeHandTarget;
                    rightHandRot = activeRot;
                    rightArmWeight = 1.0f;

                    leftHandPos = inactiveHandTarget;
                    leftHandRot = inactiveRot;
                    leftArmWeight = 1.0f;

                    currentRightHandPos = activeHandTarget;
                    currentLeftHandPos  = inactiveHandTarget;
                }
                else
                {
                    leftHandPos = activeHandTarget;
                    leftHandRot = activeRot;
                    leftArmWeight = 1.0f;

                    rightHandPos = inactiveHandTarget;
                    rightHandRot = inactiveRot;
                    rightArmWeight = 1.0f;

                    currentLeftHandPos  = activeHandTarget;
                    currentRightHandPos = inactiveHandTarget;
                }

                // Apply direct controller transforms with GT handOffset subtraction
                ApplyHandTransforms(activeHandTarget, activeRot, inactiveHandTarget, inactiveRot, swingIsRightHand);

                // Stroke completed: seamless continuous hand-off to opposite arm
                if (p >= 1.0f)
                {
                    lastHitWasRight      = swingIsRightHand;
                    swingIsRightHand     = !swingIsRightHand;
                    swingStartTime       = Time.time;
                    hasTriggeredHaptic   = false;
                    chainCount++;

                    // Blacklist the branch that was just hit so we never re-target it behind us!
                    lastSwungBranchPoint = swingBranchPoint;
                    lastSwungTime        = Time.time;

                    strokeStartHandPos   = swingIsRightHand ? currentRightHandPos : currentLeftHandPos;

                    // Find next branch along 3D gaze vector
                    if (DetectBranchNearby(head, rb, strokeDir, maxArmReach, default,
                        out Vector3 nextPt, out Vector3 nextNorm, out Collider? nextCol, out bool nextRight))
                    {
                        swingBranchPoint = nextPt;
                        strokeNormal     = nextNorm;
                        lastHitCollider  = nextCol;
                        lastHitTime      = Time.time;

                        // Resolve look-ahead for the newly acquired branch
                        if (FindNextBranchAhead(swingBranchPoint, strokeDir, 2.0f, 8.5f, out Vector3 nPos, out _))
                        {
                            targetedNextBranch = nPos;
                            nextBranchDeltaY = nPos.y - swingBranchPoint.y;
                        }
                        else
                        {
                            targetedNextBranch = Vector3.zero;
                            nextBranchDeltaY = strokeDir.y * 3.0f;
                        }
                    }
                    // Continuous flight readiness: if leaping toward targetedNextBranch, keep arm prepared!
                    else if (targetedNextBranch != Vector3.zero && Vector3.Distance(headPos, targetedNextBranch) < 5.5f)
                    {
                        swingBranchPoint = targetedNextBranch;
                        Vector3 barkPt = ForestMeshSketch.ProjectNearestBarkSurface(targetedNextBranch, out Vector3 barkNorm);
                        strokeNormal = barkNorm;
                        swingBranchPoint = barkPt;
                        lastHitCollider = null;
                        lastHitTime = Time.time;
                        isSwingingOff = true;
                    }
                    else
                    {
                        isSwingingOff = false;
                    }
                }
            }
        }

        /// <summary>
        /// Applies target hand positions to GTPlayer controller transforms with handOffset subtraction.
        /// Gorilla Tag computes: HandPosition = controllerTransform.position + (controllerTransform.rotation * (handOffset * scale))
        /// So setting controllerTransform.position = targetHandPos - (rot * (handOffset * scale)) puts the physics hand collider
        /// EXACTLY onto targetHandPos on the branch!
        /// </summary>
        private static void ApplyHandTransforms(Vector3 activePos, Quaternion activeRot, Vector3 inactivePos, Quaternion inactiveRot, bool activeIsRight)
        {
            if (GTPlayer.Instance == null) return;

            Vector3 rightTargetPos = activeIsRight ? activePos : inactivePos;
            Quaternion rightTargetRot = activeIsRight ? activeRot : inactiveRot;

            Vector3 leftTargetPos = activeIsRight ? inactivePos : activePos;
            Quaternion leftTargetRot = activeIsRight ? inactiveRot : activeRot;

            float scale = (GTPlayer.Instance.scale > 0.01f) ? GTPlayer.Instance.scale : 1.0f;

            // Right hand
            if (GTPlayer.Instance.RightHand.controllerTransform != null)
            {
                Vector3 rHandOffset = GTPlayer.Instance.RightHand.handOffset;
                Vector3 ctrlPos = rightTargetPos - (rightTargetRot * (rHandOffset * scale));
                GTPlayer.Instance.RightHand.controllerTransform.position = ctrlPos;
                GTPlayer.Instance.RightHand.controllerTransform.rotation = rightTargetRot;
            }
            if (GTPlayer.Instance.RightHand.handFollower != null)
            {
                GTPlayer.Instance.RightHand.handFollower.position = rightTargetPos;
                GTPlayer.Instance.RightHand.handFollower.rotation = rightTargetRot;
            }
            if (GorillaTagger.Instance?.rightHandTransform != null)
            {
                GorillaTagger.Instance.rightHandTransform.position = rightTargetPos;
                GorillaTagger.Instance.rightHandTransform.rotation = rightTargetRot;
            }

            // Left hand
            if (GTPlayer.Instance.LeftHand.controllerTransform != null)
            {
                Vector3 lHandOffset = GTPlayer.Instance.LeftHand.handOffset;
                Vector3 ctrlPos = leftTargetPos - (leftTargetRot * (lHandOffset * scale));
                GTPlayer.Instance.LeftHand.controllerTransform.position = ctrlPos;
                GTPlayer.Instance.LeftHand.controllerTransform.rotation = leftTargetRot;
            }
            if (GTPlayer.Instance.LeftHand.handFollower != null)
            {
                GTPlayer.Instance.LeftHand.handFollower.position = leftTargetPos;
                GTPlayer.Instance.LeftHand.handFollower.rotation = leftTargetRot;
            }
            if (GorillaTagger.Instance?.leftHandTransform != null)
            {
                GorillaTagger.Instance.leftHandTransform.position = leftTargetPos;
                GorillaTagger.Instance.leftHandTransform.rotation = leftTargetRot;
            }

            // Synchronize offlineVRRig for third-person view
            if (GorillaTagger.Instance?.offlineVRRig != null)
            {
                var rig = GorillaTagger.Instance.offlineVRRig;
                if (rig.rightHandTransform != null)
                {
                    rig.rightHandTransform.position = rightTargetPos;
                    rig.rightHandTransform.rotation = rightTargetRot;
                }
                if (rig.rightHand?.rigTarget != null)
                    rig.rightHand.rigTarget.position = rightTargetPos;

                if (rig.leftHandTransform != null)
                {
                    rig.leftHandTransform.position = leftTargetPos;
                    rig.leftHandTransform.rotation = leftTargetRot;
                }
                if (rig.leftHand?.rigTarget != null)
                    rig.leftHand.rigTarget.position = leftTargetPos;
            }
        }

        /// <summary>
        /// Direct AutoBranch update loop.
        /// </summary>
        public static void AutoBranch()
        {
            if (ControllerInputPoller.instance == null || GorillaTagger.Instance == null || GTPlayer.Instance == null)
                return;
            if (GorillaTagger.Instance.headCollider == null)
                return;

            bool rightControllerSecondaryButton = ControllerInputPoller.instance.rightControllerSecondaryButton;
            if (!rightControllerSecondaryButton)
            {
                isSwingingOff = false;
                return;
            }

            Transform head = GorillaTagger.Instance.headCollider.transform;
            Rigidbody? rb = GTPlayer.Instance.GetComponent<Rigidbody>();

            float rightArmWeight = 0f;
            float leftArmWeight = 0f;
            Vector3 rightPos = Vector3.zero;
            Vector3 leftPos = Vector3.zero;
            Quaternion rightRot = Quaternion.identity;
            Quaternion leftRot = Quaternion.identity;

            float maxReach = GTPlayer.Instance.maxArmLength > 0.3f ? GTPlayer.Instance.maxArmLength * 1.05f : 0.85f;
            Vector3 fwd = head.forward;
            Vector3 strokeDir;
            if (Mathf.Approximately(branchUpDownPitchGain, 1.0f))
            {
                strokeDir = fwd.normalized;
            }
            else
            {
                Vector3 hFwd = Vector3.ProjectOnPlane(fwd, Vector3.up);
                float pY = Mathf.Clamp(fwd.y * branchUpDownPitchGain, -0.98f, 0.98f);
                if (hFwd.sqrMagnitude > 0.001f)
                    strokeDir = (hFwd.normalized * Mathf.Sqrt(Mathf.Max(0.001f, 1f - pY * pY)) + Vector3.up * pY).normalized;
                else
                    strokeDir = (Vector3.up * Mathf.Sign(fwd.y != 0 ? fwd.y : 1f)).normalized;
            }

            bool nearby = DetectBranchNearby(head, rb, strokeDir, maxReach, default,
                out Vector3 brPt, out Vector3 brNorm, out Collider? brCol, out bool handIsRight);

            ExecuteBranchKinematics(head, head.position, fwd, rb, strokeDir, strokeDir.y, nearby,
                brPt, brNorm, brCol, handIsRight,
                ref rightArmWeight, ref leftArmWeight,
                ref rightPos, ref leftPos,
                ref rightRot, ref leftRot);
        }
    }
}
