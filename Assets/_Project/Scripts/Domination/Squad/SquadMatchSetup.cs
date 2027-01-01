using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Starts a 5v5 match: shows the hero and difficulty panel, creates every bot once, and runs both teams.
    /// The choices survive a scene reload, so Play Again and Reset Arena start straight away.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    public sealed class SquadMatchSetup : MonoBehaviour
    {
        const float SpawnClearance = 2.5f;

        static bool hasChosen;
        static bool choseKestrel;
        static bool choseNormal;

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
        SquadDirector vanguardDirector;
        SquadDirector syndicateDirector;
        Material vanguardMaterial;
        Material syndicateMaterial;
        Material healMaterial;
        ParticleSystem sparks;
        bool running;

        public static SquadMatchSetup Instance { get; private set; }

        public SquadMatchConfig Config => config;
        public DominationConfig Rules => match.Config;
        public SquadWaypointGraph Graph => graph;
        public Material HealMaterial => healMaterial;
        /// <summary>False until the player has pressed START and both teams exist.</summary>
        public bool IsRunning => running;
        public static bool IsNormalDifficulty => choseNormal;
        /// <summary>Torque is the Vanguard Brawler, Kestrel the Marksman.</summary>
        public static SquadRole HeroRole => choseKestrel ? SquadRole.Marksman : SquadRole.Brawler;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetChoices()
        {
            hasChosen = false;
            choseKestrel = false;
            choseNormal = false;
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
            return team == Team.Vanguard || choseNormal ? config.normal : config.easy;
        }

        public SquadDirector DirectorFor(Team team)
        {
            return team == Team.Vanguard ? vanguardDirector : syndicateDirector;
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
        }

        void Start()
        {
            if (config == null || match == null || match.Config == null || match.SpawnFor(Team.Vanguard) == null || match.SpawnFor(Team.Syndicate) == null || graph == null || switcher == null || playerHealth == null || botPrefab == null)
            {
                Debug.LogError("5v5 setup has missing links. Run MetalShift > Build Domination Arena.", this);
                enabled = false;
                return;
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
            new GameObject("SquadSelectPanel").AddComponent<SquadSelectPanel>().Open(choseKestrel, choseNormal, OnChosen);
        }

        void OnChosen(bool kestrel, bool normal)
        {
            hasChosen = true;
            choseKestrel = kestrel;
            choseNormal = normal;
            Begin();
        }

        void Begin()
        {
            if (choseKestrel)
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
            for (int i = 0; i < characters.Length; i++)
            {
                SquadCharacterConfig character = characters[i];
                if (character == null
                    || (character.team == Team.Vanguard && character.role == HeroRole)
                    || (character.team == Team.Syndicate && !Rules.enableSyndicateBots))
                {
                    continue;
                }

                CreateBot(character);
            }

            vanguardDirector = new SquadDirector(Team.Vanguard, config, match.Caches, vanguard);
            syndicateDirector = new SquadDirector(Team.Syndicate, config, match.Caches, syndicate);
            running = true;
            if (GamePauseState.IsPreMatch)
            {
                ArenaSession.LeavePreMatch();
            }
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
