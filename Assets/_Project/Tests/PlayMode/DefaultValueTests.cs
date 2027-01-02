using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>
    /// The documented defaults, kept in one place. If a value is changed on purpose, update its line here. Every other
    /// test reads the config instead, so tuning never breaks it.
    /// </summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    public sealed class DefaultValueTests
    {
        [Test]
        public void Capture_and_scoring()
        {
            var config = QaTestBase.LoadAsset<ScriptableObject>(QaTestBase.DominationConfigPath);
            Assert.That(config.Get<float>("captureTime"), Is.EqualTo(5f));
            Assert.That(config.Get<float>("neutralizeTime"), Is.EqualTo(3f));
            Assert.That(config.Get<float>("basePointsPerSecond"), Is.EqualTo(1f));
            Assert.That(config.Get<float[]>("cacheMultipliers"), Is.EqualTo(new[] { 0f, 1f, 2f, 3f }));
            Assert.That(config.Get<int>("targetScore"), Is.EqualTo(200));
        }

        [Test]
        public void Countdown_and_respawns()
        {
            var config = QaTestBase.LoadAsset<ScriptableObject>(QaTestBase.MatchFlowConfigPath);
            Assert.That(config.Get<int>("countdownSeconds"), Is.EqualTo(3));
            Assert.That(config.Get<float>("earlyRespawnDelay"), Is.EqualTo(3f));
            Assert.That(config.Get<float>("midRespawnDelay"), Is.EqualTo(4f));
            Assert.That(config.Get<float>("lateRespawnDelay"), Is.EqualTo(5f));
        }

        [Test]
        public void Melee_input()
        {
            var config = QaTestBase.LoadAsset<ScriptableObject>(QaTestBase.TorqueMeleePath);
            Assert.That(config.Get<float>("overheadHoldTime"), Is.EqualTo(0.3f));
            Assert.That(config.Get<int>("hitsBeforeUppercut"), Is.EqualTo(3));
        }
    }
}
