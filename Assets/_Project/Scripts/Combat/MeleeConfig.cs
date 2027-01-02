using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    public enum MeleeMoveKind
    {
        SideSwipe,
        OverheadSlam,
        Uppercut,
        LungeStab,
        DownChop
    }

    /// <summary>One melee swing. Times are in seconds. Once started it always plays startup, active, and recovery in full.</summary>
    [Serializable]
    public sealed class MeleeMove
    {
        [Header("Timing")]
        [Tooltip("Wind-up before the swing can hit. Taking damage here staggers the attacker.")]
        [Min(0.01f)] public float startupTime = 0.1f;
        [Tooltip("How long the swing can hit. Taking damage here staggers the attacker.")]
        [Min(0.02f)] public float activeTime = 0.1f;
        [Tooltip("Cooldown after the swing. It cannot be canceled, but damage here does not stagger.")]
        [Min(0f)] public float recoveryTime = 0.25f;

        [Header("Impact")]
        [Tooltip("Share of the config's Damage dealt by this move.")]
        [Min(0f)] public float damageScale = 1f;
        [Tooltip("Staggers armored (Tank-role) targets for the config's Armor Stagger Time.")]
        public bool armorBreak = false;
        [Tooltip("Freezes only the attacker and the target. Never touches Time.timeScale.")]
        [Min(0f)] public float hitstopTime = 0.04f;
        [Tooltip("Meters per second the target is pushed away.")]
        [Min(0f)] public float knockbackSpeed = 3f;
        [Tooltip("Upward meters per second given to targets on the ground. 0 = no pop-up.")]
        [Min(0f)] public float launchSpeed = 0f;

        [Header("Arc and Hit Area (measured from the feet)")]
        [Tooltip("Swing start, X = pitch (negative is up), Y = yaw (positive is right). The hit area follows the yaw.")]
        public Vector2 swingStart = new Vector2(-5f, 85f);
        [Tooltip("Swing end, same axes as Swing Start.")]
        public Vector2 swingEnd = new Vector2(15f, -75f);
        [Tooltip("Multiplies the config's Reach.")]
        [Min(0.1f)] public float reachScale = 1f;
        [Tooltip("Thickness of the area that sweeps along the swing. Small = narrow.")]
        [Min(0.1f)] public float sweepRadius = 1.1f;
        [Min(0.1f)] public float heightAboveFeet = 3.7f;
        [Tooltip("How far below the feet the swing still hits. Helps against low cars and on slopes.")]
        [Min(0f)] public float depthBelowFeet = 1.4f;

        [Header("Attacker Motion")]
        [Tooltip("Multiplies the config's Lunge Distance.")]
        [Min(0f)] public float lungeScale = 1f;
        [Tooltip("Keep lunging through the hit window instead of during startup only.")]
        public bool lungeThroughActive = false;
        [Tooltip("Upward hop of a grounded attacker, in meters per second. 0 = stays on the ground.")]
        [Min(0f)] public float riseSpeed = 0f;

        [Header("Look and Sound")]
        [Tooltip("Color of the blade and its trail.")]
        public Color color = new Color(1f, 0.72f, 0.22f, 1f);
        [Min(0f)] public float trailWidth = 0.7f;
        [Tooltip("Multiplies the config's Pop Out Size.")]
        [Min(0.1f)] public float bladeScale = 1f;
        [Tooltip("Camera shake added when this move lands (0 to 1).")]
        [Range(0f, 1f)] public float cameraTrauma = 0.2f;
        [Tooltip("Lower sounds heavier.")]
        [Range(0.3f, 2.5f)] public float hitSoundPitch = 1.2f;

        public float ActiveEnd => startupTime + activeTime;
        public float TotalTime => startupTime + activeTime + recoveryTime;
    }

    /// <summary>
    /// Data-driven melee tuning: the move set, input, stagger, target tracking, lunge, and impact feedback.
    /// </summary>
    [CreateAssetMenu(fileName = "MeleeConfig", menuName = "MetalShift/Melee Config")]
    public sealed class MeleeConfig : ScriptableObject
    {
        [Header("Damage")]
        [Min(0f)] public float damage = 45f;

        [Header("Move Set")]
        [Tooltip("First tap, and the tap after any miss. Fast and wide.")]
        public MeleeMove sideSwipe = new MeleeMove();
        [Tooltip("Hold Melee, then release. Does not change the tap rhythm.")]
        public MeleeMove overheadSlam = new MeleeMove
        {
            startupTime = 0.35f, activeTime = 0.12f, recoveryTime = 0.45f, damageScale = 1.8f, armorBreak = true, hitstopTime = 0.09f, knockbackSpeed = 6.5f,
            swingStart = new Vector2(-120f, 8f), swingEnd = new Vector2(65f, -4f), reachScale = 1.1f, sweepRadius = 0.7f, depthBelowFeet = 2f,
            color = new Color(1f, 0.3f, 0.12f, 1f), trailWidth = 1.2f, bladeScale = 1.35f, cameraTrauma = 0.5f, hitSoundPitch = 0.65f
        };
        [Tooltip("Rising Cut: the finisher after enough hits in a row, and any tap at an airborne target.")]
        public MeleeMove uppercut = new MeleeMove
        {
            startupTime = 0.18f, activeTime = 0.12f, recoveryTime = 0.4f, damageScale = 1.3f, hitstopTime = 0.06f, knockbackSpeed = 2f, launchSpeed = 9f,
            swingStart = new Vector2(70f, 15f), swingEnd = new Vector2(-100f, -5f), reachScale = 0.9f, heightAboveFeet = 6.5f, lungeScale = 0.7f, riseSpeed = 13f,
            color = new Color(0.55f, 1f, 0.5f, 1f), trailWidth = 0.9f, bladeScale = 1.15f, cameraTrauma = 0.32f, hitSoundPitch = 1.6f
        };
        [Tooltip("The tap after a hit. A light downward swing that reaches low cars.")]
        public MeleeMove downChop = new MeleeMove
        {
            startupTime = 0.14f, activeTime = 0.1f, recoveryTime = 0.3f, damageScale = 1.2f, hitstopTime = 0.05f, knockbackSpeed = 4f,
            swingStart = new Vector2(-95f, -12f), swingEnd = new Vector2(60f, 6f), sweepRadius = 0.9f, depthBelowFeet = 2f,
            color = new Color(1f, 0.5f, 0.75f, 1f), trailWidth = 0.85f, bladeScale = 1.1f, cameraTrauma = 0.28f, hitSoundPitch = 0.95f
        };
        [Tooltip("Melee out of a fast alt-mode, or just after leaving one.")]
        public MeleeMove lungeStab = new MeleeMove
        {
            startupTime = 0.12f, activeTime = 0.15f, recoveryTime = 0.35f, damageScale = 1.4f, hitstopTime = 0.06f, knockbackSpeed = 5f,
            swingStart = new Vector2(15f, 30f), swingEnd = new Vector2(0f, 0f), reachScale = 1.1f, sweepRadius = 0.8f, lungeScale = 1.6f, lungeThroughActive = true,
            color = new Color(1f, 0.95f, 0.45f, 1f), trailWidth = 0.5f, bladeScale = 1.5f, cameraTrauma = 0.35f, hitSoundPitch = 0.95f
        };

        [Header("Tap Rhythm")]
        [Tooltip("Ground moves played by tapping Melee, one step per hit in a row. Leave the Uppercut out: it is the finisher.")]
        public MeleeMoveKind[] cycleOrder = { MeleeMoveKind.SideSwipe, MeleeMoveKind.DownChop };
        [Tooltip("Which hit in a row is the Rising Cut. 3 = two landed taps, then the Rising Cut. A miss starts over.")]
        [Min(1)] public int hitsBeforeUppercut = 3;
        [Tooltip("Seconds after a swing's recovery before the rhythm starts over.")]
        [Min(0f)] public float cycleResetTime = 1f;

        [Header("Input")]
        [Tooltip("Hold Melee at least this long, then release, for the Overhead Slam.")]
        [Min(0.05f)] public float overheadHoldTime = 0.3f;
        [Tooltip("A press this long before the current swing ends starts the next swing. Paused during hitstop.")]
        [Min(0f)] public float inputBufferTime = 0.15f;
        [Tooltip("An enemy whose feet are this far above the hero's feet counts as airborne. Hovering enemies always do.")]
        [Min(0f)] public float airAutoPickHeight = 2f;
        [Tooltip("How close the camera must point to an airborne enemy for a tap to become a Rising Cut.")]
        [Range(0f, 60f)] public float aimUpAngle = 20f;
        [Tooltip("Seconds after leaving a fast alt-mode in which Melee is a Lunge Stab.")]
        [Min(0f)] public float lungeStabWindow = 0.35f;
        [Tooltip("Alt-mode speed needed for the Lunge Stab. Keep it above walking speed.")]
        [Min(0f)] public float lungeStabMinSpeed = 9f;

        [Header("Stagger (hit during startup or active)")]
        [Tooltip("Seconds without control after being interrupted.")]
        [Min(0f)] public float staggerDuration = 0.4f;
        [Tooltip("Only a single hit above this damage interrupts a swing. 0 = any hit.")]
        [Min(0f)] public float staggerDamageThreshold = 0f;
        [Tooltip("How far the body tips back while staggered.")]
        [Range(0f, 45f)] public float staggerTiltDegrees = 16f;
        [Tooltip("Seconds an armored (Tank-role) target is staggered by an Armor Break move.")]
        [Min(0f)] public float armorStaggerTime = 0.6f;

        [Header("Kid Assist")]
        [Tooltip("Easier melee: wider swings, a shorter stagger, and a more patient input buffer.")]
        public bool kidAssist = false;
        [Min(1f)] public float kidHitboxScale = 1.4f;
        [Min(0f)] public float kidStaggerDuration = 0.2f;
        [Min(0f)] public float kidInputBufferTime = 0.3f;

        [Header("Target Selection")]
        [Min(0f)] public float lungeAssistRange = 6.5f;
        [Tooltip("Half-angle for controller players. 0 turns the assist off.")]
        [Range(0f, 90f)] public float lungeAssistAngle = 50f;
        [Tooltip("Half-angle for mouse players.")]
        [Range(0f, 90f)] public float lungeAssistAngleMouse = 30f;

        [Header("Lunge")]
        [Min(0f)] public float lungeDistance = 2.6f;
        [Tooltip("Shortened to fit the move's startup, so the step-in is over when the swing lands.")]
        [Min(0.02f)] public float lungeDuration = 0.14f;
        [Tooltip("The lunge stops this far from the target so heroes do not shove into it.")]
        [Min(0f)] public float lungeStopDistance = 1.8f;
        [Tooltip("Most the lunge may bend to follow a moving target.")]
        [Range(0f, 90f)] public float lungeTrackDegrees = 20f;
        [Tooltip("Seconds for the lunge to ease out after a hit.")]
        [Min(0f)] public float lungeHitEaseTime = 0.05f;
        [Tooltip("Extra meters when attacking out of a fast alt-mode.")]
        [Min(0f)] public float transformMeleeLungeBonus = 0.8f;
        [Tooltip("Alt-mode speed that earns the full bonus.")]
        [Min(1f)] public float transformMeleeBonusSpeed = 17f;
        [Tooltip("Dive speed when attacking a lower target from the air.")]
        public float airMeleeVerticalSpeed = -8f;

        [Header("Body")]
        [Min(1f)] public float meleeTurnSpeed = 1260f;
        [Tooltip("Seconds to turn back to the camera after the swing.")]
        [Min(0f)] public float facingReturnTime = 0.1f;
        [Tooltip("Walking speed share during the whole swing.")]
        [Range(0f, 1f)] public float meleeMoveScale = 0.3f;

        [Header("Reach and Arm")]
        [Min(0.1f)] public float reach = 3.8f;
        [Tooltip("Seconds for the arm to swing back to its gun pose after a swing.")]
        [Min(0f)] public float weaponBlendTime = 0.08f;

        [Header("Target Reaction")]
        [Range(0f, 45f)] public float hitFlinchDegrees = 14f;
        [Min(0f)] public float hitFlashTime = 0.08f;
        [Tooltip("Seconds an enemy cannot act. Keep it short so groups are never locked down.")]
        [Range(0f, 0.3f)] public float hitReactionTime = 0.12f;
        [Min(0f)] public float knockbackTime = 0.18f;

        [Header("Camera")]
        [Tooltip("Overall camera shake, 0 = off, 1 = full.")]
        [Range(0f, 1f)] public float shakeAmount = 0.7f;
        [Min(0.1f)] public float traumaDecay = 2.5f;
        [Min(0f)] public float shakeMaxDegrees = 1.5f;
        [Tooltip("Higher feels rougher, lower feels like a sway.")]
        [Min(0f)] public float shakeFrequency = 22f;
        [Min(0f)] public float cameraKickPitch = 0.3f;
        [Min(0f)] public float cameraKickYaw = 0.15f;

        [Header("Pop-Out Visual and Sound")]
        public Vector3 popOutSize = new Vector3(0.3f, 0.3f, 1.4f);
        [Min(0f)] public float slashTrailTime = 0.16f;
        [Range(0f, 1f)] public float hitSoundVolume = 0.5f;

        public float StaggerDuration => kidAssist ? kidStaggerDuration : staggerDuration;
        public float InputBufferTime => kidAssist ? kidInputBufferTime : inputBufferTime;
        public float HitboxScale => kidAssist ? kidHitboxScale : 1f;

        public MeleeMove GetMove(MeleeMoveKind kind)
        {
            switch (kind)
            {
                case MeleeMoveKind.OverheadSlam:
                    return overheadSlam;
                case MeleeMoveKind.Uppercut:
                    return uppercut;
                case MeleeMoveKind.LungeStab:
                    return lungeStab;
                case MeleeMoveKind.DownChop:
                    return downChop;
                default:
                    return sideSwipe;
            }
        }
    }
}
