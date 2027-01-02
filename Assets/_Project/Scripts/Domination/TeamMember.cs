using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Marks a hero or bot as Vanguard or Syndicate. Caches count it, and 5v5 bots see, hit, and heal it through this,
    /// so the player and every bot follow the same rules.
    /// </summary>
    public sealed class TeamMember : MonoBehaviour
    {
        static readonly List<TeamMember> ActiveMembers = new List<TeamMember>();

        [SerializeField] Team team = Team.Vanguard;

        EnemyBotController bot;
        SquadBot squadBot;
        CharacterController body;
        CharacterFormController form;
        SandboxCharacterSwitcher switcher;
        float graceUntil;

        public static IReadOnlyList<TeamMember> Active => ActiveMembers;
        public Team Team => team;
        public SquadBot SquadBot => squadBot;
        public bool IsPlayer => bot == null && squadBot == null;
        public Vector3 AimPoint => transform.position + (body != null ? body.center : Vector3.up * 1.7f);
        /// <summary>Just respawned and has not attacked yet. Bots leave these units alone.</summary>
        public bool HasRespawnGrace => Time.time < graceUntil;

        public Vector3 Velocity
        {
            get
            {
                if (squadBot != null)
                {
                    return squadBot.Velocity;
                }

                return form != null ? form.PlanarVelocity : Vector3.zero;
            }
        }

        /// <summary>Health from 0 to 1.</summary>
        public float HealthShare
        {
            get
            {
                if (squadBot != null)
                {
                    return squadBot.HealthNormalized;
                }

                if (bot != null)
                {
                    return bot.HealthNormalized;
                }

                return PlayerHealth.Instance != null ? PlayerHealth.Instance.HealthNormalized : 1f;
            }
        }

        public float Health => squadBot != null
            ? squadBot.Health
            : IsPlayer && PlayerHealth.Instance != null ? PlayerHealth.Instance.CurrentHealth : HealthShare;

        /// <summary>Living bots count. For heroes, only the one being played counts, and only while alive.</summary>
        public bool CanCapture
        {
            get
            {
                if (squadBot != null)
                {
                    return squadBot.IsAlive;
                }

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

        public bool IsAlive => CanCapture;
        /// <summary>In a flying alt-mode.</summary>
        public bool IsHovering => squadBot != null ? squadBot.IsHovering : form != null && form.IsAirVehicle;

        void Awake()
        {
            bot = GetComponent<EnemyBotController>();
            squadBot = GetComponent<SquadBot>();
            body = GetComponent<CharacterController>();
            form = GetComponent<CharacterFormController>();
        }

        void OnEnable()
        {
            ActiveMembers.Add(this);
        }

        void OnDisable()
        {
            ActiveMembers.Remove(this);
        }

        public void SetTeam(Team newTeam)
        {
            team = newTeam;
        }

        public void StartRespawnGrace(float seconds)
        {
            graceUntil = Time.time + seconds;
        }

        /// <summary>Attacking gives up the respawn grace.</summary>
        public void NotifyAttacked()
        {
            graceUntil = 0f;
        }

        /// <summary>
        /// Damage from a 5v5 bot. Teammates never hurt each other, and difficulty scales the rest. The Warden boost is
        /// added here, once. Support drains pass false for boosted.
        /// </summary>
        public bool TakeHit(float amount, TeamMember attacker, Vector3 point, bool boosted = true)
        {
            if (attacker == null || attacker.team == team || !IsAlive)
            {
                return false;
            }

            amount *= SquadMatchSetup.DamageScale(attacker, this) * (boosted ? PveDirector.DamageScale(attacker.team) : 1f);
            return Hurt(amount, point);
        }

        /// <summary>Damage from a PvE unit. Neutral units pass no team. Respawn grace blocks it completely.</summary>
        public bool TakePveHit(float amount, Team? source, Vector3 point)
        {
            return source != team && IsAlive && !HasRespawnGrace && Hurt(amount * SquadMatchSetup.PveDamageShare(this), point);
        }

        bool Hurt(float amount, Vector3 point)
        {
            if (squadBot != null)
            {
                return squadBot.TakeHit(amount);
            }

            return IsPlayer && PlayerHealth.Instance != null && PlayerHealth.Instance.ApplyDamage(amount, point);
        }

        /// <summary>The played character's walking speed, as a share of the base player prefab's. Team boosts come on top.</summary>
        public float HeroWalkScale { get; set; } = 1f;

        /// <summary>Team boost for a hero in every form. Tuning assets stay untouched. Bots read their own boost.</summary>
        public void SetHeroSpeedScale(float scale)
        {
            if (!IsPlayer)
            {
                return;
            }

            if (TryGetComponent(out BasicLocomotion locomotion))
            {
                locomotion.SpeedScale = scale * HeroWalkScale;
            }

            if (TryGetComponent(out GroundVehicleController car))
            {
                car.SpeedScale = scale;
            }

            if (TryGetComponent(out AirVehicleController air))
            {
                air.SpeedScale = scale;
            }
        }

        public void Heal(float amount)
        {
            if (squadBot != null)
            {
                squadBot.Heal(amount);
            }
            else if (IsPlayer && PlayerHealth.Instance != null)
            {
                PlayerHealth.Instance.Heal(amount);
            }
        }

        /// <summary>
        /// True if the first belongs to a team and the second to a unit of that team, troopers included. Always false
        /// in the sandbox, which has no teams.
        /// </summary>
        public static bool AreAllies(Component a, Component b)
        {
            if (ActiveMembers.Count == 0 || a == null || b == null)
            {
                return false;
            }

            TeamMember first = a.GetComponentInParent<TeamMember>();
            TeamMember second = b.GetComponentInParent<TeamMember>();
            if (first != null && second == null)
            {
                PveUnit unit = b.GetComponentInParent<PveUnit>();
                return unit != null && unit.Team == first.team;
            }

            return first != null && second != null && first.team == second.team;
        }

        /// <summary>A hero, a bot, or a PvE unit, as opposed to a wall.</summary>
        public static bool IsUnit(Collider hit)
        {
            return hit.GetComponentInParent<TeamMember>() != null || hit.GetComponentInParent<PveUnit>() != null;
        }
    }
}
