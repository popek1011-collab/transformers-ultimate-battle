using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Data-driven weapon tuning for Robot and Vehicle forms. Designers iterate on the asset without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "Transformers Ultimate Battle/Weapon Config")]
    public sealed class WeaponConfig : ScriptableObject
    {
        [Header("Ballistics")]
        [Min(0.1f)] public float fireRate = 12f;
        [Min(0f)] public float damage = 12f;
        [Min(0f)] public float spreadDegrees = 0.35f;
        [Min(0f)] public float maxSpreadDegrees = 3.2f;
        [Min(0f)] public float spreadIncreasePerShot = 0.28f;
        [Min(0f)] public float spreadRecoveryRate = 8f;
        [Min(1f)] public float range = 80f;

        [Header("Magazine")]
        [Min(1)] public int magazineSize = 36;
        [Min(0.05f)] public float reloadTime = 1.35f;

        [Header("Recoil")]
        [Min(0f)] public float recoilPitchKick = 0.55f;
        [Min(0f)] public float recoilYawJitter = 0.18f;

        [Header("Presentation")]
        [Min(0.01f)] public float tracerDuration = 0.07f;
        [Min(0.01f)] public float muzzleFlashDuration = 0.045f;
    }
}
