using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Runs one Domination match: ticks captures, score and clock on game time, then freezes everything at the end.
    /// Its presence also marks a scene as Domination, so sandbox-only setup stays out.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class DominationMatchController : MonoBehaviour
    {
        [SerializeField] DominationConfig config = null;
        [SerializeField] FluxCoreCache[] caches = new FluxCoreCache[0];
        [SerializeField] TeamSpawnZone vanguardSpawn = null;
        [SerializeField] TeamSpawnZone syndicateSpawn = null;
        [SerializeField] PlayerHealth playerHealth = null;
        [SerializeField] GameObject[] heroes = new GameObject[0];
        [SerializeField] EnemyBotController[] syndicateBots = new EnemyBotController[0];

        MatchScore score;

        public DominationConfig Config => config;
        public FluxCoreCache[] Caches => caches;
        public TeamSpawnZone SyndicateSpawn => syndicateSpawn;
        public MatchOutcome Outcome => score != null ? score.Outcome : MatchOutcome.InProgress;
        public float TimeRemaining => score != null ? score.TimeRemaining : 0f;

        public event Action<MatchOutcome> MatchEnded;

        public int ScoreFor(Team team)
        {
            return score != null ? score.Display(team, config.targetScore) : 0;
        }

        void Awake()
        {
            ArenaSession.ResetTime();
            if (config == null)
            {
                Debug.LogError("Domination match has no DominationConfig. Run MetalShift > Build Domination Arena.", this);
                enabled = false;
                return;
            }

            score = new MatchScore(config.matchDuration);
            for (int i = 0; i < syndicateBots.Length; i++)
            {
                if (syndicateBots[i] != null)
                {
                    syndicateBots[i].SetArenaHalfExtent(config.airArenaHalfExtent);
                    syndicateBots[i].gameObject.SetActive(config.enableSyndicateBots);
                }
            }

            for (int i = 0; i < heroes.Length; i++)
            {
                AirVehicleController air = heroes[i] != null ? heroes[i].GetComponent<AirVehicleController>() : null;
                if (air != null)
                {
                    air.SetArenaHalfExtent(config.airArenaHalfExtent);
                }
            }

            if (playerHealth != null && vanguardSpawn != null)
            {
                playerHealth.SetTeamSpawn(vanguardSpawn.GetSpawnPoint(0), config.playerRespawnDelay);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (GamePauseState.IsPaused || dt <= 0f || score.Outcome != MatchOutcome.InProgress)
            {
                return;
            }

            int vanguardHeld = 0;
            int syndicateHeld = 0;
            for (int i = 0; i < caches.Length; i++)
            {
                if (caches[i] == null)
                {
                    continue;
                }

                caches[i].Tick(dt);
                vanguardHeld += caches[i].Owner == Team.Vanguard ? 1 : 0;
                syndicateHeld += caches[i].Owner == Team.Syndicate ? 1 : 0;
            }

            score.Tick(vanguardHeld, syndicateHeld, dt, config);
            if (score.Outcome != MatchOutcome.InProgress)
            {
                ArenaSession.EndMatch();
                MatchEnded?.Invoke(score.Outcome);
            }
        }
    }
}
