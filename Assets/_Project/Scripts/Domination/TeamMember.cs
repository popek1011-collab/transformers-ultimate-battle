using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Marks a hero or bot as Vanguard or Syndicate so Flux Core caches can count it.</summary>
    public sealed class TeamMember : MonoBehaviour
    {
        static readonly List<TeamMember> ActiveMembers = new List<TeamMember>();

        [SerializeField] Team team = Team.Vanguard;

        EnemyBotController bot;
        SandboxCharacterSwitcher switcher;

        public static IReadOnlyList<TeamMember> Active => ActiveMembers;
        public Team Team => team;

        /// <summary>Living bots count. For heroes, only the one being played counts, and only while alive.</summary>
        public bool CanCapture
        {
            get
            {
                if (bot != null)
                {
                    return bot.IsAlive;
                }

                if (switcher == null)
                {
                    switcher = FindAnyObjectByType<SandboxCharacterSwitcher>();
                }

                if (switcher != null && switcher.ActivePlayer != gameObject)
                {
                    return false;
                }

                return PlayerHealth.Instance == null || PlayerHealth.Instance.IsAlive;
            }
        }

        void Awake()
        {
            bot = GetComponent<EnemyBotController>();
        }

        void OnEnable()
        {
            ActiveMembers.Add(this);
        }

        void OnDisable()
        {
            ActiveMembers.Remove(this);
        }
    }
}
