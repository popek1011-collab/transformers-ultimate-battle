using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>Loads a fresh arena for each test, and afterwards puts time, input, and static state back.</summary>
    public abstract class QaTestBase
    {
        /// <summary>Every saved asset a test match reads. None of them may change.</summary>
        static readonly string[] WatchedAssets =
        {
            DominationConfigPath,
            MatchFlowConfigPath,
            TorqueMeleePath,
            "Assets/_Project/Data/Combat/Melee_Kestrel.asset",
            "Assets/_Project/Data/Characters/Torque_VehicleConfig.asset",
            "Assets/_Project/Data/Characters/Kestrel_FlightConfig.asset",
            "Assets/_Project/Data/Domination/Pve/PveConfig.asset",
            "Assets/_Project/Data/Domination/Squad/SquadMatchConfig.asset"
        };

        internal const string DominationConfigPath = "Assets/_Project/Data/Domination/DominationConfig.asset";
        internal const string MatchFlowConfigPath = "Assets/_Project/Resources/MetalShift/MatchFlowConfig.asset";
        internal const string TorqueMeleePath = "Assets/_Project/Data/Combat/Melee_Torque.asset";

        static int emptyScenes;

        readonly Dictionary<string, string> savedAssets = new Dictionary<string, string>();
        float oldCaptureDeltaTime;
        float oldTimeScale;
        bool oldRunInBackground;
        float deadline;
        string waitingFor;

        protected QaTestConfig Qa { get; private set; }
        private protected QaArena Arena { get; private set; }
        private protected QaInput Keys { get; private set; }
        /// <summary>Game seconds the last Wait or Until took.</summary>
        protected float Waited { get; private set; }

        [SetUp]
        public void RememberState()
        {
            Qa = LoadAsset<QaTestConfig>("Assets/_Project/Tests/Data/QaTestConfig.asset");
            savedAssets.Clear();
            foreach (string path in WatchedAssets)
            {
                savedAssets[path] = JsonUtility.ToJson(LoadAsset<ScriptableObject>(path));
            }

            oldCaptureDeltaTime = Time.captureDeltaTime;
            oldTimeScale = Time.timeScale;
            oldRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.captureDeltaTime = Qa.fixedTestDeltaTime;
            waitingFor = "the test to start";
        }

        [UnityTearDown]
        public IEnumerator RestoreState()
        {
            Keys?.Dispose();
            Keys = null;
            if (Arena != null)
            {
                Scene arena = SceneManager.GetActiveScene();
                Scene empty = SceneManager.CreateScene("QaEmpty" + emptyScenes++);
                SceneManager.SetActiveScene(empty);
                if (arena.path == QaArenaBuild.ScenePath)
                {
                    yield return SceneManager.UnloadSceneAsync(arena);
                }

                Arena.Dispose();
                Arena = null;
                Game.CallStatic("ArenaSession", "ResetTime");
                Game.CallStatic("SquadMatchSetup", "ForgetChoices");
            }

            Time.captureDeltaTime = oldCaptureDeltaTime;
            Time.timeScale = oldTimeScale;
            Application.runInBackground = oldRunInBackground;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            foreach (KeyValuePair<string, string> saved in savedAssets)
            {
                Assert.That(JsonUtility.ToJson(LoadAsset<ScriptableObject>(saved.Key)), Is.EqualTo(saved.Value), "The test changed a saved asset: " + saved.Key);
            }
        }

        internal static T LoadAsset<T>(string path) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            T asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset != null, Is.True, path + " is missing.");
            return asset;
#else
            Assert.Ignore("These tests run in the Editor only.");
            return null;
#endif
        }

        /// <summary>
        /// Runs a test step by step. It unpacks nested waits itself, so a failure inside one is reported right away
        /// instead of leaving the test hanging.
        /// </summary>
        protected IEnumerator Run(IEnumerator test)
        {
            deadline = float.MaxValue;
            var steps = new Stack<IEnumerator>();
            steps.Push(test);
            while (steps.Count > 0)
            {
                IEnumerator step = steps.Peek();
                if (!step.MoveNext())
                {
                    steps.Pop();
                    continue;
                }

                if (step.Current is IEnumerator nested)
                {
                    steps.Push(nested);
                    continue;
                }

                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "The test took too long while waiting for " + waitingFor + ".");
                yield return step.Current;
            }
        }

        /// <summary>Loads the arena and waits until the match is being played, or until the select panel is open.</summary>
        private protected IEnumerator Load(QaSetup setup = null)
        {
            setup = setup ?? new QaSetup();
            if (setup.hero.Length == 0)
            {
                setup.hero = Qa.defaultCharacter;
            }

            Keys = new QaInput();
            Arena = new QaArena(setup);
            deadline = Time.realtimeSinceStartup + 120f;
            Arena.Load();
            yield return Until(() => Arena.Loads == 1, "the arena to load");
            deadline = Time.realtimeSinceStartup + Qa.perTestTimeout;
            if (!setup.skipPanel)
            {
                yield return Until(() => Arena.FindAll("SquadSelectPanel").Count == 1, "the select panel");
                yield break;
            }

            yield return Until(() => Arena.Squad.Get<bool>("IsRunning"), "both teams to spawn");
            if (!setup.liveBots)
            {
                Arena.FreezeBots();
            }

            if (setup.shortCountdown)
            {
                yield return Until(() => Arena.Phase == "Playing", "the match to start");
            }
        }

        // ---------------------------------------------------------------- Waiting

        protected IEnumerator Wait(float gameSeconds)
        {
            waitingFor = gameSeconds + " game seconds to pass";
            Waited = 0f;
            while (Waited < gameSeconds - 0.0001f)
            {
                yield return null;
                Waited += Time.deltaTime;
            }
        }

        protected IEnumerator Until(Func<bool> condition, string what, float maxGameSeconds = float.MaxValue)
        {
            waitingFor = what;
            Waited = 0f;
            while (!condition())
            {
                Assert.That(Waited, Is.LessThanOrEqualTo(maxGameSeconds), "Still waiting for " + what + " after " + Waited.ToString("0.00") + " game seconds.");
                yield return null;
                Waited += Time.deltaTime;
            }
        }

        /// <summary>For menus, where game time stands still.</summary>
        protected IEnumerator WaitUnscaled(float seconds)
        {
            waitingFor = "a menu to accept input";
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                yield return null;
            }
        }

        protected static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        // ---------------------------------------------------------------- Input

        protected IEnumerator Hold(QaButton button, float gameSeconds)
        {
            Keys.Press(button);
            yield return Wait(gameSeconds);
            Keys.Release(button);
            yield return null;
        }

        /// <summary>A short press that also works while game time stands still.</summary>
        protected IEnumerator PressOnce(QaButton button)
        {
            Keys.Press(button);
            yield return Frames(2);
            Keys.Release(button);
            yield return Frames(2);
        }
    }
}
