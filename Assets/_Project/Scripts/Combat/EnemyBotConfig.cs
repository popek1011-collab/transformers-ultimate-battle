using UnityEngine;

namespace TransformersUltimateBattle
{
    public enum EnemyBotRole
    {
        GroundTrooper = 0,
        AirSkirmisher = 1
    }

    /// <summary>
    /// Tunable Decepticon-style combat bot stats. Designers iterate on the asset without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyBotConfig", menuName = "Transformers Ultimate Battle/Enemy Bot Config")]
    public sealed class EnemyBotConfig : ScriptableObject
    {
        [Header("Vitals")]
        [Min(1f)] public float groundMaxHealth = 84f;
        [Min(1f)] public float airMaxHealth = 72f;
        [Min(0.5f)] public float respawnDelay = 5f;

        [Header("Perception")]
        [Min(4f)] public float sightRange = 42f;
        [Min(4f)] public float fireRange = 34f;
        [Min(0.05f)] public float loseSightGrace = 0.55f;

        [Header("Ground Movement")]
        [Min(0.5f)] public float groundMoveSpeed = 4.2f;
        [Min(30f)] public float groundTurnSpeed = 240f;
        [Min(0.5f)] public float strafeDistance = 3.4f;
        [Min(0.2f)] public float strafeInterval = 1.35f;
        [Min(0.4f)] public float waypointArriveDistance = 1.15f;

        [Header("Air Movement")]
        [Min(1f)] public float airCruiseSpeed = 6.4f;
        [Min(30f)] public float airTurnSpeed = 160f;
        [Min(4f)] public float airMinAltitude = 5f;
        [Min(5f)] public float airMaxAltitude = 8f;
        [Min(8f)] public float airArenaHalfExtent = 18.5f;
        [Min(0.1f)] public float airBobAmplitude = 0.35f;
        [Min(0.1f)] public float airBobSpeed = 1.15f;

        [Header("Fire")]
        [Min(1f)] public float projectileSpeed = 28f;
        [Min(0.5f)] public float projectileLifetime = 2.8f;
        [Min(0.05f)] public float projectileRadius = 0.16f;
        [Min(1f)] public float groundDamage = 9f;
        [Min(1f)] public float airDamage = 7f;
        [Min(1)] public int groundBurstCount = 3;
        [Min(1)] public int airBurstCount = 4;
        [Min(0.05f)] public float burstShotInterval = 0.18f;
        [Min(0.05f)] public float telegraphDuration = 0.38f;
        [Min(0.2f)] public float burstPause = 1.15f;
        [Min(0f)] public float aimErrorDegrees = 2.4f;
    }
}
