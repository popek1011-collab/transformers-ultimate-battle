using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Runs one Domination match from countdown to result: ticks captures, score and clock on game time, sets the
    /// respawn delay as the match progresses, then freezes everything at the end.
    /// Its presence also marks a scene as Domination, so sandbox-only setup stays out.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class DominationMatchController : MonoBehaviour
    {
        /// <summary>A slow frame, such as the first one after loading, never skips a countdown number.</summary>
        const float LongestCountdownStep = 0.1f;

        [SerializeField] DominationConfig config = null;
        [SerializeField] FluxCoreCache[] caches = new FluxCoreCache[0];
        [SerializeField] TeamSpawnZone vanguardSpawn = null;
        [SerializeField] TeamSpawnZone syndicateSpawn = null;
        [SerializeField] PlayerHealth playerHealth = null;
        [SerializeField] GameObject[] heroes = new GameObject[0];

        MatchScore score;
        DominationConfig rules;
        MatchFlowConfig flow;
        bool ownsFlow;
        bool holdingFirstFrame;
        bool nearWinShown;
        bool rematchRequested;
        float countdown;

        /// <summary>
        /// The rules of this match. While playing this is a copy of the saved asset, because the respawn delay in it
        /// changes during the match and must never end up in the asset.
        /// </summary>
        public DominationConfig Config => rules != null ? rules : config;
        public MatchFlowConfig Flow => flow;
        public FluxCoreCache[] Caches => caches;
        public MatchPhase Phase { get; private set; } = MatchPhase.PreMatch;
        public MatchOutcome Outcome => score != null ? score.Outcome : MatchOutcome.InProgress;
        public MatchEndReason EndReason => score != null ? score.EndReason : MatchEndReason.None;
        public float TimeRemaining => score != null ? score.TimeRemaining : 0f;
        /// <summary>Seconds actually played. The countdown and pauses do not count.</summary>
        public float ElapsedTime => score != null ? score.Elapsed : 0f;
        /// <summary>The leading score or the clock, whichever is further along. From 0 to 1.</summary>
        public float Progress => score != null ? score.Progress(Config) : 0f;
        /// <summary>Delay for anyone knocked out now. A respawn that already started keeps its own.</summary>
        public float CurrentRespawnDelay => Config != null ? Config.playerRespawnDelay : 0f;
        /// <summary>The number on screen during the countdown, otherwise 0.</summary>
        public int CountdownNumber => Phase == MatchPhase.Countdown ? Mathf.Max(1, Mathf.CeilToInt(countdown)) : 0;
        public float GoBannerRemaining { get; private set; }

        public event Action<MatchOutcome> MatchEnded;
        /// <summary>Raised once per match, for the first team that gets close to the target score.</summary>
        public event Action<Team> NearWin;

        public int ScoreFor(Team team)
        {
            return score != null ? score.Display(team, Config.targetScore) : 0;
        }

        public TeamSpawnZone SpawnFor(Team team)
        {
            return team == Team.Vanguard ? vanguardSpawn : syndicateSpawn;
        }

        /// <summary>
        /// Starts the countdown. Only the first call does anything, so it does not matter how many paths lead here.
        /// Returns false if the match has already started or cannot run.
        /// </summary>
        public bool StartMatch()
        {
            if (Phase != MatchPhase.PreMatch || score == null)
            {
                return false;
            }

            Phase = MatchPhase.Countdown;
            countdown = flow.countdownSeconds;
            // Stopping time only works from the next frame on. If this frame has already moved on, a one-frame pause
            // keeps the bots still too.
            holdingFirstFrame = Time.deltaTime > 0f && !GamePauseState.IsPaused;
            ArenaSession.EnterCountdown();
            if (holdingFirstFrame)
            {
                GamePauseState.SetPaused(true);
            }

            return true;
        }

        /// <summary>Starts over with the same hero and difficulty. Works once, and only after the match has ended.</summary>
        public bool RequestRematch()
        {
            if (Phase != MatchPhase.Ended || rematchRequested)
            {
                return false;
            }

            rematchRequested = true;
            ArenaSession.Reload();
            return true;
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

            flow = Resources.Load<MatchFlowConfig>(MatchFlowConfig.ResourcePath);
            if (flow == null)
            {
                Debug.LogError("Match flow config is missing, so default values are used. Run MetalShift > Create Match Flow Config.", this);
                flow = ScriptableObject.CreateInstance<MatchFlowConfig>();
                ownsFlow = true;
            }

            rules = Instantiate(config);
            rules.name = config.name + " (this match)";
            score = new MatchScore(config.matchDuration);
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
                playerHealth.SetTeamSpawn(vanguardSpawn.GetSpawnPoint(0), flow.RespawnDelay(0f));
            }

            RefreshRules();
        }

        void OnDestroy()
        {
            if (Phase == MatchPhase.Countdown)
            {
                ArenaSession.ResetTime();
            }

            Destroy(rules);
            if (ownsFlow)
            {
                Destroy(flow);
            }
        }

        void Update()
        {
            RefreshRules();
            if (Phase == MatchPhase.PreMatch && !GamePauseState.IsPreMatch)
            {
                // After a rematch or Reset Arena the hero is already chosen, so there is no panel to wait for.
                StartMatch();
            }
            else if (Phase == MatchPhase.Countdown)
            {
                TickCountdown();
            }
            else if (Phase == MatchPhase.Playing)
            {
                TickMatch(Time.deltaTime);
            }
        }

        void LateUpdate()
        {
            if (holdingFirstFrame)
            {
                holdingFirstFrame = false;
                GamePauseState.SetPaused(false);
            }
        }

        void TickCountdown()
        {
            if (GamePauseState.IsPaused)
            {
                return;
            }

            countdown -= Mathf.Min(Time.unscaledDeltaTime, LongestCountdownStep);
            if (countdown <= 0f)
            {
                Phase = MatchPhase.Playing;
                GoBannerRemaining = flow.goBannerSeconds;
                ArenaSession.LeaveCountdown();
            }
        }

        void TickMatch(float dt)
        {
            if (GamePauseState.IsPaused || dt <= 0f)
            {
                return;
            }

            GoBannerRemaining = Mathf.Max(0f, GoBannerRemaining - dt);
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

            score.Tick(vanguardHeld, syndicateHeld, dt, rules);
            if (score.Outcome != MatchOutcome.InProgress)
            {
                Phase = MatchPhase.Ended;
                ArenaSession.EndMatch();
                MatchEnded?.Invoke(score.Outcome);
                return;
            }

            ApplyRespawnDelay();
            if (!nearWinShown && score.LeadingShare(rules) >= flow.nearWinThreshold)
            {
                nearWinShown = true;
                NearWin?.Invoke(score.Leader);
            }
        }

        /// <summary>Keeps Inspector changes to the saved asset working during Play. A build has nothing to change it.</summary>
        void RefreshRules()
        {
#if UNITY_EDITOR
            rules.CopyFrom(config);
#endif
            ApplyRespawnDelay();
        }

        /// <summary>The player and every bot read this at the moment they are knocked out.</summary>
        void ApplyRespawnDelay()
        {
            float delay = flow.RespawnDelay(Progress);
            rules.playerRespawnDelay = delay;
            if (playerHealth != null)
            {
                playerHealth.SetRespawnDelay(delay);
            }
        }
    }
}
