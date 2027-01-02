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
        /// <summary>Upward speed for targets on the ground. 0 = no pop-up.</summary>
        public float launchSpeed;
        /// <summary>Armored targets are staggered for staggerTime instead of the short reactionTime.</summary>
        public bool armorBreak;
        public float staggerTime;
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
        public const float LaunchGravity = 30f;

        MeleeImpact impact;
        float launchSpeed;
        float launchTimer;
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
        public bool Sliding => freezeTimer > 0f || knockbackTimer > 0f || Launched;
        /// <summary>Popped up by an uppercut and not back down yet.</summary>
        public bool Launched => launchTimer > 0f;
        /// <summary>Vertical speed of the pop-up: up first, then back down.</summary>
        public float LiftVelocity => freezeTimer > 0f || launchTimer <= 0f ? 0f : LaunchGravity * launchTimer - launchSpeed;
        /// <summary>Height of the pop-up above where it started.</summary>
        public float LiftHeight => launchTimer <= 0f ? 0f : launchSpeed * launchTimer - 0.5f * LaunchGravity * launchTimer * launchTimer;

        public Vector3 KnockbackVelocity => freezeTimer > 0f || knockbackTimer <= 0f
            ? Vector3.zero
            : impact.direction * (impact.knockbackSpeed * knockbackTimer / Mathf.Max(0.01f, impact.knockbackTime));

        public void Begin(MeleeImpact next)
        {
            impact = next;
            freezeTimer = next.hitstopTime;
            // A hit never shortens a stagger that is already running.
            reactionTimer = Mathf.Max(reactionTimer, next.reactionTime);
            knockbackTimer = next.knockbackTime;
            flinchDuration = Mathf.Max(0.05f, reactionTimer + 0.08f);
            flinchTimer = flinchDuration;
            if (next.launchSpeed > 0f)
            {
                Launch(next.launchSpeed);
            }
        }

        /// <summary>Interrupted mid-swing: no acting for a moment, body tipped along the given direction.</summary>
        public void Stagger(float duration, float tiltDegrees, Vector3 direction)
        {
            impact = new MeleeImpact { direction = direction, flinchDegrees = tiltDegrees };
            reactionTimer = Mathf.Max(reactionTimer, duration);
            knockbackTimer = 0f;
            flinchDuration = Mathf.Max(0.05f, reactionTimer + 0.08f);
            flinchTimer = flinchDuration;
        }

        public void Launch(float speed)
        {
            launchSpeed = speed;
            launchTimer = 2f * speed / LaunchGravity;
        }

        public void Clear()
        {
            freezeTimer = 0f;
            reactionTimer = 0f;
            knockbackTimer = 0f;
            flinchTimer = 0f;
            launchTimer = 0f;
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
            launchTimer = Mathf.Max(0f, launchTimer - dt);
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
