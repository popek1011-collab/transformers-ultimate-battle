using UnityEngine;
using UnityEngine.Rendering;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// The player's support beam. Select it like a second weapon, then hold Fire. Clank heals the weakest teammate in
    /// sight; Siphon drains an enemy near the crosshair and sends the health to the weakest teammate. Rates and range come
    /// from the character's config and are lower in alt-mode. Runs after the visuals (90), so the beam starts at the right spot.
    /// </summary>
    [DefaultExecutionOrder(95)]
    public sealed class PlayerSupportBeam : MonoBehaviour
    {
        static readonly Color DrainColor = new Color(0.72f, 1f, 0.3f, 1f);

        SquadCharacterConfig character;
        RosterVisualConfig roster;
        PlayerInputRouter input;
        RobotWeaponController weapon;
        RobotMeleeController melee;
        CharacterFormController form;
        PlayerRosterVisual visual;
        TeamMember member;
        LineRenderer healBeam;
        LineRenderer drainBeam;
        Material drainMaterial;
        Transform plus;
        float tickTimer;

        public void Setup(SquadCharacterConfig config, RosterVisualConfig rosterConfig)
        {
            character = config;
            roster = rosterConfig;
            input = GetComponent<PlayerInputRouter>();
            weapon = GetComponent<RobotWeaponController>();
            melee = GetComponent<RobotMeleeController>();
            form = GetComponent<CharacterFormController>();
            visual = GetComponent<PlayerRosterVisual>();
            member = GetComponent<TeamMember>();
            healBeam = CreateBeam("PlayerHealBeam", SquadMatchSetup.Instance.HealMaterial);
            if (character.Drains)
            {
                drainMaterial = RobotWeaponController.CreateUnlitMaterial(DrainColor);
                drainBeam = CreateBeam("PlayerDrainBeam", drainMaterial);
            }

            plus = CreatePlus(SquadMatchSetup.Instance.HealMaterial);
        }

        void OnDisable()
        {
            HideAll();
        }

        void OnDestroy()
        {
            Destroy(drainMaterial);
            if (plus != null)
            {
                Destroy(plus.gameObject);
            }
        }

        void LateUpdate()
        {
            if (character == null || GamePauseState.IsPaused)
            {
                return;
            }

            bool firing = weapon.IsBeamActive && weapon.CombatEnabled && input.GameplayEnabled && input.PrimaryFireHeld
                && member.IsAlive && (melee == null || !melee.IsBusy);
            TeamMember enemy = firing && character.Drains ? FindEnemy() : null;
            TeamMember ally = firing && (enemy != null || !character.Drains) ? FindAlly() : null;
            if (ally == null && enemy == null)
            {
                HideAll();
                return;
            }

            Vector3 origin = visual.BeamOrigin;
            Show(healBeam, ally != null, origin, ally != null ? ally.AimPoint : origin);
            Show(drainBeam, enemy != null, enemy != null ? enemy.AimPoint : origin, origin);
            ShowPlus(ally);
            tickTimer -= Time.deltaTime;
            if (tickTimer <= 0f)
            {
                tickTimer = SquadMatchSetup.Instance.Config.beamInterval;
                Pulse(ally, enemy, tickTimer);
            }
        }

        void Pulse(TeamMember ally, TeamMember enemy, float seconds)
        {
            bool alt = form.IsAltMode;
            if (enemy != null)
            {
                member.NotifyAttacked();
                // Same rule as for bots: the Warden boost never makes a drain stronger, so it is taken out again.
                float amount = (alt ? character.altDrainPerSecond : character.drainPerSecond) * seconds;
                enemy.SquadBot.ApplyDamage(amount / PveDirector.DamageScale(member.Team));
            }

            if (ally != null)
            {
                ally.Heal((alt ? character.altHealPerSecond : character.healPerSecond) * seconds);
            }
        }

        /// <summary>The teammate with the smallest share of health left, in range and in sight.</summary>
        TeamMember FindAlly()
        {
            TeamMember best = null;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember other = TeamMember.Active[i];
                if (other != member && other.Team == member.Team && InReach(other) && (best == null || other.HealthShare < best.HealthShare))
                {
                    best = other;
                }
            }

            return best;
        }

        /// <summary>The enemy closest to the crosshair, in range and in sight.</summary>
        TeamMember FindEnemy()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                return null;
            }

            TeamMember best = null;
            float bestAngle = roster.beamAimDegrees;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember other = TeamMember.Active[i];
                if (other.Team == member.Team || other.SquadBot == null || other.HasRespawnGrace || !InReach(other))
                {
                    continue;
                }

                float angle = Vector3.Angle(view.transform.forward, other.AimPoint - view.transform.position);
                if (angle <= bestAngle)
                {
                    bestAngle = angle;
                    best = other;
                }
            }

            return best;
        }

        bool InReach(TeamMember other)
        {
            return other.IsAlive
                && Vector3.Distance(transform.position, other.transform.position) <= character.beamRange
                && !SquadWaypointGraph.IsBlocked(member.AimPoint, other.AimPoint);
        }

        void HideAll()
        {
            Show(healBeam, false, Vector3.zero, Vector3.zero);
            Show(drainBeam, false, Vector3.zero, Vector3.zero);
            ShowPlus(null);
        }

        static void Show(LineRenderer line, bool visible, Vector3 from, Vector3 to)
        {
            if (line == null)
            {
                return;
            }

            line.enabled = visible;
            if (visible)
            {
                line.widthMultiplier = 0.24f + 0.07f * Mathf.Sin(Time.time * 18f);
                line.SetPosition(0, from);
                line.SetPosition(1, to);
            }
        }

        /// <summary>A green plus that bobs beside whoever is being healed.</summary>
        void ShowPlus(TeamMember ally)
        {
            if (plus == null)
            {
                return;
            }

            plus.gameObject.SetActive(ally != null);
            Camera view = Camera.main;
            if (ally != null && view != null)
            {
                plus.position = ally.AimPoint + view.transform.right * 1.9f + Vector3.up * (0.6f + 0.25f * Mathf.Sin(Time.time * 5f));
                plus.rotation = view.transform.rotation;
            }
        }

        static Transform CreatePlus(Material material)
        {
            Transform root = new GameObject("HealPlus").transform;
            AddBar(root, new Vector3(0.9f, 0.3f, 0.12f), material);
            AddBar(root, new Vector3(0.3f, 0.9f, 0.12f), material);
            root.gameObject.SetActive(false);
            return root;
        }

        static void AddBar(Transform root, Vector3 size, Material material)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Collider collider = bar.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            bar.transform.SetParent(root, false);
            bar.transform.localScale = size;
            MeshRenderer renderer = bar.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        LineRenderer CreateBeam(string beamName, Material material)
        {
            var beamObject = new GameObject(beamName);
            beamObject.transform.SetParent(transform, false);
            LineRenderer line = beamObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 3;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }
    }
}
