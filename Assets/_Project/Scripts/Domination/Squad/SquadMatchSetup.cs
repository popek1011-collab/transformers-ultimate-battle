using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Everything the player picks before a match.</summary>
    public struct SquadMatchChoices
    {
        public const int MinEnemyBots = 1;
        public const int MaxEnemyBots = 5;
        public const int MaxAllyBots = 4;

        public bool kestrel;
        public bool normal;
        public int enemyBots;
        public int allyBots;

        /// <summary>Torque on Easy in a full 5v5.</summary>
        public static SquadMatchChoices Default => new SquadMatchChoices { enemyBots = MaxEnemyBots, allyBots = MaxAllyBots };
    }

    /// <summary>
    /// Starts a match of up to 5v5: shows the pre-match panel, creates every bot once, and runs both teams.
    /// The choices survive a scene reload, so Rematch and Reset Arena start straight away.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    public sealed class SquadMatchSetup : MonoBehaviour
    {
        const float SpawnClearance = 2.5f;

        static bool hasChosen;
        static SquadMatchChoices choices = SquadMatchChoices.Default;

        [SerializeField] SquadMatchConfig config = null;
        [SerializeField] DominationMatchController match = null;
        [SerializeField] SquadWaypointGraph graph = null;
        [SerializeField] SandboxCharacterSwitcher switcher = null;
        [SerializeField] PlayerHealth playerHealth = null;
        [SerializeField] SquadBot botPrefab = null;
        [Tooltip("All ten characters. The one that matches the player's hero sits out.")]
        [SerializeField] SquadCharacterConfig[] characters = new SquadCharacterConfig[0];

        readonly List<SquadBot> vanguard = new List<SquadBot>();
        readonly List<SquadBot> syndicate = new List<SquadBot>();
        SquadRoleDirector vanguardDirector;
        SquadRoleDirector syndicateDirector;
        SquadRoleConfig roles;
        bool ownsRoles;
        Material vanguardMaterial;
        Material syndicateMaterial;
        Material healMaterial;
        ParticleSystem sparks;
        bool running;

        public static SquadMatchSetup Instance { get; private set; }

        public SquadMatchConfig Config => config;
        public SquadRoleConfig Roles => roles;
        public DominationConfig Rules => match.Config;
        public SquadWaypointGraph Graph => graph;
        public Material HealMaterial => healMaterial;
        /// <summary>False until the player has pressed START and both teams exist.</summary>
        public bool IsRunning => running;
        public static bool IsNormalDifficulty => choices.normal;
        /// <summary>Torque is the Vanguard Brawler, Kestrel the Marksman.</summary>
        public static SquadRole HeroRole => choices.kestrel ? SquadRole.Marksman : SquadRole.Brawler;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetChoices()
        {
            hasChosen = false;
            choices = SquadMatchChoices.Default;
            Instance = null;
        }

        /// <summary>Shows the panel again, with the last choices already selected.</summary>
        public static void ChangeHero()
        {
            hasChosen = false;
            ArenaSession.Reload();
        }

        /// <summary>Share of a bot's damage that gets through. Only the Syndicate is ever softened.</summary>
        public static float DamageScale(TeamMember attacker, TeamMember victim)
        {
            if (Instance == null || attacker.Team != Team.Syndicate)
            {
                return 1f;
            }

            SquadDifficulty level = Instance.SkillFor(Team.Syndicate);
            return victim.IsPlayer ? level.damageToPlayer : level.damageToVanguardBots;
        }

        public SquadDifficulty SkillFor(Team team)
        {
            return team == Team.Vanguard || choices.normal ? config.normal : config.easy;
        }

        public Material MaterialFor(Team team)
        {
            return team == Team.Vanguard ? vanguardMaterial : syndicateMaterial;
        }

        public Vector3 HomeOf(Team team)
        {
            return match.SpawnFor(team).GetSpawnPoint(0).position;
        }

        void Awake()
        {
            Instance = this;
            EnemyProjectile.ClearPool();
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (playerHealth != null)
            {
                playerHealth.Respawned -= OnPlayerRespawned;
            }

            Destroy(vanguardMaterial);
            Destroy(syndicateMaterial);
            Destroy(healMaterial);
            if (ownsRoles)
            {
                Destroy(roles);
            }
        }

        void Start()
        {
            if (config == null || match == null || match.Config == null || match.SpawnFor(Team.Vanguard) == null || match.SpawnFor(Team.Syndicate) == null || graph == null || switcher == null || playerHealth == null || botPrefab == null)
            {
                Debug.LogError("5v5 setup has missing links. Run MetalShift > Build Domination Arena.", this);
                enabled = false;
                return;
            }

            roles = config.roles;
            if (roles == null)
            {
                Debug.LogError("Squad Match Config has no Squad Role Config, so default lane jobs are used. Link SquadRoleConfig in its Roles field.", config);
                roles = ScriptableObject.CreateInstance<SquadRoleConfig>();
                ownsRoles = true;
            }

            vanguardMaterial = RobotWeaponController.CreateUnlitMaterial(Rules.vanguardColor);
            syndicateMaterial = RobotWeaponController.CreateUnlitMaterial(Rules.syndicateColor);
            healMaterial = RobotWeaponController.CreateUnlitMaterial(new Color(0.35f, 1f, 0.5f, 1f));
            sparks = FeelVisuals.CreateDust(transform, Vector3.zero, new Color(1f, 0.85f, 0.35f, 1f));

            if (hasChosen)
            {
                Begin();
                return;
            }

            ArenaSession.EnterPreMatch();
            new GameObject("SquadSelectPanel").AddComponent<SquadSelectPanel>().Open(choices, OnChosen);
        }

        void OnChosen(SquadMatchChoices chosen)
        {
            hasChosen = true;
            choices = chosen;
            Begin();
        }

        void Begin()
        {
            if (choices.kestrel)
            {
                switcher.SwitchToKestrel();
            }
            else
            {
                switcher.SwitchToTorque();
            }

            switcher.LockHeroForMatch();
            playerHealth.SpawnPointChooser = ChoosePlayerSpawn;
            playerHealth.Respawned += OnPlayerRespawned;
            CreateTeam(Team.Vanguard, choices.allyBots);
            CreateTeam(Team.Syndicate, Rules.enableSyndicateBots ? choices.enemyBots : 0);
            vanguardDirector = CreateDirector(Team.Vanguard, Team.Syndicate, vanguard);
            syndicateDirector = CreateDirector(Team.Syndicate, Team.Vanguard, syndicate);
            running = true;
            if (GamePauseState.IsPreMatch)
            {
                ArenaSession.LeavePreMatch();
            }
        }

        SquadRoleDirector CreateDirector(Team team, Team enemy, List<SquadBot> bots)
        {
            int teamSize = bots.Count + (team == Team.Vanguard ? 1 : 0);
            return new SquadRoleDirector(team, roles, config.cacheWatchRadius, match.Caches, bots, teamSize, HomeOf(team), HomeOf(enemy));
        }

        /// <summary>
        /// Creates a team's bots, the characters a small team needs most first. Each takes the first free spawn point,
        /// so a team of three uses the first three. The character matching the player's hero sits out.
        /// </summary>
        void CreateTeam(Team team, int size)
        {
            var available = new List<SquadCharacterConfig>();
            for (int i = 0; i < characters.Length; i++)
            {
                if (characters[i] != null && characters[i].team == team && (team != Team.Vanguard || characters[i].role != HeroRole))
                {
                    available.Add(characters[i]);
                }
            }

            for (int created = 0; created < size && available.Count > 0; created++)
            {
                int next = 0;
                for (int i = 1; i < available.Count; i++)
                {
                    next = PickOrder(available[i]) < PickOrder(available[next]) ? i : next;
                }

                CreateBot(available[next]);
                available.RemoveAt(next);
            }
        }

        int PickOrder(SquadCharacterConfig character)
        {
            int order = System.Array.IndexOf(roles.smallTeamOrder, character.role);
            return order >= 0 ? order : int.MaxValue;
        }

        void CreateBot(SquadCharacterConfig character)
        {
            List<SquadBot> team = character.team == Team.Vanguard ? vanguard : syndicate;
            Transform spawn = ChooseSpawn(character.team);
            SquadBot bot = Instantiate(botPrefab, spawn.position, spawn.rotation);
            bot.name = "SquadBot_" + character.displayName;
            // Spread over the interval, so the bots never all think in the same frame.
            bot.Setup(this, character, config.decisionInterval * (vanguard.Count + syndicate.Count) / 10f);
            team.Add(bot);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!running || dt <= 0f || GamePauseState.IsPaused)
            {
                return;
            }

            vanguardDirector.Tick(dt);
            syndicateDirector.Tick(dt);
        }

        /// <summary>Keeps the player from being swarmed: only a few Syndicate bots may pick them at once.</summary>
        public bool MayTargetPlayer(SquadBot asking)
        {
            int others = 0;
            for (int i = 0; i < syndicate.Count; i++)
            {
                if (syndicate[i] != asking && syndicate[i].IsAlive && syndicate[i].Target != null && syndicate[i].Target.IsPlayer)
                {
                    others++;
                }
            }

            return others < SkillFor(Team.Syndicate).maxBotsOnPlayer;
        }

        /// <summary>First free point at the team's base. If all are taken, the one with the most space.</summary>
        public Transform ChooseSpawn(Team team)
        {
            TeamSpawnZone zone = match.SpawnFor(team);
            Transform best = zone.GetSpawnPoint(0);
            float bestSpace = -1f;
            for (int i = 0; i < zone.SpawnPointCount; i++)
            {
                Transform point = zone.GetSpawnPoint(i);
                float space = float.MaxValue;
                for (int m = 0; m < TeamMember.Active.Count; m++)
                {
                    TeamMember member = TeamMember.Active[m];
                    if (member.IsAlive)
                    {
                        space = Mathf.Min(space, Vector3.Distance(member.transform.position, point.position));
                    }
                }

                for (int u = 0; u < PveUnit.Living.Count; u++)
                {
                    space = Mathf.Min(space, Vector3.Distance(PveUnit.Living[u].transform.position, point.position));
                }

                if (space >= SpawnClearance)
                {
                    return point;
                }

                if (space > bestSpace)
                {
                    bestSpace = space;
                    best = point;
                }
            }

            return best;
        }

        Transform ChoosePlayerSpawn()
        {
            return ChooseSpawn(Team.Vanguard);
        }

        void OnPlayerRespawned()
        {
            TeamMember member = switcher.ActivePlayer != null ? switcher.ActivePlayer.GetComponent<TeamMember>() : null;
            if (member != null)
            {
                member.StartRespawnGrace(config.respawnGrace);
            }
        }

        /// <summary>Cartoon sparks for hits, knockouts, and transforms.</summary>
        public void Sparks(Vector3 position, int amount)
        {
            if (sparks == null)
            {
                return;
            }

            var emit = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = false };
            for (int i = 0; i < amount; i++)
            {
                emit.velocity = Random.onUnitSphere * Random.Range(3f, 7f);
                sparks.Emit(emit, 1);
            }
        }
    }
}
