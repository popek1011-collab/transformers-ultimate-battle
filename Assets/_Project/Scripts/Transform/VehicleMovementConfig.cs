using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Data-driven arcade car tuning for Torque GroundVehicle form.
    /// </summary>
    [CreateAssetMenu(fileName = "VehicleMovementConfig", menuName = "Transformers Ultimate Battle/Vehicle Movement Config")]
    public sealed class VehicleMovementConfig : ScriptableObject
    {
        [Header("Speed")]
        [Min(1f)] public float maxSpeed = 17f;
        [Min(0f)] public float reverseSpeed = 5.5f;
        [Min(0.1f)] public float acceleration = 38f;
        [Min(0.1f)] public float brakeDeceleration = 52f;
        [Min(0.1f)] public float coastDeceleration = 22f;
        [Min(0f)] public float moveDeadzone = 0.12f;

        [Header("Steering")]
        [Min(1f)] public float turnSpeedDegrees = 210f;
        [Range(0.2f, 1f)] public float highSpeedTurnScale = 0.62f;
        [Min(0f)] public float steerAlignDegrees = 8f;
        [Range(90f, 180f)] public float reverseEngageAngle = 128f;
        [Min(0f)] public float reverseEngageSpeed = 3.2f;

        [Header("Grounding")]
        public float gravity = -38f;
        public float groundedStickForce = -16f;
        [Min(0f)] public float slopeSlideSpeed = 6f;

        [Header("Collision")]
        [Range(0f, 1f)] public float wallSlideRetain = 0.92f;
        [Min(0.4f)] public float colliderHeight = 1.48f;
        [Min(0.3f)] public float colliderRadius = 0.92f;

        [Header("Lean")]
        [Min(0f)] public float bodyRollDegrees = 11f;
        [Min(0f)] public float bodyPitchDegrees = 6.5f;
        [Min(0.1f)] public float leanRecover = 10f;
        [Min(0.1f)] public float leanResponse = 14f;

        [Header("Robot Collider Restore")]
        [Min(1f)] public float robotColliderHeight = 4.8f;
        [Min(0.3f)] public float robotColliderRadius = 0.85f;
        public Vector3 robotColliderCenter = new Vector3(0f, 2.4f, 0f);
    }
}
