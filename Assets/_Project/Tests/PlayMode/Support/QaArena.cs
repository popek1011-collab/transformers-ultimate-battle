using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MetalShift.Tests
{
    /// <summary>What a test wants from its arena. The defaults give a calm match that is already running.</summary>
    sealed class QaSetup
    {
        /// <summary>Empty picks the default hero in QaTestConfig.</summary>
        public string hero = "";
        public bool normal = false;
        /// <summary>Skip the select panel and start with the hero above.</summary>
        public bool skipPanel = true;
        /// <summary>Start playing right away instead of after 3, 2, 1.</summary>
        public bool shortCountdown = true;
        /// <summary>Let bots think and move. Otherwise they stand still but still count as living participants.</summary>
        public bool liveBots = false;
        public bool pve = false;
        /// <summary>0 keeps the saved value.</summary>
        public int targetScore = 0;
        public float matchDuration = 0f;
    }

    /// <summary>
    /// The loaded Domination arena. Every rule change goes to a runtime copy of the config, also after a rematch.
    /// </summary>
    sealed class QaArena : IDisposable
    {
        readonly QaSetup setup;
        readonly List<Object> copies = new List<Object>();
        Scene scene;

        /// <summary>1 after loading, 2 after a rematch or hero change.</summary>
        public int Loads { get; private set; }
        public Component Match { get; private set; }
        public Component Squad { get; private set; }
        public Component Switcher { get; private set; }
        public Component Health { get; private set; }
        public Component[] Caches { get; private set; }
        /// <summary>The runtime copies used by this match.</summary>
        public ScriptableObject Rules { get; private set; }
        public ScriptableObject Flow { get; private set; }

        public string Phase => Match.Text("Phase");
        public GameObject Hero => Switcher.Get<GameObject>("ActivePlayer");
        public List<Component> Bots => FindAll("SquadBot");

        public QaArena(QaSetup setup)
        {
            this.setup = setup;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        public void Load()
        {
            Game.CallStatic("SquadMatchSetup", "ForgetChoices");
            if (setup.skipPanel)
            {
                // The one place that knows how the game stores the chosen hero and difficulty.
                Assert.That(setup.hero, Is.EqualTo("Torque").Or.EqualTo("Kestrel"), "This hero cannot be played yet.");
                Game.SetStatic("SquadMatchSetup", "hasChosen", true);
                // ForgetChoices has just put full 5v5 teams back, so only these two need setting.
                object choices = Game.GetStatic<object>("SquadMatchSetup", "choices");
                choices.Set("kestrel", setup.hero == "Kestrel");
                choices.Set("normal", setup.normal);
                Game.SetStatic("SquadMatchSetup", "choices", choices);
            }

#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(QaArenaBuild.ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("These tests run in the Editor only.");
#endif
        }

        /// <summary>Runs after Awake and before Start, so the match never plays a frame with the wrong rules.</summary>
        void OnSceneLoaded(Scene loaded, LoadSceneMode mode)
        {
            if (loaded.path != QaArenaBuild.ScenePath)
            {
                return;
            }

            scene = loaded;
            Match = Find("DominationMatchController");
            Squad = Find("SquadMatchSetup");
            Switcher = Find("SandboxCharacterSwitcher");
            Health = Find("PlayerHealth");
            Caches = Match.Get<Array>("caches").Cast<Component>().ToArray();

            Rules = Copy(Match.Get<ScriptableObject>("config"));
            if (setup.targetScore > 0)
            {
                Rules.Set("targetScore", setup.targetScore);
            }

            if (setup.matchDuration > 0f)
            {
                Rules.Set("matchDuration", setup.matchDuration);
            }

            Match.Set("config", Rules);
            foreach (Component cache in Caches)
            {
                cache.Set("config", Rules);
            }

            Flow = Copy(Match.Get<ScriptableObject>("flow"));
            if (setup.shortCountdown)
            {
                Flow.Set("countdownSeconds", 0);
            }

            Match.Set("flow", Flow);
            if (!setup.pve)
            {
                ((Behaviour)Find("PveDirector")).enabled = false;
            }

            Loads++;
        }

        ScriptableObject Copy(ScriptableObject asset)
        {
            Assert.That(asset != null, Is.True, "The arena has an empty config link. Run MetalShift > Build Domination Arena.");
            ScriptableObject copy = Object.Instantiate(asset);
            copies.Add(copy);
            return copy;
        }

        public void FreezeBots()
        {
            foreach (Component bot in Bots)
            {
                ((Behaviour)bot).enabled = false;
            }
        }

        // ---------------------------------------------------------------- Finding things

        public List<Component> FindAll(string type)
        {
            Type wanted = Game.TypeOf(type);
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(wanted, true)).ToList();
        }

        /// <summary>The only one of its kind in the arena.</summary>
        public Component Find(string type)
        {
            List<Component> found = FindAll(type);
            Assert.That(found.Count, Is.EqualTo(1), "Number of " + type + " in the arena. If this is 0, run MetalShift > Build Domination Arena.");
            return found[0];
        }

        public Component HeroPart(string type)
        {
            Component part = Hero.GetComponent(Game.TypeOf(type));
            Assert.That(part != null, Is.True, Hero.name + " has no " + type + ".");
            return part;
        }

        public Component Bot(string team, string role)
        {
            Component bot = Bots.Find(one => one.Text("Team") == team && one.Text("Role") == role);
            Assert.That(bot != null, Is.True, "There is no " + team + " " + role + " bot.");
            return bot;
        }

        public static string NameOf(Component bot)
        {
            return bot.Get<object>("Character").Get<string>("displayName");
        }

        public static Component MemberOf(Component unit)
        {
            return unit.GetComponent(Game.TypeOf("TeamMember"));
        }

        // ---------------------------------------------------------------- Setting up a situation

        public static void Place(Component unit, Vector3 position)
        {
            // A CharacterController undoes direct moves while it is on. Knocked-out bots keep theirs off.
            CharacterController body = unit.GetComponent<CharacterController>();
            bool wasOn = body.enabled;
            body.enabled = false;
            unit.transform.position = position;
            body.enabled = wasOn;
            Physics.SyncTransforms();
        }

        public void PlaceHero(Vector3 position)
        {
            HeroPart("CharacterFormController").Call("ForceRobotGrounded", position, Quaternion.identity);
            Physics.SyncTransforms();
        }

        public static void KnockOut(Component bot)
        {
            bot.Call("TakeHit", 99999f);
            Assert.That(bot.Get<bool>("IsAlive"), Is.False, NameOf(bot) + " should be knocked out.");
        }

        /// <summary>Gives a cache to a team at once, by running the real capture rules for a long time.</summary>
        public void GiveCache(int index, string team)
        {
            Caches[index].Get<object>("state").Call("Tick", team == "Vanguard", team == "Syndicate", 1000f,
                Rules.Get<float>("captureTime"), Rules.Get<float>("neutralizeTime"));
            Assert.That(Caches[index].Text("Owner"), Is.EqualTo(team));
        }

        /// <summary>The score with its fraction. The HUD shows whole points only.</summary>
        public float RawScore(string team)
        {
            return Match.Get<object>("score").Get<float>(team == "Vanguard" ? "vanguard" : "syndicate");
        }

        public int ShownScore(string team)
        {
            return (int)Match.Call("ScoreFor", Enum.Parse(Game.TypeOf("Team"), team));
        }

        public void Dispose()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            foreach (Object copy in copies)
            {
                Object.Destroy(copy);
            }
        }
    }
}
