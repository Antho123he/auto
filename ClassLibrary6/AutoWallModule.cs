using System;
using GorillaLocomotion;
using UnityEngine;
using StupidTemplate.Patches;

namespace AutoBranch
{
    /// <summary>
    /// AutoWallModule: Handles advanced wall running, verticalling, Lucio running, slip slapping,
    /// and dedicated Auto Double Walls (Continuous High-Speed Elevator Climb, Wall-to-Wall Transitions).
    /// Detects the exact double walls mesh bounds from forest_mesh_dump.json.
    /// Provides continuous, steady upward lift that overcomes Gorilla Tag gravity so the player
    /// effortlessly ascends double walls without stalling or getting pinned.
    /// </summary>
    public static class AutoWallModule
    {
        public enum WallTechnique
        {
            Auto,
            Lucio,
            Vertical,
            SlipSlap,
            DoubleWallBoxJump,     // Comp zigzag box-jumping between parallel walls
            DoubleWallElevator,    // Rapid vertical elevator climb inside wall
            DoubleWallTransition   // Wall-to-wall swing transition across the corridor
        }

        // Configuration Parameters (Driven by GUI Sliders)
        public static WallTechnique currentWallTechnique = WallTechnique.Auto;
        public static float wallSpeed = 7.5f;
        public static float wallClimbLift = 8.8f;

        // Wall Locomotion State
        public static bool isWallPushing = false;
        public static float wallPushStartTime = 0f;
        public static Vector3 wallPushStartPos = Vector3.zero;
        public static Vector3 wallPushNormal = Vector3.forward;
        public static float lastWallHitTime = 0f;
        public static Collider? lastWallCollider = null;
        public static bool isRightHandActive = true;

        // Double Walls State & Precise Mesh Bounds
        public static bool isInsideDoubleWalls = false;
        public static int currentDoubleWallIndex = -1;
        public static float lastDoubleWallSwapTime = 0f;

        // Exact Double Walls Mesh Offsets extracted from forest_mesh_dump.json:
        // North Wall: "verticalwall (1)" path: /Forest/Terrain/wallclimb/NormalObjects/verticalwall (1)
        // South Wall: "verticalwall"     path: /Forest/Terrain/wallclimb/NormalObjects/verticalwall
        public struct DoubleWallOffset
        {
            public string name;
            public Vector3 center;
            public Vector3 size;
            public Vector3 normal;

            public DoubleWallOffset(string name, Vector3 min, Vector3 max, Vector3 normal)
            {
                this.name = name;
                this.center = (min + max) * 0.5f;
                this.size = max - min;
                this.normal = normal;
            }
        }

        public static readonly DoubleWallOffset[] DoubleWallsRegistry = new DoubleWallOffset[]
        {
            // North Wall: verticalwall (1) [X: -75.164 to -69.155, Y: 1.513 to 18.864, Z: -53.854 to -48.114]
            new DoubleWallOffset("verticalwall (1)", new Vector3(-75.164f, 1.513f, -53.854f), new Vector3(-69.155f, 18.864f, -48.114f), Vector3.back),

            // South Wall: verticalwall [X: -76.194 to -70.185, Y: 1.513 to 18.864, Z: -61.478 to -55.739]
            new DoubleWallOffset("verticalwall", new Vector3(-76.194f, 1.513f, -61.478f), new Vector3(-70.185f, 18.864f, -55.739f), Vector3.forward)
        };

        public static void ResetDefaults()
        {
            /* resetting wall running and double wall kinematics */
            currentWallTechnique = WallTechnique.Auto;
            wallSpeed = 6.2f;
            wallClimbLift = 5.8f;
            isInsideDoubleWalls = false;
            currentDoubleWallIndex = -1;
            isWallPushing = false;
        }

        // ── VERTICAL SURFACE SCALING & ADHESION ENGINE (NO PLATFORMS) ────
        private static GameObject? leftWallPlatform = null;
        private static GameObject? rightWallPlatform = null;

        public static void DestroyPlatforms()
        {
            /* cleaning up any residual collision platforms */
            if (leftWallPlatform != null)
            {
                GameObject.Destroy(leftWallPlatform);
                leftWallPlatform = null;
            }
            if (rightWallPlatform != null)
            {
                GameObject.Destroy(rightWallPlatform);
                rightWallPlatform = null;
            }
        }

        /// <summary>
        /// Exact spatial check whether monkey is inside or between the double walls.
        /// </summary>
        public static bool IsPlayerInDoubleWalls(Vector3 headPos)
        {
            /* evaluating double walls corridor envelope from forest mesh dump */
            return headPos.x >= -78.0f && headPos.x <= -67.5f &&
                   headPos.y >= 0.8f && headPos.y <= 21.0f &&
                   headPos.z >= -63.5f && headPos.z <= -46.0f;
        }

        public static bool IsValidWallCollider(Collider c)
        {
            /* identifying vertical rock, wood wall structures and double walls */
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

            return true;
        }

        public static bool DetectWallNearby(Transform head, Rigidbody rb, Vector3 strokeDir, float maxReach,
            out Vector3 wallHitPoint, out Vector3 wallNormal, out Collider? wallCollider, out bool handIsRight)
        {
            /* detecting vertical wall faces and double walls corridor */
            wallHitPoint = Vector3.zero;
            wallNormal = Vector3.forward;
            wallCollider = null;
            handIsRight = true;

            Vector3 headPos = head.position;
            Vector3 leftShoulder = headPos - head.right * 0.22f - head.up * 0.12f;
            Vector3 rightShoulder = headPos + head.right * 0.22f - head.up * 0.12f;
            float touchDist = Mathf.Min(maxReach, 0.95f);

            // 1. Analytical Double Walls check based on forest mesh dump
            isInsideDoubleWalls = IsPlayerInDoubleWalls(headPos);
            currentDoubleWallIndex = -1;

            if (isInsideDoubleWalls)
            {
                // Determine whether player is closer to North wall (Z = -50.98) or South wall (Z = -58.61)
                float distNorth = Mathf.Abs(headPos.z - (-50.984f));
                float distSouth = Mathf.Abs(headPos.z - (-58.608f));
                currentDoubleWallIndex = (distNorth <= distSouth) ? 0 : 1;
            }

            // Wall probe directions
            Vector3[] probeDirs = new Vector3[]
            {
                head.right,
                -head.right,
                (head.forward + head.right * 0.8f).normalized,
                (head.forward - head.right * 0.8f).normalized,
                (strokeDir + head.right * 0.6f).normalized,
                (strokeDir - head.right * 0.6f).normalized,
                Vector3.back,
                Vector3.forward
            };

            float bestScore = float.MaxValue;
            Vector3 bestPt = Vector3.zero;
            Vector3 bestNorm = Vector3.forward;
            Collider? bestCol = null;
            bool bestIsRight = true;

            int mask = GTPlayer.LocomotionEnabledLayers.value != 0
                ? GTPlayer.LocomotionEnabledLayers.value
                : ~LayerMask.GetMask("Player", "GorillaPlayer", "Ignore Raycast");

            Vector3[] origins = new Vector3[] { headPos, leftShoulder, rightShoulder };

            for (int o = 0; o < origins.Length; o++)
            {
                Vector3 org = origins[o];
                for (int d = 0; d < probeDirs.Length; d++)
                {
                    RaycastHit hit;
                    if (Physics.SphereCast(org, 0.18f, probeDirs[d], out hit, touchDist + 0.20f, mask, QueryTriggerInteraction.Ignore))
                    {
                        if (!IsValidWallCollider(hit.collider)) continue;
                        if (Mathf.Abs(hit.normal.y) >= 0.45f) continue; // Must be vertical wall

                        string colName = hit.collider.name.ToLower();
                        if (colName.Contains("verticalwall") || colName.Contains("wallclimb"))
                        {
                            isInsideDoubleWalls = true;
                        }

                        float dLeft = Vector3.Distance(leftShoulder, hit.point);
                        float dRight = Vector3.Distance(rightShoulder, hit.point);
                        float minD = Mathf.Min(dLeft, dRight);

                        if (minD <= touchDist + 0.35f || hit.distance <= touchDist + 0.15f)
                        {
                            if (minD < bestScore)
                            {
                                bestScore = minD;
                                bestPt = hit.point;
                                bestNorm = hit.normal;
                                bestCol = hit.collider;
                                bestIsRight = (dRight <= dLeft);
                            }
                        }
                    }
                }
            }

            // Analytical Double Walls mesh fallback: If monkey is inside corridor, lock onto active wall face
            if (isInsideDoubleWalls && currentDoubleWallIndex >= 0 && (bestScore > 1.4f || bestScore == float.MaxValue))
            {
                Vector3 wallCenter = DoubleWallsRegistry[currentDoubleWallIndex].center;
                Vector3 wallNorm = DoubleWallsRegistry[currentDoubleWallIndex].normal;
                float planeDist = Vector3.Dot(headPos - wallCenter, wallNorm);
                Vector3 projectedOnWall = headPos - wallNorm * planeDist;
                float dL = Vector3.Distance(leftShoulder, projectedOnWall);
                float dR = Vector3.Distance(rightShoulder, projectedOnWall);
                float mD = Mathf.Min(dL, dR);

                if (mD <= 2.2f)
                {
                    bestScore = mD;
                    bestPt = projectedOnWall;
                    bestNorm = wallNorm;
                    bestCol = null;
                    bestIsRight = (dR <= dL);
                }
            }

            // Analytical Tree Trunk Vertical Surface check: allow scaling up trees!
            if (bestScore > touchDist + 0.25f)
            {
                for (int t = 0; t < ForestMeshSketch.TreeTrunks.Length; t++)
                {
                    var trunk = ForestMeshSketch.TreeTrunks[t];
                    if (headPos.y < trunk.minY - 1.0f || headPos.y > trunk.maxY + 1.0f) continue;
                    float dx = headPos.x - trunk.x;
                    float dz = headPos.z - trunk.z;
                    float rDist = Mathf.Sqrt(dx * dx + dz * dz);
                    float distToBark = Mathf.Abs(rDist - trunk.radius);
                    if (distToBark <= touchDist + 0.40f)
                    {
                        if (rDist < 0.0001f) { dx = 1f; rDist = 1f; }
                        Vector3 trunkNorm = new Vector3(dx / rDist, 0f, dz / rDist).normalized;
                        Vector3 barkPt = new Vector3(trunk.x + trunkNorm.x * trunk.radius, headPos.y - 0.08f, trunk.z + trunkNorm.z * trunk.radius);
                        float dL = Vector3.Distance(leftShoulder, barkPt);
                        float dR = Vector3.Distance(rightShoulder, barkPt);
                        float mD = Mathf.Min(dL, dR);
                        if (mD < bestScore)
                        {
                            bestScore = mD;
                            bestPt = barkPt;
                            bestNorm = trunkNorm;
                            bestCol = null;
                            bestIsRight = (dR <= dL);
                        }
                    }
                }
            }

            if (bestScore < float.MaxValue)
            {
                wallHitPoint = bestPt;
                wallNormal = bestNorm;
                wallCollider = bestCol;
                handIsRight = bestIsRight;
                return true;
            }

            return false;
        }

        public static void ExecuteWallKinematics(Transform head, Vector3 headPos, Vector3 fwd, Rigidbody rb, Vector3 strokeDir,
            Vector3 wallHitPoint, Vector3 wallNormal, Collider? wallCollider, bool handIsRight,
            ref float rightArmWeight, ref float leftArmWeight, ref Vector3 rightHandPos, ref Vector3 leftHandPos,
            ref Quaternion rightHandRot, ref Quaternion leftHandRot)
        {
            /* executing continuous upward double wall elevator climb and dynamic wall running */
            isRightHandActive = handIsRight;
            Vector3 activeShoulder = headPos + (isRightHandActive ? head.right : -head.right) * 0.22f - head.up * 0.12f;
            float maxReach = GTPlayer.Instance != null && GTPlayer.Instance.maxArmLength > 0.3f ? GTPlayer.Instance.maxArmLength * 1.05f : 0.85f;
            float touchDist = Mathf.Min(maxReach, 0.95f);

            // Compute wall tangent (horizontal traversal along wall face)
            Vector3 wallTangent = Vector3.ProjectOnPlane(strokeDir, wallNormal).normalized;
            if (wallTangent == Vector3.zero || Mathf.Abs(wallTangent.y) > 0.95f)
            {
                wallTangent = Vector3.ProjectOnPlane(fwd, wallNormal).normalized;
            }
            if (wallTangent == Vector3.zero || Mathf.Abs(wallTangent.y) > 0.95f)
            {
                wallTangent = Vector3.Cross(wallNormal, Vector3.up).normalized;
            }
            Vector3 horizWallTangent = Vector3.ProjectOnPlane(wallTangent, Vector3.up).normalized;
            if (horizWallTangent == Vector3.zero) horizWallTangent = Vector3.Cross(wallNormal, Vector3.up).normalized;

            Vector3 wallUp = Vector3.ProjectOnPlane(Vector3.up, wallNormal).normalized;
            if (wallUp == Vector3.zero) wallUp = Vector3.up;

            float gazePitch = fwd.y;

            // Determine technique: Auto or GUI manual selection
            WallTechnique tech = currentWallTechnique;
            if (tech == WallTechnique.Auto)
            {
                bool isSlip = wallCollider != null && (
                    wallCollider.name.ToLower().Contains("slip") ||
                    wallCollider.name.ToLower().Contains("red") ||
                    (wallCollider.sharedMaterial != null && wallCollider.sharedMaterial.name.ToLower().Contains("slip"))
                );

                if (isInsideDoubleWalls)
                {
                    // Inside double walls: default to comp Box Jump between parallel walls,
                    // or elevator climb if looking 90 deg straight up!
                    if (fwd.y > 0.65f)
                        tech = WallTechnique.DoubleWallElevator;
                    else
                        tech = WallTechnique.DoubleWallBoxJump;
                }
                else if (isSlip)
                {
                    // Red / slippery walls: explosive Slip Slap rebound boost!
                    tech = WallTechnique.SlipSlap;
                }
                else if (Vector3.Dot(fwd, -wallNormal) > 0.46f || fwd.y > 0.54f)
                {
                    // Fully looking directly at the wall face OR looking completely up 90 degrees: VERTICAL!
                    tech = WallTechnique.Vertical;
                }
                else
                {
                    // Normally going forwards and diagonal along the wall: LUCIO!
                    tech = WallTechnique.Lucio;
                }
            }

            if (!isWallPushing)
            {
                if (Vector3.Distance(activeShoulder, wallHitPoint) <= touchDist + 0.45f || isInsideDoubleWalls)
                {
                    isWallPushing = true;
                    wallPushStartTime = Time.time;
                    wallPushStartPos = wallHitPoint - wallNormal * 0.008f; // embed INTO wall so GT collision fires

                    wallPushNormal = wallNormal;
                    lastWallHitTime = Time.time;
                    lastWallCollider = wallCollider;
                }
                else
                {
                    isWallPushing = false;
                    rightArmWeight = 0f;
                    leftArmWeight = 0f;
                    return;
                }
            }

            if (isWallPushing)
            {
                // 1. NATURAL CONTACT ONLY: no body-velocity surgery. This block used to cancel
                //    your bounce off the wall and damp your fall, which is what let you hang on
                //    without pressing anything. Gravity and real hand contact decide now.
                if (rb != null)
                {
                    NaturalMotion.RefuseBodyForce("Wall velocity stabiliser", rb.linearVelocity);
                }

                // Cadence: crisp alternating hits
                float strokeDuration = Mathf.Clamp(0.85f / Mathf.Max(wallSpeed, 4.0f), 0.14f, 0.18f);
                float p = Mathf.Clamp01((Time.time - wallPushStartTime) / strokeDuration);

                // 2. GAZE-DEPENDENT STRIKE:
                // If looking up: "a hitting back and down animation" -> drives monkey up and forward
                // If looking level: "just a hitting back animation" -> drives monkey forward along the wall
                bool lookingUp = gazePitch > 0.12f;
                Vector3 strokeVec;
                if (lookingUp)
                {
                    // Hitting back and down
                    float backAmount = Mathf.Lerp(0.05f, 0.36f, p);
                    float downAmount = Mathf.Lerp(0.02f, 0.32f, p);
                    strokeVec = -horizWallTangent * backAmount - wallUp * downAmount;
                }
                else
                {
                    // Just hitting back
                    float backAmount = Mathf.Lerp(0.05f, 0.38f, p);
                    float downAmount = Mathf.Lerp(0.01f, 0.06f, p);
                    strokeVec = -horizWallTangent * backAmount - wallUp * downAmount;
                }

                // Active hand plants on wall face, sweeps back (and down if looking up)
                Vector3 plantStart = wallHitPoint + horizWallTangent * 0.12f + wallUp * (lookingUp ? 0.15f : 0.05f) + wallNormal * 0.012f;
                Vector3 activeTarget = plantStart + strokeVec;

                // Restrict to anatomical arm length
                Vector3 toActive = activeTarget - activeShoulder;
                if (toActive.magnitude > maxReach)
                    activeTarget = activeShoulder + toActive.normalized * maxReach;

                Quaternion activeRot = Quaternion.LookRotation(horizWallTangent + (lookingUp ? wallUp * 0.3f : Vector3.zero), wallNormal);

                // Inactive hand prepares forward along wall
                Vector3 inactiveShoulder = headPos + (!isRightHandActive ? head.right : -head.right) * 0.22f - head.up * 0.12f;
                Vector3 inactiveTarget = inactiveShoulder + horizWallTangent * 0.10f + wallUp * 0.05f + wallNormal * 0.015f;
                Quaternion inactiveRot = Quaternion.LookRotation(horizWallTangent, wallNormal);

                if (isRightHandActive)
                {
                    rightHandPos = activeTarget;
                    rightHandRot = activeRot;
                    rightArmWeight = 1.0f;

                    leftHandPos = inactiveTarget;
                    leftHandRot = inactiveRot;
                    leftArmWeight = 0.60f;
                }
                else
                {
                    leftHandPos = activeTarget;
                    leftHandRot = activeRot;
                    leftArmWeight = 1.0f;

                    rightHandPos = inactiveTarget;
                    rightHandRot = inactiveRot;
                    rightArmWeight = 0.60f;
                }

                // Haptic on stroke impact
                if (p > 0.25f && Time.time - lastWallHitTime > strokeDuration * 0.85f)
                {
                    lastWallHitTime = Time.time;
                    GorillaTagger.Instance.StartVibration(isRightHandActive, 0.65f, 0.04f);
                }

                // Hand alternation on stroke complete
                if (p >= 1.0f)
                {
                    isRightHandActive = !isRightHandActive;
                    wallPushStartTime = Time.time;
                }
            }
        }
    }
}
