using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Everything a target needs to show that a melee hit had weight.</summary>
    public struct MeleeImpact
    {
        public Vector3 direction;
        public float hitstopTime;
        public float reactionTime;
        public float flinchDegrees;
        public float flashTime;
        public float knockbackSpeed;
        public float knockbackTime;
    }

    /// <summary>Optional extra for targets that react to melee beyond losing health.</summary>
    public interface IMeleeReactive
    {
        void ApplyMeleeHit(MeleeImpact impact);
    }

    /// <summary>
    /// Local hitstop, flinch tilt, and linear knockback for one target. Never touches Time.timeScale.
    /// The tilt is added in LateUpdate and removed at the next Update, so AI facing never sees it.
    /// </summary>
    public sealed class HitReaction
    {
        MeleeImpact impact;
        float freezeTimer;
        float reactionTimer;
        float knockbackTimer;
        float flinchTimer;
        float flinchDuration;
        bool posed;
        Quaternion restRotation;

        /// <summary>Frozen or flinching: the target cannot act. Kept short so combos never lock a bot down.</summary>
        public bool Stunned => freezeTimer > 0f || reactionTimer > 0f;
        /// <summary>Being pushed. The target can already attack again, but not walk.</summary>
        public bool Sliding => freezeTimer > 0f || knockbackTimer > 0f;

        public Vector3 KnockbackVelocity => freezeTimer > 0f || knockbackTimer <= 0f
            ? Vector3.zero
            : impact.direction * (impact.knockbackSpeed * knockbackTimer / Mathf.Max(0.01f, impact.knockbackTime));

        public void Begin(MeleeImpact next)
        {
            impact = next;
            freezeTimer = next.hitstopTime;
            reactionTimer = next.reactionTime;
            knockbackTimer = next.knockbackTime;
            flinchDuration = Mathf.Max(0.05f, next.reactionTime + 0.08f);
            flinchTimer = flinchDuration;
        }

        public void Clear()
        {
            freezeTimer = 0f;
            reactionTimer = 0f;
            knockbackTimer = 0f;
            flinchTimer = 0f;
        }

        public void Tick(float dt)
        {
            if (freezeTimer > 0f)
            {
                freezeTimer -= dt;
                return;
            }

            reactionTimer = Mathf.Max(0f, reactionTimer - dt);
            knockbackTimer = Mathf.Max(0f, knockbackTimer - dt);
            flinchTimer = Mathf.Max(0f, flinchTimer - dt);
        }

        public void ApplyPose(Transform target)
        {
            if (posed || flinchTimer <= 0f)
            {
                return;
            }

            restRotation = target.rotation;
            float amount = flinchTimer / flinchDuration;
            Vector3 axis = Vector3.Cross(Vector3.up, impact.direction);
            target.rotation = Quaternion.AngleAxis(impact.flinchDegrees * amount * amount, axis) * restRotation;
            posed = true;
        }

        public void RestorePose(Transform target)
        {
            if (posed)
            {
                target.rotation = restRotation;
                posed = false;
            }
        }
    }
}
