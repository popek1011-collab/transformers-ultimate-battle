using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Data-driven melee tuning: damage, timing, lunge, forgiving hitbox, and pop-out placeholder visuals.
    /// </summary>
    [CreateAssetMenu(fileName = "MeleeConfig", menuName = "MetalShift/Melee Config")]
    public sealed class MeleeConfig : ScriptableObject
    {
        [Header("Damage")]
        [Min(0f)] public float damage = 45f;

        [Header("Timing (seconds)")]
        [Min(0f)] public float windupTime = 0.06f;
        [Min(0.02f)] public float activeTime = 0.14f;
        [Min(0f)] public float recoveryTime = 0.22f;
        [Tooltip("A melee press this long before the current swing ends chains into the next swing.")]
        [Min(0f)] public float inputBufferTime = 0.25f;

        [Header("Lunge")]
        [Min(0f)] public float lungeDistance = 2.2f;
        [Min(0.02f)] public float lungeDuration = 0.14f;
        [Tooltip("The lunge bends toward a live target inside this half-angle. 0 turns the assist off.")]
        [Range(0f, 90f)] public float lungeAssistAngle = 40f;
        [Min(0f)] public float lungeAssistRange = 7f;
        [Tooltip("The lunge stops this far from the assisted target so heroes do not shove into it.")]
        [Min(0f)] public float lungeStopDistance = 1.8f;

        [Header("Hitbox (measured from the hero's feet)")]
        [Min(0.1f)] public float reach = 3.8f;
        [Min(0.1f)] public float width = 3.4f;
        [Min(0.1f)] public float heightAboveFeet = 3.6f;
        [Min(0f)] public float depthBelowFeet = 1.2f;

        [Header("Impact")]
        [Tooltip("Freezes only this swing and its lunge. Never touches Time.timeScale.")]
        [Min(0f)] public float hitstopTime = 0.05f;
        [Min(0f)] public float cameraKickPitch = 0.6f;
        [Min(0f)] public float cameraKickYaw = 0.2f;

        [Header("Pop-Out Visual")]
        [Tooltip("Arm swing start, X = pitch (negative is up), Y = yaw (positive is right).")]
        public Vector2 swingStart = new Vector2(-60f, 30f);
        public Vector2 swingEnd = new Vector2(45f, -30f);
        public Vector3 popOutSize = new Vector3(0.3f, 0.3f, 1.4f);
        public Color color = new Color(1f, 0.72f, 0.22f, 1f);

        public float TotalTime => windupTime + activeTime + recoveryTime;
    }
}
