using UnityEngine;

namespace TransformersUltimateBattle
{
    public enum TankShieldState
    {
        Ready,
        Active,
        Cooldown
    }

    /// <summary>
    /// Lets one Tank plant its wall. The player uses Ability 1: press to plant, press again to pack up. Bots call
    /// TryDeploy. Works in both forms and keeps the same cooldown across them.
    /// </summary>
    public sealed class TankShield : MonoBehaviour
    {
        const float GroundSearch = 3f;

        static readonly RaycastHit[] Ground = new RaycastHit[24];

        TankShieldConfig config;
        TeamMember member;
        PlayerInputRouter input;
        TankShieldWall wall;
        bool wasUp;
        float cooldownLeft;

        public TankShieldConfig Config => config;
        public bool IsUp => wall != null && wall.gameObject.activeSelf;
        public TankShieldState State => IsUp ? TankShieldState.Active : wasUp || cooldownLeft > 0f ? TankShieldState.Cooldown : TankShieldState.Ready;
        public float CooldownLeft => wasUp && !IsUp ? config.cooldown : cooldownLeft;
        public float WallHealthShare => IsUp ? wall.HealthShare : 0f;
        public float WallTimeLeft => IsUp ? wall.TimeLeft : 0f;
        /// <summary>Where the Tank stood when it planted the wall: right behind it.</summary>
        public Vector3 Cover { get; private set; }

        /// <summary>Adds the shield to a Tank hero or bot. Does nothing for other roles.</summary>
        public static TankShield AddTo(GameObject unit, SquadCharacterConfig character, RosterVisualConfig roster, Material edge)
        {
            if (character.role != SquadRole.Tank)
            {
                return null;
            }

            if (roster.tankShield == null)
            {
                Debug.LogError("RosterVisualConfig has no Tank Shield config, so " + character.displayName + " has no shield.", roster);
                return null;
            }

            TankShield shield = unit.AddComponent<TankShield>();
            shield.config = roster.tankShield;
            shield.member = unit.GetComponent<TeamMember>();
            shield.wall = TankShieldWall.Create(shield.config, character.team, edge);
            shield.input = unit.GetComponent<PlayerInputRouter>();
            if (shield.input != null)
            {
                shield.input.Ability1Performed += shield.OnAbility;
            }

            return shield;
        }

        void OnDestroy()
        {
            if (input != null)
            {
                input.Ability1Performed -= OnAbility;
            }

            if (wall != null)
            {
                Destroy(wall.gameObject);
            }
        }

        void Update()
        {
            if (GamePauseState.IsPaused)
            {
                return;
            }

            if (wasUp && !IsUp)
            {
                // Timed out, broken, or packed up: all start the same cooldown.
                wasUp = false;
                cooldownLeft = config.cooldown;
            }
            else
            {
                cooldownLeft = Mathf.Max(0f, cooldownLeft - Time.deltaTime);
            }
        }

        void OnAbility()
        {
            if (!isActiveAndEnabled || GamePauseState.IsPaused || !member.IsAlive)
            {
                return;
            }

            if (IsUp)
            {
                wall.PackUp();
                return;
            }

            Camera view = Camera.main;
            TryDeploy(view != null ? view.transform.forward : transform.forward);
        }

        public bool TryDeploy(Vector3 facing)
        {
            if (State != TankShieldState.Ready)
            {
                return false;
            }

            Vector3 forward = FeelMath.Flatten(facing, FeelMath.Flatten(transform.forward, Vector3.forward));
            Vector3 spot = transform.position + forward * config.placeDistance;
            spot.y = GroundHeight(spot);
            Cover = transform.position;
            wall.Raise(spot, Quaternion.LookRotation(forward, Vector3.up));
            wasUp = true;
            return true;
        }

        /// <summary>Floor under the wall, so it stands right on ramps and when planted mid-jump.</summary>
        float GroundHeight(Vector3 spot)
        {
            int count = Physics.RaycastNonAlloc(spot + Vector3.up * 1.5f, Vector3.down, Ground, 1.5f + GroundSearch, ~0, QueryTriggerInteraction.Ignore);
            float height = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                if (!TeamMember.IsUnit(Ground[i].collider))
                {
                    height = Mathf.Max(height, Ground[i].point.y);
                }
            }

            return height > float.MinValue ? height : spot.y;
        }
    }
}
