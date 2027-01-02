using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>Points per second for held caches.</summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    [PrebuildSetup(typeof(QaArenaBuild))]
    [PostBuildCleanup(typeof(QaArenaBuild))]
    public sealed class ScoringTests : QaTestBase
    {
        const float MeasureSeconds = 2f;

        [UnityTest]
        public IEnumerator Held_caches_set_the_score_rate([Values("Vanguard", "Syndicate")] string team)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                string rivals = team == "Vanguard" ? "Syndicate" : "Vanguard";
                float[] multipliers = Arena.Rules.Get<float[]>("cacheMultipliers");
                float basePoints = Arena.Rules.Get<float>("basePointsPerSecond");
                for (int held = 0; held <= 3; held++)
                {
                    if (held > 0)
                    {
                        Arena.GiveCache(held - 1, team);
                    }

                    float before = Arena.RawScore(team);
                    yield return Wait(MeasureSeconds);
                    float gained = Arena.RawScore(team) - before;
                    Assert.That(gained, Is.EqualTo(basePoints * multipliers[held] * Waited).Within(Qa.scoreTolerance), "Points gained with " + held + " caches.");
                }

                Assert.That(Arena.RawScore(rivals), Is.EqualTo(0f), "The other team holds nothing.");
                Assert.That(Arena.ShownScore(team), Is.EqualTo(Mathf.FloorToInt(Arena.RawScore(team) + 0.001f)), "The shown score is the whole points.");
            }
        }

        [UnityTest]
        public IEnumerator Pausing_stops_the_score_and_the_clock()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                Arena.GiveCache(0, "Vanguard");
                yield return Wait(0.5f);
                Game.CallStatic("GamePauseState", "SetPaused", true);
                float score = Arena.RawScore("Vanguard");
                float played = Arena.Match.Get<float>("ElapsedTime");
                Assert.That(score, Is.GreaterThan(0f));
                yield return Wait(1f);
                Assert.That(Arena.RawScore("Vanguard"), Is.EqualTo(score));
                Assert.That(Arena.Match.Get<float>("ElapsedTime"), Is.EqualTo(played));

                Game.CallStatic("GamePauseState", "SetPaused", false);
                yield return Wait(0.5f);
                Assert.That(Arena.RawScore("Vanguard"), Is.GreaterThan(score), "Scoring goes on after the pause.");
            }
        }

        [UnityTest]
        public IEnumerator Ended_match_stops_the_score()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { targetScore = 1 });
                Arena.GiveCache(0, "Syndicate");
                yield return Until(() => Arena.Phase == "Ended", "the match to end", 3f);
                float score = Arena.RawScore("Syndicate");

                // The result screen freezes time. Scoring has to stay off even if something starts it again.
                Time.timeScale = 1f;
                yield return Wait(1f);
                Assert.That(Arena.RawScore("Syndicate"), Is.EqualTo(score));
            }
        }
    }
}
