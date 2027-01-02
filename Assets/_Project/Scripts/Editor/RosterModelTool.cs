using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>
    /// Fills empty model and character links in RosterVisualConfig and checks the whole roster. Build Domination Arena
    /// does this too; the menu is for checking models without rebuilding. Links and numbers already set are left alone.
    /// </summary>
    public static class RosterModelTool
    {
        public const string ConfigPath = "Assets/_Project/Data/Roster/RosterVisualConfig.asset";
        const string ShaderName = "MetalShift/Roster Cel";
        const float SizeTolerance = 0.02f;

        /// <summary>Flicker's files use the project name of the model.</summary>
        static readonly string[] FlickerFiles = { "FoxScout/FoxScout_Robot", "FoxScout/FoxScout_Car" };

        [MenuItem("MetalShift/Apply Roster Models")]
        public static void ApplyFromMenu()
        {
            if (PlayModeGuard.Blocks())
            {
                return;
            }

            var config = AssetDatabase.LoadAssetAtPath<RosterVisualConfig>(ConfigPath);
            var problems = new List<string>();
            if (config == null)
            {
                problems.Add(ConfigPath + " is missing. Run MetalShift > Build Domination Arena.");
            }
            else
            {
                FillLinks(config);
                AssetDatabase.SaveAssets();
                FindProblems(config, problems);
            }

            for (int i = 0; i < problems.Count; i++)
            {
                Debug.LogError("Roster: " + problems[i]);
            }

            EditorUtility.DisplayDialog("Roster Models", problems.Count == 0
                ? "All roster models are linked. Characters without a model yet keep their greybox body and say PLACEHOLDER."
                : "Some roster links are missing. Check the red messages in the Console.", "OK");
        }

        /// <summary>Adds missing characters and models by file name. A model that arrives later is picked up the same way.</summary>
        internal static void FillLinks(RosterVisualConfig config)
        {
            var target = new SerializedObject(config);
            SerializedProperty list = target.FindProperty("entries");
            for (int i = 0; i < DominationArenaBuilder.SquadNames.Length; i++)
            {
                string name = DominationArenaBuilder.SquadNames[i];
                var character = AssetDatabase.LoadAssetAtPath<SquadCharacterConfig>(DominationArenaBuilder.SquadFolder + "Squad_" + name + ".asset");
                if (character == null)
                {
                    continue;
                }

                SerializedProperty entry = Find(list, character);
                if (entry == null)
                {
                    list.InsertArrayElementAtIndex(list.arraySize);
                    entry = list.GetArrayElementAtIndex(list.arraySize - 1);
                    ResetEntry(entry, character);
                }

                bool flicker = name == "Flicker";
                FillModel(entry.FindPropertyRelative("robotModel"), flicker ? FlickerFiles[0] : name + "/" + name + "_Robot");
                FillModel(entry.FindPropertyRelative("altModel"), flicker ? FlickerFiles[1] : name + "/" + name + "_Alt");
            }

            if (target.ApplyModifiedPropertiesWithoutUndo())
            {
                EditorUtility.SetDirty(config);
            }
        }

        static SerializedProperty Find(SerializedProperty list, SquadCharacterConfig character)
        {
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("character").objectReferenceValue == character)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>A new list element starts as a copy of the last one, so everything is set.</summary>
        static void ResetEntry(SerializedProperty entry, SquadCharacterConfig character)
        {
            entry.FindPropertyRelative("character").objectReferenceValue = character;
            entry.FindPropertyRelative("altModeName").stringValue = "Alt-mode";
            entry.FindPropertyRelative("robotModel").objectReferenceValue = null;
            entry.FindPropertyRelative("altModel").objectReferenceValue = null;
            entry.FindPropertyRelative("robotHeight").floatValue = character.robotHeight;
            entry.FindPropertyRelative("altScale").floatValue = 1f;
            string[] names = { "robotGun", "robotBeam", "altGunLeft", "altGunRight", "altBeam" };
            for (int i = 0; i < names.Length; i++)
            {
                entry.FindPropertyRelative(names[i]).stringValue = string.Empty;
            }

            entry.FindPropertyRelative("keepHeroTuning").boolValue = character.displayName == "Torque" || character.displayName == "Kestrel";
            entry.FindPropertyRelative("playerDamageScale").floatValue = 1f;
            ClearGun(entry.FindPropertyRelative("playerRobotGun"));
            ClearGun(entry.FindPropertyRelative("playerAltGun"));
        }

        /// <summary>A new list entry starts as a copy of the last one, so its gun values are set back to "same as the bots".</summary>
        static void ClearGun(SerializedProperty gun)
        {
            string[] values = { "damage", "fireRate", "reloadTime", "range", "spread", "maxSpread" };
            for (int i = 0; i < values.Length; i++)
            {
                gun.FindPropertyRelative(values[i]).floatValue = 0f;
            }

            gun.FindPropertyRelative("magazineSize").intValue = 0;
        }

        static void FillModel(SerializedProperty link, string file)
        {
            if (link.objectReferenceValue == null)
            {
                link.objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(RosterModelImporter.ModelFolder + file + ".fbx");
            }
        }

        internal static void FindProblems(RosterVisualConfig config, List<string> problems)
        {
            if (Shader.Find(ShaderName) == null)
            {
                problems.Add("the shader " + ShaderName + " is missing.");
            }

            if (RosterLoadout.MeleeConfigField == null)
            {
                problems.Add("RobotMeleeController no longer has a 'config' field, so the player would use the base melee settings. Update RosterLoadout.cs.");
            }

            if (config.tankVehicle == null || config.tankShield == null)
            {
                problems.Add("RosterVisualConfig has no Tank Vehicle or Tank Shield link. Use Tank_VehicleConfig and TankShieldConfig.");
            }

            for (int i = 0; i < DominationArenaBuilder.SquadNames.Length; i++)
            {
                string name = DominationArenaBuilder.SquadNames[i];
                RosterEntry entry = System.Array.Find(config.entries, item => item.character != null && item.character.displayName == name);
                if (entry == null)
                {
                    problems.Add(name + " has no entry in " + ConfigPath + ".");
                    continue;
                }

                if (entry.character.melee == null)
                {
                    problems.Add(name + " is missing its melee settings.");
                }

                if (Mathf.Abs(entry.robotHeight - entry.character.robotHeight) > entry.robotHeight * SizeTolerance)
                {
                    problems.Add(name + " is " + entry.robotHeight + " m tall in RosterVisualConfig but " + entry.character.robotHeight + " m in its Squad asset. Bots would not match their collider.");
                }

                CheckModel(name, entry.robotModel, problems, entry.robotGun, entry.robotBeam);
                CheckModel(name, entry.altModel, problems, entry.altGunLeft, entry.altGunRight, entry.altBeam);
            }
        }

        static void CheckModel(string name, GameObject model, List<string> problems, params string[] parts)
        {
            if (model == null)
            {
                return;
            }

            Transform[] all = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrEmpty(parts[i]) && !System.Array.Exists(all, part => part.name == parts[i]))
                {
                    problems.Add(name + ": " + model.name + " has no part called '" + parts[i] + "'.");
                }
            }

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                foreach (Material material in renderers[i].sharedMaterials)
                {
                    if (material == null || material.shader.name != ShaderName)
                    {
                        problems.Add(name + ": " + model.name + " does not use the shared roster materials. Right-click the model and choose Reimport.");
                        return;
                    }
                }
            }
        }
    }
}
