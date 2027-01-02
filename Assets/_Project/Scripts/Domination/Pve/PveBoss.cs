using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// The Flux Core Warden. Walks slowly around cache B, shoots, and slams the ground after marking the floor. It
    /// fights for the team that owns B, and against both teams while B is neutral.
    /// </summary>
    public sealed class PveBoss : PveUnit
    {
        const float KeepDistance = 5f;
        const float SlamPoseTime = 0.35f;

        float thinkTimer;
        float stay;
        float slamTimer;
        float slamCharge = -1f;
        float slamPose;
        Team? pendingSide;
        float switchTimer;
        PveTelegraph telegraph;

        public override PveKind Kind => PveKind.Boss;
        protected override float MaxHealth => Config.bossHealth;
        protected override float BodyHeight => Config.bossHeight;
        protected override float MeleePush => 0f;

        /// <summary>The floor is marked and the slam is about to land.</summary>
        public bool IsSlamming => IsAlive && slamCharge >= 0f;

        public void Arrive(Vector3 position, Quaternion rotation)
        {
            thinkTimer = 0f;
            stay = Config.bossStayTime;
            slamTimer = Config.slamInterval;
            slamCharge = -1f;
            slamPose = 0f;
            if (telegraph == null)
            {
                telegraph = new PveTelegraph(Director.transform, Director.DangerMaterial);
            }

            telegraph.Hide();
            pendingSide = WantedSide;
            SetSide(pendingSide);
            Spawn(position, rotation);
        }

        protected override void OnShutDown()
        {
            slamCharge = -1f;
            telegraph.Hide();
        }

        protected override void OnDefeated(Team? by)
        {
            Director.BossDefeated(by);
        }

        protected override void Think(float dt)
        {
            stay -= dt;
            if (stay <= 0f)
            {
                // Out of time: it leaves, and nobody gets the boost.
                ShutDown();
                return;
            }

            TickSide(dt);
            thinkTimer -= dt;
            if (thinkTimer <= 0f)
            {
                thinkTimer = ThinkInterval;
                SetTarget(ChooseTarget());
            }

            slamTimer -= dt;
            if (slamCharge >= 0f)
            {
                ChargeSlam(dt);
                Walk(Vector3.zero, dt);
                return;
            }

            if (slamPose > 0f)
            {
                slamPose = Mathf.Max(0f, slamPose - dt);
                Body.PoseSlam(0f, slamPose / SlamPoseTime);
            }

            if (slamTimer <= 0f && AnyoneInReach())
            {
                slamCharge = 0f;
                StopShooting();
                telegraph.Show(transform.position, Config.slamRadius);
                Walk(Vector3.zero, dt);
                return;
            }

            if (HasTarget)
            {
                FaceToward(Target.Position - transform.position, 120f, dt);
            }

            Walk(Approach(), dt);
            TickGun(dt, Config.bossShotDamage, Config.bossShotInterval, Config.bossShotRange);
        }

        Team? WantedSide => Config.wardenFollowsCacheOwner ? Director.BossCache.Owner : null;

        /// <summary>Follows the owner of its cache after a short delay. A cache that flips back in time changes nothing.</summary>
        void TickSide(float dt)
        {
            Team? wanted = WantedSide;
            if (wanted != pendingSide)
            {
                pendingSide = wanted;
                switchTimer = Config.wardenSwitchDelay;
            }

            if (pendingSide == Team)
            {
                return;
            }

            switchTimer -= dt;
            if (switchTimer > 0f)
            {
                return;
            }

            if (slamCharge >= 0f)
            {
                // Its new enemies had no reason to leave the marked floor, so this slam is called off.
                slamCharge = -1f;
                slamTimer = Config.slamInterval;
                telegraph.Hide();
                Body.PoseSlam(0f, 0f);
            }

            StopShooting();
            SetSide(pendingSide);
            thinkTimer = 0f;
            Director.Flash(AimPoint, Height);
        }

        PveTarget ChooseTarget()
        {
            Vector3 here = transform.position;
            PveTarget member = NearestMember(here, Config.bossShotRange);
            return member.CanBeAttacked ? member : NearestUnit(PveKind.Trooper, here, Config.bossShotRange);
        }

        /// <summary>Slowly toward its target, or back to the cache, and never past its roaming circle.</summary>
        Vector3 Approach()
        {
            Vector3 home = Director.BossHome;
            Vector3 here = transform.position;
            Vector3 to = (HasTarget ? Target.Position : home) - here;
            to.y = 0f;
            float gap = to.magnitude;
            if (gap <= (HasTarget ? KeepDistance : 0.5f))
            {
                return Vector3.zero;
            }

            Vector3 wish = to / gap * Config.bossSpeed;
            Vector3 fromHome = here + wish * 0.5f - home;
            fromHome.y = 0f;
            Vector3 current = here - home;
            current.y = 0f;
            bool leaving = fromHome.magnitude > Config.bossRoam && fromHome.sqrMagnitude > current.sqrMagnitude;
            return leaving ? Vector3.zero : wish;
        }

        void ChargeSlam(float dt)
        {
            slamCharge += dt;
            float amount = Mathf.Clamp01(slamCharge / Config.slamTelegraph);
            telegraph.Fill(amount);
            Body.SetGlow(amount);
            Body.PoseSlam(amount, 0f);
            if (amount >= 1f)
            {
                Slam();
            }
        }

        void Slam()
        {
            slamCharge = -1f;
            slamTimer = Config.slamInterval;
            slamPose = SlamPoseTime;
            telegraph.Hide();
            StopShooting();
            Director.Sparks(transform.position + Vector3.up * 0.5f, 24);
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember member = TeamMember.Active[i];
                if (member.Team != Team && SlamReaches(new PveTarget(member)))
                {
                    member.TakePveHit(Config.slamDamage, Team, member.AimPoint);
                }
            }

            // Backwards, because a defeated unit leaves the list.
            for (int i = Living.Count - 1; i >= 0; i--)
            {
                PveUnit unit = Living[i];
                if (unit != this && unit.Team.HasValue && unit.Team != Team && SlamReaches(new PveTarget(unit)))
                {
                    unit.TakePveHit(Config.slamDamage, this);
                }
            }
        }

        bool AnyoneInReach()
        {
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember member = TeamMember.Active[i];
                if (member.Team != Team && SlamReaches(new PveTarget(member)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>On the ground inside the marked circle, and not behind a wall.</summary>
        bool SlamReaches(PveTarget target)
        {
            return target.CanBeAttacked
                && Planar(target.Position, transform.position) <= Config.slamRadius
                && Mathf.Abs(target.Position.y - transform.position.y) <= Config.slamHeight
                && !SquadWaypointGraph.IsBlocked(AimPoint, target.AimPoint);
        }
    }
}
