using System;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Shared pause flag so camera look, hero swap, and gameplay input can freeze together.
    /// </summary>
    public static class GamePauseState
    {
        public static bool IsPaused { get; private set; }

        /// <summary>A finished match stays frozen, and pausing or resuming can no longer change that.</summary>
        public static bool IsMatchOver { get; private set; }

        /// <summary>Waiting for START on the pre-match panel. Frozen like a pause, but the pause menu stays away.</summary>
        public static bool IsPreMatch { get; private set; }

        public static event Action<bool> Changed;

        public static void SetPreMatch(bool waiting)
        {
            IsPreMatch = waiting;
            SetPaused(waiting);
        }

        public static void SetMatchOver()
        {
            IsMatchOver = true;
            SetPaused(true);
        }

        /// <summary>Clears pause and match-over. Call before loading or restarting an arena.</summary>
        public static void Reset()
        {
            IsMatchOver = false;
            IsPreMatch = false;
            SetPaused(false);
        }

        public static void SetPaused(bool paused)
        {
            if (IsPaused == paused)
            {
                return;
            }

            IsPaused = paused;
            Changed?.Invoke(IsPaused);
        }
    }
}
