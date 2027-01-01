using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Light trooper of one team. Walks the squad waypoints to the next cache its team does not own and fights what it
    /// meets: enemy troopers first, then enemy heroes and bots, then Guardians. It never captures.
    /// </summary>
    public sealed class PveTrooper : PveUnit
    {
        const float SpotRadius = 4.5f;
        const float StuckTime = 1.5f;

        readonly List<Vector3> path = new List<Vector3>();

        int slot;
        float life;
        float thinkTimer;
        Vector3 goal;
        int pathIndex;
        Vector3 stuckPosition;
        float stuckTimer;
        float useGraphFor;
        float sidestepFor;
        float sidestepSide = 1f;

        public override PveKind Kind => PveKind.Trooper;
        protected override float MaxHealth => Config.trooperHealth;
        protected override float BodyHeight => Config.trooperHeight;
        protected override float MeleePush => 1f;

        /// <summary>The slot spreads troopers out around a cache, and over the caches while the team owns them all.</summary>
        public void Deploy(int slotNumber, Vector3 position, Quaternion rotation)
        {
            slot = slotNumber;
            life = Config.trooperLifetime;
            // Spread out, so a wave never does all its searching in the same frame.
            thinkTimer = ThinkInterval * (slot % 3) / 3f;
            goal = position;
            path.Clear();
            pathIndex = 0;
            stuckPosition = position;
            stuckTimer = 0f;
            useGraphFor = 0f;
            sidestepFor = 0f;
            Spawn(position, rotation);
        }

        protected override void Think(float dt)
        {
            life -= dt;
            if (life <= 0f)
            {
                ShutDown();
                return;
            }

            useGraphFor -= dt;
            sidestepFor -= dt;
            thinkTimer -= dt;
            if (thinkTimer <= 0f)
            {
                thinkTimer = ThinkInterval;
                SetTarget(ChooseTarget());
                if (!HasTarget)
                {
                    goal = ChooseGoal();
                    ChoosePath();
                }
            }

            if (HasTarget)
            {
                FaceToward(Target.Position - transform.position, 480f, dt);
                Walk(Separation() * Config.trooperSpeed, dt);
                stuckTimer = 0f;
                stuckPosition = transform.position;
            }
            else
            {
                March(dt);
            }

            TickGun(dt, Config.trooperDamage, Config.trooperInterval, Config.trooperRange + 1f);
        }

        PveTarget ChooseTarget()
        {
            Vector3 here = transform.position;
            PveTarget found = NearestUnit(PveKind.Trooper, here, Config.trooperRange);
            if (!found.CanBeAttacked)
            {
                found = NearestMember(here, Config.trooperRange);
            }

            return found.CanBeAttacked ? found : NearestUnit(PveKind.Guardian, here, Config.trooperRange);
        }

        /// <summary>Vanguard goes A, B, C and Syndicate C, B, A. With all three owned, troopers spread out and hold.</summary>
        Vector3 ChooseGoal()
        {
            FluxCoreCache[] caches = Director.Caches;
            bool forward = Team == TransformersUltimateBattle.Team.Vanguard;
            FluxCoreCache next = null;
            for (int i = 0; i < caches.Length && next == null; i++)
            {
                FluxCoreCache cache = caches[forward ? i : caches.Length - 1 - i];
                next = cache.Owner != Team ? cache : null;
            }

            if (next == null)
            {
                int hold = slot % caches.Length;
                next = caches[forward ? hold : caches.Length - 1 - hold];
            }

            Vector3 center = next.transform.position;
            float angle = (slot * 60f + (forward ? 0f : 180f)) * Mathf.Deg2Rad;
            Vector3 spot = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * SpotRadius;
            return SquadWaypointGraph.IsPathClear(center, spot) ? spot : center;
        }

        void ChoosePath()
        {
            Vector3 here = transform.position;
            if (useGraphFor <= 0f && Mathf.Abs(goal.y - here.y) < 1.2f && SquadWaypointGraph.IsPathClear(here, goal))
            {
                path.Clear();
                return;
            }

            if (path.Count == 0 || Planar(path[path.Count - 1], goal) > 3f)
            {
                Director.Graph.FindPath(here, goal, false, 0f, path);
                pathIndex = 0;
            }

            while (pathIndex + 1 < path.Count && Mathf.Abs(path[pathIndex + 1].y - here.y) < 1f && SquadWaypointGraph.IsPathClear(here, path[pathIndex + 1]))
            {
                pathIndex++;
            }
        }

        void March(float dt)
        {
            Vector3 waypoint = goal;
            if (path.Count > 0)
            {
                pathIndex = Mathf.Min(pathIndex, path.Count - 1);
                if (pathIndex + 1 < path.Count && Planar(transform.position, path[pathIndex]) < 2f)
                {
                    pathIndex++;
                }

                waypoint = path[pathIndex];
            }

            Vector3 to = waypoint - transform.position;
            to.y = 0f;
            float gap = to.magnitude;
            bool last = path.Count == 0 || pathIndex == path.Count - 1;
            float speed = Config.trooperSpeed;
            Vector3 wish = gap > 0.05f ? to / gap : Vector3.zero;
            if (last)
            {
                wish *= Mathf.Clamp01((gap - 0.4f) * 3f / speed);
            }

            if (sidestepFor > 0f)
            {
                wish = Vector3.Cross(Vector3.up, wish) * sidestepSide;
            }

            Walk(Vector3.ClampMagnitude(wish + Separation(), 1f) * speed, dt);
            if (gap > 0.6f || !last)
            {
                FaceToward(to, 480f, dt);
            }

            CheckStuck(dt, last ? gap : float.MaxValue);
        }

        /// <summary>A soft push away from heroes, bots, and other PvE units.</summary>
        Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember member = TeamMember.Active[i];
                if (member.IsAlive)
                {
                    push += PushFrom(member.transform.position, 2.2f);
                }
            }

            for (int i = 0; i < Living.Count; i++)
            {
                if (Living[i] != this)
                {
                    push += PushFrom(Living[i].transform.position, Living[i].Radius + 1.4f);
                }
            }

            return Vector3.ClampMagnitude(push, 1f);
        }

        Vector3 PushFrom(Vector3 other, float reach)
        {
            Vector3 away = transform.position - other;
            float rise = Mathf.Abs(away.y);
            away.y = 0f;
            float distance = away.magnitude;
            if (rise > 3f || distance >= reach)
            {
                return Vector3.zero;
            }

            return (distance > 0.05f ? away / distance : transform.right) * (1f - distance / reach);
        }

        void CheckStuck(float dt, float gap)
        {
            stuckTimer += dt;
            if (stuckTimer < StuckTime)
            {
                return;
            }

            bool stuck = gap > 2.5f && Planar(transform.position, stuckPosition) < 0.8f;
            stuckTimer = 0f;
            stuckPosition = transform.position;
            if (stuck)
            {
                path.Clear();
                useGraphFor = 3f;
                sidestepFor = 0.5f;
                sidestepSide = -sidestepSide;
                thinkTimer = 0f;
            }
        }
    }
}
