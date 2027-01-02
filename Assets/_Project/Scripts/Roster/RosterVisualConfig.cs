using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>A gun in the player's hands. 0 keeps the Squad weapon's value. Bots never use this.</summary>
    [Serializable]
    public sealed class PlayerGunOverride
    {
        [Min(0f)] public float damage = 0f;
        [Tooltip("Shots per second.")]
        [Min(0f)] public float fireRate = 0f;
        [Min(0)] public int magazineSize = 0;
        [Min(0f)] public float reloadTime = 0f;
        [Min(0f)] public float range = 0f;
        [Tooltip("Spread of a rested gun, in degrees.")]
        [Min(0f)] public float spread = 0f;
        [Tooltip("Spread after holding Fire, in degrees.")]
        [Min(0f)] public float maxSpread = 0f;

        /// <summary>Changes the given weapon, so only pass a runtime copy.</summary>
        public void ApplyTo(WeaponConfig weapon)
        {
            weapon.damage = damage > 0f ? damage : weapon.damage;
            weapon.fireRate = fireRate > 0f ? fireRate : weapon.fireRate;
            weapon.magazineSize = magazineSize > 0 ? magazineSize : weapon.magazineSize;
            weapon.reloadTime = reloadTime > 0f ? reloadTime : weapon.reloadTime;
            weapon.range = range > 0f ? range : weapon.range;
            weapon.spreadDegrees = spread > 0f ? spread : weapon.spreadDegrees;
            weapon.maxSpreadDegrees = Mathf.Max(weapon.spreadDegrees, maxSpread > 0f ? maxSpread : weapon.maxSpreadDegrees);
        }
    }

    /// <summary>How one of the ten characters looks. Health, speed, and weapons stay in its SquadCharacterConfig.</summary>
    [Serializable]
    public sealed class RosterEntry
    {
        [Tooltip("The character this entry belongs to.")]
        public SquadCharacterConfig character = null;
        [Tooltip("Shown on the character-select card.")]
        public string altModeName = "Alt-mode";
        [Tooltip("Robot model. Empty = greybox body, marked PLACEHOLDER.")]
        public GameObject robotModel = null;
        [Tooltip("Alt-mode model. Empty = greybox body, marked PLACEHOLDER.")]
        public GameObject altModel = null;

        [Header("Size")]
        [Tooltip("Robot height in meters. The model is scaled evenly to fit, and the player's collider matches it. Keep Robot Height in the Squad asset the same.")]
        [Min(1f)] public float robotHeight = 4.4f;
        [Tooltip("1 keeps the alt-mode at the size it was exported.")]
        [Min(0.1f)] public float altScale = 1f;

        [Header("Model Part Names")]
        [Tooltip("Robot gun. Shots start at its tip, and the arm that holds it stays raised.")]
        public string robotGun = "";
        [Tooltip("Robot healing tool, if any. Support beams start at its tip.")]
        public string robotBeam = "";
        [Tooltip("Alt-mode guns. Shots take turns when both are set.")]
        public string altGunLeft = "";
        public string altGunRight = "";
        [Tooltip("Alt-mode part the support beam comes from.")]
        public string altBeam = "";

        [Header("Player")]
        [Tooltip("Keep the tuned guns, second weapon, and driving or flight feel of the base player prefab. On for Torque and Kestrel.")]
        public bool keepHeroTuning = false;
        [Tooltip("Extra multiplier on the player's gun damage, after the values below. 1 = off.")]
        [Min(0.1f)] public float playerDamageScale = 1f;
        [Tooltip("The player's robot gun. 0 = same as the bots' Squad weapon. Not used with Keep Hero Tuning.")]
        public PlayerGunOverride playerRobotGun = new PlayerGunOverride();
        [Tooltip("The player's alt-mode gun. 0 = same as the bots' Squad weapon. Not used with Keep Hero Tuning.")]
        public PlayerGunOverride playerAltGun = new PlayerGunOverride();

        public bool IsPlaceholder => robotModel == null || altModel == null;
    }

    /// <summary>
    /// Look of the whole roster: models, sizes, and shared visual tuning. Used by the player, the bots, and the
    /// character-select preview. Rebuilding the arena only fills in empty model links and never changes values.
    /// </summary>
    [CreateAssetMenu(fileName = "RosterVisualConfig", menuName = "MetalShift/Roster Visual Config")]
    public sealed class RosterVisualConfig : ScriptableObject
    {
        static readonly int OutlineWidth = Shader.PropertyToID("_RosterOutlineWidth");

        [Header("Transforming")]
        [Tooltip("Seconds the fold animation takes. Only the look: the form itself changes at once.")]
        [Range(0.02f, 0.6f)] public float transformBlendTime = 0.18f;

        [Header("Walking")]
        [Tooltip("How far legs swing at full robot speed, in degrees.")]
        [Range(0f, 60f)] public float walkSwingDegrees = 25f;
        [Tooltip("Seconds to ease between walking and standing.")]
        [Min(0.01f)] public float walkBlendTime = 0.15f;
        [Tooltip("Turns per second of helicopter rotors.")]
        [Min(0f)] public float rotorTurnsPerSecond = 5f;

        [Header("Cel Look")]
        [Tooltip("Width of the dark outline in meters, for every model. 0 = no outline.")]
        [Range(0f, 0.1f)] public float outlineWidth = 0.025f;
        [Tooltip("How much of the robots' paint wear shows on alt-modes. Vehicles stay mostly clean.")]
        [Range(0f, 1f)] public float altWearShare = 0.25f;

        [Header("Character Select")]
        [Tooltip("Degrees per second the preview turns.")]
        public float previewDegreesPerSecond = 20f;
        [Tooltip("Seconds the preview shows each form before it transforms.")]
        [Min(0.5f)] public float previewFormSeconds = 4f;

        [Header("Nameplates")]
        [Tooltip("Meters between the top of a bot and its name.")]
        [Min(0f)] public float nameplateOffset = 1f;

        [Header("Support Beam (Player)")]
        [Tooltip("The player's drain beam picks a visible enemy within this many degrees of the crosshair.")]
        [Range(5f, 90f)] public float beamAimDegrees = 35f;

        [Header("Tanks")]
        [Tooltip("Driving feel of the player's tank mode, used for every Tank.")]
        public VehicleMovementConfig tankVehicle = null;
        [Tooltip("The deployable wall of every Tank, player and bot.")]
        public TankShieldConfig tankShield = null;

        [Header("Characters")]
        public RosterEntry[] entries = new RosterEntry[0];

        public RosterEntry EntryFor(SquadCharacterConfig character)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].character == character)
                {
                    return entries[i];
                }
            }

            return null;
        }

        /// <summary>Sends the outline width to the shared cel shader.</summary>
        public void ApplyShaderSettings()
        {
            // The shader reads 0 as "never set", so "no outline" is sent as a width too small to see.
            Shader.SetGlobalFloat(OutlineWidth, Mathf.Max(outlineWidth, 0.00001f));
        }
    }
}
