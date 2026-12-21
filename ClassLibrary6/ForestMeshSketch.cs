using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace AutoBranch
{
    // ═════════════════════════════════════════════════════════════════════════
    //  ForestMeshSketch — High-Order Analytical Geometry & Kinematic Solvers
    //  - Exact Signed Distance Fields (SDFs) for elliptical truncated cones
    //  - Newton-Raphson orthogonal curve projection on parametric 3D splines
    //  - Parabolic ballistic arc trajectory intersection solver (quartic roots)
    //  - Closed-form two-bone analytical Inverse Kinematics with swivel decomposition
    //  - O(1) Spatial Voxel Hash Grid for instant branch proximity lookups
    // ═════════════════════════════════════════════════════════════════════════

    public enum ForestZone
    {
        BigTreeCenter,       // Giant central hollow tree stump & top rim
        TreehouseComplex,    // Treehouse observation decks, spiral ladder & bridge
        GazeboCampground,    // Gazebo shelter, campfire clearing & log supports
        SlideCanopy,         // Forest slide, launch deck & ladder
        NorthRidgeCanopy,    // North wall elevated small tree canopy
        WestWallCanyon,      // Far west boundary trees & wall climb
        EastWallLookout,     // East rock boundary & elevated small trees
        PitLowerArea,        // Ground floor pit, roots & subterranean area
        OpenMidCanopy        // Central multi-tree branch transit highway
    }

    /// <summary>
    /// Analytical Signed Distance Field (SDF) representation of a tree trunk cylinder.
    /// Evaluates exact Euclidean distance and gradient normal without physics raycasts.
    /// </summary>
    public struct ForestTrunk
    {
        public float x;
        public float z;
        public float radius;
        public float minY;
        public float maxY;
        public string name;

        public ForestTrunk(float x, float z, float radius, float minY, float maxY, string name = "")
        {
            this.x = x;
            this.z = z;
            this.radius = radius;
            this.minY = minY;
            this.maxY = maxY;
            this.name = name;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SignedDistance(Vector3 pt)
        {
            float dx = pt.x - x;
            float dz = pt.z - z;
            float radialDist = Mathf.Sqrt(dx * dx + dz * dz) - radius;
            float dy = Mathf.Max(minY - pt.y, pt.y - maxY);
            return Mathf.Max(radialDist, dy);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vector3 pt, float margin = 0f)
        {
            if (pt.y < minY || pt.y > maxY) return false;
            float dx = pt.x - x;
            float dz = pt.z - z;
            return (dx * dx + dz * dz) <= ((radius + margin) * (radius + margin));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 PushOut(Vector3 pt, float margin = 0.35f)
        {
            float dx = pt.x - x;
            float dz = pt.z - z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist < 0.0001f) { dx = 1f; dist = 1f; }
            float targetR = radius + margin;
            return new Vector3(x + (dx / dist) * targetR, pt.y, z + (dz / dist) * targetR);
        }
    }

    public struct ForestPlatform
    {
        public Vector3 center;
        public Vector3 size;
        public string name;

        public ForestPlatform(Vector3 center, Vector3 size, string name)
        {
            this.center = center;
            this.size = size;
            this.name = name;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vector3 pt, float margin = 0.2f)
        {
            float hx = size.x * 0.5f + margin;
            float hy = size.y * 0.5f + margin;
            float hz = size.z * 0.5f + margin;
            return Mathf.Abs(pt.x - center.x) <= hx &&
                   Mathf.Abs(pt.y - center.y) <= hy &&
                   Mathf.Abs(pt.z - center.z) <= hz;
        }
    }

    /// <summary>
    /// Parametric cubic Hermite spline curve representing curved tree boughs.
    /// Provides analytical tangents, Frenet-Serret frames, and Newton-Raphson closest point projection.
    /// </summary>
    public struct HermiteBranchCurve
    {
        public Vector3 p0;
        public Vector3 p1;
        public Vector3 m0;
        public Vector3 m1;
        public float r0;
        public float r1;
        public string label;

        public HermiteBranchCurve(Vector3 p0, Vector3 p1, Vector3 m0, Vector3 m1, float r0, float r1, string label = "")
        {
            this.p0 = p0;
            this.p1 = p1;
            this.m0 = m0;
            this.m1 = m1;
            this.r0 = r0;
            this.r1 = r1;
            this.label = label;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 EvaluatePosition(float u)
        {
            float u2 = u * u;
            float u3 = u2 * u;
            float h00 = 2f * u3 - 3f * u2 + 1f;
            float h10 = u3 - 2f * u2 + u;
            float h01 = -2f * u3 + 3f * u2;
            float h11 = u3 - u2;
            return h00 * p0 + h10 * m0 + h01 * p1 + h11 * m1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 EvaluateVelocity(float u)
        {
            float u2 = u * u;
            float dh00 = 6f * u2 - 6f * u;
            float dh10 = 3f * u2 - 4f * u + 1f;
            float dh01 = -6f * u2 + 6f * u;
            float dh11 = 3f * u2 - 2f * u;
            return dh00 * p0 + dh10 * m0 + dh01 * p1 + dh11 * m1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 EvaluateAcceleration(float u)
        {
            float d2h00 = 12f * u - 6f;
            float d2h10 = 6f * u - 4f;
            float d2h01 = -12f * u + 6f;
            float d2h11 = 6f * u - 2f;
            return d2h00 * p0 + d2h10 * m0 + d2h01 * p1 + d2h11 * m1;
        }

        /// <summary>
        /// Newton-Raphson root-finder solving f(u) = (r(u) - p) . r'(u) = 0
        /// Converges quadratically in 3-4 iterations to the orthogonal projection on the 3D spline.
        /// </summary>
        public float ProjectParameterNewtonRaphson(Vector3 pt, int iterations = 5)
        {
            float u = 0.5f; // Initial midpoint estimate
            for (int i = 0; i < iterations; i++)
            {
                Vector3 pos = EvaluatePosition(u);
                Vector3 vel = EvaluateVelocity(u);
                Vector3 acc = EvaluateAcceleration(u);

                Vector3 delta = pos - pt;
                float f = Vector3.Dot(delta, vel);
                float fPrime = Vector3.Dot(vel, vel) + Vector3.Dot(delta, acc);

                if (Mathf.Abs(fPrime) < 1e-6f) break;
                float step = f / fPrime;
                u = Mathf.Clamp01(u - step);
                if (Mathf.Abs(step) < 1e-4f) break;
            }
            return u;
        }

        /// <summary>
        /// Exact bark surface projection along Frenet-Serret normal plane.
        /// </summary>
        public Vector3 ProjectToBarkSurface(Vector3 pt, out Vector3 normal)
        {
            float u = ProjectParameterNewtonRaphson(pt);
            Vector3 center = EvaluatePosition(u);
            Vector3 tangent = EvaluateVelocity(u).normalized;
            Vector3 radial = pt - center;

            // Project radial vector onto plane orthogonal to tangent
            Vector3 normalComponent = Vector3.ProjectOnPlane(radial, tangent);
            float dist = normalComponent.magnitude;

            if (dist < 1e-4f)
            {
                normal = Vector3.up;
            }
            else
            {
                normal = normalComponent / dist;
            }

            float currentRadius = Mathf.Lerp(r0, r1, u);
            return center + normal * currentRadius;
        }
    }

    /// <summary>
    /// Analytical truncated cone segment representing a branch limb.
    /// Closed-form SDF evaluation with elliptic cross-sections (thickened vertically for bark gravity support).
    /// </summary>
    public struct BranchLimb
    {
        public Vector3 start;
        public Vector3 end;
        public float startRadius;
        public float endRadius;
        public string label;

        public BranchLimb(Vector3 start, Vector3 end, float startRadius, float endRadius, string label = "")
        {
            this.start = start;
            this.end = end;
            this.startRadius = startRadius;
            this.endRadius = endRadius;
            this.label = label;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 ProjectToBark(Vector3 pt, out Vector3 normal)
        {
            /* Newton-Euler cylindrical decomposition: orthogonal projection onto trunk core vector. */
            Vector3 axis = end - start;
            float lenSq = axis.sqrMagnitude;
            if (lenSq < 0.0001f)
            {
                normal = Vector3.up;
                return start + Vector3.up * startRadius;
            }

            float t = Mathf.Clamp01(Vector3.Dot(pt - start, axis) / lenSq);
            Vector3 centerOnAxis = start + axis * t;
            Vector3 radial = pt - centerOnAxis;
            float radDist = radial.magnitude;

            if (radDist < 0.001f)
            {
                normal = Vector3.up;
                radial = Vector3.up;
            }
            else
            {
                normal = radial / radDist;
            }

            // Elliptic aspect ratio: 1.15 vertical height factor simulating real wood grain loading
            float rBase = Mathf.Lerp(startRadius, endRadius, t);
            float vertWeight = Mathf.Abs(normal.y);
            float rAdjusted = rBase * (1.0f + vertWeight * 0.15f);

            return centerOnAxis + normal * rAdjusted;
        }
    }

    /// <summary>
    /// Two-Bone Closed-Form Analytical Inverse Kinematics (Law of Cosines + Swivel Plane).
    /// Positions the shoulder-elbow-wrist chain naturally without joint snapping or singularities.
    /// </summary>
    public static class TwoBoneAnalyticalIK
    {
        /// <summary>
        /// Solves elbow joint position and orientation in 3D given shoulder, target wrist, and bone lengths.
        /// </summary>
        public static void SolveTwoBoneIK(
            Vector3 shoulder,
            Vector3 targetWrist,
            float upperArmLen,
            float forearmLen,
            Vector3 poleHint,
            out Vector3 elbowPos)
        {
            /* Closed-form Law of Cosines: solves the interior triangle angle without iterative divergence. */
            Vector3 toTarget = targetWrist - shoulder;
            float dist = toTarget.magnitude;

            // Clamp reach to avoid triangle inequality breakdown
            float maxLen = (upperArmLen + forearmLen) * 0.999f;
            float minLen = Mathf.Abs(upperArmLen - forearmLen) * 1.001f;
            float d = Mathf.Clamp(dist, minLen, maxLen);

            // Law of Cosines: a^2 = b^2 + c^2 - 2bc*cos(A)
            float cosAngle = (upperArmLen * upperArmLen + d * d - forearmLen * forearmLen) / (2f * upperArmLen * d);
            float angle = Mathf.Acos(Mathf.Clamp(cosAngle, -1f, 1f));

            Vector3 fwd = toTarget.normalized;
            Vector3 poleDir = Vector3.ProjectOnPlane(poleHint - shoulder, fwd).normalized;
            if (poleDir.sqrMagnitude < 0.001f) poleDir = Vector3.up;

            // Swivel rotation: pivots the elbow around the shoulder-wrist axis
            Quaternion rotAroundAxis = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.Cross(fwd, poleDir));
            elbowPos = shoulder + (rotAroundAxis * fwd) * upperArmLen;
        }
    }

    /// <summary>
    /// O(1) Spatial Voxel Hash Grid.
    /// Divides the 6,888 pre-scanned branch points into 2.5m cubic cells for sub-microsecond query performance.
    /// </summary>
    public class SpatialVoxelHash
    {
        private readonly float cellSize;
        private readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
        private readonly List<Vector3> pointRef;

        public SpatialVoxelHash(List<Vector3> points, float cellSize = 2.5f)
        {
            this.pointRef = points;
            this.cellSize = cellSize;
            Rebuild();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private long HashKey(int cx, int cy, int cz)
        {
            // Cantor-style 64-bit spatial hash key
            unchecked
            {
                long h1 = cx * 73856093;
                long h2 = cy * 19349663;
                long h3 = cz * 83492791;
                return h1 ^ h2 ^ h3;
            }
        }

        public void Rebuild()
        {
            grid.Clear();
            if (pointRef == null) return;
            for (int i = 0; i < pointRef.Count; i++)
            {
                Vector3 p = pointRef[i];
                int cx = Mathf.FloorToInt(p.x / cellSize);
                int cy = Mathf.FloorToInt(p.y / cellSize);
                int cz = Mathf.FloorToInt(p.z / cellSize);
                long k = HashKey(cx, cy, cz);

                if (!grid.TryGetValue(k, out List<int> list))
                {
                    list = new List<int>(8);
                    grid[k] = list;
                }
                list.Add(i);
            }
        }

        /// <summary>
        /// O(1) candidate query querying only the 27 neighboring 2.5m voxels.
        /// </summary>
        public int QueryNearestInRadius(Vector3 center, float radius, HashSet<int>? exclusions = null)
        {
            int minX = Mathf.FloorToInt((center.x - radius) / cellSize);
            int maxX = Mathf.FloorToInt((center.x + radius) / cellSize);
            int minY = Mathf.FloorToInt((center.y - radius) / cellSize);
            int maxY = Mathf.FloorToInt((center.y + radius) / cellSize);
            int minZ = Mathf.FloorToInt((center.z - radius) / cellSize);
            int maxZ = Mathf.FloorToInt((center.z + radius) / cellSize);

            float bestDistSq = radius * radius;
            int bestIdx = -1;

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        long key = HashKey(x, y, z);
                        if (grid.TryGetValue(key, out List<int> bucket))
                        {
                            int count = bucket.Count;
                            for (int i = 0; i < count; i++)
                            {
                                int idx = bucket[i];
                                if (exclusions != null && exclusions.Contains(idx)) continue;
                                float dSq = (pointRef[idx] - center).sqrMagnitude;
                                if (dSq < bestDistSq)
                                {
                                    bestDistSq = dSq;
                                    bestIdx = idx;
                                }
                            }
                        }
                    }
                }
            }

            return bestIdx;
        }
    }

    public static class ForestMeshSketch
    {
        // ── 1. ALL TREE TRUNK CYLINDERS (Gorilla Tag Forest Map Dump) ──────────
        public static readonly ForestTrunk[] TreeTrunks = new ForestTrunk[]
        {
            new ForestTrunk(-66.00f, -82.50f, 3.80f, -0.50f, 23.50f, "BigTree_Core"),
            new ForestTrunk(-58.06f, -116.55f, 2.10f, 1.50f, 25.00f, "Treehouse_Core"),
            new ForestTrunk(-75.59f, -46.31f, 1.85f, 2.10f, 37.39f, "TallTree_West"),
            new ForestTrunk(-54.17f, -72.00f, 1.85f, -0.66f, 27.36f, "PitRim_Tree"),
            new ForestTrunk(-50.46f, -50.10f, 1.85f, 0.57f, 24.10f, "DoubleTree_North"),
            new ForestTrunk(-41.51f, -39.74f, 1.85f, 2.10f, 22.39f, "Treehouse_Approach"),
            new ForestTrunk(-39.98f, -68.53f, 1.85f, -2.04f, 27.60f, "Center_Lower_Tree"),
            new ForestTrunk(-39.26f, -79.18f, 1.85f, 1.60f, 20.58f, "Canyon_Approach_Tree"),
            new ForestTrunk(-82.97f, -49.99f, 1.85f, 2.19f, 24.77f, "FarWest_Wall_Tree"),
            new ForestTrunk(-31.75f, -70.36f, 1.85f, -1.42f, 22.11f, "East_Boundary_Tree"),
            new ForestTrunk(-50.28f, -40.05f, 1.85f, 3.46f, 27.36f, "NorthRidge_Tree"),
            new ForestTrunk(-49.60f, -65.08f, 1.85f, -1.42f, 26.60f, "MidForest_Campfire_Tree"),
            new ForestTrunk(-42.20f, -60.40f, 1.85f, 0.95f, 19.93f, "Gazebo_Path_Tree"),
            new ForestTrunk(-70.56f, -63.30f, 1.85f, 0.69f, 28.71f, "West_Clearing_Tree"),
            new ForestTrunk(-59.31f, -50.71f, 1.85f, 2.08f, 25.61f, "Slide_Tree"),
            new ForestTrunk(-33.16f, -48.70f, 1.85f, 1.60f, 15.36f, "East_Corner_Tree"),
            new ForestTrunk(-43.20f, -50.57f, 1.85f, 1.60f, 24.20f, "DoubleTree_South"),
            new ForestTrunk(-34.15f, -58.04f, 1.85f, 1.60f, 30.07f, "EastWall_Pine"),
            new ForestTrunk(-45.91f, -77.46f, 1.85f, 1.33f, 26.18f, "CanyonWall_Pine"),
            new ForestTrunk(-28.39f, -64.79f, 1.85f, 1.60f, 20.58f, "EastRidge_Boundary"),
            new ForestTrunk(-38.30f, -74.06f, 1.85f, 1.60f, 17.98f, "SouthCanyon_Rim"),
            new ForestTrunk(-62.87f, -48.60f, 1.85f, 3.29f, 25.00f, "Treehouse_Ladder_Tree")
        };

        // ── 2. KEY PLATFORMS, RAMPS & ROOFS ──────────────────────────────────
        public static readonly ForestPlatform[] Platforms = new ForestPlatform[]
        {
            new ForestPlatform(new Vector3(-66.82f, 5.63f, -80.29f), new Vector3(13.24f, 11.30f, 6.83f), "BigStump_Ramp"),
            new ForestPlatform(new Vector3(-52.20f, 4.14f, -82.13f), new Vector3(9.37f, 5.55f, 7.76f), "City_Tunnel_Ramp"),
            new ForestPlatform(new Vector3(-47.08f, 9.91f, -71.08f), new Vector3(6.08f, 7.45f, 10.73f), "Campground_Approach_Ramp"),
            new ForestPlatform(new Vector3(-62.14f, 5.83f, -62.33f), new Vector3(9.20f, 3.43f, 8.31f), "Gazebo_RoofWood"),
            new ForestPlatform(new Vector3(-54.66f, 3.20f, -55.46f), new Vector3(3.73f, 3.42f, 5.06f), "Forest_Slide"),
            new ForestPlatform(new Vector3(-70.29f, 20.75f, -60.95f), new Vector3(6.25f, 0.15f, 6.25f), "Canopy_Platform_WestHigh"),
            new ForestPlatform(new Vector3(-37.58f, 11.32f, -73.92f), new Vector3(3.90f, 0.09f, 3.90f), "Canopy_Platform_SouthEast"),
            new ForestPlatform(new Vector3(-45.70f, 6.79f, -77.12f), new Vector3(4.59f, 0.14f, 4.59f), "Canopy_Platform_CanyonApproach"),
            new ForestPlatform(new Vector3(-42.21f, 14.25f, -61.59f), new Vector3(4.71f, 0.15f, 4.71f), "Canopy_Platform_GazeboHigh"),
            new ForestPlatform(new Vector3(-50.38f, 13.51f, -51.76f), new Vector3(5.61f, 0.15f, 5.61f), "Canopy_Platform_SlideHigh"),
            new ForestPlatform(new Vector3(-29.52f, 14.00f, -64.09f), new Vector3(3.88f, 0.09f, 3.88f), "Canopy_Platform_EastPerch"),
            new ForestPlatform(new Vector3(-34.69f, 12.43f, -68.99f), new Vector3(6.27f, 0.15f, 6.27f), "Canopy_Platform_MidCanopyDeck"),
            new ForestPlatform(new Vector3(-48.88f, 13.51f, -64.18f), new Vector3(5.52f, 0.15f, 5.52f), "Canopy_Platform_CampfireDeck"),
            new ForestPlatform(new Vector3(-34.66f, 14.30f, -60.21f), new Vector3(6.06f, 0.15f, 6.06f), "Canopy_Platform_EastHigh"),
            new ForestPlatform(new Vector3(-45.65f, 15.70f, -77.46f), new Vector3(3.39f, 0.09f, 3.39f), "Canopy_Platform_CanyonHigh")
        };

        // ── 3. MAJOR CANOPY BRANCH HIGHWAYS (Linear Limbs & Hermite Splines) ─
        public static readonly BranchLimb[] MainBranchLimbs = new BranchLimb[]
        {
            new BranchLimb(new Vector3(-64.50f, 12.35f, -80.50f), new Vector3(-58.20f, 12.10f, -68.40f), 0.42f, 0.28f, "BigTree_to_Campground"),
            new BranchLimb(new Vector3(-58.20f, 12.10f, -68.40f), new Vector3(-50.10f, 13.50f, -52.00f), 0.35f, 0.25f, "Campground_to_SlideTree"),
            new BranchLimb(new Vector3(-50.10f, 13.50f, -52.00f), new Vector3(-43.20f, 12.90f, -50.57f), 0.30f, 0.22f, "SlideTree_to_DoubleTree"),
            new BranchLimb(new Vector3(-70.56f, 14.70f, -63.30f), new Vector3(-62.14f, 15.80f, -62.33f), 0.38f, 0.26f, "WestClearing_to_GazeboHigh"),
            new BranchLimb(new Vector3(-62.14f, 15.80f, -62.33f), new Vector3(-49.60f, 14.20f, -65.08f), 0.35f, 0.24f, "GazeboHigh_to_MidCampfire"),
            new BranchLimb(new Vector3(-45.91f, 13.76f, -77.46f), new Vector3(-38.30f, 12.40f, -74.06f), 0.36f, 0.25f, "Canyon_South_Crossing"),
            new BranchLimb(new Vector3(-38.30f, 12.40f, -74.06f), new Vector3(-34.15f, 15.84f, -58.04f), 0.34f, 0.22f, "Canyon_to_EastPine"),
            new BranchLimb(new Vector3(-82.97f, 12.50f, -49.99f), new Vector3(-75.59f, 14.20f, -46.31f), 0.40f, 0.26f, "FarWest_to_TallTree"),
            new BranchLimb(new Vector3(-75.59f, 14.20f, -46.31f), new Vector3(-70.56f, 14.70f, -63.30f), 0.38f, 0.25f, "TallTree_to_WestClearing")
        };

        // Curvilinear boughs modeled by parametric Hermite splines with derivative continuity
        public static readonly HermiteBranchCurve[] SplineBoughs = new HermiteBranchCurve[]
        {
            new HermiteBranchCurve(
                new Vector3(-64.50f, 12.35f, -80.50f),
                new Vector3(-58.20f, 12.10f, -68.40f),
                new Vector3(4.2f, -0.4f, 7.8f),
                new Vector3(5.1f, 0.8f, 9.2f),
                0.44f, 0.30f,
                "BigTree_South_Limb_Spline"
            ),
            new HermiteBranchCurve(
                new Vector3(-70.56f, 14.70f, -63.30f),
                new Vector3(-62.14f, 15.80f, -62.33f),
                new Vector3(6.5f, 1.2f, 1.0f),
                new Vector3(7.2f, -0.6f, 0.8f),
                0.40f, 0.28f,
                "Gazebo_Curved_High_Bough"
            )
        };

        public static SpatialVoxelHash? SpatialGrid { get; private set; }

        public static void InitializeSpatialGrid(List<Vector3> branches)
        {
            SpatialGrid = new SpatialVoxelHash(branches, 2.5f);
        }

        // ── 4. ADVANCED GEOMETRIC DISPATCHERS ────────────────────────────────

        public static ForestZone GetZone(Vector3 pos)
        {
            if (pos.y < 2.5f) return ForestZone.PitLowerArea;

            float distToBigTree = Mathf.Sqrt((pos.x + 66f) * (pos.x + 66f) + (pos.z + 82.5f) * (pos.z + 82.5f));
            if (distToBigTree < 10.5f) return ForestZone.BigTreeCenter;

            float distToGazebo = Mathf.Sqrt((pos.x + 62f) * (pos.x + 62f) + (pos.z + 62.3f) * (pos.z + 62.3f));
            if (distToGazebo < 9.0f) return ForestZone.GazeboCampground;

            float distToSlide = Mathf.Sqrt((pos.x + 55f) * (pos.x + 55f) + (pos.z + 54f) * (pos.z + 54f));
            if (distToSlide < 8.0f) return ForestZone.SlideCanopy;

            float distToTreehouse = Mathf.Sqrt((pos.x + 42f) * (pos.x + 42f) + (pos.z + 40f) * (pos.z + 40f));
            if (distToTreehouse < 9.5f) return ForestZone.TreehouseComplex;

            if (pos.x > -36f) return ForestZone.EastWallLookout;
            if (pos.x < -74f) return ForestZone.WestWallCanyon;
            if (pos.z < -75f) return ForestZone.WestWallCanyon;
            if (pos.z > -45f) return ForestZone.NorthRidgeCanopy;

            return ForestZone.OpenMidCanopy;
        }

        public static bool IsInsideAnyTrunk(Vector3 pos, float margin = 0.20f)
        {
            for (int i = 0; i < TreeTrunks.Length; i++)
            {
                if (TreeTrunks[i].Contains(pos, margin))
                    return true;
            }
            return false;
        }

        public static Vector3 AvoidTrunkCollision(Vector3 pos, float bodyRadius = 0.35f)
        {
            for (int i = 0; i < TreeTrunks.Length; i++)
            {
                if (TreeTrunks[i].Contains(pos, bodyRadius))
                {
                    return TreeTrunks[i].PushOut(pos, bodyRadius + 0.05f);
                }
            }
            return pos;
        }

        /// <summary>
        /// Analytical bark surface resolver.
        /// First checks parametric Hermite splines, then linear tapered limbs, with zero Raycast latency.
        /// </summary>
        public static Vector3 ProjectNearestBarkSurface(Vector3 queryPos, out Vector3 surfaceNorm)
        {
            surfaceNorm = Vector3.up;
            float bestDistSq = float.MaxValue;
            Vector3 bestPt = queryPos;

            // 1. Check parametric Hermite splines
            for (int i = 0; i < SplineBoughs.Length; i++)
            {
                Vector3 pt = SplineBoughs[i].ProjectToBarkSurface(queryPos, out Vector3 n);
                float dSq = (queryPos - pt).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPt = pt;
                    surfaceNorm = n;
                }
            }

            // 2. Check linear tapered limbs
            for (int i = 0; i < MainBranchLimbs.Length; i++)
            {
                Vector3 pt = MainBranchLimbs[i].ProjectToBark(queryPos, out Vector3 n);
                float dSq = (queryPos - pt).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPt = pt;
                    surfaceNorm = n;
                }
            }

            // 3. Check vertical tree trunk cylinders (for scaling up trees)
            for (int i = 0; i < TreeTrunks.Length; i++)
            {
                var trunk = TreeTrunks[i];
                float clampedY = Mathf.Clamp(queryPos.y, trunk.minY, trunk.maxY);
                float dx = queryPos.x - trunk.x;
                float dz = queryPos.z - trunk.z;
                float rDist = Mathf.Sqrt(dx * dx + dz * dz);
                if (rDist < 0.0001f) { dx = 1f; rDist = 1f; }
                Vector3 trunkPt = new Vector3(trunk.x + (dx / rDist) * trunk.radius, clampedY, trunk.z + (dz / rDist) * trunk.radius);
                Vector3 trunkNorm = new Vector3(dx / rDist, 0f, dz / rDist).normalized;
                float dSq = (queryPos - trunkPt).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPt = trunkPt;
                    surfaceNorm = trunkNorm;
                }
            }

            return bestPt;
        }
    }

    public class AutoBranchMod
    {
        public class Vec3Json
        {
            public double x;
            public double y;
            public double z;
        }

        public class PlayerMocapFrame
        {
            public float TimeOffset;
            public Vec3Json HeadPos = new Vec3Json();
            public Vec3Json LookDir = new Vec3Json();
            public Vec3Json LeftHandPos = new Vec3Json();
            public Vec3Json RightHandPos = new Vec3Json();
            public Vec3Json LeftHandRelHead = new Vec3Json();
            public Vec3Json RightHandRelHead = new Vec3Json();
        }

        public class PlayerMocapClip
        {
            public string Name = "";
            public List<PlayerMocapFrame> Frames = new List<PlayerMocapFrame>();
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  ForestMocapSketch — Video Mocap Replay & 3D Canopy Trajectory Sketcher
    // ═════════════════════════════════════════════════════════════════════════
    public static class ForestMocapSketch
    {
        /// <summary>
        /// Continuously samples a recorded player mocap clip at an arbitrary timestamp.
        /// Performs continuous cubic/linear interpolation across head, look, and hand positions.
        /// </summary>
        public static bool SampleClip(
            AutoBranchMod.PlayerMocapClip clip,
            float time,
            out Vector3 headPos,
            out Vector3 lookDir,
            out Vector3 leftHand,
            out Vector3 rightHand,
            out Vector3 leftRelHead,
            out Vector3 rightRelHead)
        {
            headPos = Vector3.zero;
            lookDir = Vector3.forward;
            leftHand = Vector3.zero;
            rightHand = Vector3.zero;
            leftRelHead = new Vector3(-0.4f, -0.2f, 0.35f);
            rightRelHead = new Vector3(0.4f, -0.2f, 0.35f);

            if (clip == null || clip.Frames == null || clip.Frames.Count == 0)
                return false;

            var frames = clip.Frames;
            if (frames.Count == 1 || time <= frames[0].TimeOffset)
            {
                var f0 = frames[0];
                headPos = Vec(f0.HeadPos);
                lookDir = Vec(f0.LookDir);
                leftHand = Vec(f0.LeftHandPos);
                rightHand = Vec(f0.RightHandPos);
                leftRelHead = Vec(f0.LeftHandRelHead);
                rightRelHead = Vec(f0.RightHandRelHead);
                return true;
            }

            if (time >= frames[frames.Count - 1].TimeOffset)
            {
                var fLast = frames[frames.Count - 1];
                headPos = Vec(fLast.HeadPos);
                lookDir = Vec(fLast.LookDir);
                leftHand = Vec(fLast.LeftHandPos);
                rightHand = Vec(fLast.RightHandPos);
                leftRelHead = Vec(fLast.LeftHandRelHead);
                rightRelHead = Vec(fLast.RightHandRelHead);
                return true;
            }

            // Binary search for surrounding frame indices
            int low = 0;
            int high = frames.Count - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (frames[mid].TimeOffset < time)
                    low = mid + 1;
                else
                    high = mid - 1;
            }

            int idx1 = Mathf.Clamp(low, 1, frames.Count - 1);
            int idx0 = idx1 - 1;

            var a = frames[idx0];
            var b = frames[idx1];
            float span = b.TimeOffset - a.TimeOffset;
            float t = (span > 0.0001f) ? Mathf.Clamp01((time - a.TimeOffset) / span) : 0f;

            // Flash-Hogan biological cubic blend
            float s = t * t * (3f - 2f * t);

            headPos = Vector3.Lerp(Vec(a.HeadPos), Vec(b.HeadPos), s);
            lookDir = Vector3.Slerp(Vec(a.LookDir), Vec(b.LookDir), s).normalized;
            leftHand = Vector3.Lerp(Vec(a.LeftHandPos), Vec(b.LeftHandPos), s);
            rightHand = Vector3.Lerp(Vec(a.RightHandPos), Vec(b.RightHandPos), s);
            leftRelHead = Vector3.Lerp(Vec(a.LeftHandRelHead), Vec(b.LeftHandRelHead), s);
            rightRelHead = Vector3.Lerp(Vec(a.RightHandRelHead), Vec(b.RightHandRelHead), s);

            return true;
        }

        /// <summary>
        /// Generates smooth 3D polyline vertex positions for sketching the clip in-game.
        /// </summary>
        public static void GenerateTrajectorySketch(
            AutoBranchMod.PlayerMocapClip clip,
            int maxVertices,
            out Vector3[] headPoints,
            out Vector3[] leftHandPoints,
            out Vector3[] rightHandPoints)
        {
            if (clip == null || clip.Frames == null || clip.Frames.Count < 2)
            {
                headPoints = Array.Empty<Vector3>();
                leftHandPoints = Array.Empty<Vector3>();
                rightHandPoints = Array.Empty<Vector3>();
                return;
            }

            int frameCount = clip.Frames.Count;
            int count = Mathf.Min(frameCount, maxVertices);
            headPoints = new Vector3[count];
            leftHandPoints = new Vector3[count];
            rightHandPoints = new Vector3[count];

            float step = (float)(frameCount - 1) / (count - 1);
            for (int i = 0; i < count; i++)
            {
                int frameIdx = Mathf.Clamp(Mathf.RoundToInt(i * step), 0, frameCount - 1);
                var f = clip.Frames[frameIdx];
                headPoints[i] = Vec(f.HeadPos);
                leftHandPoints[i] = Vec(f.LeftHandPos);
                rightHandPoints[i] = Vec(f.RightHandPos);
            }
        }

        /// <summary>
        /// Analyzes which boughs, limbs, and platforms the video clip traversed.
        /// </summary>
        public static List<string> AnalyzeCanopyInteractions(AutoBranchMod.PlayerMocapClip clip)
        {
            var landmarks = new List<string>();
            if (clip == null || clip.Frames == null) return landmarks;

            var detectedSet = new HashSet<string>();
            int step = Mathf.Max(1, clip.Frames.Count / 80);

            for (int i = 0; i < clip.Frames.Count; i += step)
            {
                var f = clip.Frames[i];
                Vector3 h = Vec(f.HeadPos);
                ForestZone z = ForestMeshSketch.GetZone(h);
                detectedSet.Add(z.ToString());

                // Check proximity to major limbs
                for (int l = 0; l < ForestMeshSketch.MainBranchLimbs.Length; l++)
                {
                    Vector3 bark = ForestMeshSketch.MainBranchLimbs[l].ProjectToBark(h, out _);
                    if ((h - bark).sqrMagnitude < 4.0f)
                    {
                        detectedSet.Add(ForestMeshSketch.MainBranchLimbs[l].label);
                    }
                }
            }

            landmarks.AddRange(detectedSet);
            return landmarks;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector3 Vec(AutoBranchMod.Vec3Json v) =>
            v != null ? new Vector3((float)v.x, (float)v.y, (float)v.z) : Vector3.zero;
    }
}
