using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>Checks every link a 5v5 match needs in a built arena. Logs one error for each thing that is missing.</summary>
    static class DominationArenaCheck
    {
        const string FlightConfigPath = "Assets/_Project/Data/Characters/Kestrel_FlightConfig.asset";

        static int errors;

        /// <summary>Returns how many problems were found.</summary>
        public static int Run(Scene scene)
        {
            errors = 0;
            Check<DominationMatchController>(scene, 1, "config", "caches", "vanguardSpawn", "syndicateSpawn", "playerHealth", "heroes");
            Check<FluxCoreCache>(scene, DominationArenaLayout.CachePositions.Length, "config");
            Check<TeamSpawnZone>(scene, 2, "spawnPoints");
            Check<PlayerHealth>(scene, 1, "heroSpawnPoint", "characterSwitcher");
            Check<DominationHUD>(scene, 1, "match");
            Check<CameraSeeThrough>(scene, DominationArenaLayout.BuildCover().FindAll(piece => piece.kind == GreyboxKind.Bridge).Count, "fadedMaterial");
            CheckLaneWalls();
            List<SquadMatchSetup> setups = Check<SquadMatchSetup>(scene, 1, "config", "match", "graph", "switcher", "playerHealth", "botPrefab", "roster");
            if (setups.Count > 0)
            {
                var setup = new SerializedObject(setups[0]);
                CheckCharacters(setup.FindProperty("characters"));
                CheckRoster(setup.FindProperty("roster").objectReferenceValue as RosterVisualConfig);
                var squadConfig = setup.FindProperty("config").objectReferenceValue as SquadMatchConfig;
                if (squadConfig != null && squadConfig.roles == null)
                {
                    Report("SquadMatchConfig has no Squad Role Config. Link " + DominationArenaBuilder.SquadFolder + "SquadRoleConfig.asset in its Roles field.");
                }
            }

            List<PveDirector> directors = Check<PveDirector>(scene, 1, "config", "match", "squad", "guardianPrefab", "trooperPrefab", "bossPrefab", "shellMaterial");
            Check<PveHud>(scene, 1, "director");
            if (directors.Count > 0)
            {
                CheckPve(new SerializedObject(directors[0]));
            }

            List<ThirdPersonCameraRig> rigs = Check<ThirdPersonCameraRig>(scene, 1);
            if (rigs.Count > 0 && (new SerializedObject(rigs[0]).FindProperty("collisionMask").intValue & (1 << DominationArenaBuilder.PveLayer)) != 0)
            {
                Report("the camera would stop at PvE units. Build the arena again.");
            }

            return errors;
        }

        static void CheckPve(SerializedObject director)
        {
            string[] prefabs = { "guardianPrefab", "trooperPrefab", "bossPrefab" };
            for (int i = 0; i < prefabs.Length; i++)
            {
                var unit = director.FindProperty(prefabs[i]).objectReferenceValue as PveUnit;
                if (unit != null && unit.gameObject.layer != DominationArenaBuilder.PveLayer)
                {
                    Report(unit.name + " is not on the Ignore Raycast layer, so the camera would stop at it.");
                }
            }

            var config = director.FindProperty("config").objectReferenceValue as PveConfig;
            if (config != null && config.guardianLeash < config.guardianAggro)
            {
                Report("Guardian Leash is shorter than Guardian Aggro in PveConfig, so Guardians would drop targets right away.");
            }
        }

        /// <summary>The lanes only work if no flyer can climb over their walls.</summary>
        static void CheckLaneWalls()
        {
            var flight = AssetDatabase.LoadAssetAtPath<AirFlightConfig>(FlightConfigPath);
            if (flight == null)
            {
                Report(FlightConfigPath + " is missing.");
            }
            else if (DominationArenaLayout.LaneWallHeight < Mathf.Max(flight.softCeiling, flight.hardCeiling) + 1f)
            {
                Report("the lane walls are too low for the flight ceiling in " + FlightConfigPath + ". Raise LaneWallHeight in DominationArenaLayout.cs.");
            }
        }

        static List<T> Check<T>(Scene scene, int expected, params string[] links) where T : Component
        {
            var found = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                found.AddRange(roots[i].GetComponentsInChildren<T>(true));
            }

            if (found.Count != expected)
            {
                Report("the scene has " + found.Count + " " + typeof(T).Name + " instead of " + expected + ".");
            }

            for (int i = 0; i < found.Count; i++)
            {
                var target = new SerializedObject(found[i]);
                for (int k = 0; k < links.Length; k++)
                {
                    CheckLink(found[i], links[k], target.FindProperty(links[k]));
                }
            }

            return found;
        }

        static void CheckLink(Component owner, string link, SerializedProperty property)
        {
            string label = owner.name + " (" + owner.GetType().Name + ")";
            if (property == null)
            {
                Report(label + " has no field called '" + link + "'.");
                return;
            }

            if (!property.isArray)
            {
                if (property.objectReferenceValue == null)
                {
                    Report(label + " is missing its '" + link + "' link.");
                }

                return;
            }

            if (property.arraySize == 0)
            {
                Report(label + " has an empty '" + link + "' list.");
            }

            for (int i = 0; i < property.arraySize; i++)
            {
                if (property.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    Report(label + " is missing item " + i + " of '" + link + "'.");
                }
            }
        }

        static void CheckRoster(RosterVisualConfig roster)
        {
            var problems = new List<string>();
            if (roster != null)
            {
                RosterModelTool.FindProblems(roster, problems);
            }

            for (int i = 0; i < problems.Count; i++)
            {
                Report(problems[i]);
            }
        }

        static void CheckCharacters(SerializedProperty list)
        {
            string[] names = DominationArenaBuilder.SquadNames;
            for (int i = 0; i < names.Length; i++)
            {
                var character = list != null && i < list.arraySize ? list.GetArrayElementAtIndex(i).objectReferenceValue as SquadCharacterConfig : null;
                if (character == null)
                {
                    Report("character " + names[i] + " is missing. Expected " + DominationArenaBuilder.SquadFolder + "Squad_" + names[i] + ".asset.");
                    continue;
                }

                if (character.robotWeapon == null)
                {
                    Report(names[i] + " is missing its robot weapon.");
                }

                if (character.altWeapon == null)
                {
                    Report(names[i] + " is missing its alt-mode weapon.");
                }

                for (int k = 0; k < character.materials.Length; k++)
                {
                    if (character.materials[k] == null)
                    {
                        Report(names[i] + " is missing material " + k + ".");
                    }
                }
            }
        }

        static void Report(string message)
        {
            errors++;
            Debug.LogError("Domination check: " + message);
        }
    }
}
