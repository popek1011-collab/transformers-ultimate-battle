using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    public enum PveKind
    {
        Guardian,
        Trooper,
        Boss
    }

    /// <summary>
    /// Shared body of every PvE unit: health, hits, shooting, and the warning glow. The director creates each unit
    /// once, ticks it on match time, and reuses it. PvE units are not TeamMembers, so they never capture or score.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public abstract class PveUnit : MonoBehaviour, IDamageableTarget, IMeleeReactive
    {
        protected const float ThinkInterval = 0.25f;

        static readonly List<PveUnit> LivingUnits = new List<PveUnit>();

        readonly HitReaction reaction = new HitReaction();

        CharacterController controller;
        PveBody body;
        PveMarker marker;
        Team? team;
        float health;
        float cooldown;
        float charge;
        float vertical;

        public static IReadOnlyList<PveUnit> Living => LivingUnits;
        /// <summary>Empty for neutral units, which fight both teams.</summary>
        public Team? Team => team;
        public abstract PveKind Kind { get; }
        protected abstract float MaxHealth { get; }
        protected abstract float BodyHeight { get; }
        /// <summary>How much of a melee hit's push and flinch gets through. Big units stand firm.</summary>
        protected abstract float MeleePush { get; }

        public bool IsAlive { get; private set; }
        public float Health => health;
        public float HealthShare => Mathf.Clamp01(health / Mathf.Max(1f, MaxHealth));
        public float Height => controller.height;
        public float Radius => controller.radius;
        public Vector3 AimPoint => transform.position + controller.center;
        public Vector3 Velocity { get; private set; }

        protected PveDirector Director { get; private set; }
        protected PveConfig Config => Director.Config;
        protected PveBody Body => body;
        protected bool Stunned => reaction.Stunned;
        protected PveTarget LastAttacker { get; private set; }
        protected PveTarget Target { get; set; }
        protected bool HasTarget => Target.CanBeAttacked;
        Vector3 Eye => transform.position + Vector3.up * (controller.height * 0.85f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetUnits()
        {
            LivingUnits.Clear();
        }

        /// <summary>Called once, right after the unit is created.</summary>
        public void Setup(PveDirector director, Team? side)
        {
            Director = director;
            team = side;
            controller = GetComponent<CharacterController>();
            body = new PveBody(transform, Kind, BodyHeight, director, side);
            marker = gameObject.AddComponent<PveMarker>();
            marker.Setup(this, director);
            gameObject.SetActive(false);
        }

        /// <summary>Changes sides, with the colors and the marker shape to match.</summary>
        protected void SetSide(Team? side)
        {
            team = side;
            body.SetSide(Director, side);
            marker.SetSide(side);
        }

        public virtual void Spawn(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            float scale = BodyHeight / PveBody.ModelHeight(Kind);
            float radius = Mathf.Min(PveBody.ModelRadius(Kind) * scale, BodyHeight * 0.5f);
            controller.height = BodyHeight;
            controller.radius = radius;
            controller.stepOffset = 0.2f;
            controller.center = new Vector3(0f, BodyHeight * 0.5f + controller.skinWidth * 0.5f, 0f);
            health = MaxHealth;
            cooldown = 0f;
            charge = 0f;
            vertical = 0f;
            Velocity = Vector3.zero;
            Target = default;
            LastAttacker = default;
            reaction.Clear();
            IsAlive = true;
            gameObject.SetActive(true);
            controller.enabled = true;
            body.ResetPose();
            if (!LivingUnits.Contains(this))
            {
                LivingUnits.Add(this);
            }
        }

        /// <summary>Powers down with a small flash and goes back to the pool. Nobody gets credit.</summary>
        public void ShutDown()
        {
            if (!IsAlive)
            {
                return;
            }

            IsAlive = false;
            health = 0f;
            reaction.RestorePose(transform);
            reaction.Clear();
            Director.Flash(AimPoint, controller.height);
            OnShutDown();
            gameObject.SetActive(false);
        }

        protected virtual void OnShutDown()
        {
        }

        /// <summary>Called once when a hit takes the last health.</summary>
        protected virtual void OnDefeated(Team? by)
        {
        }

        void OnDisable()
        {
            LivingUnits.Remove(this);
        }

        /// <summary>Called by the director with match time only, so pauses and the pre-match panel freeze every unit.</summary>
        public void Tick(float dt)
        {
            reaction.RestorePose(transform);
            reaction.Tick(dt);
            Think(dt);
            if (IsAlive)
            {
                body.Animate(dt, Velocity.magnitude);
            }
        }

        public void LateTick()
        {
            reaction.ApplyPose(transform);
        }

        protected abstract void Think(float dt);

        // ---------------------------------------------------------------- Taking hits

        /// <summary>Damage through the shared target contract. Only the player's guns and melee use it.</summary>
        public bool ApplyDamage(float amount)
        {
            if (team == TransformersUltimateBattle.Team.Vanguard)
            {
                return false;
            }

            TeamMember player = PveDirector.FindPlayer();
            amount *= PveDirector.DamageScale(TransformersUltimateBattle.Team.Vanguard);
            if (!Hurt(amount, new PveTarget(player), TransformersUltimateBattle.Team.Vanguard))
            {
                return false;
            }

            SquadBot.ReportPlayerHit();
            return true;
        }

        /// <summary>Damage from a squad bot. The Warden boost is added here, once.</summary>
        public bool TakeHit(float amount, TeamMember attacker)
        {
            return attacker != null && team != attacker.Team
                && Hurt(amount * PveDirector.DamageScale(attacker.Team), new PveTarget(attacker), attacker.Team);
        }

        /// <summary>Damage from another PvE unit. Neutral units never hurt each other.</summary>
        public bool TakePveHit(float amount, PveUnit source)
        {
            return source != null && team != source.team && Hurt(amount, new PveTarget(source), source.team);
        }

        bool Hurt(float amount, PveTarget attacker, Team? by)
        {
            if (!IsAlive || amount <= 0f || GamePauseState.IsMatchOver)
            {
                return false;
            }

            health -= amount;
            LastAttacker = attacker;
            body.FlashHit();
            if (health <= 0f)
            {
                ShutDown();
                OnDefeated(by);
            }

            return true;
        }

        public void ApplyMeleeHit(MeleeImpact impact)
        {
            if (!IsAlive)
            {
                return;
            }

            Director.Sparks(AimPoint, 8);
            impact.knockbackSpeed *= MeleePush;
            impact.launchSpeed *= MeleePush;
            impact.flinchDegrees *= Mathf.Lerp(0.3f, 1f, MeleePush);
            if (MeleePush <= 0f)
            {
                // Big units show the hit but keep acting, so nobody can lock them down.
                impact.hitstopTime = 0f;
                impact.reactionTime = 0f;
            }

            reaction.Begin(impact);
        }

        // ---------------------------------------------------------------- Helpers for each kind

        protected bool CanSee(PveTarget target)
        {
            return !SquadWaypointGraph.IsBlocked(Eye, target.AimPoint);
        }

        /// <summary>Nearest visible hero or bot this unit may attack, measured flat from a point.</summary>
        protected PveTarget NearestMember(Vector3 from, float range)
        {
            PveTarget best = default;
            float nearest = range;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember member = TeamMember.Active[i];
                if (member.Team == team)
                {
                    continue;
                }

                Consider(new PveTarget(member), from, ref best, ref nearest);
            }

            return best;
        }

        /// <summary>Nearest visible PvE unit of one kind on another side.</summary>
        protected PveTarget NearestUnit(PveKind kind, Vector3 from, float range)
        {
            PveTarget best = default;
            float nearest = range;
            for (int i = 0; i < LivingUnits.Count; i++)
            {
                PveUnit unit = LivingUnits[i];
                if (unit != this && unit.Kind == kind && unit.team != team)
                {
                    Consider(new PveTarget(unit), from, ref best, ref nearest);
                }
            }

            return best;
        }

        void Consider(PveTarget candidate, Vector3 from, ref PveTarget best, ref float nearest)
        {
            if (!candidate.CanBeAttacked)
            {
                return;
            }

            float distance = Planar(candidate.Position, from);
            if (distance <= nearest && CanSee(candidate))
            {
                best = candidate;
                nearest = distance;
            }
        }

        protected void SetTarget(PveTarget next)
        {
            if (!next.IsSame(Target))
            {
                Target = next;
                StopShooting();
            }
        }

        protected void StopShooting()
        {
            charge = 0f;
            body.SetGlow(0f);
        }

        /// <summary>Warning glow first, then one dodgeable shot.</summary>
        protected void TickGun(float dt, float damage, float interval, float range)
        {
            cooldown = Mathf.Max(0f, cooldown - dt);
            if (!HasTarget || Stunned || Vector3.Distance(Target.Position, transform.position) > range || !IsFacing(Target.Position))
            {
                StopShooting();
                return;
            }

            float telegraph = Director.Telegraph;
            if (cooldown <= telegraph)
            {
                charge += dt;
            }

            body.SetGlow(telegraph > 0f ? Mathf.Clamp01(charge / telegraph) : 0f);
            if (cooldown > 0f || charge < telegraph)
            {
                return;
            }

            cooldown = interval;
            StopShooting();
            if (CanSee(Target))
            {
                Shoot(damage, range);
            }
        }

        void Shoot(float damage, float range)
        {
            Vector3 muzzle = body.Muzzle;
            Vector3 aim = Target.AimPoint;
            // Half the lead it would need, so moving targets can slip away.
            aim += Target.Velocity * (Vector3.Distance(muzzle, aim) / Config.shotSpeed * 0.5f);
            Vector2 miss = Random.insideUnitCircle * Config.aimError;
            Quaternion rotation = Quaternion.LookRotation(aim - muzzle, Vector3.up) * Quaternion.Euler(miss.y, miss.x, 0f);
            EnemyProjectile.SpawnForPve(muzzle, rotation * Vector3.forward, Config.shotSpeed, damage, Config.shotRadius,
                range * 1.3f / Config.shotSpeed, this, Director.AccentFor(team), Director.MaxProjectiles);
        }

        bool IsFacing(Vector3 point)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            return to.sqrMagnitude < 1f || Vector3.Angle(transform.forward, to) < 25f;
        }

        protected void FaceToward(Vector3 direction, float degreesPerSecond, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.05f && !Stunned)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction, Vector3.up), degreesPerSecond * dt);
            }
        }

        /// <summary>Walks on the ground. Walls, cover, and other units stop it like they stop any squad bot.</summary>
        protected void Walk(Vector3 wish, float dt)
        {
            Vector3 planar = reaction.Sliding || reaction.Stunned ? reaction.KnockbackVelocity : Vector3.MoveTowards(Velocity, wish, 30f * dt);
            vertical = reaction.Launched ? reaction.LiftVelocity
                : controller.isGrounded ? -6f : Mathf.Max(-45f, Mathf.Min(vertical, 0f) - 30f * dt);
            controller.Move((planar + Vector3.up * vertical) * dt);
            Vector3 actual = controller.velocity;
            actual.y = 0f;
            Velocity = Vector3.ClampMagnitude(actual, planar.magnitude);
        }

        protected static float Planar(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
