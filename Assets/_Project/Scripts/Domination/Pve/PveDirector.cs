using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    public enum PveBossState
    {
        Waiting,
        Warning,
        Fighting,
        Done
    }

    /// <summary>
    /// Runs the PvE layer of one Domination match: cache Guardians, trooper waves, the Flux Core Warden, and its team
    /// boost. Everything runs on match time, so the pre-match panel, a countdown, and pauses never advance it.
    /// It reads caches and scores but never changes them.
    /// </summary>
    public sealed class PveDirector : MonoBehaviour
    {
        const float SpawnHeight = 0.05f;
        const float FlashTime = 0.28f;

        sealed class Post
        {
            public FluxCoreCache cache;
            public PveGuardian guardian;
            public bool wasOwned;
            /// <summary>Seconds until the Guardian appears. Below zero: none is due.</summary>
            public float timer;
        }

        sealed class FlashBall
        {
            public Transform ball;
            public float left;
            public float size;
        }

        [SerializeField] PveConfig config = null;
        [SerializeField] DominationMatchController match = null;
        [SerializeField] SquadMatchSetup squad = null;
        [SerializeField] PveGuardian guardianPrefab = null;
        [SerializeField] PveTrooper trooperPrefab = null;
        [SerializeField] PveBoss bossPrefab = null;
        [Tooltip("Lit material the unit colors are copied from.")]
        [SerializeField] Material shellMaterial = null;

        readonly List<PveUnit> units = new List<PveUnit>();
        readonly List<Post> posts = new List<Post>();
        readonly List<PveTrooper> vanguardTroopers = new List<PveTrooper>();
        readonly List<PveTrooper> syndicateTroopers = new List<PveTrooper>();
        readonly List<FlashBall> flashes = new List<FlashBall>();

        Material neutralShell;
        Material vanguardShell;
        Material syndicateShell;
        Material dark;
        Material amber;
        Material danger;
        Material flashMaterial;
        PveBoss boss;
        bool running;
        bool stopped;
        float clock;
        float nextWave;
        float bossTimer;
        float buffLeft;
        Team buffTeam;

        public static PveDirector Instance { get; private set; }

        public PveConfig Config => config;
        public DominationConfig Rules => match.Config;
        public FluxCoreCache[] Caches => match.Caches;
        public SquadWaypointGraph Graph => squad.Graph;
        public int MaxProjectiles => squad.Config.maxProjectiles;
        public Material DarkMaterial => dark;
        public Material DangerMaterial => danger;
        /// <summary>True from the first moment of play until the match ends. Always false while PvE is turned off.</summary>
        public bool IsRunning => running && !stopped;
        public float Telegraph => SquadMatchSetup.IsNormalDifficulty ? config.normalTelegraph : config.easyTelegraph;

        public PveBossState BossState { get; private set; }
        /// <summary>The living Warden, or null.</summary>
        public PveBoss Boss => IsRunning && boss != null && boss.IsAlive ? boss : null;
        public FluxCoreCache BossCache => match.Caches[match.Caches.Length / 2];
        public Vector3 BossHome => BossCache.transform.position;
        public float BossArrivesIn => BossState == PveBossState.Warning ? Mathf.Max(0f, bossTimer) : 0f;
        public float BuffRemaining => IsRunning ? buffLeft : 0f;
        public Team BuffTeam => buffTeam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            Instance = null;
        }

        // ---------------------------------------------------------------- Questions from the rest of the match

        /// <summary>Damage multiplier for one team's heroes and bots. 1 unless the team has the Warden boost.</summary>
        public static float DamageScale(Team team)
        {
            return HasBuff(team) ? Instance.config.buffDamage : 1f;
        }

        /// <summary>Speed multiplier for one team's heroes and bots. 1 unless the team has the Warden boost.</summary>
        public static float SpeedScale(Team team)
        {
            return HasBuff(team) ? Instance.config.buffSpeed : 1f;
        }

        static bool HasBuff(Team team)
        {
            return Instance != null && Instance.BuffRemaining > 0f && Instance.buffTeam == team;
        }

        /// <summary>Share of PvE damage that gets through. Only Easy softens it, and only for Vanguard.</summary>
        public static float DamageShare(TeamMember victim)
        {
            if (Instance == null || SquadMatchSetup.IsNormalDifficulty || victim.Team != Team.Vanguard)
            {
                return 1f;
            }

            return victim.IsPlayer ? Instance.config.easyDamageToPlayer : Instance.config.easyDamageToVanguardBots;
        }

        /// <summary>The hero being played, or null while knocked out.</summary>
        public static TeamMember FindPlayer()
        {
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                if (TeamMember.Active[i].IsPlayer && TeamMember.Active[i].IsAlive)
                {
                    return TeamMember.Active[i];
                }
            }

            return null;
        }

        public Material AccentFor(Team? team)
        {
            return team.HasValue ? squad.MaterialFor(team.Value) : amber;
        }

        public Material ShellFor(Team? team)
        {
            return !team.HasValue ? neutralShell : team.Value == Team.Vanguard ? vanguardShell : syndicateShell;
        }

        // ---------------------------------------------------------------- Match life

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            Destroy(neutralShell);
            Destroy(vanguardShell);
            Destroy(syndicateShell);
            Destroy(dark);
            Destroy(amber);
            Destroy(danger);
            Destroy(flashMaterial);
        }

        void Start()
        {
            if (config == null || match == null || match.Config == null || squad == null || guardianPrefab == null || trooperPrefab == null || bossPrefab == null || shellMaterial == null)
            {
                Debug.LogError("PvE has missing links. Run MetalShift > Build Domination Arena.", this);
                enabled = false;
                return;
            }

            if (!config.enabled || match.Caches.Length == 0)
            {
                enabled = false;
            }
        }

        void Update()
        {
            if (stopped)
            {
                return;
            }

            if (GamePauseState.IsMatchOver || match.Outcome != MatchOutcome.InProgress)
            {
                Stop();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f || GamePauseState.IsPaused || !squad.IsRunning)
            {
                return;
            }

            if (!running)
            {
                Begin();
            }

            clock += dt;
            TickBuff(dt);
            TickPosts(dt);
            TickWaves();
            TickBoss(dt);
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].IsAlive)
                {
                    units[i].Tick(dt);
                }
            }

            TickFlashes(dt);
        }

        void LateUpdate()
        {
            if (!IsRunning)
            {
                return;
            }

            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].IsAlive)
                {
                    units[i].LateTick();
                }
            }
        }

        /// <summary>Creates every unit this match can need, so nothing is created or destroyed while playing.</summary>
        void Begin()
        {
            running = true;
            nextWave = config.firstWaveTime;
            neutralShell = Shell(config.neutralColor);
            vanguardShell = Shell(Color.Lerp(Rules.vanguardColor, Color.gray, 0.45f));
            syndicateShell = Shell(Color.Lerp(Rules.syndicateColor, Color.gray, 0.45f));
            dark = Shell(new Color(0.16f, 0.17f, 0.21f));
            amber = RobotWeaponController.CreateUnlitMaterial(config.amberColor);
            danger = RobotWeaponController.CreateUnlitMaterial(config.dangerColor);
            flashMaterial = RobotWeaponController.CreateUnlitMaterial(new Color(1f, 0.97f, 0.8f));

            for (int i = 0; i < Caches.Length; i++)
            {
                if (Caches[i] != null)
                {
                    posts.Add(new Post { cache = Caches[i], guardian = Create(guardianPrefab, null), timer = 0f });
                }
            }

            for (int i = 0; i < config.maxTroopersPerTeam; i++)
            {
                vanguardTroopers.Add(Create(trooperPrefab, Team.Vanguard));
                syndicateTroopers.Add(Create(trooperPrefab, Team.Syndicate));
            }

            boss = Create(bossPrefab, null);
        }

        T Create<T>(T prefab, Team? team) where T : PveUnit
        {
            T unit = Instantiate(prefab, transform);
            unit.name = prefab.name + (team.HasValue ? "_" + team.Value : string.Empty);
            unit.Setup(this, team);
            units.Add(unit);
            return unit;
        }

        Material Shell(Color color)
        {
            var material = new Material(shellMaterial);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            return material;
        }

        /// <summary>The match is over: no more spawns, attacks, or boosts. A new match starts from a fresh scene.</summary>
        void Stop()
        {
            stopped = true;
            buffLeft = 0f;
            SetPlayerSpeed(1f);
        }

        // ---------------------------------------------------------------- Guardians

        void TickPosts(float dt)
        {
            for (int i = 0; i < posts.Count; i++)
            {
                Post post = posts[i];
                bool owned = post.cache.Owner.HasValue;
                if (owned)
                {
                    post.guardian.ShutDown();
                    post.timer = -1f;
                }
                else if (post.wasOwned)
                {
                    post.timer = config.guardianReturnDelay;
                }

                post.wasOwned = owned;
                if (owned || post.timer < 0f || post.guardian.IsAlive)
                {
                    continue;
                }

                post.timer = Mathf.Max(0f, post.timer - dt);
                if (post.timer <= 0f && TryGuardianSpot(post.cache, out Vector3 spot, out Quaternion facing))
                {
                    post.guardian.Guard(post.cache, spot, facing);
                    // Destroyed while the cache is still neutral: it stays away until the cache was owned and lost again.
                    post.timer = -1f;
                }
            }
        }

        /// <summary>Beside the Flux Core, mirrored for A and C. Waits while somebody stands on every possible spot.</summary>
        bool TryGuardianSpot(FluxCoreCache cache, out Vector3 spot, out Quaternion facing)
        {
            Vector3 center = cache.transform.position;
            float side = center.x > 0.01f ? -1f : 1f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, 90f * i, 0f) * new Vector3(config.guardianOffset * side, 0f, 0f);
                spot = center + offset + Vector3.up * SpawnHeight;
                if (SpaceAround(spot) >= 2.2f)
                {
                    facing = Quaternion.LookRotation(offset.sqrMagnitude > 0.01f ? offset : Vector3.forward, Vector3.up);
                    return true;
                }
            }

            spot = center;
            facing = Quaternion.identity;
            return false;
        }

        /// <summary>Distance to the nearest living hero, bot, or PvE unit.</summary>
        static float SpaceAround(Vector3 point)
        {
            float space = float.MaxValue;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                if (TeamMember.Active[i].IsAlive)
                {
                    space = Mathf.Min(space, Vector3.Distance(TeamMember.Active[i].transform.position, point));
                }
            }

            for (int i = 0; i < PveUnit.Living.Count; i++)
            {
                PveUnit unit = PveUnit.Living[i];
                space = Mathf.Min(space, Vector3.Distance(unit.transform.position, point) - Mathf.Max(0f, unit.Radius - 0.8f));
            }

            return space;
        }

        // ---------------------------------------------------------------- Waves

        void TickWaves()
        {
            if (clock < nextWave)
            {
                return;
            }

            nextWave += Mathf.Max(1f, config.waveInterval);
            SendWave(Team.Vanguard, vanguardTroopers);
            SendWave(Team.Syndicate, syndicateTroopers);
        }

        void SendWave(Team team, List<PveTrooper> pool)
        {
            int sent = 0;
            // The pool is exactly as big as the limit, so a full team simply has nobody left to send.
            for (int i = 0; i < pool.Count && sent < config.troopersPerWave; i++)
            {
                if (pool[i].IsAlive)
                {
                    continue;
                }

                Transform point = squad.ChooseSpawn(team);
                pool[i].Deploy(i, point.position, point.rotation);
                sent++;
            }
        }

        // ---------------------------------------------------------------- Warden and boost

        void TickBoss(float dt)
        {
            switch (BossState)
            {
                case PveBossState.Waiting:
                    int lead = Mathf.Max(match.ScoreFor(Team.Vanguard), match.ScoreFor(Team.Syndicate));
                    if (clock >= config.bossMatchTime || lead >= Rules.targetScore * config.bossScoreShare)
                    {
                        BossState = PveBossState.Warning;
                        bossTimer = config.bossWarningTime;
                    }

                    break;
                case PveBossState.Warning:
                    bossTimer -= dt;
                    if (bossTimer <= 0f)
                    {
                        BossState = PveBossState.Fighting;
                        boss.Arrive(BossSpot(), Quaternion.identity);
                        Flash(boss.AimPoint, config.bossHeight);
                    }

                    break;
                case PveBossState.Fighting:
                    if (!boss.IsAlive)
                    {
                        BossState = PveBossState.Done;
                    }

                    break;
            }
        }

        /// <summary>The middle of B, or the emptiest spot near it if somebody is standing there.</summary>
        Vector3 BossSpot()
        {
            Vector3 home = BossHome + Vector3.up * SpawnHeight;
            Vector3 best = home;
            float bestSpace = SpaceAround(home);
            for (int i = 0; i < 8 && bestSpace < 3f; i++)
            {
                Vector3 spot = home + Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * Mathf.Min(4.5f, config.bossRoam);
                float space = SpaceAround(spot);
                if (space > bestSpace)
                {
                    best = spot;
                    bestSpace = space;
                }
            }

            return best;
        }

        /// <summary>Called once by the Warden when its last health is gone. The state check keeps the boost to one per match.</summary>
        public void BossDefeated(Team? by)
        {
            if (BossState != PveBossState.Fighting || !IsRunning)
            {
                return;
            }

            BossState = PveBossState.Done;
            if (!by.HasValue || config.buffDuration <= 0f)
            {
                return;
            }

            buffTeam = by.Value;
            buffLeft = config.buffDuration;
            if (buffTeam == Team.Vanguard)
            {
                SetPlayerSpeed(config.buffSpeed);
            }
        }

        void TickBuff(float dt)
        {
            if (buffLeft <= 0f)
            {
                return;
            }

            buffLeft = Mathf.Max(0f, buffLeft - dt);
            if (buffLeft <= 0f)
            {
                SetPlayerSpeed(1f);
            }
        }

        /// <summary>Bots ask for their speed every frame. Heroes are told, so their movement scripts need no match links.</summary>
        static void SetPlayerSpeed(float scale)
        {
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember.Active[i].SetHeroSpeedScale(scale);
            }
        }

        // ---------------------------------------------------------------- Effects

        public void Sparks(Vector3 position, int amount)
        {
            squad.Sparks(position, amount);
        }

        /// <summary>A quick soft ball of light plus sparks for arriving and powering down.</summary>
        public void Flash(Vector3 position, float size)
        {
            Sparks(position, 16);
            FlashBall flash = null;
            for (int i = 0; i < flashes.Count && flash == null; i++)
            {
                flash = flashes[i].left <= 0f ? flashes[i] : null;
            }

            if (flash == null)
            {
                flash = new FlashBall { ball = PveShapes.AddMesh(transform, "Flash", PveShapes.Primitive(PrimitiveType.Sphere), flashMaterial, false) };
                flashes.Add(flash);
            }

            flash.left = FlashTime;
            flash.size = size;
            flash.ball.position = position;
            flash.ball.localScale = Vector3.zero;
            flash.ball.gameObject.SetActive(true);
        }

        void TickFlashes(float dt)
        {
            for (int i = 0; i < flashes.Count; i++)
            {
                FlashBall flash = flashes[i];
                if (flash.left <= 0f)
                {
                    continue;
                }

                flash.left -= dt;
                flash.ball.localScale = Vector3.one * (flash.size * Mathf.Sin(Mathf.PI * Mathf.Clamp01(flash.left / FlashTime)));
                flash.ball.gameObject.SetActive(flash.left > 0f);
            }
        }
    }
}
