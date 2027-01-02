using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MetalShift.Tests
{
    /// <summary>The built arena has every link a match needs. Guards against the empty arena of issue #19.</summary>
    [TestFixture]
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor, RuntimePlatform.LinuxEditor)]
    [PrebuildSetup(typeof(QaArenaBuild))]
    [PostBuildCleanup(typeof(QaArenaBuild))]
    public sealed class ArenaLinkTests : QaTestBase
    {
        [UnityTest]
        public IEnumerator Every_match_link_is_set()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                AssertLinks(Arena.Match, "config", "vanguardSpawn", "syndicateSpawn", "playerHealth");
                AssertLinks(Arena.Squad, "config", "match", "graph", "switcher", "playerHealth", "botPrefab");
                AssertLinks(Arena.Find("PveDirector"), "config", "match", "squad", "guardianPrefab", "trooperPrefab", "bossPrefab", "shellMaterial");
                AssertLinks(Arena.Find("DominationHUD"), "match");
                AssertLinks(Arena.Find("PveHud"), "director");
                AssertLinks(Arena.Health, "heroSpawnPoint", "characterSwitcher");

                AssertList(Arena.Match, "heroes");
                AssertList(Arena.Squad, "characters");
                Assert.That(Arena.Squad.Get<Array>("characters").Length, Is.EqualTo(10), "Characters in the squad setup.");
            }
        }

        [UnityTest]
        public IEnumerator Caches_A_B_and_C_are_linked()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                Assert.That(Arena.Caches.Select(cache => cache.Get<string>("Letter")), Is.EqualTo(new[] { "A", "B", "C" }));
                Assert.That(Arena.FindAll("FluxCoreCache").Count, Is.EqualTo(3), "Caches in the scene.");
                foreach (Component cache in Arena.Caches)
                {
                    AssertLinks(cache, "config");
                }
            }
        }

        [UnityTest]
        public IEnumerator Each_base_has_five_spawn_points()
        {
            return Run(Body());

            IEnumerator Body()
            {
                yield return Load();
                foreach (string zone in new[] { "vanguardSpawn", "syndicateSpawn" })
                {
                    Component spawn = Arena.Match.Get<Component>(zone);
                    AssertList(spawn, "spawnPoints");
                    Assert.That(spawn.Get<int>("SpawnPointCount"), Is.EqualTo(5), zone);
                }

                Assert.That(Arena.Match.Get<Component>("vanguardSpawn").Text("Team"), Is.EqualTo("Vanguard"));
                Assert.That(Arena.Match.Get<Component>("syndicateSpawn").Text("Team"), Is.EqualTo("Syndicate"));
            }
        }

        static void AssertLinks(Component owner, params string[] links)
        {
            foreach (string link in links)
            {
                // Compared as a Unity object, so a deleted asset counts as missing too.
                Assert.That(owner.Get<Object>(link) != null, Is.True, owner.name + " is missing its " + link + " link. Run MetalShift > Build Domination Arena.");
            }
        }

        static void AssertList(Component owner, string list)
        {
            Object[] items = owner.Get<Array>(list).Cast<Object>().ToArray();
            Assert.That(items, Is.Not.Empty, owner.name + " has an empty " + list + " list.");
            Assert.That(items.All(item => item != null), Is.True, owner.name + " has an empty slot in " + list + ".");
        }
    }
}
