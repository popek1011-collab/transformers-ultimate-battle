using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>One swing of the melee combo. All times are in seconds.</summary>
    [Serializable]
    public sealed class MeleeHit
    {
        [Min(0f)] public float windupTime = 0.05f;
        [Min(0.02f)] public float activeTime = 0.1f;
        [Min(0f)] public float recoveryTime = 0.17f;
        [Tooltip("Share of the config's Damage dealt by this hit.")]
        [Min(0f)] public float damageScale = 0.7f;
        [Tooltip("Freezes only the attacker and the target. Never touches Time.timeScale.")]
        [Min(0f)] public float hitstopTime = 0.04f;
        [Min(0f)] public float knockbackSpeed = 3.5f;
        [Tooltip("Camera shake added when this hit lands (0 to 1).")]
        [Range(0f, 1f)] public float meleeTrauma = 0.25f;
        [Tooltip("Swing start, X = pitch (negative is up), Y = yaw (positive is right). The hit area follows the yaw.")]
        public Vector2 swingStart = new Vector2(-15f, 80f);
        public Vector2 swingEnd = new Vector2(30f, -65f);

        public float ActiveEnd => windupTime + activeTime;
        public float TotalTime => windupTime + activeTime + recoveryTime;
    }

    /// <summary>
    /// Data-driven melee tuning: combo timing, target tracking, lunge, swept hit area, cancels, and impact feedback.
    /// </summary>
    [CreateAssetMenu(fileName = "MeleeConfig", menuName = "MetalShift/Melee Config")]
    public sealed class MeleeConfig : ScriptableObject
    {
        [Header("Damage")]
        [Min(0f)] public float damage = 45f;

        [Header("Combo")]
        [Tooltip("How many entries of Combo Hits to use before starting over.")]
        [Range(1, 6)] public int comboCount = 3;
        public MeleeHit[] comboHits =
        {
            new MeleeHit(),
            new MeleeHit { swingStart = new Vector2(-10f, -65f), swingEnd = new Vector2(25f, 75f) },
            new MeleeHit { windupTime = 0.09f, damageScale = 1f, hitstopTime = 0.09f, knockbackSpeed = 6.5f, meleeTrauma = 0.4f, swingStart = new Vector2(-85f, 20f), swingEnd = new Vector2(50f, -20f) }
        };
        [Tooltip("A melee press this long before the next swing is allowed still counts. Paused during hitstop.")]
        [Min(0f)] public float inputBufferTime = 0.22f;
        [Tooltip("Share of recovery that must pass before the next swing can start.")]
        [Range(0f, 1f)] public float comboChainStart = 0.35f;
        [Tooltip("Seconds after a swing before the combo starts over.")]
        [Min(0f)] public float comboResetTime = 0.5f;

        [Header("Target Selection")]
        [Min(0f)] public float lungeAssistRange = 6.5f;
        [Tooltip("Half-angle for controller players. 0 turns the assist off.")]
        [Range(0f, 90f)] public float lungeAssistAngle = 50f;
        [Tooltip("Half-angle for mouse players.")]
        [Range(0f, 90f)] public float lungeAssistAngleMouse = 30f;

        [Header("Lunge")]
        [Min(0f)] public float lungeDistance = 2.6f;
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
        [Tooltip("Seconds to turn back to the camera after the hit window.")]
        [Min(0f)] public float facingReturnTime = 0.1f;
        [Tooltip("Walking speed share during windup and the hit window. Recovery is always full speed.")]
        [Range(0f, 1f)] public float meleeMoveScale = 0.7f;

        [Header("Hit Area (measured from the hero's feet)")]
        [Min(0.1f)] public float reach = 3.8f;
        [Tooltip("Thickness of the area that sweeps along the swing.")]
        [Min(0.1f)] public float meleeSweepRadius = 1f;
        [Min(0.1f)] public float heightAboveFeet = 3.6f;
        [Min(0f)] public float depthBelowFeet = 1.4f;

        [Header("Cancels")]
        [Tooltip("Fire and Reload can cut recovery short.")]
        public bool fireCancel = true;
        [Tooltip("Transform waits for the hit window to finish. Off = transform at any moment and lose the hit.")]
        public bool transformCancelAfterHit = true;
        [Tooltip("Seconds after the hit window before a cancel is allowed.")]
        [Min(0f)] public float cancelDelay = 0.03f;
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

        [Header("Pop-Out Visual")]
        public Vector3 popOutSize = new Vector3(0.3f, 0.3f, 1.4f);
        public Color color = new Color(1f, 0.72f, 0.22f, 1f);
        [Min(0f)] public float slashTrailTime = 0.16f;
        [Min(0f)] public float slashTrailWidth = 0.6f;

        static readonly MeleeHit DefaultHit = new MeleeHit();

        public int ComboLength => comboHits == null || comboHits.Length == 0 ? 1 : Mathf.Clamp(comboCount, 1, comboHits.Length);

        public MeleeHit GetHit(int index)
        {
            return comboHits == null || comboHits.Length == 0 ? DefaultHit : comboHits[Mathf.Clamp(index, 0, comboHits.Length - 1)];
        }
    }
}
