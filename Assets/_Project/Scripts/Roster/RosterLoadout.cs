using System.Reflection;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Turns one of the two player prefabs into any roster character for a match. Everything comes from that character's
    /// SquadCharacterConfig, and only runtime copies are changed.
    /// </summary>
    public static class RosterLoadout
    {
        const string MeleeField = "config";

        /// <summary>
        /// The melee controller has no way to receive another config, and its file belongs to the melee slice, so its
        /// private link is set by name. The arena check makes sure the field is still there.
        /// </summary>
        public static FieldInfo MeleeConfigField => typeof(RobotMeleeController).GetField(MeleeField, BindingFlags.Instance | BindingFlags.NonPublic);

        public static void Apply(GameObject hero, SquadCharacterConfig character, RosterVisualConfig roster, PlayerHealth health)
        {
            RosterEntry entry = roster.EntryFor(character);
            if (hero == null || entry == null)
            {
                Debug.LogError(character.displayName + " has no entry in RosterVisualConfig, so the hero keeps its greybox look.", roster);
                return;
            }

            CharacterFormController form = hero.GetComponent<CharacterFormController>();
            RobotWeaponController weapon = hero.GetComponent<RobotWeaponController>();
            BasicLocomotion locomotion = hero.GetComponent<BasicLocomotion>();
            TeamMember member = hero.GetComponent<TeamMember>();
            form.ApplyRoster(character, entry, roster.transformBlendTime, character.role == SquadRole.Tank ? roster.tankVehicle : null);
            health.SetMaxHealth(character.maxHealth);
            member.SetTeam(character.team);
            member.SetHeroSpeedScale(1f);
            member.HeroWalkScale = character.robotSpeed / Mathf.Max(0.1f, locomotion.WalkSpeed / member.HeroWalkScale);
            member.SetHeroSpeedScale(1f);

            hero.AddComponent<PlayerRosterVisual>().Setup(character, roster);
            string beam = character.HasBeam ? (character.Drains ? "WINCH DRAIN BEAM" : "HEAL BEAM") : null;
            if (entry.keepHeroTuning)
            {
                weapon.ApplyLoadout(null, null, null, beam);
            }
            else
            {
                weapon.ApplyLoadout(ForPlayer(character.robotWeapon, entry, entry.playerRobotGun), ForPlayer(character.altWeapon, entry, entry.playerAltGun), AltLabel(character.altWeapon), beam);
            }

            if (character.HasBeam)
            {
                hero.AddComponent<PlayerSupportBeam>().Setup(character, roster);
            }

            Material teamMaterial = SquadMatchSetup.Instance.MaterialFor(character.team);
            TankShield shield = TankShield.AddTo(hero, character, roster, teamMaterial);
            if (shield != null)
            {
                hero.AddComponent<TankShieldHud>().Setup(shield, RobotWeaponController.ReadMaterialColor(teamMaterial));
            }

            ApplyMelee(hero.GetComponent<RobotMeleeController>(), character);
        }

        static void ApplyMelee(RobotMeleeController melee, SquadCharacterConfig character)
        {
            FieldInfo field = MeleeConfigField;
            if (melee == null || character.melee == null || field == null)
            {
                Debug.LogError(character.displayName + " could not get its own melee settings, so it uses those of the base player prefab.", character);
                return;
            }

            field.SetValue(melee, character.melee);
        }

        static WeaponConfig ForPlayer(WeaponConfig source, RosterEntry entry, PlayerGunOverride values)
        {
            WeaponConfig copy = Object.Instantiate(source);
            copy.name = source.name + " (player)";
            copy.displayName = source.displayName.ToUpperInvariant();
            values.ApplyTo(copy);
            copy.damage *= entry.playerDamageScale;
            return copy;
        }

        static string AltLabel(WeaponConfig source)
        {
            return source.displayName.Replace("(Alt)", string.Empty).Trim().ToUpperInvariant();
        }
    }
}
