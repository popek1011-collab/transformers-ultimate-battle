using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>Capturing, contesting, and losing a Flux Core cache. Bots stand still, so only the placed ones count.</summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    [PrebuildSetup(typeof(QaArenaBuild))]
    [PostBuildCleanup(typeof(QaArenaBuild))]
    public sealed class CacheCaptureTests : QaTestBase
    {
        const float Standing = 0.05f;

        Component A => Arena.Caches[0];
        float CaptureTime => Arena.Rules.Get<float>("captureTime");
        float NeutralizeTime => Arena.Rules.Get<float>("neutralizeTime");

        [UnityTest]
        public IEnumerator Neutral_cache_is_captured_after_the_capture_time([Values("Vanguard", "Syndicate")] string team)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                Assert.That(A.Text("Owner"), Is.EqualTo("none"), "Caches start neutral.");
                PutInRing(Arena.Bot(team, "Tank"), 2f);
                yield return Until(() => A.Text("Owner") != "none", "the capture", CaptureTime + 1f);
                Assert.That(A.Text("Owner"), Is.EqualTo(team));
                Assert.That(Waited, Is.EqualTo(CaptureTime).Within(Qa.timeTolerance), "Seconds to capture.");
            }
        }

        [UnityTest]
        public IEnumerator Both_teams_in_the_ring_pause_the_capture()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                Component rival = Arena.Bot("Syndicate", "Tank");
                Vector3 away = rival.transform.position;
                PutInRing(Arena.Bot("Vanguard", "Tank"), 2f);
                yield return Wait(CaptureTime * 0.4f);

                PutInRing(rival, -2f);
                yield return Frames(1);
                float before = A.Get<float>("Progress");
                Assert.That(before, Is.EqualTo(0.4f).Within(0.05f), "Progress before the rival arrives.");
                Assert.That(A.Get<bool>("IsContested"), Is.True);
                yield return Wait(1f);
                Assert.That(A.Get<float>("Progress"), Is.EqualTo(before).Within(0.0001f), "A contested cache keeps its progress.");

                QaArena.Place(rival, away);
                yield return Until(() => A.Text("Owner") == "Vanguard", "the capture to finish", CaptureTime);
                Assert.That(Waited, Is.EqualTo(CaptureTime * (1f - before)).Within(Qa.timeTolerance), "Only the rest of the capture is left.");
            }
        }

        [UnityTest]
        public IEnumerator Enemy_cache_turns_neutral_and_can_then_be_captured([Values("Vanguard", "Syndicate")] string attackers)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                string owners = attackers == "Vanguard" ? "Syndicate" : "Vanguard";
                Arena.GiveCache(0, owners);
                PutInRing(Arena.Bot(attackers, "Tank"), 2f);
                yield return Until(() => A.Text("Owner") != owners, "the cache to turn neutral", NeutralizeTime + 1f);
                Assert.That(A.Text("Owner"), Is.EqualTo("none"), "It turns neutral before it changes hands.");
                Assert.That(Waited, Is.EqualTo(NeutralizeTime).Within(Qa.timeTolerance), "Seconds to neutralize.");

                yield return Until(() => A.Text("Owner") != "none", "the capture", CaptureTime + 1f);
                Assert.That(A.Text("Owner"), Is.EqualTo(attackers));
                Assert.That(Waited, Is.EqualTo(CaptureTime).Within(Qa.timeTolerance), "Seconds to capture.");
            }
        }

        [UnityTest]
        public IEnumerator Knocked_out_bot_does_not_capture()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                Component bot = Arena.Bot("Vanguard", "Tank");
                PutInRing(bot, 2f);
                QaArena.KnockOut(bot);
                yield return Wait(1f);
                AssertUntouched(A);
            }
        }

        [UnityTest]
        public IEnumerator Player_captures_only_while_alive()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                Arena.PlaceHero(A.transform.position + new Vector3(2f, Standing, 0f));
                yield return Wait(1f);
                float progress = A.Get<float>("Progress");
                Assert.That(progress, Is.EqualTo(1f / CaptureTime).Within(0.05f), "A living hero captures.");

                Arena.Health.Call("ApplyDamage", 99999f, Arena.Hero.transform.position);
                Assert.That(Arena.Health.Get<bool>("IsRespawning"), Is.True);
                yield return Wait(1f);
                Assert.That(A.Get<float>("Progress"), Is.EqualTo(progress).Within(0.0001f), "A knocked-out hero does not.");
            }
        }

        [UnityTest]
        public IEnumerator Pve_units_do_not_capture()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { pve = true });
                yield return Wait(CaptureTime + 0.5f);
                List<Component> inside = Arena.FindAll("PveUnit").Where(unit => unit.Get<bool>("IsAlive") && (bool)A.Call("Contains", unit.transform.position)).ToList();
                Assert.That(inside, Is.Not.Empty, "A Guardian should be standing in the ring.");
                AssertUntouched(A);
            }
        }

        [UnityTest]
        public IEnumerator Air_column_above_the_ring_captures_up_to_the_flight_ceiling()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                float top = Arena.Rules.Get<float>("captureHeight");
                Component flyer = Arena.Bot("Vanguard", "Marksman");
                flyer.Call("SetForm", true);

                QaArena.Place(flyer, A.transform.position + new Vector3(2f, top + 1f, 0f));
                yield return Wait(0.5f);
                AssertUntouched(A);

                QaArena.Place(flyer, A.transform.position + new Vector3(2f, top, 0f));
                yield return Until(() => A.Text("Owner") == "Vanguard", "the capture from the air", CaptureTime + 1f);
                Assert.That(Waited, Is.EqualTo(CaptureTime).Within(Qa.timeTolerance), "Seconds to capture.");
            }
        }

        void PutInRing(Component bot, float side)
        {
            QaArena.Place(bot, A.transform.position + new Vector3(side, Standing, 0f));
        }

        static void AssertUntouched(Component cache)
        {
            Assert.That(cache.Text("Owner"), Is.EqualTo("none"));
            Assert.That(cache.Get<float>("Progress"), Is.EqualTo(0f));
        }
    }
}
