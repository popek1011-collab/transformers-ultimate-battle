using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>What starts a drift in the car.</summary>
    public enum DriftMode
    {
        Automatic = 0,
        Button = 1,
        Both = 2
    }

    /// <summary>
    /// Data-driven arcade car tuning for Torque GroundVehicle form.
    /// Every driving knob stays on this asset so Inspector tweaks do not require code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "VehicleMovementConfig", menuName = "MetalShift/Vehicle Movement Config")]
    public sealed class VehicleMovementConfig : ScriptableObject
    {
        [Header("Speed")]
        [Min(1f)] public float maxSpeed = 17f;
        [Min(0f)] public float reverseSpeed = 5.5f;
        [Tooltip("Seconds from standstill to about top speed.")]
        [Min(0.05f)] public float accelTime = 0.4f;
        [Tooltip("Launch punch. X = speed (0 to 1), Y = acceleration multiplier.")]
        public AnimationCurve accelCurve = AnimationCurve.Linear(0f, 1.4f, 1f, 0.85f);
        [Tooltip("Seconds to stop from top speed when braking.")]
        [Min(0.05f)] public float brakeTime = 0.2f;
        [Tooltip("Seconds to stop from top speed after letting go.")]
        [Min(0.05f)] public float coastTime = 0.45f;

        [Header("Input")]
        [Range(0f, 0.5f)] public float moveDeadzone = 0.12f;
        [Tooltip("Higher is gentler near the stick's center.")]
        [Range(1f, 3f)] public float stickExponent = 1.3f;

        [Header("Steering")]
        [Min(1f)] public float turnSpeedDegrees = 268f;
        [Range(0.2f, 1f)] public float highSpeedTurnScale = 0.75f;
        [Tooltip("How turning fades with speed. X = speed (0 to 1), Y = 0 for full turning, 1 for High Speed Turn Scale.")]
        public AnimationCurve turnFadeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [Tooltip("Keyboard only: seconds for steering to reach full strength.")]
        [Min(0f)] public float steerResponse = 0.08f;
        [Tooltip("The stick must point at least this far from the car's nose to brake. 150 brakes only within 30 degrees of straight back. Lower it to brake on back diagonals too.")]
        [Range(0f, 180f)] public float brakeInputAngle = 150f;
        [Range(90f, 180f)] public float reverseEngageAngle = 128f;
        [Min(0f)] public float reverseEngageSpeed = 3.2f;

        [Header("Pivot Turn (tanks)")]
        [Tooltip("Degrees per second the hull turns in place, like tracks, when nearly stopped. 0 = off.")]
        [Min(0f)] public float pivotTurnSpeed = 0f;
        [Tooltip("Turns in place below this speed (m/s).")]
        [Min(0f)] public float pivotMaxSpeed = 1.5f;
        [Tooltip("Drives off once the nose is this close to where the stick points.")]
        [Range(1f, 90f)] public float pivotDriveAngle = 20f;

        [Header("Ramming (tanks)")]
        [Tooltip("Damage to an enemy bot or PvE unit that is hit at speed. 0 = off.")]
        [Min(0f)] public float ramDamage = 0f;
        [Tooltip("Slowest speed toward the target (m/s) that counts as a ram.")]
        [Min(0f)] public float ramMinSpeed = 5f;
        [Min(0f)] public float ramKnockback = 9f;
        [Min(0.05f)] public float ramKnockbackTime = 0.3f;
        [Tooltip("Seconds before the same target can be rammed again.")]
        [Min(0f)] public float ramCooldown = 1f;

        [Header("Grip")]
        [Tooltip("How fast sideways sliding is turned back into forward speed (m/s per second).")]
        [Min(0f)] public float lateralGrip = 48f;

        [Header("Drift")]
        public bool driftEnabled = true;
        [Tooltip("Automatic: hard turns on the gas drift by themselves. Button: hold B / Circle, Left Ctrl or C while steering. Both: either one.")]
        public DriftMode driftMode = DriftMode.Automatic;
        [Tooltip("Automatic drift starts when the stick points at least this far from the car's nose. Lower drifts more often. Keyboard diagonals are 45 degrees.")]
        [Range(5f, 120f)] public float autoDriftAngle = 35f;
        [Tooltip("Automatic drift ends once the nose is this close to where the stick points. Keep it below Auto Drift Angle.")]
        [Range(0f, 90f)] public float autoDriftExitAngle = 15f;
        [Min(0f)] public float driftGrip = 15f;
        [Min(1f)] public float driftTurnMultiplier = 1.25f;
        [Min(0.01f)] public float driftRecoverTime = 0.15f;
        [Tooltip("Lowest share of speed a drift can scrub down to.")]
        [Range(0.5f, 1f)] public float driftSpeedKeep = 0.85f;
        [Tooltip("Slowest speed (m/s) that can start a drift.")]
        [Min(0f)] public float driftMinSpeed = 6f;

        [Header("Grounding")]
        public float gravity = -56f;
        public float groundedStickForce = -32f;
        [Min(0f)] public float downforce = 28f;
        [Min(0f)] public float groundProbeDistance = 0.42f;
        [Tooltip("The car snaps down over bumps this small. Bigger drops launch it.")]
        [Min(0f)] public float groundSnapDistance = 0.5f;
        [Tooltip("Seconds the car still counts as grounded after a bump.")]
        [Min(0f)] public float groundCoyoteTime = 0.08f;

        [Header("Air Control")]
        [Range(0f, 1f)] public float airControl = 0.16f;
        [Min(0f)] public float airYawDegrees = 60f;

        [Header("Collision")]
        [Tooltip("Speed kept after hitting a wall. Charged once per impact, not every frame.")]
        [Range(0f, 1f)] public float wallSlideRetain = 0.85f;
        [Min(0.4f)] public float colliderHeight = 1.48f;
        [Min(0.3f)] public float colliderRadius = 0.92f;

        [Header("Body Weight (visual only)")]
        [Tooltip("Rolls out of turns. A negative value leans into them instead.")]
        [Range(-20f, 20f)] public float bodyRollDegrees = 9f;
        [Range(0f, 20f)] public float bodyPitchDegrees = 5f;
        [Min(0.1f)] public float leanResponse = 16f;
        [Tooltip("How far the body and wheels can travel up or down, in meters.")]
        [Range(0f, 0.3f)] public float suspensionDepth = 0.1f;
        [Tooltip("Bounces per second.")]
        [Min(0.5f)] public float suspensionFrequency = 3.2f;
        [Tooltip("0 keeps bouncing, 1 settles without a bounce.")]
        [Range(0f, 1.5f)] public float suspensionDamping = 0.55f;
        [Tooltip("How hard landings squash the suspension.")]
        [Range(0f, 0.4f)] public float landingCompression = 0.12f;
        [Range(0f, 45f)] public float maxTerrainTilt = 28f;

        [Header("Dust")]
        [Tooltip("Puffs per second at top speed. Drifting and braking add more. 0 turns dust off.")]
        [Min(0f)] public float dustRate = 22f;
        public Color dustColor = new Color(0.72f, 0.66f, 0.55f, 1f);

        [Header("Kid Assist (off by default)")]
        [Tooltip("One switch: turns on the ledge guard and controller camera recentering, and trims top speed.")]
        public bool kidAssist = false;
        [Range(0.5f, 1f)] public float kidAssistSpeedScale = 0.85f;
        [Tooltip("Slows the car near drops, even with Kid Assist off.")]
        public bool ledgeGuard = false;
        [Range(0.5f, 4f)] public float ledgeGuardProbe = 1.5f;
        [Min(0f)] public float ledgeGuardSpeed = 4f;
        [Min(0.1f)] public float ledgeGuardDrop = 1.2f;

        [Header("Camera")]
        [Range(30f, 110f)] public float vehicleFovMin = 64f;
        [Range(30f, 110f)] public float vehicleFovMax = 70f;
        [Min(0.01f)] public float fovSmoothTime = 0.2f;
        [Tooltip("Meters the camera leads the car at top speed. Fades out while firing.")]
        [Min(0f)] public float lookAheadMax = 1f;
        [Min(0.01f)] public float lookAheadSmoothTime = 0.15f;
        public CameraRecenterSettings cameraRecenter = new CameraRecenterSettings();

        [Header("Transform")]
        public TransformFeelSettings transformFeel = new TransformFeelSettings();

        [Header("Robot Collider Restore")]
        [Min(1f)] public float robotColliderHeight = 4.8f;
        [Min(0.3f)] public float robotColliderRadius = 0.85f;
        public Vector3 robotColliderCenter = new Vector3(0f, 2.4f, 0f);

        public float TopSpeed => maxSpeed * (kidAssist ? kidAssistSpeedScale : 1f);
        public bool LedgeGuardActive => ledgeGuard || kidAssist;
    }
}
