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
        /// <summary>Melee targets this far above a bot get an Uppercut.</summary>
        const float MeleeDrop = 3.5f;
        /// <summary>A body center below this is a car, which a Down Chop suits best.</summary>
        const float LowTargetCenter = 1.2f;

        static MeleeConfig defaultMelee;

        /// <summary>Hits made by the player only. The flag is true for a knockout.</summary>
        public static event Action<SquadBot, bool> HitByPlayer;

        readonly HitReaction reaction = new HitReaction();
        readonly List<Vector3> path = new List<Vector3>();

        SquadMatchSetup squad;
        SquadMatchConfig config;
        SquadRoleConfig roles;
        SquadCharacterConfig character;
        SquadDifficulty skill;
        TeamMember member;
        CharacterController controller;
        SquadBody body;
        SquadNameplate nameplate;
        LineRenderer beam;
        LineRenderer drainBeam;
        TankShield shield;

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
        PveUnit pveTarget;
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
        bool swinging;
        bool swingLanded;
        bool chopNext;
        MeleeMoveKind swingKind;
        float swingTime;
        float swingFreeze;
        TeamMember swingVictim;
        float beamTimer;
        float groundedFight;

        public SquadCharacterConfig Character => character;
        public SquadRole Role => character.role;
        public Team Team => character.team;
        /// <summary>The hero or bot being fought. Empty while the bot fights a PvE unit instead.</summary>
        public TeamMember Target { get; private set; }
        /// <summary>Set by the director: this bot may go after the Flux Core Warden.</summary>
        public bool RaidsBoss { get; set; }
        public FluxCoreCache Assigned { get; private set; }
        public LaneRole LaneRole { get; private set; }
        public bool IsAlive => alive;
        public bool IsAlt => alt;
        public float Health => health;
        public float HealthNormalized => character == null ? 0f : Mathf.Clamp01(health / character.maxHealth);
        public Vector3 Velocity => planar;
        public Vector3 AimPoint => transform.position + controller.center;
        public float Height => controller.height;
        bool HasFoe => Target != null || pveTarget != null;
        bool FoeInSight => Target != null ? targetVisible && Target.IsAlive : pveTarget != null && pveTarget.IsAlive;
        Vector3 FoePosition => Target != null ? Target.transform.position : pveTarget.transform.position;
        Vector3 FoeAimPoint => Target != null ? Target.AimPoint : pveTarget.AimPoint;
        Vector3 FoeVelocity => Target != null ? Target.Velocity : pveTarget.Velocity;
        public bool IsHovering => Flying;
        bool Flying => alt && character.flies;
        MeleeMove SwingMove => Melee.GetMove(swingKind);
        MeleeConfig Melee
        {
            get
            {
                if (character.melee != null)
                {
                    return character.melee;
                }

                if (defaultMelee == null)
                {
                    defaultMelee = ScriptableObject.CreateInstance<MeleeConfig>();
                }

                return defaultMelee;
            }
        }

        WeaponConfig Weapon => alt ? character.altWeapon : character.robotWeapon;

        public void Setup(SquadMatchSetup owner, SquadCharacterConfig config, float firstDecision)
        {
            squad = owner;
            this.config = owner.Config;
            roles = owner.Roles;
            character = config;
            skill = owner.SkillFor(config.team);
            member = GetComponent<TeamMember>();
            member.SetTeam(config.team);
            controller = GetComponent<CharacterController>();
            body = new SquadBody(transform, config, owner.Roster);
            if (config.HasBeam)
            {
                beam = CreateBeam("HealBeam", owner.HealMaterial);
                drainBeam = config.Drains ? CreateBeam("DrainBeam", owner.MaterialFor(config.team)) : null;
            }

            shield = TankShield.AddTo(gameObject, config, owner.Roster, owner.MaterialFor(config.team));
            nameplate = gameObject.AddComponent<SquadNameplate>();
            nameplate.Setup(this, owner);
            ComeAlive();
            decisionTimer = firstDecision;
        }

        /// <summary>Called by the director.</summary>
        public void Assign(LaneRole role, FluxCoreCache cache)
        {
            LaneRole = role;
            if (Assigned != cache)
            {
                Assigned = cache;
                localSpotUntil = 0f;
            }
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

        /// <summary>Shows the player's hit marker for a PvE unit. Never a knockout, so the KO counter stays about rivals.</summary>
        public static void ReportPlayerHit()
        {
            HitByPlayer?.Invoke(null, false);
        }

        /// <summary>Damage through the shared target contract. Only the player's guns and melee use it, so their boost is added here.</summary>
        public bool ApplyDamage(float amount)
        {
            if (Team == SquadMatchSetup.PlayerTeam || !TakeHit(amount * PveDirector.DamageScale(SquadMatchSetup.PlayerTeam)))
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
            else if (swinging && swingTime < SwingMove.ActiveEnd && amount > Melee.staggerDamageThreshold)
            {
                // Same rule as the heroes: a hit during startup or active frames interrupts the swing.
                StopSwing();
                inMelee = false;
                reaction.Stagger(Melee.StaggerDuration, Melee.staggerTiltDegrees, -transform.forward);
            }

            return true;
        }

        public void ApplyMeleeHit(MeleeImpact impact)
        {
            if (alive)
            {
                bool armorBroken = impact.armorBreak && Role == SquadRole.Tank;
                squad.Sparks(AimPoint, armorBroken ? 20 : 8);
                if (armorBroken)
                {
                    impact.reactionTime = Mathf.Max(impact.reactionTime, impact.staggerTime);
                }

                if (Flying)
                {
                    impact.launchSpeed = 0f;
                }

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
            pveTarget = null;
            RaidsBoss = false;
            Assigned = null;
            ally = null;
            reaction.RestorePose(transform);
            reaction.Clear();
            StopSwing();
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
            anchor = Assigned != null ? Assigned.transform.position : transform.position;
            if (Role == SquadRole.Support)
            {
                ChooseAlly();
            }

            ChooseTarget();
            RaiseShield();
            ChooseGoal();
            AvoidSlam();
            ChooseForm();
            ChoosePath();
        }

        /// <summary>Tanks only: plants the wall toward a visible enemy while standing in the assigned cache.</summary>
        void RaiseShield()
        {
            if (shield != null && FoeInSight && Assigned != null && Assigned.Contains(transform.position)
                && Vector3.Distance(transform.position, FoePosition) <= shield.Config.botEnemyRange)
            {
                shield.TryDeploy(FoePosition - transform.position);
            }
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
                if (distance > config.sightRange || !InLane(enemy.transform.position))
                {
                    continue;
                }

                float score = distance;
                score *= Planar(enemy.transform.position, anchor) <= config.cacheWatchRadius ? 0.6f : 1f;
                score *= enemy == Target ? 0.7f : 1f;
                if (score >= bestScore
                    || (enemy.IsPlayer && !squad.MayTargetPlayer(this))
                    || !CanSee(enemy))
                {
                    continue;
                }

                best = enemy;
                bestScore = score;
            }

            PveUnit unit = ChoosePveTarget(best);
            if (unit != pveTarget)
            {
                pveTarget = unit;
                reactionTimer = skill.reactionDelay;
                StopAttack();
            }

            targetVisible = best != null && unit == null;
            if (unit != null)
            {
                Target = null;
                return;
            }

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

        /// <summary>True near the assigned cache or the way there. Fights elsewhere are left to the teammates whose job they are.</summary>
        bool InLane(Vector3 point)
        {
            if (Planar(point, anchor) <= roles.engageRadius)
            {
                return true;
            }

            Vector3 from = transform.position;
            for (int i = pathIndex; i < path.Count; i++)
            {
                if (PlanarToSegment(point, from, path[i]) <= roles.engageRadius)
                {
                    return true;
                }

                from = path[i];
            }

            return PlanarToSegment(point, from, goal) <= roles.engageRadius;
        }

        /// <summary>
        /// The Guardian of the assigned cache, a hostile trooper nearby, or the Warden for raiders. Null while a rival
        /// at the assigned cache, or a closer one anywhere, matters more.
        /// </summary>
        PveUnit ChoosePveTarget(TeamMember rival)
        {
            PveDirector pve = PveDirector.Instance;
            // Raiders keep shooting the Warden while rivals are around, unless their own cache is at stake.
            bool raiding = RaidsBoss && Assigned != null && Assigned.Owner != Team;
            if (pve == null || !pve.IsRunning || (!raiding && rival != null && Planar(rival.transform.position, anchor) <= config.cacheWatchRadius))
            {
                return null;
            }

            PveUnit best = null;
            float bestScore = rival != null ? Vector3.Distance(transform.position, rival.transform.position) : float.MaxValue;
            for (int i = 0; i < PveUnit.Living.Count; i++)
            {
                PveUnit unit = PveUnit.Living[i];
                float distance = Vector3.Distance(transform.position, unit.transform.position);
                // Staying on the same unit keeps bots from switching back and forth.
                float score = unit == pveTarget ? distance * 0.7f : distance;
                score *= raiding && unit.Kind == PveKind.Boss ? 0.6f : 1f;
                if (unit.Team != Team && distance <= PveRange(unit, pve.Config) && score < bestScore && CanSee(unit.AimPoint))
                {
                    best = unit;
                    bestScore = score;
                }
            }

            return best;
        }

        /// <summary>How close a PvE unit must be before this bot fights it. 0 for units that are not its job.</summary>
        float PveRange(PveUnit unit, PveConfig pve)
        {
            switch (unit.Kind)
            {
                case PveKind.Trooper:
                    return pve.botTrooperRange;
                case PveKind.Guardian:
                    return Assigned != null && ((PveGuardian)unit).Cache == Assigned ? pve.botGuardianRange : 0f;
                default:
                    return RaidsBoss ? config.sightRange : 0f;
            }
        }

        bool CanSee(TeamMember other)
        {
            return CanSee(other.AimPoint);
        }

        bool CanSee(Vector3 point)
        {
            Vector3 eye = transform.position + Vector3.up * (controller.height * 0.85f);
            return !SquadWaypointGraph.IsBlocked(eye, point);
        }

        /// <summary>The most hurt teammate near the assigned cache, or the Tank or Brawler there while everybody is fine.</summary>
        void ChooseAlly()
        {
            TeamMember hurt = null;
            float lowest = config.healBelow;
            TeamMember follow = null;
            int followRank = int.MaxValue;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember other = TeamMember.Active[i];
                if (other == member || other.Team != Team || !other.IsAlive || Planar(other.transform.position, anchor) > roles.leashDistance)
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

        static int FollowOrder(TeamMember other)
        {
            SquadRole role = other.SquadBot != null ? other.SquadBot.Role : SquadMatchSetup.HeroRole;
            return role == SquadRole.Tank ? 0 : role == SquadRole.Brawler ? 1 : 2;
        }

        void ChooseGoal()
        {
            float share = HealthNormalized;
            // A flanker stays in: the way home is so long that it would spend most of the match retreating.
            retreating = Role == SquadRole.Speedster && LaneRole != LaneRole.Flank && (retreating ? share < config.returnHealth : share < config.retreatHealth);
            if (retreating)
            {
                goal = squad.HomeOf(Team);
                return;
            }

            if (Assigned == null)
            {
                goal = transform.position;
                return;
            }

            bool owned = Assigned.Owner == Team;
            // A guard stays at its ring, whoever it is.
            bool guarding = LaneRole == LaneRole.HoldHome;
            if (Role == SquadRole.Support && ally != null && (allyHurt || owned) && !guarding)
            {
                goal = FollowSpot();
                return;
            }

            if (Target != null && Role == SquadRole.Marksman && owned && !guarding)
            {
                goal = SniperSpot();
                return;
            }

            if (Target != null && Role == SquadRole.Brawler)
            {
                Vector3 enemy = Target.transform.position;
                // An unfinished capture comes first, so only enemies at the ring itself pull the Brawler away.
                float leash = owned && !guarding ? roles.leashDistance : squad.Rules.captureRadius + 1f;
                if (Planar(enemy, anchor) <= leash && enemy.y - transform.position.y < AirMeleeReach)
                {
                    Vector3 away = transform.position - enemy;
                    away.y = 0f;
                    goal = enemy + away.normalized * (character.meleeReach * 0.65f);
                    if (enemy.y - transform.position.y > 3f)
                    {
                        // Waits on the ground below a hovering enemy.
                        goal.y = transform.position.y;
                    }

                    return;
                }
            }

            // A Tank stays behind its own wall while it stands.
            goal = shield != null && shield.IsUp && Assigned.Contains(shield.Cover) ? shield.Cover : RingSpot();
        }

        /// <summary>Steps out of the marked floor area before the Warden's slam lands. Hovering bots are safe already.</summary>
        void AvoidSlam()
        {
            PveBoss boss = PveDirector.Instance != null ? PveDirector.Instance.Boss : null;
            if (boss == null || !boss.IsSlamming || boss.Team == Team || Flying)
            {
                return;
            }

            float safe = PveDirector.Instance.Config.slamRadius + 1.2f;
            Vector3 center = boss.transform.position;
            Vector3 away = transform.position - center;
            away.y = 0f;
            if (away.magnitude >= safe)
            {
                // Already outside: wait there instead of walking back in.
                goal = Planar(goal, center) < safe ? transform.position : goal;
                return;
            }

            away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            for (int i = 0; i < 5; i++)
            {
                // Straight out first, then to the sides if cover is in the way.
                float turn = (i + 1) / 2 * 40f * (i % 2 == 0 ? 1f : -1f);
                goal = center + Quaternion.Euler(0f, turn, 0f) * away * safe;
                goal.y = transform.position.y;
                if (SquadWaypointGraph.IsPathClear(transform.position, goal))
                {
                    break;
                }
            }

            // Picks a fresh spot once the slam is over.
            localSpotUntil = 0f;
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
                    float score = HasFoe
                        ? Mathf.Abs(Planar(spot, FoePosition) - (character.preferredRange.x + character.preferredRange.y) * 0.5f)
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
            spot = anchor + Vector3.ClampMagnitude(fromCache, Mathf.Min(config.chaseDistance, roles.leashDistance));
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

            if (wantAlt != alt && formTime >= config.minFormTime && !swinging)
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
            bool flank = (retreating || LaneRole == LaneRole.Flank) && distance > 25f;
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
            float maxSpeed = (alt ? character.altSpeed : character.robotSpeed) * PveDirector.SpeedScale(Team);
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

            if (swinging)
            {
                wish *= Melee.meleeMoveScale;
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

            if (reaction.Launched)
            {
                vertical = reaction.LiftVelocity;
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
            if (!drives && HasFoe)
            {
                look = FoePosition - transform.position;
            }

            look.y = 0f;
            // A swing can only be aimed during its startup.
            bool committed = swinging && swingTime >= SwingMove.startupTime;
            if (look.sqrMagnitude > 0.2f && !reaction.Stunned && !committed)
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

            for (int i = 0; i < PveUnit.Living.Count; i++)
            {
                PveUnit unit = PveUnit.Living[i];
                Vector3 away = transform.position - unit.transform.position;
                float rise = Mathf.Abs(away.y);
                away.y = 0f;
                float distance = away.magnitude;
                float reach = unit.Radius + 2f;
                if (rise < unit.Height && distance < reach)
                {
                    away = distance > 0.05f ? away / distance : transform.right;
                    push += away * (1f - distance / reach);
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

            if (swinging)
            {
                TickSwing(dt);
                return;
            }

            bool ready = FoeInSight && !reaction.Stunned;
            if (ready && reactionTimer > 0f)
            {
                reactionTimer -= dt;
                ready = false;
            }

            // Beams and melee are for rivals. PvE units are fought with guns.
            bool rivalReady = ready && Target != null;
            if (character.HasBeam && TickBeam(rivalReady, dt))
            {
                return;
            }

            if (rivalReady && TickMelee())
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
            Vector3 toTarget = FoeAimPoint - transform.position;
            float distance = toTarget.magnitude;
            toTarget.y = 0f;
            float angle = alt && !character.flies ? config.altFireAngle : RobotFireAngle;
            return distance <= weapon.range && (toTarget.sqrMagnitude < 4f || Vector3.Angle(transform.forward, toTarget) <= angle);
        }

        void Shoot(WeaponConfig weapon)
        {
            Vector3 muzzle = body.Muzzle;
            Vector3 aim = FoeAimPoint;
            float flight = Vector3.Distance(muzzle, aim) / config.projectileSpeed;
            aim += FoeVelocity * (flight * config.aimAhead);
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

            float rise = Target.transform.position.y - transform.position.y;
            if (Planar(transform.position, Target.transform.position) > character.meleeReach || rise < -MeleeDrop || rise > AirMeleeReach)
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
            StartSwing(rise);
            return true;
        }

        /// <summary>Highest enemy an Uppercut can reach, including the bot's own hop.</summary>
        float AirMeleeReach => Melee.uppercut.heightAboveFeet
            + Melee.uppercut.riseSpeed * Melee.uppercut.riseSpeed / (2f * HitReaction.LaunchGravity);

        /// <summary>Uppercut for airborne enemies only, Overhead Slam for Tanks, Down Chop for cars, and Side Swipe or Down Chop in turn for the rest.</summary>
        void StartSwing(float rise)
        {
            swingVictim = Target;
            bool hovering = swingVictim.IsHovering && swingVictim.AimPoint.y >= transform.position.y;
            if (hovering || rise > Melee.airAutoPickHeight)
            {
                swingKind = MeleeMoveKind.Uppercut;
            }
            else
            {
                bool tank = swingVictim.SquadBot != null && swingVictim.SquadBot.Role == SquadRole.Tank;
                bool low = swingVictim.AimPoint.y - swingVictim.transform.position.y < LowTargetCenter;
                if (tank)
                {
                    swingKind = MeleeMoveKind.OverheadSlam;
                }
                else
                {
                    swingKind = low || chopNext ? MeleeMoveKind.DownChop : MeleeMoveKind.SideSwipe;
                    chopNext = swingKind == MeleeMoveKind.SideSwipe;
                }
            }

            swinging = true;
            swingLanded = false;
            swingTime = 0f;
            swingFreeze = 0f;
            member.NotifyAttacked();
            if (rise > MeleeDrop && SwingMove.riseSpeed > 0f)
            {
                reaction.Launch(SwingMove.riseSpeed);
            }
        }

        /// <summary>Plays the whole swing. Only a stagger or a knockout can end it early.</summary>
        void TickSwing(float dt)
        {
            if (swingFreeze > 0f)
            {
                swingFreeze -= dt;
                return;
            }

            MeleeMove move = SwingMove;
            float previous = swingTime;
            swingTime += dt;
            // Interval test, so a slow frame can never step over the whole active window.
            if (!swingLanded && swingTime >= move.startupTime && previous < move.ActiveEnd)
            {
                TryLandSwing(move);
            }

            if (swingTime >= move.TotalTime)
            {
                StopSwing();
                return;
            }

            body.PoseSwing(swingKind, move, swingTime);
            body.SetGlow(swingTime < move.ActiveEnd ? 1f : 0f);
        }

        void TryLandSwing(MeleeMove move)
        {
            if (swingVictim == null || !swingVictim.IsAlive)
            {
                return;
            }

            Vector3 push = swingVictim.transform.position - transform.position;
            float rise = push.y;
            push.y = 0f;
            float halfArc = Mathf.Max(Mathf.Abs(move.swingStart.y), Mathf.Abs(move.swingEnd.y)) + 25f;
            if (push.magnitude > character.meleeReach * move.reachScale
                || rise < -MeleeDrop || rise > move.heightAboveFeet
                || (push.sqrMagnitude > 2f && Vector3.Angle(transform.forward, push) > halfArc)
                || !CanSee(swingVictim))
            {
                return;
            }

            swingLanded = true;
            if (!swingVictim.TakeHit(character.meleeDamage * move.damageScale, member, swingVictim.AimPoint))
            {
                return;
            }

            swingFreeze = move.hitstopTime;
            squad.Sparks(swingVictim.AimPoint, 10);
            if (swingVictim.SquadBot != null)
            {
                swingVictim.SquadBot.ApplyMeleeHit(new MeleeImpact
                {
                    direction = push.sqrMagnitude > 0.01f ? push.normalized : transform.forward,
                    hitstopTime = move.hitstopTime,
                    reactionTime = Melee.hitReactionTime,
                    flinchDegrees = 9f,
                    // The match config sets the Side Swipe push; other moves scale from there.
                    knockbackSpeed = config.meleeKnockback * move.knockbackSpeed / Mathf.Max(0.1f, Melee.sideSwipe.knockbackSpeed),
                    knockbackTime = 0.2f,
                    launchSpeed = move.launchSpeed,
                    armorBreak = move.armorBreak,
                    staggerTime = Melee.armorStaggerTime
                });
            }
        }

        void StopSwing()
        {
            if (swinging)
            {
                swinging = false;
                swingVictim = null;
                body.ClearSwing();
                body.SetGlow(0f);
            }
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
            Vector3 muzzle = body.BeamOrigin;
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
                Target.TakeHit((alt ? character.altDrainPerSecond : character.drainPerSecond) * config.beamInterval, member, Target.AimPoint, false);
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

        static float PlanarToSegment(Vector3 point, Vector3 from, Vector3 to)
        {
            point.y = from.y = to.y = 0f;
            Vector3 along = to - from;
            float share = along.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(point - from, along) / along.sqrMagnitude) : 0f;
            return Vector3.Distance(point, from + along * share);
        }

        static float Planar(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
