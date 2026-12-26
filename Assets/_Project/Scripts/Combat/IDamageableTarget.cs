using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Shared shootable contract for range dummies and live AI combat bots.
    /// Weapons, hitmarkers, and gamepad aim assist all resolve targets through this.
    /// </summary>
    public interface IDamageableTarget
    {
        bool IsAlive { get; }
        Vector3 AimPoint { get; }
        bool ApplyDamage(float amount);
    }
}
