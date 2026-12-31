using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle.Editor
{
    public enum GreyboxKind
    {
        LowCover,
        HighCover,
        Platform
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
            // Splits the left lane from the near cache, and the center lane from the right lane.
            AddPair(pieces, "LaneDivider_Outer", GreyboxKind.HighCover, -31f, -22f, 2f, 5f, 10f);
            AddPair(pieces, "LaneDivider_Inner", GreyboxKind.HighCover, 16f, -19f, 3f, 6f, 10f);
            // Keeps bots at B from shooting at someone making the first capture at A.
            AddPair(pieces, "CacheShield", GreyboxKind.HighCover, -9f, -11f, 10f, 6f, 1.5f, 39.3f);
            AddPair(pieces, "Tower_Side", GreyboxKind.HighCover, 30f, -6f, 6f, 5f, 6f);
            AddPair(pieces, "Tower_Center", GreyboxKind.HighCover, 13f, 7f, 2f, 6f, 6f);
            AddPair(pieces, "Tower_Base", GreyboxKind.HighCover, 27f, -36f, 5f, 5f, 2f);
            AddPair(pieces, "Low_Center", GreyboxKind.LowCover, 7.4f, -7.4f, 4f, 1.4f, 1.2f, 45f);
            AddPair(pieces, "Low_CacheFront", GreyboxKind.LowCover, -25.5f, -14f, 4f, 1.4f, 1.2f, -45f);
            AddPair(pieces, "Low_CacheBack", GreyboxKind.LowCover, -14f, -33f, 4f, 1.4f, 1.2f);
            AddPair(pieces, "Low_CacheSide", GreyboxKind.LowCover, -6.5f, -19f, 1.2f, 1.4f, 4f);
            AddPair(pieces, "Low_RightLane", GreyboxKind.LowCover, 41f, -24f, 4f, 1.4f, 1.2f);
            AddPair(pieces, "Low_RightLaneFar", GreyboxKind.LowCover, 23f, -14f, 1.2f, 1.4f, 4f);
            AddPair(pieces, "Low_LeftBase", GreyboxKind.LowCover, -36f, -38f, 4f, 1.4f, 1.2f);

            // Drive-over platform with a gentle ramp at each end.
            const float x = -40f;
            const float z = -10f;
            const float half = 5f;
            AddPair(pieces, "Platform", GreyboxKind.Platform, x, z, half * 2f, PlatformHeight, half * 2f);
            AddRampPair(pieces, "Ramp_South", x, z - half - RampLength * 0.5f, half * 2f, true);
            AddRampPair(pieces, "Ramp_North", x, z + half + RampLength * 0.5f, half * 2f, false);
            return pieces;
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
