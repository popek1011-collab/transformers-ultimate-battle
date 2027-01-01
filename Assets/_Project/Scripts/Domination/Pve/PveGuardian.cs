using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Neutral turret-like robot beside an uncaptured cache. It stands still, attacks either team near its cache,
    /// and prefers whoever hit it last. It never stops a capture.
    /// </summary>
    public sealed class PveGuardian : PveUnit
    {
        float thinkTimer;

        public FluxCoreCache Cache { get; private set; }
        public override PveKind Kind => PveKind.Guardian;
        protected override float MaxHealth => Config.guardianHealth;
        protected override float BodyHeight => Config.guardianHeight;
        protected override float MeleePush => 0f;

        public void Guard(FluxCoreCache cache, Vector3 position, Quaternion rotation)
        {
            Cache = cache;
            thinkTimer = 0f;
            Spawn(position, rotation);
        }

        protected override void Think(float dt)
        {
            thinkTimer -= dt;
            if (thinkTimer <= 0f)
            {
                thinkTimer = ThinkInterval;
                SetTarget(ChooseTarget());
            }

            if (HasTarget)
            {
                FaceToward(Target.Position - transform.position, 240f, dt);
            }

            Walk(Vector3.zero, dt);
            // The leash is measured from the cache, so the gun has to reach a little farther, and up to flyers.
            TickGun(dt, Config.guardianDamage, Config.guardianInterval, Config.guardianLeash + Config.guardianOffset + 6f);
        }

        PveTarget ChooseTarget()
        {
            if (MayKeep(LastAttacker))
            {
                return LastAttacker;
            }

            if (MayKeep(Target))
            {
                return Target;
            }

            Vector3 home = Cache.transform.position;
            PveTarget member = NearestMember(home, Config.guardianAggro);
            return member.CanBeAttacked ? member : NearestUnit(PveKind.Trooper, home, Config.guardianAggro);
        }

        bool MayKeep(PveTarget target)
        {
            return target.CanBeAttacked && Planar(target.Position, Cache.transform.position) <= Mathf.Max(Config.guardianAggro, Config.guardianLeash) && CanSee(target);
        }
    }
}
