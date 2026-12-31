using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Every Domination rule and timer. Rebuilding the arena never overwrites these values.</summary>
    [CreateAssetMenu(fileName = "DominationConfig", menuName = "MetalShift/Domination Config")]
    public sealed class DominationConfig : ScriptableObject
    {
        [Header("Capture")]
        [Tooltip("Ring size in meters.")]
        [Min(1f)] public float captureRadius = 9f;
        [Tooltip("Highest point that still counts, in meters above the ring. Matches the flight ceiling.")]
        [Min(1f)] public float captureHeight = 11.5f;
        [Min(0f)] public float captureDepth = 1f;
        [Tooltip("Seconds from neutral to captured.")]
        [Min(0.1f)] public float captureTime = 5f;
        [Tooltip("Seconds to turn an enemy cache neutral.")]
        [Min(0.1f)] public float neutralizeTime = 3f;

        [Header("Scoring")]
        [Min(0f)] public float basePointsPerSecond = 1f;
        [Tooltip("Score multiplier for holding 0, 1, 2 and 3 caches.")]
        public float[] cacheMultipliers = { 0f, 1f, 2f, 3f };
        [Min(1)] public int targetScore = 200;

        [Header("Match Timer")]
        [Tooltip("Off: only the target score ends the match.")]
        public bool useMatchTimer = true;
        [Tooltip("Seconds. 480 is 8 minutes.")]
        [Min(5f)] public float matchDuration = 480f;

        [Header("Respawn")]
        [Range(3f, 5f)] public float playerRespawnDelay = 3f;

        [Header("Syndicate Bots")]
        [Tooltip("Turn off before pressing Play to test captures in peace.")]
        public bool enableSyndicateBots = true;

        [Header("Arena")]
        [Tooltip("How far flyers can go from the center, in meters. Applies to Domination only.")]
        [Min(4f)] public float airArenaHalfExtent = 48f;

        [Header("Team Colors")]
        public Color vanguardColor = new Color(0.16f, 0.55f, 1f, 1f);
        public Color syndicateColor = new Color(1f, 0.2f, 0.72f, 1f);
        public Color neutralColor = new Color(0.9f, 0.92f, 0.95f, 1f);
        public Color contestedColor = new Color(1f, 0.86f, 0.15f, 1f);

        [Header("Screen")]
        [Tooltip("Seconds the title and capture tip stay up at match start.")]
        [Min(0f)] public float introSeconds = 7f;
        [Tooltip("Seconds before the result screen accepts a button, so a jump cannot restart the match.")]
        [Min(0f)] public float resultInputDelay = 0.8f;
        [Tooltip("The floating letter hides when the camera is this close, to keep the crosshair clear.")]
        [Min(0f)] public float labelHideDistance = 14f;

        public float ScorePerSecond(int cachesHeld)
        {
            if (cacheMultipliers == null || cacheMultipliers.Length == 0)
            {
                return 0f;
            }

            return basePointsPerSecond * cacheMultipliers[Mathf.Clamp(cachesHeld, 0, cacheMultipliers.Length - 1)];
        }

        public Color ColorFor(Team? team)
        {
            return team.HasValue ? (team.Value == Team.Vanguard ? vanguardColor : syndicateColor) : neutralColor;
        }
    }
}
