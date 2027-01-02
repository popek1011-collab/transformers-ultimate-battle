using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Ramming for the player's tank mode. Fed by the vehicle's own collisions. Walls and allies are never rammed.
    /// </summary>
    public sealed class TankRam
    {
        const float FlinchDegrees = 10f;

        readonly Dictionary<Component, float> lastRam = new Dictionary<Component, float>();

        /// <summary>
        /// Returns true while the target is being shoved aside, so the contact should not stop the tank like a wall.
        /// </summary>
        public bool TryRam(TeamMember self, VehicleMovementConfig config, ControllerColliderHit hit, Vector3 velocity)
        {
            if (config.ramDamage <= 0f || self == null)
            {
                return false;
            }

            SquadBot bot = hit.collider.GetComponentInParent<SquadBot>();
            PveUnit unit = bot == null ? hit.collider.GetComponentInParent<PveUnit>() : null;
            Component target = bot != null ? (Component)bot : unit;
            if (target == null)
            {
                return false;
            }

            if (lastRam.TryGetValue(target, out float last) && Time.time - last < config.ramCooldown)
            {
                return Time.time - last < config.ramKnockbackTime;
            }

            Vector3 toTarget = FeelMath.Flatten(target.transform.position - self.transform.position, self.transform.forward);
            if (Vector3.Dot(velocity, toTarget) < config.ramMinSpeed || !((IDamageableTarget)target).ApplyDamage(config.ramDamage))
            {
                return false;
            }

            lastRam[target] = Time.time;
            self.NotifyAttacked();
            ((IMeleeReactive)target).ApplyMeleeHit(new MeleeImpact
            {
                direction = toTarget,
                knockbackSpeed = config.ramKnockback,
                knockbackTime = config.ramKnockbackTime,
                flinchDegrees = FlinchDegrees
            });
            return true;
        }
    }
}
