using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Ensures health, combat HUD, hero spawn, and the four courtyard AI bots exist when Play starts.
    /// Safe if the scene was rebuilt or opened from an older sandbox layout.
    /// </summary>
    public sealed class CombatSandboxBootstrap : MonoBehaviour
    {
        [SerializeField] EnemyBotConfig config = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureCombatSandbox()
        {
            if (GameObject.Find("Player_Torque_Greybox") == null)
            {
                return;
            }

            // Domination scenes are fully wired by their own builder and must not get the sandbox bots.
            if (FindAnyObjectByType<CombatSandboxBootstrap>() != null || FindAnyObjectByType<DominationMatchController>() != null)
            {
                return;
            }

            var host = new GameObject("CombatSandboxBootstrap");
            host.AddComponent<CombatSandboxBootstrap>();
        }

        void Awake()
        {
            EnsureSpawnPoint();
            EnsureHealth();
            EnsureHud();
            EnsureBots();
        }

        void EnsureSpawnPoint()
        {
            if (GameObject.Find("HeroSpawnPoint") != null)
            {
                return;
            }

            var spawn = new GameObject("HeroSpawnPoint");
            spawn.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);
        }

        void EnsureHealth()
        {
            if (FindAnyObjectByType<PlayerHealth>() != null)
            {
                return;
            }

            var host = new GameObject("PlayerHealth");
            host.AddComponent<PlayerHealth>();
        }

        void EnsureHud()
        {
            if (FindAnyObjectByType<CombatStatusHUD>() != null)
            {
                return;
            }

            var host = new GameObject("CombatStatusHUD");
            host.AddComponent<CombatStatusHUD>();
        }

        void EnsureBots()
        {
            if (FindAnyObjectByType<EnemyBotController>() != null)
            {
                return;
            }

            EnemyBotConfig botConfig = config;
            if (botConfig == null)
            {
                botConfig = ScriptableObject.CreateInstance<EnemyBotConfig>();
                botConfig.name = "EnemyBotConfig_Runtime";
            }

            SpawnBot("EnemyBot_Trooper_NorthWest", EnemyBotRole.GroundTrooper, new Vector3(-12f, 0.05f, 17.5f), botConfig);
            SpawnBot("EnemyBot_Trooper_NorthEast", EnemyBotRole.GroundTrooper, new Vector3(12.5f, 0.05f, 16.5f), botConfig);
            SpawnBot("EnemyBot_Trooper_SouthWest", EnemyBotRole.GroundTrooper, new Vector3(-13.5f, 0.05f, -11.5f), botConfig);
            SpawnBot("EnemyBot_AirSkirmisher", EnemyBotRole.AirSkirmisher, new Vector3(1.5f, 6.5f, 8.5f), botConfig);
        }

        static void SpawnBot(string name, EnemyBotRole role, Vector3 position, EnemyBotConfig config)
        {
            EnemyBotFactory.Create(name, role, position, config, EnemyBotFactory.DefaultPatrol(role, position));
        }
    }
}
