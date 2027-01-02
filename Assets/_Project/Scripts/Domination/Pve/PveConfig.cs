using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Every tuning value for Guardians, trooper waves, and the Flux Core Warden.
    /// Rebuilding the arena never overwrites these values.
    /// </summary>
    [CreateAssetMenu(fileName = "PveConfig", menuName = "MetalShift/PvE Config")]
    public sealed class PveConfig : ScriptableObject
    {
        [Tooltip("Off: no Guardians, troopers, or Warden. The match plays like plain Domination. Takes effect at the next match start.")]
        public bool enabled = true;

        [Header("Cache Guardians")]
        [Min(1f)] public float guardianHealth = 100f;
        [Tooltip("Meters. The body and its collider both scale to this.")]
        [Min(1f)] public float guardianHeight = 3.2f;
        [Tooltip("Attacks units that come this close to its cache, in meters.")]
        [Min(1f)] public float guardianAggro = 14f;
        [Tooltip("Gives up on a target this far from its cache. Keep it above Guardian Aggro.")]
        [Min(1f)] public float guardianLeash = 18f;
        [Min(0f)] public float guardianDamage = 5f;
        [Tooltip("Seconds between shots.")]
        [Min(0.1f)] public float guardianInterval = 1.2f;
        [Tooltip("Seconds until a new Guardian appears after an owned cache turns neutral again.")]
        [Min(0f)] public float guardianReturnDelay = 20f;
        [Tooltip("Meters it stands beside the middle of its ring, so the Flux Core stays visible.")]
        [Range(0f, 8f)] public float guardianOffset = 4f;

        [Header("Light Troopers")]
        [Min(1f)] public float trooperHealth = 40f;
        [Min(1f)] public float trooperHeight = 2.6f;
        [Tooltip("Meters per second.")]
        [Min(0.1f)] public float trooperSpeed = 5.5f;
        [Min(0f)] public float trooperDamage = 3f;
        [Tooltip("Seconds between shots.")]
        [Min(0.1f)] public float trooperInterval = 1f;
        [Tooltip("Troopers stop and shoot at enemies this close, in meters.")]
        [Min(1f)] public float trooperRange = 12f;
        [Tooltip("Seconds before a trooper powers down by itself.")]
        [Min(1f)] public float trooperLifetime = 75f;

        [Header("Waves")]
        [Tooltip("Seconds of match time before the first wave.")]
        [Min(0f)] public float firstWaveTime = 20f;
        [Min(1f)] public float waveInterval = 30f;
        [Tooltip("Troopers each team sends per wave.")]
        [Range(0, 5)] public int troopersPerWave = 2;
        [Tooltip("Most living troopers per team. A wave only fills up to this.")]
        [Range(0, 10)] public int maxTroopersPerTeam = 6;

        [Header("Flux Core Warden (boss)")]
        [Tooltip("The warning starts after this many seconds of match time...")]
        [Min(0f)] public float bossMatchTime = 80f;
        [Tooltip("...or when the leading team has this share of the target score, whichever comes first.")]
        [Range(0f, 1f)] public float bossScoreShare = 0.4f;
        [Tooltip("Seconds between the warning and the Warden's arrival at B.")]
        [Min(0f)] public float bossWarningTime = 10f;
        [Min(1f)] public float bossHealth = 700f;
        [Min(1f)] public float bossHeight = 6.5f;
        [Tooltip("The Warden never walks farther than this from cache B, in meters.")]
        [Min(0f)] public float bossRoam = 10f;
        [Tooltip("Meters per second.")]
        [Min(0f)] public float bossSpeed = 2.5f;
        [Min(0f)] public float bossShotDamage = 8f;
        [Min(0.1f)] public float bossShotInterval = 1.5f;
        [Min(1f)] public float bossShotRange = 20f;
        [Min(0f)] public float slamDamage = 20f;
        [Tooltip("Meters. The marked floor area has the same size.")]
        [Min(1f)] public float slamRadius = 7f;
        [Tooltip("Seconds between ground slams.")]
        [Min(0.5f)] public float slamInterval = 6f;
        [Tooltip("Seconds the floor is marked before the slam lands.")]
        [Min(0.1f)] public float slamTelegraph = 1.2f;
        [Tooltip("The slam only reaches units this close to the Warden's own height, so jumping and hovering avoid it.")]
        [Min(0.1f)] public float slamHeight = 2.5f;
        [Tooltip("Seconds until the Warden leaves if nobody defeats it. Nobody gets the boost then.")]
        [Min(1f)] public float bossStayTime = 90f;

        [Tooltip("On: the Warden fights for the team that owns its cache, and against everyone while the cache is neutral. Off: always neutral.")]
        public bool wardenFollowsCacheOwner = true;
        [Tooltip("Seconds after the cache changes hands before the Warden changes sides.")]
        [Min(0f)] public float wardenSwitchDelay = 1f;

        [Header("Warden Boost (for the team with the final hit)")]
        [Min(0f)] public float buffDuration = 45f;
        [Tooltip("Damage multiplier for guns and melee. Healing and support drains are never boosted.")]
        [Min(1f)] public float buffDamage = 1.25f;
        [Tooltip("Speed multiplier on foot and in alt-mode.")]
        [Min(1f)] public float buffSpeed = 1.2f;

        [Header("Difficulty")]
        [Tooltip("Easy only: share of PvE damage the player takes.")]
        [Range(0f, 2f)] public float easyDamageToPlayer = 0.35f;
        [Tooltip("Easy only: share of PvE damage Vanguard bots take.")]
        [Range(0f, 2f)] public float easyDamageToVanguardBots = 0.7f;
        [Tooltip("Seconds of visible warning glow before each PvE shot on Easy.")]
        [Min(0f)] public float easyTelegraph = 1f;
        [Tooltip("Seconds of visible warning glow before each PvE shot on Normal.")]
        [Min(0f)] public float normalTelegraph = 0.5f;

        [Header("Squad Bots")]
        [Tooltip("Most bots per team that go after the Warden.")]
        [Range(0, 4)] public int bossBotsPerTeam = 2;
        [Tooltip("Bots shoot the Guardian of their assigned cache from this close, in meters.")]
        [Min(1f)] public float botGuardianRange = 26f;
        [Tooltip("Bots shoot enemy troopers this close, in meters.")]
        [Min(1f)] public float botTrooperRange = 18f;

        [Header("Shots")]
        [Tooltip("Meters per second. Slower shots are easier to dodge.")]
        [Min(1f)] public float shotSpeed = 32f;
        [Min(0.02f)] public float shotRadius = 0.2f;
        [Tooltip("Shots miss by up to this many degrees.")]
        [Range(0f, 30f)] public float aimError = 2.5f;

        [Header("Look")]
        public Color neutralColor = new Color(0.95f, 0.96f, 1f, 1f);
        public Color amberColor = new Color(1f, 0.66f, 0.12f, 1f);
        [Tooltip("The marked floor area before a slam.")]
        public Color dangerColor = new Color(1f, 0.34f, 0.1f, 1f);
        [Tooltip("Health bars over PvE units show up to this distance, in meters.")]
        [Min(1f)] public float markerDistance = 60f;
    }
}
