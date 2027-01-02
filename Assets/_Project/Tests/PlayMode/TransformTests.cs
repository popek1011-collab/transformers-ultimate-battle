using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>Transforming is free and instant, keeps momentum, and never protects from damage.</summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    [PrebuildSetup(typeof(QaArenaBuild))]
    [PostBuildCleanup(typeof(QaArenaBuild))]
    public sealed class TransformTests : QaTestBase
    {
        /// <summary>Open floor in the middle of the arena.</summary>
        static readonly Vector3 OpenFloor = new Vector3(0f, 0.05f, -3f);

        Component Form => Arena.HeroPart("CharacterFormController");

        [UnityTest]
        public IEnumerator Two_quick_presses_go_to_alt_mode_and_back(
            [Values("Torque", "Kestrel")] string hero,
            [Values(QaDevice.Keyboard, QaDevice.Gamepad)] QaDevice device)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { hero = hero });
                Keys.Device = device;
                float health = Arena.Health.Get<float>("CurrentHealth");
                AssertForm("Robot");

                Keys.Press(QaButton.Transform);
                yield return null;
                AssertForm(AltFormOf(hero));
                Keys.Release(QaButton.Transform);
                yield return null;

                // Two frames after the first press: no cooldown, and the fold animation is still running.
                Keys.Press(QaButton.Transform);
                yield return null;
                AssertForm("Robot");
                Keys.Release(QaButton.Transform);
                yield return null;
                AssertForm("Robot");
                Assert.That(Arena.Health.Get<float>("CurrentHealth"), Is.EqualTo(health), "Transforming costs nothing.");
            }
        }

        [UnityTest]
        public IEnumerator Momentum_carries_over_both_ways([Values("Torque", "Kestrel")] string hero)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { hero = hero });
                Arena.PlaceHero(OpenFloor);
                yield return Wait(0.3f);
                float keep = Form.Get<object>("Feel").Get<float>("momentumKeep");

                Vector3 walking = Vector3.forward * 7f;
                Arena.HeroPart("BasicLocomotion").Call("SetPlanarVelocity", walking);
                Form.Call("ToggleForm");
                AssertForm(AltFormOf(hero));
                AssertVelocity(walking * keep);
                float start = Arena.Hero.transform.position.z;
                yield return Frames(4);
                Assert.That(Arena.Hero.transform.position.z - start, Is.GreaterThan(0.2f), "The hero keeps moving forward.");

                Vector3 fast = Vector3.forward * 15f;
                Arena.HeroPart(hero == "Kestrel" ? "AirVehicleController" : "GroundVehicleController").Call("SetPlanarVelocity", fast);
                Form.Call("ToggleForm");
                AssertForm("Robot");
                AssertVelocity(fast * keep);
                start = Arena.Hero.transform.position.z;
                yield return Frames(4);
                Assert.That(Arena.Hero.transform.position.z - start, Is.GreaterThan(0.5f), "The hero keeps alt-mode speed for a moment.");
            }
        }

        [UnityTest]
        public IEnumerator Hero_takes_damage_while_transforming([Values("Torque", "Kestrel")] string hero)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { hero = hero });
                Component enemy = QaArena.MemberOf(Arena.Bot("Syndicate", "Tank"));
                for (int i = 0; i < 2; i++)
                {
                    Form.Call("ToggleForm");
                    yield return null;
                    Assert.That(Form.Get<bool>("IsTransforming"), Is.True, "The fold animation should be running.");
                    float before = Arena.Health.Get<float>("CurrentHealth");
                    bool hit = (bool)QaArena.MemberOf(Form).Call("TakeHit", 20f, enemy, Arena.Hero.transform.position, true);
                    Assert.That(hit, Is.True, "The hit should count.");
                    Assert.That(Arena.Health.Get<float>("CurrentHealth"), Is.LessThan(before));
                }
            }
        }

        /// <summary>Covers the characters the player cannot pick yet, Razorwing included.</summary>
        [UnityTest]
        public IEnumerator Bots_use_only_their_own_alt_mode([Values("Torque", "Kestrel")] string hero)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { hero = hero });
                foreach (Component bot in Arena.Bots)
                {
                    string name = QaArena.NameOf(bot);
                    object character = bot.Get<object>("Character");
                    bool flies = name == "Kestrel" || name == "Razorwing";
                    for (int i = 0; i < 2; i++)
                    {
                        bot.Call("SetForm", true);
                        Assert.That(bot.Get<bool>("IsAlt"), Is.True, name);
                        Assert.That(bot.Get<bool>("IsHovering"), Is.EqualTo(flies), name + " hovers in alt-mode.");
                        Assert.That(bot.Get<float>("Height"), Is.EqualTo(character.Get<float>("altHeight")).Within(0.05f), name + " alt-mode collider.");

                        bot.Call("SetForm", false);
                        Assert.That(bot.Get<bool>("IsAlt"), Is.False, name);
                        Assert.That(bot.Get<bool>("IsHovering"), Is.False, name);
                        Assert.That(bot.Get<float>("Height"), Is.EqualTo(character.Get<float>("robotHeight")).Within(0.05f), name + " robot collider.");
                    }
                }
            }
        }

        static string AltFormOf(string hero)
        {
            return hero == "Kestrel" ? "AirVehicle" : "GroundVehicle";
        }

        /// <summary>The form, its collider, and the one controller that moves the hero all have to agree.</summary>
        void AssertForm(string expected)
        {
            Assert.That(Form.Text("CurrentForm"), Is.EqualTo(expected));
            bool air = Form.Text("AllowedAltMode") == "AirVehicle";
            bool robot = expected == "Robot";
            object config = Form.Get<object>(air ? "flightConfig" : "vehicleConfig");
            float radius = config.Get<float>(robot ? "robotColliderRadius" : "colliderRadius");
            float height = config.Get<float>(robot ? "robotColliderHeight" : "colliderHeight");
            CharacterController body = Arena.Hero.GetComponent<CharacterController>();
            Assert.That(body.enabled, Is.True, "The collider is on.");
            Assert.That(body.radius, Is.EqualTo(radius).Within(0.01f), expected + " collider radius.");
            // A capsule is never shorter than it is wide.
            Assert.That(body.height, Is.EqualTo(Mathf.Max(height, radius * 2f)).Within(0.05f), expected + " collider height.");

            Assert.That(Arena.HeroPart("BasicLocomotion").Get<bool>("SimulationEnabled"), Is.EqualTo(robot), "Walking is on.");
            Assert.That(Arena.HeroPart(air ? "AirVehicleController" : "GroundVehicleController").Get<bool>("SimulationEnabled"), Is.EqualTo(!robot), "Alt-mode movement is on.");
        }

        void AssertVelocity(Vector3 expected)
        {
            Vector3 actual = Form.Get<Vector3>("PlanarVelocity");
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(0.1f), "Speed after transforming is " + actual + " instead of " + expected + ".");
        }
    }
}
