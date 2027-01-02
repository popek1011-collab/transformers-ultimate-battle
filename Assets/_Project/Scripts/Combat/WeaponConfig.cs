using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Data-driven weapon tuning for Robot and Vehicle forms. Designers iterate on the asset without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "Transformers Ultimate Battle/Weapon Config")]
    public sealed class WeaponConfig : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("HUD name. Leave empty to use the label on the weapon controller.")]
        public string displayName = "";

        [Header("Ballistics")]
        [Min(0.1f)] public float fireRate = 12f;
        [Min(0f)] public float damage = 12f;
        [Min(0f)] public float spreadDegrees = 0.35f;
        [Min(0f)] public float maxSpreadDegrees = 3.2f;
        [Min(0f)] public float spreadIncreasePerShot = 0.28f;
        [Min(0f)] public float spreadRecoveryRate = 8f;
        [Min(1f)] public float range = 80f;

        [Header("Shot Pattern")]
        [Tooltip("Rays per shot. Each deals full damage; one shot still costs one round.")]
        [Min(1)] public int pelletCount = 1;
        [Tooltip("Rounds per trigger pull. Fire Rate then counts bursts per second.")]
        [Min(1)] public int burstCount = 1;
        [Min(0.01f)] public float burstInterval = 0.06f;

        [Header("Magazine")]
        [Min(1)] public int magazineSize = 36;
        [Min(0.05f)] public float reloadTime = 1.35f;

        [Header("Recoil")]
        [Min(0f)] public float recoilPitchKick = 0.55f;
        [Min(0f)] public float recoilYawJitter = 0.18f;

        [Header("Swap")]
        [Tooltip("Delay before the first shot after swapping to this weapon.")]
        [Min(0f)] public float equipTime = 0.1f;

        [Header("Presentation")]
        [Tooltip("Tracer, flash, and gun tint while this is the secondary weapon.")]
        public Color secondaryTint = new Color(1f, 0.5f, 0.16f, 1f);
        [Min(0.01f)] public float tracerDuration = 0.07f;
        [Min(0.01f)] public float muzzleFlashDuration = 0.045f;
    }
}
