using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>Hero select, countdown, match end, respawns, rematch, and changing hero.</summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    [PrebuildSetup(typeof(QaArenaBuild))]
    [PostBuildCleanup(typeof(QaArenaBuild))]
    public sealed class MatchFlowTests : QaTestBase
    {
        [UnityTest]
        public IEnumerator Confirming_the_select_panel_starts_the_countdown([Values(QaDevice.Keyboard, QaDevice.Gamepad)] QaDevice device)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { skipPanel = false, shortCountdown = false });
                Keys.Device = device;
                Assert.That(Arena.Phase, Is.EqualTo("PreMatch"));
                Assert.That(Time.timeScale, Is.EqualTo(0f), "Nothing moves behind the panel.");
                yield return WaitUnscaled(0.5f);
                // One press per row. A few spare ones, so an extra step in the panel does not fail this test.
                for (int i = 0; i < 8 && Arena.Phase == "PreMatch"; i++)
                {
                    yield return PressOnce(QaButton.Confirm);
                }

                Assert.That(Arena.Phase, Is.EqualTo("Countdown"));
                Assert.That(Arena.Bots.Count, Is.EqualTo(9));
            }
        }

        [UnityTest]
        public IEnumerator Countdown_holds_the_match_until_go()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { shortCountdown = false, liveBots = true });
                Assert.That(Arena.Phase, Is.EqualTo("Countdown"));
                int seconds = Arena.Flow.Get<int>("countdownSeconds");
                Component melee = Arena.HeroPart("RobotMeleeController");
                List<Component> bots = Arena.Bots;
                List<Vector3> botStarts = bots.Select(bot => bot.transform.position).ToList();
                Vector3 heroStart = Arena.Hero.transform.position;
                var numbers = new List<int>();
                float counted = 0f;

                Keys.Press(QaButton.Forward);
                Keys.Press(QaButton.Transform);
                while (Arena.Phase == "Countdown")
                {
                    int number = Arena.Match.Get<int>("CountdownNumber");
                    if (numbers.Count == 0 || numbers[numbers.Count - 1] != number)
                    {
                        numbers.Add(number);
                    }

                    Assert.That(Time.timeScale, Is.EqualTo(0f));
                    Assert.That(melee.Get<bool>("IsSwinging"), Is.False);
                    Assert.That(Arena.Match.Get<float>("ElapsedTime"), Is.EqualTo(0f), "The match clock waits for GO.");
                    Assert.That(HorizontalGap(Arena.Hero.transform.position, heroStart), Is.LessThan(0.01f), "The hero waits for GO.");
                    for (int i = 0; i < bots.Count; i++)
                    {
                        Assert.That(HorizontalGap(bots[i].transform.position, botStarts[i]), Is.LessThan(0.01f), bots[i].name + " waits for GO.");
                    }

                    yield return null;
                    // The game counts a slow frame as 0.1 s at most, so numbers are never skipped.
                    counted += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                }

                Assert.That(Arena.Phase, Is.EqualTo("Playing"));
                Assert.That(Arena.HeroPart("CharacterFormController").Text("CurrentForm"), Is.EqualTo("Robot"), "A press during the countdown does nothing.");
                Assert.That(numbers, Is.EqualTo(Enumerable.Range(1, seconds).Reverse()), "Numbers on screen.");
                Assert.That(counted, Is.EqualTo(seconds).Within(Qa.timeTolerance + 0.1f), "Seconds counted down.");
                Assert.That(Arena.Match.Get<float>("GoBannerRemaining"), Is.GreaterThan(0f), "GO! is showing.");
                Assert.That(Time.timeScale, Is.EqualTo(1f));

                yield return Wait(1f);
                Assert.That(HorizontalGap(Arena.Hero.transform.position, heroStart), Is.GreaterThan(1f), "The hero moves after GO.");
                Assert.That(bots.Where((bot, i) => HorizontalGap(bot.transform.position, botStarts[i]) > 1f), Is.Not.Empty, "Bots move after GO.");
            }
        }

        [UnityTest]
        public IEnumerator Reaching_the_target_score_ends_the_match_once([Values("Vanguard", "Syndicate")] string winner)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { targetScore = Qa.testTargetScore });
                EventProbe ended = EventProbe.On(Arena.Match, "MatchEnded");
                yield return WinFor(winner);
                Assert.That(Waited, Is.EqualTo(Qa.testTargetScore / (float)Arena.Rules.Call("ScorePerSecond", 3)).Within(Qa.timeTolerance), "Seconds to win with three caches.");
                yield return Frames(30);

                Assert.That(ended.Count, Is.EqualTo(1), "MatchEnded fires once.");
                Assert.That(ended.Last, Is.EqualTo(winner + "Wins"));
                Assert.That(Arena.Match.Text("EndReason"), Is.EqualTo("TargetReached"));
                Assert.That(Arena.ShownScore(winner), Is.EqualTo(Qa.testTargetScore));
                Assert.That(Time.timeScale, Is.EqualTo(0f), "The arena is frozen.");
                string heroTeam = QaArena.MemberOf(Arena.HeroPart("CharacterFormController")).Text("Team");
                AssertResult(winner == heroTeam ? "VICTORY!" : "DEFEAT");
            }
        }

        [UnityTest]
        public IEnumerator Time_up_with_equal_scores_is_a_draw()
        {
            return Run(Body());

            IEnumerator Body()
            {
                const float duration = 3f;
                yield return Load(new QaSetup { matchDuration = duration });
                EventProbe ended = EventProbe.On(Arena.Match, "MatchEnded");
                Arena.GiveCache(0, "Vanguard");
                Arena.GiveCache(2, "Syndicate");
                yield return Until(() => Arena.Phase == "Ended", "the time to run out", duration + 1f);
                yield return Frames(10);

                Assert.That(Arena.Match.Get<float>("ElapsedTime"), Is.EqualTo(duration).Within(Qa.timeTolerance));
                Assert.That(Arena.ShownScore("Vanguard"), Is.GreaterThan(0));
                Assert.That(Arena.ShownScore("Vanguard"), Is.EqualTo(Arena.ShownScore("Syndicate")));
                Assert.That(ended.Count, Is.EqualTo(1));
                Assert.That(ended.Last, Is.EqualTo("Draw"));
                Assert.That(Arena.Match.Text("EndReason"), Is.EqualTo("TimeUp"));
                AssertResult("DRAW");
            }
        }

        [UnityTest]
        public IEnumerator Respawn_delay_grows_with_match_progress(
            [Values("earlyRespawnDelay", "midRespawnDelay", "lateRespawnDelay")] string stage)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                float progress = stage == "earlyRespawnDelay" ? 0f : Arena.Flow.Get<float>(stage == "midRespawnDelay" ? "midRespawnProgress" : "lateRespawnProgress") + 0.01f;
                Arena.Match.Get<object>("score").Set("vanguard", progress * Arena.Rules.Get<int>("targetScore"));
                yield return Frames(2);
                float expected = Arena.Flow.Get<float>(stage);
                Assert.That(Arena.Match.Get<float>("CurrentRespawnDelay"), Is.EqualTo(expected).Within(0.001f));

                Component form = Arena.HeroPart("CharacterFormController");
                form.Call("ToggleForm");
                Component ally = Arena.Bot("Vanguard", "Tank");
                Component enemy = Arena.Bot("Syndicate", "Tank");
                Arena.Health.Call("ApplyDamage", 99999f, Arena.Hero.transform.position);
                Assert.That(Arena.Health.Get<bool>("IsRespawning"), Is.True);
                foreach (Component bot in new[] { ally, enemy })
                {
                    QaArena.KnockOut(bot);
                    // Bots count down their own respawn, so these two have to run again.
                    ((Behaviour)bot).enabled = true;
                }

                float heroTime = -1f;
                float allyTime = -1f;
                float enemyTime = -1f;
                float time = 0f;
                while (heroTime < 0f || allyTime < 0f || enemyTime < 0f)
                {
                    Assert.That(time, Is.LessThan(expected + 1f), "Somebody did not respawn.");
                    yield return null;
                    time += Time.deltaTime;
                    heroTime = heroTime < 0f && Arena.Health.Get<bool>("IsAlive") ? time : heroTime;
                    allyTime = allyTime < 0f && ally.Get<bool>("IsAlive") ? time : allyTime;
                    enemyTime = enemyTime < 0f && enemy.Get<bool>("IsAlive") ? time : enemyTime;
                    foreach (Component bot in new[] { ally, enemy })
                    {
                        // Only on the frame it comes back. After that it is free to drive off.
                        if (time == (bot == ally ? allyTime : enemyTime))
                        {
                            Assert.That(bot.Get<bool>("IsAlt"), Is.False, bot.name + " comes back as a robot.");
                            Assert.That(bot.Get<float>("HealthNormalized"), Is.EqualTo(1f), bot.name + " comes back with full health.");
                        }
                    }
                }

                Assert.That(heroTime, Is.EqualTo(expected).Within(Qa.timeTolerance), "Player respawn.");
                Assert.That(allyTime, Is.EqualTo(expected).Within(Qa.timeTolerance), "Vanguard bot respawn.");
                Assert.That(enemyTime, Is.EqualTo(expected).Within(Qa.timeTolerance), "Syndicate bot respawn.");
                Assert.That(form.Text("CurrentForm"), Is.EqualTo("Robot"), "The hero comes back as a robot.");
                Assert.That(Arena.Health.Get<float>("HealthNormalized"), Is.EqualTo(1f));
                AssertAtBase(Arena.Hero.transform.position, "vanguardSpawn", "The hero");
                AssertAtBase(ally.transform.position, "vanguardSpawn", "The Vanguard bot");
                AssertAtBase(enemy.transform.position, "syndicateSpawn", "The Syndicate bot");
            }
        }

        [UnityTest]
        public IEnumerator Rematch_starts_clean_with_the_same_hero_and_difficulty([Values(QaDevice.Keyboard, QaDevice.Gamepad)] QaDevice device)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { hero = Qa.airCharacter, normal = true, targetScore = Qa.testTargetScore, shortCountdown = false });
                Keys.Device = device;
                yield return Until(() => Arena.Phase == "Playing", "GO");
                Component firstMatch = Arena.Match;
                QaArena.KnockOut(Arena.Bot("Vanguard", "Tank"));
                yield return WinFor("Vanguard");

                // REMATCH is preselected, so one press is enough.
                yield return WaitForResultButtons();
                yield return PressOnce(QaButton.Confirm);
                yield return Until(() => Arena.Loads == 2, "the rematch to load");
                yield return Until(() => Arena.Squad.Get<bool>("IsRunning"), "both teams to spawn");

                Assert.That(firstMatch == null, Is.True, "The old match is gone.");
                Assert.That(Arena.Phase, Is.EqualTo("Countdown"), "A rematch skips the panel and counts down again.");
                Assert.That(Arena.ShownScore("Vanguard"), Is.EqualTo(0));
                Assert.That(Arena.ShownScore("Syndicate"), Is.EqualTo(0));
                foreach (Component cache in Arena.Caches)
                {
                    Assert.That(cache.Text("Owner"), Is.EqualTo("none"));
                    Assert.That(cache.Get<float>("Progress"), Is.EqualTo(0f));
                }

                Assert.That(Arena.Bots.Count, Is.EqualTo(9));
                Assert.That(Arena.Bots.All(bot => bot.Get<bool>("IsAlive") && bot.Get<float>("HealthNormalized") >= 1f), Is.True, "Every bot starts with full health.");
                Assert.That(Arena.Health.Get<float>("HealthNormalized"), Is.EqualTo(1f));
                Assert.That(Arena.HeroPart("CharacterFormController").Get<string>("CharacterDisplayName"), Is.EqualTo(Qa.airCharacter), "Same hero.");
                Assert.That(Game.GetStatic<bool>("SquadMatchSetup", "IsNormalDifficulty"), Is.True, "Same difficulty.");
                Assert.That(Arena.FindAll("DominationHUD").Count, Is.EqualTo(1), "One HUD.");
                yield return Until(() => Arena.Phase == "Playing", "GO");
            }
        }

        [UnityTest]
        public IEnumerator Changing_hero_returns_to_the_select_panel([Values(QaDevice.Keyboard, QaDevice.Gamepad)] QaDevice device)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { targetScore = 1 });
                Keys.Device = device;
                yield return WinFor("Syndicate");
                yield return WaitForResultButtons();
                yield return PressOnce(QaButton.Down);
                yield return PressOnce(QaButton.Confirm);
                yield return Until(() => Arena.Loads == 2, "the arena to load again");
                yield return Until(() => Arena.FindAll("SquadSelectPanel").Count == 1, "the select panel");
                Assert.That(Arena.Phase, Is.EqualTo("PreMatch"));
                Assert.That(Arena.Bots, Is.Empty, "No bots before START.");
            }
        }

        // ---------------------------------------------------------------- Helpers

        IEnumerator WinFor(string team)
        {
            for (int i = 0; i < 3; i++)
            {
                Arena.GiveCache(i, team);
            }

            yield return Until(() => Arena.Phase == "Ended", team + " to win", 10f);
        }

        IEnumerator WaitForResultButtons()
        {
            yield return WaitUnscaled(Arena.Rules.Get<float>("resultInputDelay") + 0.1f);
        }

        void AssertResult(string title)
        {
            Component hud = Arena.Find("DominationHUD");
            Assert.That(hud.Get<GameObject>("resultRoot").activeInHierarchy, Is.True, "The result screen is open.");
            Assert.That(hud.Get<UnityEngine.UI.Text>("resultTitle").text, Is.EqualTo(title));
        }

        /// <summary>Bots may already have taken a step or two when this is checked.</summary>
        void AssertAtBase(Vector3 position, string zone, string who)
        {
            Transform[] points = Arena.Match.Get<Component>(zone).Get<Transform[]>("spawnPoints");
            Assert.That(points.Min(point => HorizontalGap(point.position, position)), Is.LessThan(3f), who + " comes back at its own base.");
        }

        static float HorizontalGap(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
