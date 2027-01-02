using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>
    /// The melee moves as they play since the v2-05 playtest. The Uppercut (Rising Cut) has no button of its own:
    /// a tap becomes one at an airborne target, and on the third landed hit in a row.
    /// </summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    [PrebuildSetup(typeof(QaArenaBuild))]
    [PostBuildCleanup(typeof(QaArenaBuild))]
    public sealed class MeleeTests : QaTestBase
    {
        static readonly Vector3 HeroSpot = new Vector3(0f, 0.05f, -3f);
        static readonly Vector3 InFront = new Vector3(0f, 0.05f, 0f);
        /// <summary>About 55 degrees to the right of the hero once the step-in is over.</summary>
        static readonly Vector3 ToTheSide = new Vector3(2.5f, 0.05f, -0.2f);

        Component Melee => Arena.HeroPart("RobotMeleeController");
        object Config => Melee.Get<object>("Config");
        bool Swinging => Melee.Get<bool>("IsSwinging");
        string Move => Melee.Text("CurrentMove");

        [UnityTest]
        public IEnumerator Tap_is_a_side_swipe_with_a_wide_arc([Values(QaDevice.Keyboard, QaDevice.Gamepad)] QaDevice device)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Prepare(device);
                Component front = Put(Arena.Bot("Syndicate", "Brawler"), InFront);
                Component side = Put(Arena.Bot("Syndicate", "Tank"), ToTheSide);
                float frontHealth = HealthOf(front);
                float sideHealth = HealthOf(side);

                yield return Hold(QaButton.Melee, Qa.meleeTapSeconds);
                yield return FinishSwing("SideSwipe");
                Assert.That(frontHealth - HealthOf(front), Is.EqualTo(DamageOf("sideSwipe")).Within(0.01f), "One hit on the target in front.");
                Assert.That(sideHealth - HealthOf(side), Is.EqualTo(DamageOf("sideSwipe")).Within(0.01f), "One hit on the target to the side.");
            }
        }

        [UnityTest]
        public IEnumerator Hold_and_release_is_an_overhead_slam_that_breaks_armor([Values(QaDevice.Keyboard, QaDevice.Gamepad)] QaDevice device)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Prepare(device);
                Component tank = Arena.Bot("Syndicate", "Tank");
                tank.Call("SetForm", true);
                Put(tank, InFront);
                Assert.That(tank.Get<float>("Height"), Is.LessThan(2f), "The target is as low as a car.");
                float health = HealthOf(tank);

                yield return Hold(QaButton.Melee, Qa.meleeHoldSeconds);
                yield return FinishSwing("OverheadSlam");
                float damage = health - HealthOf(tank);
                Assert.That(damage, Is.EqualTo(DamageOf("overheadSlam")).Within(0.01f), "One hit.");
                Assert.That(damage, Is.GreaterThan(DamageOf("sideSwipe")), "A slam hurts more than a Side Swipe.");
                Assert.That(StaggerOf(tank), Is.EqualTo(Config.Get<float>("armorStaggerTime")).Within(0.01f), "An armored target is staggered.");
            }
        }

        [UnityTest]
        public IEnumerator Side_swipe_does_not_break_armor()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Prepare(QaDevice.Keyboard);
                Component tank = Put(Arena.Bot("Syndicate", "Tank"), InFront);
                float health = HealthOf(tank);
                yield return Hold(QaButton.Melee, Qa.meleeTapSeconds);
                yield return FinishSwing("SideSwipe");
                Assert.That(HealthOf(tank), Is.LessThan(health));
                Assert.That(StaggerOf(tank), Is.LessThan(Config.Get<float>("armorStaggerTime") * 0.5f));
            }
        }

        [UnityTest]
        public IEnumerator Tap_at_an_airborne_target_is_an_uppercut([Values(QaDevice.Keyboard, QaDevice.Gamepad)] QaDevice device)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Prepare(device);
                Component flyer = Arena.Bot("Syndicate", "Marksman");
                flyer.Call("SetForm", true);
                Put(flyer, InFront + Vector3.up * 4f);
                float health = HealthOf(flyer);
                yield return Hold(QaButton.Melee, Qa.meleeTapSeconds);
                yield return FinishSwing("Uppercut");
                Assert.That(health - HealthOf(flyer), Is.EqualTo(DamageOf("uppercut")).Within(0.01f), "One hit.");
            }
        }

        [UnityTest]
        public IEnumerator Third_landed_tap_in_a_row_is_an_uppercut()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Prepare(QaDevice.Gamepad);
                Assert.That(Config.Get<int>("hitsBeforeUppercut"), Is.EqualTo(3), "This test is written for a rhythm of three.");
                Component tank = Put(Arena.Bot("Syndicate", "Tank"), InFront);
                foreach (string move in new[] { "SideSwipe", "DownChop", "Uppercut", "SideSwipe" })
                {
                    tank.Call("Heal", 99999f);
                    float health = HealthOf(tank);
                    yield return Hold(QaButton.Melee, Qa.meleeTapSeconds);
                    yield return FinishSwing(move);
                    Assert.That(HealthOf(tank), Is.LessThan(health), move + " should land.");
                }
            }
        }

        [UnityTest]
        public IEnumerator Melee_does_not_hurt_allies()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Prepare(QaDevice.Keyboard);
                Component ally = Put(Arena.Bot("Vanguard", "Tank"), ToTheSide);
                Component enemy = Put(Arena.Bot("Syndicate", "Tank"), InFront);
                float allyHealth = HealthOf(ally);
                float enemyHealth = HealthOf(enemy);
                yield return Hold(QaButton.Melee, Qa.meleeTapSeconds);
                yield return FinishSwing("SideSwipe");
                Assert.That(HealthOf(enemy), Is.LessThan(enemyHealth), "The swing should hit the enemy.");
                Assert.That(HealthOf(ally), Is.EqualTo(allyHealth));
            }
        }

        [UnityTest]
        public IEnumerator Swing_cannot_be_canceled_into_another_swing()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Prepare(QaDevice.Keyboard);
                Component tank = Put(Arena.Bot("Syndicate", "Tank"), InFront);
                float health = HealthOf(tank);
                object slam = Config.Get<object>("overheadSlam");
                float total = slam.Get<float>("TotalTime");
                // Presses near the end are kept for the next swing on purpose, so mashing stops before that.
                float stopMashing = total - Config.Get<float>("InputBufferTime") - 0.1f;
                Assert.That(stopMashing, Is.GreaterThan(slam.Get<float>("ActiveEnd")), "Mashing should reach into the recovery.");

                yield return Hold(QaButton.Melee, Qa.meleeHoldSeconds);
                yield return Until(() => Swinging, "the slam to start", 0.3f);
                float lasted = 0f;
                bool down = false;
                int presses = 0;
                while (Swinging)
                {
                    Assert.That(Move, Is.EqualTo("OverheadSlam"), "The swing changed after " + lasted + " s.");
                    Assert.That(lasted, Is.LessThan(total * 2f), "The swing never ended.");
                    if (down)
                    {
                        Keys.Release(QaButton.Melee);
                        down = false;
                    }
                    else if (lasted < stopMashing)
                    {
                        Keys.Press(QaButton.Melee);
                        down = true;
                        presses++;
                    }

                    yield return null;
                    lasted += Time.deltaTime;
                }

                Assert.That(presses, Is.GreaterThan(5));
                // Hitstop adds a little on top, and the swing was already running when the clock started.
                Assert.That(lasted, Is.EqualTo(total + slam.Get<float>("hitstopTime")).Within(Qa.timeTolerance), "The swing plays in full.");
                Assert.That(health - HealthOf(tank), Is.EqualTo(DamageOf("overheadSlam")).Within(0.01f), "Mashing adds no extra hits.");
            }
        }

        // ---------------------------------------------------------------- Helpers

        IEnumerator Prepare(QaDevice device)
        {
            yield return Load(new QaSetup { hero = "Torque" });
            Keys.Device = device;
            Arena.PlaceHero(HeroSpot);
            // The camera aims the swing, so let it catch up and face the same way as the hero.
            Component rig = Arena.Find("ThirdPersonCameraRig");
            rig.Call("SetLookAngles", 0f, 20f);
            yield return Wait(0.5f);
        }

        /// <summary>Waits for the swing that was just asked for, checks which move it is, and lets it play out.</summary>
        IEnumerator FinishSwing(string move)
        {
            yield return Until(() => Swinging, "a " + move, 0.3f);
            Assert.That(Move, Is.EqualTo(move));
            yield return Until(() => !Swinging, move + " to end", 3f);
        }

        static Component Put(Component bot, Vector3 position)
        {
            QaArena.Place(bot, position);
            return bot;
        }

        static float HealthOf(Component bot)
        {
            return bot.Get<float>("Health");
        }

        /// <summary>Frozen bots keep the stagger they were given, so it can be read after the swing.</summary>
        static float StaggerOf(Component bot)
        {
            return bot.Get<object>("reaction").Get<float>("reactionTimer");
        }

        float DamageOf(string move)
        {
            return Config.Get<float>("damage") * Config.Get<object>(move).Get<float>("damageScale");
        }
    }
}
