using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Data-driven arcade flight tuning for Kestrel AirVehicle form.
    /// </summary>
    [CreateAssetMenu(fileName = "AirFlightConfig", menuName = "Transformers Ultimate Battle/Air Flight Config")]
    public sealed class AirFlightConfig : ScriptableObject
    {
        [Header("Speed")]
        [Min(1f)] public float maxSpeed = 20f;
        [Min(0f)] public float reverseSpeed = 8.5f;
        [Min(0f)] public float strafeSpeed = 14f;
        [Min(0.1f)] public float acceleration = 46f;
        [Min(0.1f)] public float hoverDamping = 9.5f;
        [Min(0.1f)] public float verticalSpeed = 12.5f;
        [Min(0f)] public float moveDeadzone = 0.12f;

        [Header("Handling")]
        [Min(1f)] public float yawTurnSpeed = 220f;
        [Min(0f)] public float cameraAimWeight = 1f;
        [Min(0f)] public float bankRollDegrees = 28f;
        [Min(0f)] public float pitchTiltDegrees = 16f;
        [Min(0.1f)] public float leanResponse = 12f;

        [Header("Bounds")]
        [Min(0.4f)] public float minGroundClearance = 1.2f;
        [Min(4f)] public float softCeiling = 11f;
        [Min(4f)] public float hardCeiling = 11.5f;
        [Min(4f)] public float arenaHalfExtent = 22.4f;
        [Min(0.2f)] public float ceilingSoftness = 1.5f;
        [Min(0.2f)] public float wallSoftness = 1.4f;

        [Header("Collision")]
        [Range(0f, 1f)] public float wallSlideRetain = 0.9f;
        [Min(0.4f)] public float colliderHeight = 1.35f;
        [Min(0.3f)] public float colliderRadius = 1.05f;

        [Header("Robot Collider Restore")]
        [Min(1f)] public float robotColliderHeight = 4.4f;
        [Min(0.3f)] public float robotColliderRadius = 0.68f;
        public Vector3 robotColliderCenter = new Vector3(0f, 2.2f, 0f);
    }
}
