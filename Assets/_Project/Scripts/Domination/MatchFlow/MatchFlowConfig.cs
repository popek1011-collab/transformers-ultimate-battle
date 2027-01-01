using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Where a Domination match is right now.</summary>
    public enum MatchPhase
    {
        PreMatch,
        Countdown,
        Playing,
        Ended
    }

    public enum MatchEndReason
    {
        None,
        TargetReached,
        TimeUp
    }

    /// <summary>
    /// Countdown, respawn, and notice timing for Domination. The target score and the result screen delay stay in
    /// DominationConfig, and the respawn grace stays in SquadMatchConfig, so each value lives in one place only.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchFlowConfig", menuName = "MetalShift/Match Flow Config")]
    public sealed class MatchFlowConfig : ScriptableObject
    {
        /// <summary>Where Resources.Load finds the asset.</summary>
        public const string ResourcePath = "MetalShift/MatchFlowConfig";

        [Header("Countdown")]
        [Tooltip("Number the countdown starts at. Counts down once per second. 0 starts right away.")]
        [Range(0, 10)] public int countdownSeconds = 3;
        [Tooltip("Seconds GO! stays up. The match is already running then.")]
        [Min(0f)] public float goBannerSeconds = 0.8f;
        [Tooltip("How fast the controller stick turns the camera during the countdown, in degrees per second.")]
        [Min(0f)] public float countdownLookSpeed = 140f;

        [Header("Almost There Notice")]
        [Tooltip("Share of the target score that shows the notice. 0.8 is 80%.")]
        [Range(0f, 1f)] public float nearWinThreshold = 0.8f;
        [Min(0f)] public float nearWinSeconds = 3f;

        [Header("Respawn (Domination only; replaces Player Respawn Delay in DominationConfig)")]
        [Tooltip("Seconds to respawn early in the match. Used by the player and every bot.")]
        [Min(0f)] public float earlyRespawnDelay = 3f;
        [Min(0f)] public float midRespawnDelay = 4f;
        [Min(0f)] public float lateRespawnDelay = 5f;
        [Tooltip("Match progress where the middle delay starts. Progress is the leading score or the clock, whichever is further along.")]
        [Range(0f, 1f)] public float midRespawnProgress = 0.5f;
        [Tooltip("Match progress where the late delay starts.")]
        [Range(0f, 1f)] public float lateRespawnProgress = 0.8f;

        /// <summary>Respawn delay for a knockout at this point of the match, from 0 to 1.</summary>
        public float RespawnDelay(float progress)
        {
            if (progress >= lateRespawnProgress)
            {
                return lateRespawnDelay;
            }

            return progress >= midRespawnProgress ? midRespawnDelay : earlyRespawnDelay;
        }
    }
}
