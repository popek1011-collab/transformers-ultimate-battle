using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>A bot's lane job. What a character is good at (Tank, Brawler, ...) is its SquadRole.</summary>
    public enum LaneRole
    {
        ContestB,
        HoldHome,
        Flank,
        Flex
    }

    /// <summary>How each bot team spreads over the caches. Rebuilding the arena never overwrites these values.</summary>
    [CreateAssetMenu(fileName = "SquadRoleConfig", menuName = "MetalShift/Squad Role Config")]
    public sealed class SquadRoleConfig : ScriptableObject
    {
        [Header("Jobs per Team (filled from top to bottom; everyone left is Flex and helps where needed)")]
        [Tooltip("Bots that fight for B, the middle cache.")]
        [Range(0, 5)] public int contestB = 2;
        [Tooltip("Bots that capture and guard the cache nearest their own base.")]
        [Range(0, 5)] public int holdHome = 1;
        [Tooltip("Bots that go for the enemy's home cache through a side lane.")]
        [Range(0, 5)] public int flank = 1;
        [Tooltip("In a team of three, counting the player, one Contest B bot flanks instead.")]
        public bool flankInTeamsOfThree = true;
        [Tooltip("Who plays when a team has fewer bots than characters: the first ones in this list.")]
        public SquadRole[] smallTeamOrder = { SquadRole.Brawler, SquadRole.Tank, SquadRole.Speedster, SquadRole.Marksman, SquadRole.Support };

        [Header("Changing Jobs")]
        [Tooltip("Seconds between checks. A cache changing owner always triggers one right away.")]
        [Min(0.25f)] public float reassignInterval = 4f;
        [Tooltip("While the Warden fights for a team, one of its Contest B bots flanks instead.")]
        public bool wardenAllyFreesContester = true;

        [Header("Staying in the Lane")]
        [Tooltip("Bots only fight enemies this close to their route or their assigned cache, in meters.")]
        [Min(1f)] public float engageRadius = 18f;
        [Tooltip("Bots never chase or follow anyone farther than this from their assigned cache, in meters.")]
        [Min(1f)] public float leashDistance = 25f;

        [Header("Debug")]
        [Tooltip("Shows each bot's job above its name: B, H (Hold Home), F (Flank), or X (Flex). Works during Play.")]
        public bool showRoleLabels = false;

        public static string LetterFor(LaneRole role)
        {
            switch (role)
            {
                case LaneRole.ContestB:
                    return "B";
                case LaneRole.HoldHome:
                    return "H";
                case LaneRole.Flank:
                    return "F";
                default:
                    return "X";
            }
        }
    }
}
