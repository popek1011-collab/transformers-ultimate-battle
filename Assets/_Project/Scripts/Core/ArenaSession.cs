using UnityEngine;
using UnityEngine.SceneManagement;

namespace TransformersUltimateBattle
{
    /// <summary>Restart, quit, and end-of-match freeze, shared by every arena and menu.</summary>
    public static class ArenaSession
    {
        public static void ResetTime()
        {
            Time.timeScale = 1f;
            GamePauseState.Reset();
        }

        /// <summary>
        /// Freezes the match the same way pausing does. Melee hitstop is timed per hero and never writes
        /// Time.timeScale, so nothing in progress can unfreeze it.
        /// </summary>
        public static void EndMatch()
        {
            GamePauseState.SetMatchOver();
            Time.timeScale = 0f;
            SetHeroesLocked(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Freezes the arena behind the pre-match panel.</summary>
        public static void EnterPreMatch()
        {
            GamePauseState.SetPreMatch(true);
            Time.timeScale = 0f;
            SetHeroesLocked(true);
        }

        /// <summary>Closes the pre-match panel. Domination counts down first; anything else starts right away.</summary>
        public static void LeavePreMatch()
        {
            GamePauseState.SetPreMatch(false);
            DominationMatchController match = Object.FindAnyObjectByType<DominationMatchController>();
            if (match != null && match.StartMatch())
            {
                return;
            }

            Time.timeScale = 1f;
            SetHeroesLocked(false);
            HideCursor();
        }

        /// <summary>Freezes the arena for the countdown, but leaves the camera and the pause menu working.</summary>
        public static void EnterCountdown()
        {
            GamePauseState.SetCountdown(true);
            Time.timeScale = 0f;
            SetHeroesLocked(true);
            if (!GamePauseState.IsPaused)
            {
                HideCursor();
            }
        }

        /// <summary>GO!</summary>
        public static void LeaveCountdown()
        {
            GamePauseState.SetCountdown(false);
            Time.timeScale = 1f;
            SetHeroesLocked(false);
        }

        static void HideCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public static void SetHeroesLocked(bool locked)
        {
            SetHeroLocked(GameObject.Find("Player_Torque_Greybox"), locked);
            SetHeroLocked(GameObject.Find("Player_Kestrel_Greybox"), locked);
            SandboxCharacterSwitcher switcher = Object.FindAnyObjectByType<SandboxCharacterSwitcher>();
            if (switcher != null)
            {
                switcher.SetSwapLocked(locked);
            }
        }

        static void SetHeroLocked(GameObject hero, bool locked)
        {
            if (hero == null)
            {
                return;
            }

            PlayerInputRouter input = hero.GetComponent<PlayerInputRouter>();
            if (input != null)
            {
                input.SetGameplayEnabled(!locked);
            }

            RobotWeaponController weapon = hero.GetComponent<RobotWeaponController>();
            if (weapon != null)
            {
                weapon.SetCombatEnabled(!locked);
            }
        }

        /// <summary>Starts the current arena over, whichever one it is.</summary>
        public static void Reload()
        {
            ResetTime();
            Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            // Loading by path works in the Editor even if the active build profile does not list this arena.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }

        public static void Quit()
        {
            ResetTime();
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
