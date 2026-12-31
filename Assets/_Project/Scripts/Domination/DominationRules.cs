using UnityEngine;

namespace TransformersUltimateBattle
{
    public enum Team
    {
        Vanguard,
        Syndicate
    }

    public enum MatchOutcome
    {
        InProgress,
        VanguardWins,
        SyndicateWins,
        Draw
    }

    public enum CaptureActivity
    {
        Idle,
        Capturing,
        Clearing,
        Neutralizing,
        Restoring,
        Contested
    }

    /// <summary>
    /// Capture rules for one cache, with no scene dependencies. Both teams follow the same rules.
    /// Progress is the holder's bar: 0 is empty, 1 is fully captured.
    /// </summary>
    public sealed class CaptureState
    {
        public Team? Owner { get; private set; }
        /// <summary>Whose progress the bar shows. Can be set while the cache is still neutral.</summary>
        public Team? Holder { get; private set; }
        public float Progress { get; private set; }
        public CaptureActivity Activity { get; private set; }

        public void Tick(bool vanguardPresent, bool syndicatePresent, float deltaTime, float captureTime, float neutralizeTime)
        {
            if (vanguardPresent && syndicatePresent)
            {
                Activity = CaptureActivity.Contested;
                return;
            }

            if (!vanguardPresent && !syndicatePresent)
            {
                Activity = CaptureActivity.Idle;
                return;
            }

            Team actor = vanguardPresent ? Team.Vanguard : Team.Syndicate;
            captureTime = Mathf.Max(0.01f, captureTime);
            neutralizeTime = Mathf.Max(0.01f, neutralizeTime);
            if (Owner == actor)
            {
                Activity = Progress < 1f ? CaptureActivity.Restoring : CaptureActivity.Idle;
                Progress = Mathf.Min(1f, Progress + deltaTime / neutralizeTime);
                return;
            }

            if (Owner.HasValue)
            {
                Activity = CaptureActivity.Neutralizing;
                Progress -= deltaTime / neutralizeTime;
                if (Progress > 0f)
                {
                    return;
                }

                // Time left over in this frame counts toward the capture, so results do not depend on frame rate.
                deltaTime = -Progress * neutralizeTime;
                Owner = null;
                Holder = null;
                Progress = 0f;
            }

            if (Holder.HasValue && Holder != actor && Progress > 0f)
            {
                Activity = CaptureActivity.Clearing;
                Progress -= deltaTime / captureTime;
                if (Progress > 0f)
                {
                    return;
                }

                deltaTime = -Progress * captureTime;
                Progress = 0f;
            }

            Holder = actor;
            Activity = CaptureActivity.Capturing;
            Progress += deltaTime / captureTime;
            if (Progress >= 1f)
            {
                Progress = 1f;
                Owner = actor;
                Activity = CaptureActivity.Idle;
            }
        }
    }

    /// <summary>Score and clock for one match. The target score is checked before the timer.</summary>
    public sealed class MatchScore
    {
        float vanguard;
        float syndicate;

        public float TimeRemaining { get; private set; }
        public MatchOutcome Outcome { get; private set; }

        public MatchScore(float duration)
        {
            TimeRemaining = duration;
        }

        public int Display(Team team, int target)
        {
            float raw = team == Team.Vanguard ? vanguard : syndicate;
            return Mathf.Clamp(Mathf.FloorToInt(raw + 0.001f), 0, target);
        }

        public void Tick(int vanguardCaches, int syndicateCaches, float deltaTime, DominationConfig config)
        {
            if (Outcome != MatchOutcome.InProgress)
            {
                return;
            }

            vanguard += config.ScorePerSecond(vanguardCaches) * deltaTime;
            syndicate += config.ScorePerSecond(syndicateCaches) * deltaTime;
            if (vanguard >= config.targetScore || syndicate >= config.targetScore)
            {
                Outcome = Compare();
                return;
            }

            if (!config.useMatchTimer)
            {
                return;
            }

            TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);
            if (TimeRemaining <= 0f)
            {
                // Compare what players see, so a "57 - 57" screen always reads as a draw.
                int target = config.targetScore;
                int difference = Display(Team.Vanguard, target) - Display(Team.Syndicate, target);
                Outcome = difference == 0 ? MatchOutcome.Draw : difference > 0 ? MatchOutcome.VanguardWins : MatchOutcome.SyndicateWins;
            }
        }

        MatchOutcome Compare()
        {
            if (Mathf.Approximately(vanguard, syndicate))
            {
                return MatchOutcome.Draw;
            }

            return vanguard > syndicate ? MatchOutcome.VanguardWins : MatchOutcome.SyndicateWins;
        }
    }
}
