using System;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Shared pause flag so camera look, hero swap, and gameplay input can freeze together.
    /// </summary>
    public static class GamePauseState
    {
        public static bool IsPaused { get; private set; }

        public static event Action<bool> Changed;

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
