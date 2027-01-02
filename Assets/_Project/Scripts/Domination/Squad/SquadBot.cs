using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// One 5v5 bot. The team's director picks its cache; this decides four times a second where to stand, whom to
    /// fight, and which form to use, then moves and attacks every frame. Created once per match and reused.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(TeamMember))]
    public sealed class SquadBot : MonoBehaviour, IDamageableTarget, IMeleeReactive
    {
        const float RingInner = 2f;
        const float RingOuter = 6f;
        const float RobotFireAngle = 30f;

        /// <summary>Hits made by the player only. The flag is true for a knockout.</summary>
        public static event Action<SquadBot, bool> HitByPlayer;

        readonly HitReaction reaction = new HitReaction();
        readonly List<Vector3> path = new List<Vector3>();

        SquadMatchSetup squad;
        SquadMatchConfig config;
        SquadCharacterConfig character;
        SquadDifficulty skill;
        TeamMember member;
        CharacterController controller;
        SquadBody body;
        SquadNameplate nameplate;
        LineRenderer beam;
        LineRenderer drainBeam;

        float health;
        bool alive;
        float respawnTimer;
        float sinceDamage;
        float decisionTimer;

        // Where to go.
        Vector3 goal;
        Vector3 anchor;
        Vector3 localSpot;
        float localSpotUntil;
        int pathIndex;
        bool retreating;
        bool landing;
        float strafeSide = 1f;
        float strafeUntil;

        // How it moves.
        Vector3 planar;
        float vertical;
        bool alt;
        float formTime;
        Vector3 stuckPosition;
        float stuckTimer;
        float forceGraphUntil;
        float sidestepUntil;
        float bob;

        // How it fights.
        TeamMember ally;
        bool allyHurt;
        bool allyVisible;
        bool targetVisible;
        float lastSeen;
        float reactionTimer;
        float charge;
        float cooldown;
        int shotsLeft;
        float spread;
        float meleeReadyAt;
        bool inMelee;
        float beamTimer;
        float groundedFight;

        public SquadCharacterConfig Character => character;
        public SquadRole Role => character.role;
        public Team Team => character.team;
        public TeamMember Target { get; private set; }
        public FluxCoreCache Assigned { get; private set; }
        public float AssignedAt { get; private set; }
        public bool IsAlive => alive;
        public bool IsAlt => alt;
        public float Health => health;
        public float HealthNormalized => character == null ? 0f : Mathf.Clamp01(health / character.maxHealth);
        public Vector3 Velocity => planar;
        public Vector3 AimPoint => transform.position + controller.center;
        public float Height => controller.height;
        bool Flying => alt && character.flies;
        WeaponConfig Weapon => alt ? character.altWeapon : character.robotWeapon;

        public void Setup(SquadMatchSetup owner, SquadCharacterConfig config, float firstDecision)
        {
            squad = owner;
            this.config = owner.Config;
            character = config;
            skill = owner.SkillFor(config.team);
            member = GetComponent<TeamMember>();
            member.SetTeam(config.team);
            controller = GetComponent<CharacterController>();
            body = new SquadBody(transform, config);
            if (config.HasBeam)
            {
                beam = CreateBeam("HealBeam", owner.HealMaterial);
                drainBeam = config.Drains ? CreateBeam("DrainBeam", owner.MaterialFor(config.team)) : null;
            }

            nameplate = gameObject.AddComponent<SquadNameplate>();
            nameplate.Setup(this, owner);
            ComeAlive();
            decisionTimer = firstDecision;
        }

        /// <summary>Called by the director.</summary>
        public void Assign(FluxCoreCache cache, float time)
        {
            Assigned = cache;
            AssignedAt = time;
            localSpotUntil = 0f;
        }

        void Update()
        {
            reaction.RestorePose(transform);
            float dt = Time.deltaTime;
            if (character == null || dt <= 0f || GamePauseState.IsPaused)
            {
                return;
            }

            if (!alive)
            {
                respawnTimer -= dt;
                if (respawnTimer <= 0f)
                {
                    Respawn();
                }

                return;
            }

            sinceDamage += dt;
            if (sinceDamage >= config.regenDelay)
            {
                Heal(config.regenPerSecond * dt);
            }

            reaction.Tick(dt);
            decisionTimer -= dt;
            if (decisionTimer <= 0f)
            {
                decisionTimer = config.decisionInterval;
                Decide();
            }

            Move(dt);
            Fight(dt);
            body.Animate(dt, transform.InverseTransformDirection(planar));
        }

        void LateUpdate()
        {
            if (alive)
            {
                reaction.ApplyPose(transform);
            }
        }

        // ---------------------------------------------------------------- Health

        /// <summary>Damage through the shared target contract. Only the player's weapons use it.</summary>
        public bool ApplyDamage(float amount)
        {
            if (Team == Team.Vanguard || !TakeHit(amount))
            {
                return false;
            }

            HitByPlayer?.Invoke(this, !alive);
            return true;
        }

        /// <summary>Damage that has already passed the team and difficulty checks.</summary>
        public bool TakeHit(float amount)
        {
            if (!alive || amount <= 0f || GamePauseState.IsMatchOver)
            {
                return false;
            }

            health = Mathf.Max(0f, health - amount);
            sinceDamage = 0f;
            if (health <= 0f)
            {
                KnockOut();
            }

            return true;
        }

        public void ApplyMeleeHit(MeleeImpact impact)
        {
            if (alive)
            {
                squad.Sparks(AimPoint, 8);
                reaction.Begin(impact);
            }
        }

        public void Heal(float amount)
        {
            if (alive)
            {
                health = Mathf.Min(character.maxHealth, health + amount);
            }
        }

        void KnockOut()
        {
            squad.Sparks(AimPoint, 26);
            alive = false;
            respawnTimer = squad.Rules.playerRespawnDelay;
            Target = null;
            Assigned = null;
            ally = null;
            reaction.RestorePose(transform);
            reaction.Clear();
            StopAttack();
            body.Hide();
            controller.enabled = false;
        }

        void Respawn()
        {
            Transform point = squad.ChooseSpawn(Team);
            transform.SetPositionAndRotation(point.position, point.rotation);
            ComeAlive();
            member.StartRespawnGrace(config.respawnGrace);
        }

        void ComeAlive()
        {
            alive = true;
            health = character.maxHealth;
            sinceDamage = config.regenDelay;
            planar = Vector3.zero;
            vertical = 0f;
            retreating = false;
            landing = false;
            localSpotUntil = 0f;
            path.Clear();
            goal = transform.position;
            anchor = transform.position;
            stuckPosition = transform.position;
            stuckTimer = 0f;
            decisionTimer = 0f;
            cooldown = 0f;
            SetForm(false);
            // Free to drive off right away.
            formTime = config.minFormTime;
            controller.enabled = true;
        }

        // ---------------------------------------------------------------- Decisions

        void Decide()
        {
            if (Role == SquadRole.Support)
            {
                ChooseAlly();
            }

            anchor = Role == SquadRole.Support && ally != null
                ? ally.transform.position
                : Assigned != null ? Assigned.transform.position : transform.position;
            ChooseTarget();
            ChooseGoal();
            ChooseForm();
            ChoosePath();
        }

        void ChooseTarget()
        {
            TeamMember best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember enemy = TeamMember.Active[i];
                if (enemy.Team == Team || !enemy.IsAlive || enemy.HasRespawnGrace)
                {
                    continue;
                }

                float distance = Vector3.Distance(transform.position, enemy.transform.position);
                if (distance > config.sightRange)
                {
                    continue;
                }

                float score = distance;
                score *= Planar(enemy.transform.position, anchor) <= config.cacheWatchRadius ? 0.6f : 1f;
                score *= enemy == Target ? 0.7f : 1f;
                if (score >= bestScore
                    || (enemy.IsPlayer && Team == Team.Syndicate && !squad.MayTargetPlayer(this))
                    || !CanSee(enemy))
                {
                    continue;
                }

                best = enemy;
                bestScore = score;
            }

            targetVisible = best != null;
            if (best != null)
            {
                lastSeen = Time.time;
            }
            else if (Target != null && Target.IsAlive && Time.time - lastSeen < config.loseSightGrace)
            {
                return;
            }

            if (best != Target)
            {
                Target = best;
                reactionTimer = skill.reactionDelay;
                StopAttack();
            }
        }

        bool CanSee(TeamMember other)
        {
            Vector3 eye = transform.position + Vector3.up * (controller.height * 0.85f);
            return !SquadWaypointGraph.IsBlocked(eye, other.AimPoint);
        }

        /// <summary>The most hurt teammate, or the Tank or Brawler while everybody is fine.</summary>
        void ChooseAlly()
        {
            TeamMember hurt = null;
            float lowest = config.healBelow;
            TeamMember follow = null;
            int followRank = int.MaxValue;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember other = TeamMember.Active[i];
                if (other == member || other.Team != Team || !other.IsAlive)
                {
                    continue;
                }

                float share = other.HealthShare;
                // Stays with the current patient until full, unless someone is clearly worse off.
                float limit = allyHurt && other == ally ? 0.999f : config.healBelow;
                float rank = allyHurt && other == ally ? share - 0.15f : share;
                if (share < limit && (hurt == null || rank < lowest))
                {
                    lowest = rank;
                    hurt = other;
                }

                int order = FollowOrder(other);
                if (order < followRank)
                {
                    followRank = order;
                    follow = other;
                }
            }

            TeamMember next = hurt != null ? hurt : follow;
            if (next != ally)
            {
                ally = next;
                localSpotUntil = 0f;
            }

            allyHurt = hurt != null;
            allyVisible = ally != null && Vector3.Distance(transform.position, ally.transform.position) <= character.beamRange && CanSee(ally);
        }

        int FollowOrder(TeamMember other)
        {
            SquadRole role = other.SquadBot != null ? other.SquadBot.Role : SquadMatchSetup.HeroRole;
            int order = role == SquadRole.Tank ? 0 : role == SquadRole.Brawler ? 1 : 4;
            // A healthy friend at a full cache does not need one more.
            FluxCoreCache cache = other.SquadBot != null ? other.SquadBot.Assigned : null;
            return cache != null && !squad.DirectorFor(Team).HasRoom(cache) ? order + 2 : order;
        }

        void ChooseGoal()
        {
            float share = HealthNormalized;
            retreating = Role == SquadRole.Speedster && (retreating ? share < config.returnHealth : share < config.retreatHealth);
            if (retreating)
            {
                goal = squad.HomeOf(Team);
                return;
            }

            if (Role == SquadRole.Support && ally != null)
            {
                goal = FollowSpot();
                return;
            }

            if (Assigned == null)
            {
                goal = Role == SquadRole.Support ? squad.DirectorFor(Team).LeastCrowded().transform.position : transform.position;
                return;
            }

            bool owned = Assigned.Owner == Team;
            if (Target != null && Role == SquadRole.Marksman && owned)
            {
                goal = SniperSpot();
                return;
            }

            if (Target != null && Role == SquadRole.Brawler)
            {
                Vector3 enemy = Target.transform.position;
                // An unfinished capture comes first, so only enemies at the ring itself pull the Brawler away.
                float leash = owned ? config.chaseDistance : squad.Rules.captureRadius + 1f;
                if (Planar(enemy, anchor) <= leash && Planar(transform.position, anchor) <= config.chaseDistance + 3f && enemy.y - transform.position.y < 3f)
                {
                    Vector3 away = transform.position - enemy;
                    away.y = 0f;
                    goal = enemy + away.normalized * (character.meleeReach * 0.65f);
                    return;
                }
            }

            goal = RingSpot();
        }

        /// <summary>A spot inside the assigned ring. Moves around while there, keeping the preferred range if it can.</summary>
        Vector3 RingSpot()
        {
            bool arrived = Assigned.Contains(transform.position) && Planar(transform.position, localSpot) < 1.5f;
            if (localSpotUntil <= 0f || (arrived && Time.time >= localSpotUntil))
            {
                float bestScore = float.MaxValue;
                Vector3 best = anchor;
                for (int i = 0; i < 5; i++)
                {
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    float radius = Random.Range(RingInner, RingOuter);
                    Vector3 spot = anchor + new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
                    float score = Target != null
                        ? Mathf.Abs(Planar(spot, Target.transform.position) - (character.preferredRange.x + character.preferredRange.y) * 0.5f)
                        : Random.value;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = spot;
                    }
                }

                localSpot = best;
                localSpotUntil = Time.time + Random.Range(1.6f, 2.8f);
            }

            return localSpot;
        }

        Vector3 FollowSpot()
        {
            Vector3 center = ally.transform.position;
            // A flying friend is followed on the ground below.
            center.y = center.y > 3.2f ? 0.05f : center.y;
            if (localSpotUntil <= 0f || Time.time >= localSpotUntil || Planar(localSpot, center) > config.followDistance + 1f)
            {
                localSpot = center;
                localSpotUntil = Time.time + Random.Range(1.6f, 2.8f);
                for (int i = 0; i < 4; i++)
                {
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    float radius = Random.Range(3f, config.followDistance);
                    Vector3 spot = center + new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
                    if (SquadWaypointGraph.IsPathClear(center, spot))
                    {
                        localSpot = spot;
                        break;
                    }
                }
            }

            return localSpot;
        }

        /// <summary>Slides sideways around the target at rifle range, without leaving the cache area.</summary>
        Vector3 SniperSpot()
        {
            if (Time.time >= strafeUntil)
            {
                strafeUntil = Time.time + Random.Range(2f, 3.5f);
                strafeSide = Random.value < 0.5f ? -1f : 1f;
            }

            Vector3 enemy = Target.transform.position;
            Vector3 away = transform.position - enemy;
            away.y = 0f;
            away = away.sqrMagnitude < 0.01f ? -transform.forward : away.normalized;
            float range = Mathf.Clamp(Planar(transform.position, enemy), character.preferredRange.x, character.preferredRange.y);
            Vector3 spot = enemy + Quaternion.Euler(0f, 18f * strafeSide, 0f) * away * range;
            Vector3 fromCache = spot - anchor;
            fromCache.y = 0f;
            spot = anchor + Vector3.ClampMagnitude(fromCache, config.chaseDistance);
            float limit = squad.Rules.airArenaHalfExtent - 1f;
            spot = new Vector3(Mathf.Clamp(spot.x, -limit, limit), 0.05f, Mathf.Clamp(spot.z, -limit, limit));
            // Stays on the cache's side of the lane walls.
            for (int i = 0; i < 4 && !SquadWaypointGraph.IsAirPathClear(anchor, spot, AirHeight); i++)
            {
                spot = Vector3.Lerp(spot, anchor, 0.3f);
            }

            return spot;
        }

        void ChooseForm()
        {
            float distance = Planar(transform.position, goal);
            bool enemyHere = Target != null && targetVisible
                && Planar(Target.transform.position, anchor) <= config.chaseDistance
                && Planar(transform.position, anchor) <= config.chaseDistance + 3f;
            bool wantAlt = alt;
            landing = false;
            if (character.flies)
            {
                groundedFight = !alt && Target != null && targetVisible ? groundedFight + config.decisionInterval : 0f;
                if (!alt)
                {
                    wantAlt = distance > config.altTravelDistance || groundedFight > config.groundedFightTime;
                }
                else if (Target == null && distance < 3f)
                {
                    landing = true;
                    wantAlt = transform.position.y > config.landingHeight + 0.3f;
                }
            }
            else if (!alt)
            {
                wantAlt = distance > config.altTravelDistance && (retreating || !enemyHere || Planar(transform.position, Target.transform.position) > config.robotEnemyDistance);
            }
            else if (distance < config.robotArriveDistance)
            {
                wantAlt = false;
            }
            else if (!retreating && enemyHere && Planar(transform.position, Target.transform.position) < config.robotEnemyDistance)
            {
                wantAlt = false;
            }

            if (wantAlt != alt && formTime >= config.minFormTime)
            {
                SetForm(wantAlt);
                squad.Sparks(AimPoint, 6);
            }
        }

        void SetForm(bool altForm)
        {
            alt = altForm;
            formTime = 0f;
            groundedFight = 0f;
            float height = altForm ? character.altHeight : character.robotHeight;
            float radius = Mathf.Min(altForm ? character.altRadius : character.robotRadius, height * 0.5f);
            controller.stepOffset = 0.2f;
            controller.height = height;
            controller.radius = radius;
            controller.center = new Vector3(0f, height * 0.5f + controller.skinWidth * 0.5f, 0f);
            body.Show(altForm);
            if (character.flies)
            {
                // Routes differ between walking and flying.
                path.Clear();
            }

            StopAttack();
        }

        void ChoosePath()
        {
            float distance = Planar(transform.position, goal);
            bool flank = Role == SquadRole.Speedster && distance > 25f;
            bool sameLevel = Mathf.Abs(goal.y - transform.position.y) < 1.2f || transform.position.y > goal.y;
            if (!flank && Time.time >= forceGraphUntil && (Flying || sameLevel) && IsWayClear(goal))
            {
                path.Clear();
                return;
            }

            if (path.Count == 0 || Planar(path[path.Count - 1], goal) > 3f)
            {
                squad.Graph.FindPath(transform.position, goal, flank, Flying ? AirHeight : 0f, path);
                pathIndex = 0;
            }
            else
            {
                path[path.Count - 1] = goal;
            }

            while (pathIndex + 1 < path.Count
                && (Flying || Mathf.Abs(path[pathIndex + 1].y - transform.position.y) < 1f)
                && IsWayClear(path[pathIndex + 1]))
            {
                pathIndex++;
            }
        }

        /// <summary>Middle of a hovering body at its lowest: over high cover, but under bridges and between lane walls.</summary>
        float AirHeight => config.hoverHeight.x + 0.4f;

        bool IsWayClear(Vector3 point)
        {
            return Flying
                ? SquadWaypointGraph.IsAirPathClear(transform.position, point, AirHeight)
                : SquadWaypointGraph.IsPathClear(transform.position, point);
        }

        // ---------------------------------------------------------------- Movement

        void Move(float dt)
        {
            formTime += dt;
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

            Vector3 toWaypoint = waypoint - transform.position;
            toWaypoint.y = 0f;
            float gap = toWaypoint.magnitude;
            bool last = path.Count == 0 || pathIndex == path.Count - 1;
            float maxSpeed = alt ? character.altSpeed : character.robotSpeed;
            float speed = last ? Mathf.Min(maxSpeed, Mathf.Max(0f, gap - 0.4f) * 3f) : maxSpeed;
            Vector3 direction = gap > 0.05f ? toWaypoint / gap : Vector3.zero;
            if (Time.time < sidestepUntil)
            {
                direction = Vector3.Cross(Vector3.up, direction) * strafeSide;
                speed = maxSpeed * 0.7f;
            }

            Vector3 wish = Vector3.ClampMagnitude(direction * (speed / maxSpeed) + Separation(), 1f) * maxSpeed;
            if (Flying && transform.position.y < config.hoverHeight.x - 1.5f && !landing)
            {
                // Mostly up first, so takeoff clears nearby cover.
                wish *= 0.35f;
            }

            if (reaction.Sliding || reaction.Stunned)
            {
                planar = reaction.KnockbackVelocity;
            }
            else
            {
                Steer(wish, maxSpeed, dt);
            }

            MoveVertical(dt);
            CollisionFlags hit = controller.Move((planar + Vector3.up * vertical) * dt);
            if ((hit & CollisionFlags.Sides) != 0)
            {
                // Slides along walls at the speed that is left, instead of pushing into them.
                Vector3 actual = controller.velocity;
                actual.y = 0f;
                planar = Vector3.ClampMagnitude(actual, planar.magnitude);
            }

            KeepInside();
            Face(wish, dt);
            CheckStuck(dt, gap);
        }

        void Steer(Vector3 wish, float maxSpeed, float dt)
        {
            float current = planar.magnitude;
            if (current > maxSpeed + 0.1f)
            {
                // Just left a faster form: keep the speed and let it fade.
                Vector3 heading = wish.sqrMagnitude > 0.1f
                    ? Vector3.RotateTowards(planar / current, wish.normalized, 6f * dt, 0f)
                    : planar / current;
                planar = heading * Mathf.MoveTowards(current, maxSpeed, config.momentumFade * dt);
                return;
            }

            if (alt && !character.flies && wish.sqrMagnitude > 0.5f)
            {
                // Wheels: turn first, then go where the nose points.
                Vector3 nose = transform.forward;
                nose.y = 0f;
                nose.Normalize();
                float facing = Mathf.Max(0.2f, Vector3.Dot(nose, wish.normalized));
                planar = Vector3.MoveTowards(planar, nose * (wish.magnitude * facing), config.altAcceleration * 2f * dt);
                return;
            }

            planar = Vector3.MoveTowards(planar, wish, (alt ? config.altAcceleration : config.robotAcceleration) * dt);
        }

        void MoveVertical(float dt)
        {
            if (Flying)
            {
                bob += dt;
                float height = (config.hoverHeight.x + config.hoverHeight.y) * 0.5f
                    + Mathf.Sin(bob * 0.9f) * (config.hoverHeight.y - config.hoverHeight.x) * 0.45f;
                height = landing ? config.landingHeight : Mathf.Min(height, Mathf.Min(config.softCeiling, RoofLimit()));
                vertical = Mathf.Clamp((height - transform.position.y) * 3f, -config.climbSpeed, config.climbSpeed);
                return;
            }

            vertical = controller.isGrounded ? -6f : Mathf.Max(-45f, Mathf.Min(vertical, 0f) - config.gravity * dt);
        }

        /// <summary>Highest safe spot under any bridge here or just ahead, so flyers dip before they reach it.</summary>
        float RoofLimit()
        {
            const float step = 4f;
            float speed = planar.magnitude;
            Vector3 ahead = speed > 1f ? planar / speed : Vector3.zero;
            float reach = speed > 1f ? speed * config.roofLookAhead : 0f;
            float roof = float.MaxValue;
            for (float distance = 0f; distance <= reach; distance += step)
            {
                Vector3 point = transform.position + ahead * distance;
                // Ramps and platforms are lower than this and do not count as roofs.
                point.y = Mathf.Max(point.y + 0.1f, config.landingHeight + 2f);
                roof = Mathf.Min(roof, SquadWaypointGraph.RoofAbove(point, 8f));
            }

            return roof - character.altHeight - config.roofClearance;
        }

        void KeepInside()
        {
            float limit = squad.Rules.airArenaHalfExtent;
            Vector3 position = transform.position;
            var inside = new Vector3(Mathf.Clamp(position.x, -limit, limit), Mathf.Min(position.y, config.hardCeiling), Mathf.Clamp(position.z, -limit, limit));
            if ((inside - position).sqrMagnitude > 0.0001f)
            {
                controller.enabled = false;
                transform.position = inside;
                controller.enabled = true;
            }
        }

        void Face(Vector3 wish, float dt)
        {
            Vector3 look = wish;
            bool drives = alt && !character.flies;
            if (!drives && Target != null)
            {
                look = Target.transform.position - transform.position;
            }

            look.y = 0f;
            if (look.sqrMagnitude > 0.2f && !reaction.Stunned)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look, Vector3.up), (alt ? config.altTurnSpeed : config.robotTurnSpeed) * dt);
            }
        }

        Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember other = TeamMember.Active[i];
                if (other == member || !other.IsAlive)
                {
                    continue;
                }

                Vector3 away = transform.position - other.transform.position;
                float rise = Mathf.Abs(away.y);
                away.y = 0f;
                float distance = away.magnitude;
                if (rise < 4f && distance < config.separationDistance)
                {
                    away = distance > 0.05f ? away / distance : transform.right;
                    push += away * (1f - distance / config.separationDistance);
                }
            }

            return push * config.separationStrength;
        }

        void CheckStuck(float dt, float gap)
        {
            stuckTimer += dt;
            if (stuckTimer < config.stuckTime)
            {
                return;
            }

            bool stuck = gap > 2.5f && !reaction.Sliding && Planar(transform.position, stuckPosition) < config.stuckDistance;
            stuckTimer = 0f;
            stuckPosition = transform.position;
            if (stuck)
            {
                path.Clear();
                localSpotUntil = 0f;
                forceGraphUntil = Time.time + 3f;
                sidestepUntil = Time.time + 0.5f;
                strafeSide = -strafeSide;
                decisionTimer = 0f;
            }
        }

        // ---------------------------------------------------------------- Combat

        void Fight(float dt)
        {
            cooldown -= dt;
            WeaponConfig weapon = Weapon;
            if (weapon != null)
            {
                spread = Mathf.MoveTowards(spread, weapon.spreadDegrees, weapon.spreadRecoveryRate * dt);
            }

            bool ready = Target != null && targetVisible && Target.IsAlive && !reaction.Stunned;
            if (ready && reactionTimer > 0f)
            {
                reactionTimer -= dt;
                ready = false;
            }

            if (character.HasBeam && TickBeam(ready, dt))
            {
                return;
            }

            if (ready && TickMelee())
            {
                return;
            }

            inMelee = false;
            TickShooting(ready, dt);
        }

        void TickShooting(bool ready, float dt)
        {
            WeaponConfig weapon = Weapon;
            if (!ready || weapon == null || !CanShoot(weapon))
            {
                charge = 0f;
                shotsLeft = 0;
                body.SetGlow(0f);
                return;
            }

            if (shotsLeft <= 0 && cooldown <= skill.telegraph)
            {
                charge += dt;
                if (charge >= skill.telegraph && cooldown <= 0f)
                {
                    shotsLeft = weapon.magazineSize;
                    charge = 0f;
                }
            }

            body.SetGlow(shotsLeft > 0 ? 1f : skill.telegraph > 0f ? Mathf.Clamp01(charge / skill.telegraph) : 0f);
            if (shotsLeft > 0 && cooldown <= 0f)
            {
                Shoot(weapon);
                shotsLeft--;
                cooldown = 1f / weapon.fireRate + (shotsLeft > 0 ? 0f : weapon.reloadTime);
            }
        }

        bool CanShoot(WeaponConfig weapon)
        {
            Vector3 toTarget = Target.AimPoint - transform.position;
            float distance = toTarget.magnitude;
            toTarget.y = 0f;
            float angle = alt && !character.flies ? config.altFireAngle : RobotFireAngle;
            return distance <= weapon.range && (toTarget.sqrMagnitude < 4f || Vector3.Angle(transform.forward, toTarget) <= angle);
        }

        void Shoot(WeaponConfig weapon)
        {
            Vector3 muzzle = body.Muzzle;
            Vector3 aim = Target.AimPoint;
            float flight = Vector3.Distance(muzzle, aim) / config.projectileSpeed;
            aim += Target.Velocity * (flight * config.aimAhead);
            Vector2 miss = Random.insideUnitCircle * (skill.aimError + spread);
            Quaternion rotation = Quaternion.LookRotation(aim - muzzle, Vector3.up) * Quaternion.Euler(miss.y, miss.x, 0f);
            EnemyProjectile.SpawnForTeam(muzzle, rotation * Vector3.forward, config.projectileSpeed, weapon.damage, config.projectileRadius,
                weapon.range * 1.15f / config.projectileSpeed, member, squad.MaterialFor(Team), config.maxProjectiles);
            spread = Mathf.Min(weapon.maxSpreadDegrees, spread + weapon.spreadIncreasePerShot);
            member.NotifyAttacked();
        }

        /// <summary>Returns true while in striking distance, which replaces shooting.</summary>
        bool TickMelee()
        {
            if (alt || character.meleeDamage <= 0f)
            {
                return false;
            }

            Vector3 enemy = Target.transform.position;
            if (Planar(transform.position, enemy) > character.meleeReach || Mathf.Abs(enemy.y - transform.position.y) > 3.5f)
            {
                return false;
            }

            if (!inMelee)
            {
                inMelee = true;
                shotsLeft = 0;
                charge = 0f;
                meleeReadyAt = Mathf.Max(meleeReadyAt, Time.time + skill.telegraph);
            }

            float wait = meleeReadyAt - Time.time;
            body.SetGlow(skill.telegraph > 0f ? Mathf.Clamp01(1f - wait / skill.telegraph) : 0f);
            if (wait > 0f)
            {
                return true;
            }

            meleeReadyAt = Time.time + character.meleeInterval;
            body.Swing();
            member.NotifyAttacked();
            TeamMember victim = Target;
            if (victim.TakeHit(character.meleeDamage, member, victim.AimPoint))
            {
                squad.Sparks(victim.AimPoint, 10);
                if (victim.SquadBot != null)
                {
                    Vector3 push = enemy - transform.position;
                    push.y = 0f;
                    victim.SquadBot.ApplyMeleeHit(new MeleeImpact
                    {
                        direction = push.sqrMagnitude > 0.01f ? push.normalized : transform.forward,
                        hitstopTime = 0.05f,
                        reactionTime = 0.12f,
                        flinchDegrees = 9f,
                        knockbackSpeed = config.meleeKnockback,
                        knockbackTime = 0.2f
                    });
                }
            }

            return true;
        }

        /// <summary>Returns true while a teammate needs healing. Supports do not shoot then.</summary>
        bool TickBeam(bool ready, float dt)
        {
            if (ally == null || !allyHurt || !ally.IsAlive || reaction.Stunned)
            {
                HideBeams();
                return false;
            }

            bool inRange = Vector3.Distance(transform.position, ally.transform.position) <= character.beamRange;
            bool active = character.Drains
                ? inRange && ready && Vector3.Distance(transform.position, Target.transform.position) <= character.beamRange
                : inRange && allyVisible;
            if (active && character.Drains && charge < skill.telegraph)
            {
                // Draining is an attack, so it gets the same warning glow.
                charge += dt;
                body.SetGlow(charge / Mathf.Max(0.01f, skill.telegraph));
                active = false;
            }
            else if (!active)
            {
                charge = 0f;
            }

            if (!active)
            {
                beam.enabled = false;
                if (drainBeam != null)
                {
                    drainBeam.enabled = false;
                }

                return true;
            }

            body.SetGlow(1f);
            Vector3 muzzle = body.Muzzle;
            ShowBeam(beam, muzzle, ally.AimPoint);
            if (drainBeam != null)
            {
                ShowBeam(drainBeam, Target.AimPoint, muzzle);
            }

            beamTimer -= dt;
            if (beamTimer > 0f)
            {
                return true;
            }

            beamTimer = config.beamInterval;
            if (character.Drains)
            {
                member.NotifyAttacked();
                Target.TakeHit((alt ? character.altDrainPerSecond : character.drainPerSecond) * config.beamInterval, member, Target.AimPoint);
            }

            ally.Heal((alt ? character.altHealPerSecond : character.healPerSecond) * config.beamInterval);
            return true;
        }

        void StopAttack()
        {
            charge = 0f;
            shotsLeft = 0;
            inMelee = false;
            body.SetGlow(0f);
            HideBeams();
        }

        void HideBeams()
        {
            if (beam != null)
            {
                beam.enabled = false;
            }

            if (drainBeam != null)
            {
                drainBeam.enabled = false;
            }
        }

        static void ShowBeam(LineRenderer line, Vector3 from, Vector3 to)
        {
            line.enabled = true;
            line.widthMultiplier = 0.2f + 0.06f * Mathf.Sin(Time.time * 18f);
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        LineRenderer CreateBeam(string beamName, Material material)
        {
            var beamObject = new GameObject(beamName);
            beamObject.transform.SetParent(transform, false);
            LineRenderer line = beamObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 3;
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        static float Planar(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
