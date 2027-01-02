using UnityEngine;

namespace MetalShift.Tests
{
    /// <summary>Tuning for the PlayMode tests. The game never reads this.</summary>
    public sealed class QaTestConfig : ScriptableObject
    {
        [Tooltip("Target score of the runtime copy used by match-end tests. The saved DominationConfig is not touched.")]
        [Min(1)] public int testTargetScore = 12;
        [Tooltip("How far a measured time may be off, in seconds.")]
        [Min(0f)] public float timeTolerance = 0.15f;
        [Tooltip("How far a measured score may be off, in points.")]
        [Min(0f)] public float scoreTolerance = 0.25f;
        [Tooltip("Real seconds one test may take after its arena has loaded.")]
        [Min(1f)] public float perTestTimeout = 30f;
        [Tooltip("Game seconds per frame while testing, so results do not depend on the computer's speed.")]
        [Min(0.001f)] public float fixedTestDeltaTime = 0.02f;
        [Tooltip("How long Melee is held for an Overhead Slam.")]
        [Min(0f)] public float meleeHoldSeconds = 0.4f;
        [Tooltip("How long Melee is held for a tap.")]
        [Min(0f)] public float meleeTapSeconds = 0.05f;
        [Tooltip("Hero for tests that work with any character.")]
        public string defaultCharacter = "Torque";
        [Tooltip("Hero for tests that need a flyer.")]
        public string airCharacter = "Kestrel";
    }
}
