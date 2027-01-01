using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    public enum SquadRole
    {
        Tank,
        Speedster,
        Brawler,
        Support,
        Marksman
    }

    public enum SquadShape
    {
        Cube,
        Cylinder,
        Sphere
    }

    /// <summary>One greybox block of a character. Position and scale in meters, measured from the feet.</summary>
    [Serializable]
    public struct SquadPart
    {
        public string name;
        public SquadShape shape;
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 scale;
        [Tooltip("Index into the Materials list.")]
        [Min(0)] public int material;
        [Tooltip("Turns per second around the part's own up axis, for rotor blades.")]
        public float spin;
    }

    /// <summary>Swaps one material for another when a bot copies an existing hero's visuals.</summary>
    [Serializable]
    public struct SquadRecolor
    {
        public Material from;
        public Material to;
    }

    /// <summary>One character of a 5v5 team: who they are, how they look, and how they fight.</summary>
    [CreateAssetMenu(fileName = "Squad_Name", menuName = "MetalShift/Squad Character")]
    public sealed class SquadCharacterConfig : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Name";
        public Team team = Team.Vanguard;
        public SquadRole role = SquadRole.Tank;

        [Header("Health and Speed")]
        [Min(1f)] public float maxHealth = 100f;
        [Tooltip("Meters per second on foot.")]
        [Min(0.1f)] public float robotSpeed = 7f;
        [Tooltip("Meters per second in alt-mode.")]
        [Min(0.1f)] public float altSpeed = 16f;
        [Tooltip("Hover alt-mode. Only Marksmen fly.")]
        public bool flies = false;

        [Header("Body Size")]
        [Min(1f)] public float robotHeight = 4.4f;
        [Min(0.2f)] public float robotRadius = 0.75f;
        [Min(0.5f)] public float altHeight = 1.6f;
        [Min(0.2f)] public float altRadius = 0.8f;

        [Header("Weapons")]
        public WeaponConfig robotWeapon = null;
        [Tooltip("Keep this at half the robot weapon's damage, with a wider spread.")]
        public WeaponConfig altWeapon = null;
        [Tooltip("Distance the bot likes to fight at, in meters: X is the closest, Y the farthest.")]
        public Vector2 preferredRange = new Vector2(8f, 18f);

        [Header("Melee (0 damage = none)")]
        [Min(0f)] public float meleeDamage = 0f;
        [Min(0f)] public float meleeReach = 4.5f;
        [Tooltip("Shortest time between the starts of two swings.")]
        [Min(0.1f)] public float meleeInterval = 0.8f;
        [Tooltip("Move set and stagger rules, shared with the heroes. Empty = default values.")]
        public MeleeConfig melee = null;

        [Header("Support Beam (0 = none)")]
        [Tooltip("Health per second given to one ally.")]
        [Min(0f)] public float healPerSecond = 0f;
        [Min(0f)] public float altHealPerSecond = 0f;
        [Tooltip("Health per second taken from an enemy. When set, healing only works while draining.")]
        [Min(0f)] public float drainPerSecond = 0f;
        [Min(0f)] public float altDrainPerSecond = 0f;
        [Min(0f)] public float beamRange = 20f;

        [Header("Appearance")]
        [Tooltip("Copy the look of this hero prefab instead of using the parts below. Only its meshes are copied.")]
        public GameObject visualSource = null;
        public SquadRecolor[] recolors = new SquadRecolor[0];
        public Material[] materials = new Material[0];
        public SquadPart[] robotParts = new SquadPart[0];
        public SquadPart[] altParts = new SquadPart[0];
        [Tooltip("Where shots and beams start, measured from the feet.")]
        public Vector3 robotMuzzle = new Vector3(0.9f, 2.4f, 1.1f);
        public Vector3 altMuzzle = new Vector3(0f, 0.9f, 1.9f);

        public bool HasBeam => healPerSecond > 0f;
        public bool Drains => drainPerSecond > 0f;
    }
}
