using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle.Editor
{
    public enum GreyboxKind
    {
        LowCover,
        HighCover,
        Platform,
        LaneWall,
        Bridge
    }

    /// <summary>One greybox block. Center and size in meters, angles in degrees.</summary>
    public struct GreyboxPiece
    {
        public string name;
        public GreyboxKind kind;
        public Vector3 center;
        public Vector3 size;
        public float yaw;
        public float pitch;
    }

    /// <summary>
    /// Domination map measurements, kept apart from the builder so the map can be checked without Unity.
    /// Every block has a twin turned half a circle around the center, so both teams get the same map.
    /// </summary>
    public static class DominationArenaLayout
    {
        public const float HalfSize = 50f;
        public const float WallHeight = 32f;
        public const float BaseDepth = 42f;
        public const int SpawnPointsPerTeam = 5;

        /// <summary>Taller than any flyer can climb (11.5 m), so lanes hold in the air too.</summary>
        public const float LaneWallHeight = 15f;
        public const float LaneWallThickness = 1.5f;
        /// <summary>How far the two long lane walls stand from the middle line.</summary>
        public const float LaneWallX = 30f;
        /// <summary>Start and end of each piece of the left lane wall, south to north. The gaps between them are the doorways.</summary>
        static readonly float[] LaneWallSpans = { -38f, -33f, -24f, -6f, 2f, 10f, 20f, 35f };

        /// <summary>Free height under a bridge. Hovering flyers fit under it and can only just skim over it.</summary>
        public const float BridgeClearance = 9.5f;
        public const float BridgeThickness = 0.7f;
        public const float BridgeDepth = 5f;

        const float PlatformHeight = 2.5f;
        const float RampLength = 10f;
        const float RampThickness = 0.4f;

        public static readonly string[] CacheLetters = { "A", "B", "C" };
        public static readonly Vector3[] CachePositions =
        {
            new Vector3(-18f, 0f, -22f),
            new Vector3(0f, 0f, 0f),
            new Vector3(18f, 0f, 22f)
        };

        /// <summary>Spawn 0 is the middle of the base; the rest fan out beside it.</summary>
        public static Vector3 VanguardSpawn(int index)
        {
            int side = index % 2 == 0 ? 1 : -1;
            return new Vector3((index + 1) / 2 * 4f * side, 0.05f, -BaseDepth);
        }

        public static List<GreyboxPiece> BuildCover()
        {
            var pieces = new List<GreyboxPiece>();
            // Blocks the straight view between the two bases.
            AddPair(pieces, "BaseShield", GreyboxKind.HighCover, 0f, -35.5f, 18f, 7f, 2f);
            // Splits both outer lanes from the middle. Doorways open near each cache.
            for (int i = 0; i < LaneWallSpans.Length; i += 2)
            {
                float length = LaneWallSpans[i + 1] - LaneWallSpans[i];
                AddPair(pieces, "LaneWall_Outer" + (i / 2 + 1), GreyboxKind.LaneWall, -LaneWallX, LaneWallSpans[i] + length * 0.5f, LaneWallThickness, LaneWallHeight, length);
            }

            // Splits the center lane from the approach to the far cache.
            AddPair(pieces, "LaneWall_Inner", GreyboxKind.LaneWall, 16f, -19.5f, LaneWallThickness, LaneWallHeight, 19f);
            // Keeps bots at B from shooting at someone making the first capture at A.
            AddPair(pieces, "CacheShield", GreyboxKind.LaneWall, -9f, -11f, 10f, LaneWallHeight, 1.5f, 39.3f);
            AddPair(pieces, "Tower_Side", GreyboxKind.HighCover, 26.2f, -6f, 6f, 5f, 6f);
            AddPair(pieces, "Tower_Center", GreyboxKind.HighCover, 13f, 7f, 2f, 6f, 6f);
            AddPair(pieces, "Tower_Base", GreyboxKind.HighCover, 27f, -36f, 5f, 5f, 2f);
            AddPair(pieces, "Low_Center", GreyboxKind.LowCover, 7.4f, -7.4f, 4f, 1.4f, 1.2f, 45f);
            AddPair(pieces, "Low_CacheFront", GreyboxKind.LowCover, -25.5f, -14f, 4f, 1.4f, 1.2f, -45f);
            AddPair(pieces, "Low_CacheBack", GreyboxKind.LowCover, -14f, -33f, 4f, 1.4f, 1.2f);
            AddPair(pieces, "Low_CacheSide", GreyboxKind.LowCover, -6.5f, -19f, 1.2f, 1.4f, 4f);
            AddPair(pieces, "Low_RightLane", GreyboxKind.LowCover, 41f, -24f, 4f, 1.4f, 1.2f);
            AddPair(pieces, "Low_RightLaneFar", GreyboxKind.LowCover, 23f, -14f, 1.2f, 1.4f, 4f);
            AddPair(pieces, "Low_LeftBase", GreyboxKind.LowCover, -36f, -38f, 4f, 1.4f, 1.2f);

            // Roofs to hide under: two on the way into B, and one over each outer lane. None reaches over a cache ring.
            AddBridgePair(pieces, "Bridge_Center", -7f, 16f, -14.5f);
            AddBridgePair(pieces, "Bridge_Flank", LaneWallX, HalfSize, -24f);

            // Drive-over platform with a gentle ramp at each end.
            const float x = -40f;
            const float z = -10f;
            const float half = 5f;
            AddPair(pieces, "Platform", GreyboxKind.Platform, x, z, half * 2f, PlatformHeight, half * 2f);
            AddRampPair(pieces, "Ramp_South", x, z - half - RampLength * 0.5f, half * 2f, true);
            AddRampPair(pieces, "Ramp_North", x, z + half + RampLength * 0.5f, half * 2f, false);
            return pieces;
        }

        /// <summary>Clearance bots need beside a route: their radius plus a little room to turn.</summary>
        public const float RouteClearance = 1.05f;
        const float LongestRoute = 24f;

        /// <summary>
        /// Waypoints for bots through the bases, all three lanes, their crossings, and the caches.
        /// The second half mirrors the first, so both teams get the same routes.
        /// </summary>
        public static List<Vector3> BuildWaypoints()
        {
            var half = new[]
            {
                // Base and both ways around its shield.
                new Vector3(0f, 0f, -42f), new Vector3(-12f, 0f, -38f), new Vector3(12f, 0f, -38f), new Vector3(-24f, 0f, -40f), new Vector3(20f, 0f, -42f),
                new Vector3(-20f, 0f, -34f), new Vector3(20f, 0f, -31f), new Vector3(0f, 0f, -31f), new Vector3(33f, 0f, -36f),
                // Home cache and its exits.
                new Vector3(-18f, 0f, -22f), new Vector3(-27f, 0f, -22f), new Vector3(-27f, 0f, -30f), new Vector3(-10f, 0f, -26f), new Vector3(-18f, 0f, -11f), new Vector3(-27.5f, 0f, -10f),
                // Center lane.
                new Vector3(0f, 0f, -21f), new Vector3(1f, 0f, -12f), new Vector3(11.5f, 0f, -22f), new Vector3(12f, 0f, -11f),
                // Between the center and right lanes.
                new Vector3(21f, 0f, -22f), new Vector3(20f, 0f, -9f), new Vector3(24f, 0f, 1f), new Vector3(27f, 0f, -15f),
                // Right lane, up to the foot of the far ramp.
                new Vector3(36f, 0f, -26f), new Vector3(44.5f, 0f, -28f), new Vector3(38f, 0f, -12f), new Vector3(40f, 0f, -7f),
                // Left lane: over the platform.
                new Vector3(-40f, 0f, -34f), new Vector3(-40f, 0f, -26.5f), new Vector3(-40f, PlatformHeight, -14f), new Vector3(-40f, PlatformHeight, -6f),
                // Lane wall doorways, and the way past the platform to the one at B.
                new Vector3(-30f, 0f, -28f), new Vector3(-30f, 0f, -2f), new Vector3(30f, 0f, -15f),
                new Vector3(-26f, 0f, -2f), new Vector3(-32.8f, 0f, -26.5f), new Vector3(-32.8f, 0f, -2f), new Vector3(33.5f, 0f, -8f), new Vector3(34f, 0f, -15f)
            };
            var nodes = new List<Vector3>(half);
            for (int i = 0; i < half.Length; i++)
            {
                nodes.Add(new Vector3(-half[i].x, half[i].y, -half[i].z));
            }

            nodes.Add(CachePositions[1]);
            return nodes;
        }

        /// <summary>Pairs of waypoint numbers. Every ground link is checked against the cover above.</summary>
        public static List<int> BuildRoutes(List<Vector3> nodes)
        {
            var links = new List<int>();
            List<GreyboxPiece> cover = BuildCover();
            cover.RemoveAll(piece => piece.kind == GreyboxKind.Bridge);
            for (int a = 0; a < nodes.Count; a++)
            {
                for (int b = a + 1; b < nodes.Count; b++)
                {
                    if (IsRamp(nodes[a], nodes[b]) || IsGroundRouteClear(cover, nodes[a], nodes[b]))
                    {
                        links.Add(a);
                        links.Add(b);
                    }
                }
            }

            return links;
        }

        /// <summary>Straight up, across, or down a drive-over platform.</summary>
        static bool IsRamp(Vector3 a, Vector3 b)
        {
            bool onPlatform = a.y > 0f || b.y > 0f;
            return onPlatform && Mathf.Abs(a.x - b.x) < 0.1f && Mathf.Abs(a.z - b.z) < 14f;
        }

        public static bool IsGroundRouteClear(List<GreyboxPiece> cover, Vector3 a, Vector3 b)
        {
            if (a.y > 0f || b.y > 0f || (b - a).magnitude > LongestRoute)
            {
                return false;
            }

            for (int i = 0; i < cover.Count; i++)
            {
                if (Crosses(cover[i], a, b))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Does a flat line pass within the clearance of a block? Works in the block's own turned axes.</summary>
        static bool Crosses(GreyboxPiece piece, Vector3 a, Vector3 b)
        {
            float yaw = piece.yaw * (Mathf.PI / 180f);
            float sin = Mathf.Sin(yaw);
            float cos = Mathf.Cos(yaw);
            float halfX = piece.size.x * 0.5f + RouteClearance;
            float halfZ = piece.size.z * 0.5f + RouteClearance;
            a -= piece.center;
            b -= piece.center;
            float startX = a.x * cos - a.z * sin;
            float startZ = a.x * sin + a.z * cos;
            float stepX = b.x * cos - b.z * sin - startX;
            float stepZ = b.x * sin + b.z * cos - startZ;
            float enter = 0f;
            float exit = 1f;
            return Clip(startX, stepX, halfX, ref enter, ref exit) && Clip(startZ, stepZ, halfZ, ref enter, ref exit);
        }

        static bool Clip(float start, float step, float half, ref float enter, ref float exit)
        {
            if (Mathf.Abs(step) < 0.0001f)
            {
                return Mathf.Abs(start) <= half;
            }

            float near = (-half - start) / step;
            float far = (half - start) / step;
            enter = Mathf.Max(enter, Mathf.Min(near, far));
            exit = Mathf.Min(exit, Mathf.Max(near, far));
            return enter <= exit;
        }

        static void AddPair(List<GreyboxPiece> pieces, string name, GreyboxKind kind, float x, float z, float width, float height, float depth, float yaw = 0f)
        {
            AddWithTwin(pieces, new GreyboxPiece
            {
                name = name,
                kind = kind,
                center = new Vector3(x, height * 0.5f, z),
                size = new Vector3(width, height, depth),
                yaw = yaw
            });
        }

        static void AddBridgePair(List<GreyboxPiece> pieces, string name, float fromX, float toX, float z)
        {
            AddWithTwin(pieces, new GreyboxPiece
            {
                name = name,
                kind = GreyboxKind.Bridge,
                center = new Vector3((fromX + toX) * 0.5f, BridgeClearance + BridgeThickness * 0.5f, z),
                size = new Vector3(toX - fromX, BridgeThickness, BridgeDepth)
            });
        }

        static void AddRampPair(List<GreyboxPiece> pieces, string name, float x, float z, float width, bool risesNorth)
        {
            float angle = Mathf.Atan2(PlatformHeight, RampLength);
            float length = Mathf.Sqrt(PlatformHeight * PlatformHeight + RampLength * RampLength);
            // Shifted along the slope normal so the top face meets the floor and the platform exactly.
            float sink = RampThickness * 0.5f;
            float direction = risesNorth ? 1f : -1f;
            AddWithTwin(pieces, new GreyboxPiece
            {
                name = name,
                kind = GreyboxKind.Platform,
                center = new Vector3(x, PlatformHeight * 0.5f - Mathf.Cos(angle) * sink, z + Mathf.Sin(angle) * sink * direction),
                size = new Vector3(width, RampThickness, length),
                pitch = -angle * Mathf.Rad2Deg * direction
            });
        }

        static void AddWithTwin(List<GreyboxPiece> pieces, GreyboxPiece piece)
        {
            string name = piece.name;
            piece.name = name + "_Vanguard";
            pieces.Add(piece);
            piece.name = name + "_Syndicate";
            piece.center = new Vector3(-piece.center.x, piece.center.y, -piece.center.z);
            piece.yaw += 180f;
            pieces.Add(piece);
        }
    }
}
