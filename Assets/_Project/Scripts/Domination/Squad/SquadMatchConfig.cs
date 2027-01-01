using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>How tough the Syndicate bots are. Vanguard bots always use the Normal reaction, aim, and telegraph.</summary>
    [Serializable]
    public sealed class SquadDifficulty
    {
        [Tooltip("Seconds between seeing an enemy and starting to attack.")]
        [Min(0f)] public float reactionDelay = 0.5f;
        [Tooltip("Shots miss by up to this many degrees.")]
        [Range(0f, 30f)] public float aimError = 3f;
        [Tooltip("Share of Syndicate damage the player takes. 1 is full damage.")]
        [Range(0f, 2f)] public float damageToPlayer = 1f;
        [Tooltip("Share of Syndicate damage your bot teammates take.")]
        [Range(0f, 2f)] public float damageToVanguardBots = 1f;
        [Tooltip("Most Syndicate bots that may attack the player at the same time.")]
        [Range(0, 5)] public int maxBotsOnPlayer = 3;
        [Tooltip("Seconds of visible warning glow before each attack.")]
        [Min(0f)] public float telegraph = 0.4f;
    }

    /// <summary>Shared tuning for 5v5 bot teams. Rebuilding the arena never overwrites these values.</summary>
    [CreateAssetMenu(fileName = "SquadMatchConfig", menuName = "MetalShift/Squad Match Config")]
    public sealed class SquadMatchConfig : ScriptableObject
    {
        [Header("Difficulty")]
        public SquadDifficulty easy = new SquadDifficulty
        {
            reactionDelay = 1.2f, aimError = 7f, damageToPlayer = 0.35f, damageToVanguardBots = 0.7f, maxBotsOnPlayer = 2, telegraph = 0.7f
        };
        public SquadDifficulty normal = new SquadDifficulty();

        [Header("Team Decisions")]
        [Tooltip("Seconds between team plans.")]
        [Min(0.1f)] public float planInterval = 1.5f;
        [Tooltip("Seconds a bot keeps a job before the team may change it.")]
        [Min(0f)] public float minAssignmentTime = 6f;
        [Tooltip("Enemies this close to a cache count as attacking or defending it.")]
        [Min(1f)] public float cacheWatchRadius = 12f;
        [Tooltip("Most teammates sent to one cache, counting the player.")]
        [Range(1, 5)] public int maxPerCache = 3;

        [Header("Bot Decisions")]
        [Tooltip("Seconds between one bot's decisions.")]
        [Min(0.05f)] public float decisionInterval = 0.25f;
        [Min(1f)] public float sightRange = 55f;
        [Tooltip("Seconds a bot remembers a target that slipped behind cover.")]
        [Min(0f)] public float loseSightGrace = 0.75f;
        [Tooltip("Bots do not chase farther than this from their cache.")]
        [Min(1f)] public float chaseDistance = 15f;
        [Tooltip("Speedsters back off below this share of health.")]
        [Range(0f, 1f)] public float retreatHealth = 0.35f;
        [Tooltip("Speedsters return above this share of health.")]
        [Range(0f, 1f)] public float returnHealth = 0.75f;

        [Header("Transforming")]
        [Tooltip("Seconds a bot stays in one form, so it never flickers.")]
        [Min(0f)] public float minFormTime = 1.5f;
        [Tooltip("Trips longer than this use alt-mode.")]
        [Min(0f)] public float altTravelDistance = 15f;
        [Tooltip("Back to robot mode this close to the destination.")]
        [Min(0f)] public float robotArriveDistance = 10f;
        [Tooltip("Back to robot mode when an enemy near the assigned cache is this close.")]
        [Min(0f)] public float robotEnemyDistance = 18f;

        [Header("Hovering (Marksmen)")]
        [Tooltip("Hover height in meters: X is the lowest, Y the highest.")]
        public Vector2 hoverHeight = new Vector2(8f, 9f);
        [Min(1f)] public float softCeiling = 11f;
        [Min(1f)] public float hardCeiling = 11.5f;
        [Tooltip("Height to come down to before turning back into a robot.")]
        [Min(0f)] public float landingHeight = 2f;
        [Min(0.1f)] public float climbSpeed = 8f;
        [Tooltip("How many seconds of flight ahead flyers look for a bridge to dip under.")]
        [Min(0f)] public float roofLookAhead = 0.8f;
        [Tooltip("Space flyers keep below a bridge.")]
        [Min(0f)] public float roofClearance = 0.3f;
        [Tooltip("Seconds a landed Marksman uses the full-power rifle before taking off to fight.")]
        [Min(0f)] public float groundedFightTime = 4f;

        [Header("Movement")]
        [Min(1f)] public float robotAcceleration = 40f;
        [Min(1f)] public float altAcceleration = 24f;
        [Tooltip("How fast extra alt-mode speed fades after turning into a robot. Lower keeps more momentum.")]
        [Min(1f)] public float momentumFade = 16f;
        [Min(1f)] public float robotTurnSpeed = 480f;
        [Min(1f)] public float altTurnSpeed = 260f;
        [Min(1f)] public float gravity = 30f;
        [Tooltip("Bots softly push apart inside this distance.")]
        [Min(0f)] public float separationDistance = 3.5f;
        [Range(0f, 2f)] public float separationStrength = 0.9f;
        [Tooltip("Seconds without progress before finding a new way.")]
        [Min(0.2f)] public float stuckTime = 1.5f;
        [Tooltip("Moving less than this in Stuck Time counts as stuck.")]
        [Min(0.05f)] public float stuckDistance = 0.8f;

        [Header("Shooting")]
        [Min(1f)] public float projectileSpeed = 45f;
        [Min(0.02f)] public float projectileRadius = 0.18f;
        [Tooltip("How well bots aim ahead of moving targets. 0 = not at all, 1 = perfectly.")]
        [Range(0f, 1f)] public float aimAhead = 0.85f;
        [Tooltip("Traveling bots only fire at enemies inside this angle in front of them.")]
        [Range(5f, 180f)] public float altFireAngle = 70f;
        [Range(10, 300)] public int maxProjectiles = 120;
        [Tooltip("Push speed when a bot's melee hits another bot.")]
        [Min(0f)] public float meleeKnockback = 5f;

        [Header("Support")]
        [Tooltip("Supports start healing below this share of health and stop when full.")]
        [Range(0f, 1f)] public float healBelow = 0.95f;
        [Min(1f)] public float followDistance = 6f;
        [Tooltip("Seconds between beam heals and drains.")]
        [Min(0.05f)] public float beamInterval = 0.25f;

        [Header("Health and Respawn (the delay is in DominationConfig)")]
        [Tooltip("Seconds without damage before bots recover.")]
        [Min(0f)] public float regenDelay = 6f;
        [Min(0f)] public float regenPerSecond = 8f;
        [Tooltip("Seconds bots ignore someone who just respawned, unless that unit attacks.")]
        [Min(0f)] public float respawnGrace = 1.5f;

        [Header("Nameplates")]
        [Min(1f)] public float nameplateDistance = 60f;
        [Min(0.02f)] public float nameplateInterval = 0.1f;
    }
}
