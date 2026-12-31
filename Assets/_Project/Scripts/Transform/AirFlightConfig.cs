using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Data-driven hover gunship tuning for Kestrel AirVehicle form.
    /// </summary>
    [CreateAssetMenu(fileName = "AirFlightConfig", menuName = "Transformers Ultimate Battle/Air Flight Config")]
    public sealed class AirFlightConfig : ScriptableObject
    {
        [Header("Horizontal")]
        [Min(1f)] public float maxSpeed = 20f;
        [Min(0.1f)] public float strafeSpeed = 14f;
        [Min(0.1f)] public float reverseSpeed = 10f;
        [Tooltip("Seconds from hover to top speed.")]
        [Min(0.05f)] public float airAccelTime = 0.35f;
        [Tooltip("Seconds to stop from top speed after letting go.")]
        [Min(0.05f)] public float airStopTime = 0.25f;
        [Tooltip("0 = aiming never changes height. 1 = fly where the camera looks.")]
        [Range(0f, 1f)] public float cameraAimWeight = 0f;

        [Header("Input")]
        [Range(0f, 0.5f)] public float moveDeadzone = 0.12f;
        [Tooltip("Higher is gentler near the stick's center.")]
        [Range(1f, 3f)] public float stickExponent = 1.3f;

        [Header("Height")]
        [Min(0.1f)] public float verticalSpeed = 7f;
        [Min(0.01f)] public float verticalAccelTime = 0.15f;
        [Tooltip("How softly the craft holds its height once Up and Down are released.")]
        [Min(0.01f)] public float altitudeSmoothTime = 0.08f;
        [Min(0.1f)] public float altitudeMaxCorrection = 3f;

        [Header("Ceiling and Floor")]
        [Tooltip("Climbing starts to slow here.")]
        [Min(1f)] public float ceilingSlowStart = 9.5f;
        [Min(4f)] public float softCeiling = 11f;
        [Min(4f)] public float hardCeiling = 11.5f;
        [Tooltip("Climb speed left at the soft ceiling.")]
        [Min(0f)] public float ceilingMinClimb = 1.5f;
        [Min(0.4f)] public float minGroundClearance = 1.2f;
        [Tooltip("How far ahead to look for obstacles to rise over.")]
        [Min(0f)] public float obstacleLookAhead = 1f;
        [Tooltip("Seconds to ease up to safe height over an obstacle.")]
        [Min(0.02f)] public float clearanceRiseTime = 0.1f;
        [Tooltip("Fastest the craft may be pushed up over an obstacle.")]
        [Min(1f)] public float obstacleRiseSpeed = 12f;
        [Tooltip("Seconds to lift off after transforming on the ground.")]
        [Min(0.02f)] public float takeoffTime = 0.14f;

        [Header("Facing and Banking (banking is visual only)")]
        [Min(1f)] public float yawTurnSpeed = 360f;
        [Range(0f, 45f)] public float bankRollDegrees = 15f;
        [Range(0f, 45f)] public float pitchTiltDegrees = 10f;
        [Min(0.1f)] public float leanResponse = 12f;
        [Min(0f)] public float hoverBobHeight = 0.04f;
        [Tooltip("Bobs per second.")]
        [Min(0f)] public float hoverBobRate = 1f;

        [Header("Hover Shadow")]
        [Tooltip("Width of the ground marker at low height. 0 turns it off.")]
        [Min(0f)] public float hoverShadowSize = 2.6f;
        [Tooltip("Share of that width left at the ceiling.")]
        [Range(0.1f, 1f)] public float hoverShadowMinScale = 0.5f;
        public Color hoverShadowColor = new Color(0.05f, 0.06f, 0.09f, 1f);

        [Header("Height Marker")]
        [Tooltip("Small height bar beside the crosshair while hovering.")]
        public bool showHeightMarker = true;

        [Header("Arena Bounds")]
        [Min(4f)] public float arenaHalfExtent = 22.4f;
        [Min(0.2f)] public float wallSoftness = 1.4f;

        [Header("Collision")]
        [Tooltip("Speed kept after hitting a wall. Charged once per impact, not every frame.")]
        [Range(0f, 1f)] public float wallSlideRetain = 0.9f;
        [Min(0.4f)] public float colliderHeight = 1.35f;
        [Min(0.3f)] public float colliderRadius = 1.05f;

        [Header("Camera")]
        [Range(30f, 110f)] public float airFovMin = 66f;
        [Range(30f, 110f)] public float airFovMax = 72f;
        [Min(0.01f)] public float fovSmoothTime = 0.2f;
        public CameraRecenterSettings cameraRecenter = new CameraRecenterSettings();

        [Header("Transform")]
        public TransformFeelSettings transformFeel = new TransformFeelSettings();

        [Header("Robot Collider Restore")]
        [Min(1f)] public float robotColliderHeight = 4.4f;
        [Min(0.3f)] public float robotColliderRadius = 0.68f;
        public Vector3 robotColliderCenter = new Vector3(0f, 2.2f, 0f);
    }
}
