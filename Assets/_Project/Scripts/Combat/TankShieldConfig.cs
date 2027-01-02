using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>The Tanks' deployable wall. The player and Tank bots share every value.</summary>
    [CreateAssetMenu(fileName = "TankShieldConfig", menuName = "MetalShift/Tank Shield Config")]
    public sealed class TankShieldConfig : ScriptableObject
    {
        [Header("Wall")]
        [Tooltip("Meters in front of the Tank.")]
        [Min(1f)] public float placeDistance = 2.5f;
        [Min(0.5f)] public float width = 6f;
        [Min(0.5f)] public float height = 3.2f;
        [Min(0.05f)] public float thickness = 0.3f;
        [Min(1f)] public float health = 450f;

        [Header("Timing")]
        [Tooltip("Longest time the wall stays up, in seconds.")]
        [Min(0.5f)] public float duration = 8f;
        [Tooltip("Seconds until the next wall. Starts when the wall ends, however it ends.")]
        [Min(0f)] public float cooldown = 14f;

        [Header("Bots")]
        [Tooltip("A Tank bot inside its assigned cache raises the wall once it sees an enemy this close.")]
        [Min(1f)] public float botEnemyRange = 25f;

        [Header("Look")]
        [Range(0.05f, 1f)] public float opacity = 0.35f;
        [Tooltip("How much of the opacity the flicker takes away just before the wall breaks. A full wall does not flicker.")]
        [Range(0f, 1f)] public float flickerStrength = 0.8f;
        [Tooltip("Flickers per second at the first scratch and just before it breaks.")]
        public Vector2 flickerRate = new Vector2(1.5f, 7f);
        [Min(0.01f)] public float riseTime = 0.15f;
        [Range(0, 80)] public int shardCount = 32;
        [Min(0.1f)] public float shardTime = 0.8f;
    }
}
