using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MetalShift.Tests
{
    /// <summary>Every match is 5v5 with one character per role, whoever the player picks.</summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    [PrebuildSetup(typeof(QaArenaBuild))]
    [PostBuildCleanup(typeof(QaArenaBuild))]
    public sealed class BotSpawnTests : QaTestBase
    {
        [UnityTest]
        public IEnumerator Both_teams_have_five_different_characters_and_roles([Values("Torque", "Kestrel")] string hero)
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load(new QaSetup { hero = hero });
                CheckTeams(hero, "Vanguard");
            }
        }

        [UnityTest]
        [Ignore("The player can only be Vanguard until v2-08 adds the full character select. Then start as a Syndicate character and call CheckTeams.")]
        public IEnumerator Starting_as_a_Syndicate_character_keeps_teams_even()
        {
            yield break;
        }

        void CheckTeams(string hero, string heroTeam)
        {
            string heroRole = Game.GetStatic<object>("SquadMatchSetup", "HeroRole").ToString();
            List<Component> members = Game.GetStatic<IEnumerable>("TeamMember", "Active").Cast<Component>().ToList();
            string[] allRoles = Enum.GetNames(Game.TypeOf("SquadRole")).OrderBy(role => role).ToArray();
            Assert.That(Arena.Bots.Count, Is.EqualTo(9), "Bots in the arena.");
            Assert.That(QaArena.MemberOf(Arena.HeroPart("CharacterFormController")).Text("Team"), Is.EqualTo(heroTeam), "The player's team.");

            foreach (string team in new[] { "Vanguard", "Syndicate" })
            {
                Assert.That(members.Count(member => member.Text("Team") == team), Is.EqualTo(5), team + " participants.");
                List<Component> bots = Arena.Bots.Where(bot => bot.Text("Team") == team).ToList();
                List<string> roles = bots.Select(bot => bot.Text("Role")).ToList();
                if (team == heroTeam)
                {
                    roles.Add(heroRole);
                }

                Assert.That(roles.OrderBy(role => role), Is.EqualTo(allRoles), team + " has one of each role.");
            }

            List<string> names = Arena.Bots.Select(QaArena.NameOf).ToList();
            Assert.That(names, Is.Unique, "No bot character appears twice.");
            Assert.That(names, Has.No.Member(hero), "No bot copies the player's hero.");
            Assert.That(Arena.HeroPart("CharacterFormController").Get<string>("CharacterDisplayName"), Is.EqualTo(hero));

            foreach (Component bot in Arena.Bots)
            {
                Assert.That(bot.Get<object>("Character").Get<bool>("flies"), Is.EqualTo(bot.Text("Role") == "Marksman"), QaArena.NameOf(bot) + " flies.");
            }

            bool heroFlies = Arena.HeroPart("CharacterFormController").Text("AllowedAltMode") == "AirVehicle";
            Assert.That(heroFlies, Is.EqualTo(heroRole == "Marksman"), hero + " flies.");
        }
    }
}
