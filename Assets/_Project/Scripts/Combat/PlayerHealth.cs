using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Shared hero health pool for Torque and Kestrel. Survives character swap,
    /// regenerates out of combat, and runs a clean timed respawn at the Hero Spawn Point.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class PlayerHealth : MonoBehaviour
    {
        public static PlayerHealth Instance { get; private set; }

        [SerializeField] float maxHealth = 210f;
        [SerializeField] float regenDelay = 4f;
        [SerializeField] float regenPerSecond = 18f;
        [SerializeField] float respawnDelay = 3f;
        [SerializeField] Transform heroSpawnPoint = null;
        [SerializeField] SandboxCharacterSwitcher characterSwitcher = null;

        float health;
        float timeSinceDamage;
        float respawnTimer;
        bool respawning;
        int lastCountdown = -1;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => health;
        public float HealthNormalized => maxHealth <= 0f ? 0f : Mathf.Clamp01(health / maxHealth);
        public bool IsRespawning => respawning;
        public bool IsAlive => !respawning && health > 0f;
        public float RespawnRemaining => respawning ? Mathf.Max(0f, respawnTimer) : 0f;
        public int RespawnCountdown => respawning ? Mathf.Max(1, Mathf.CeilToInt(respawnTimer)) : 0;

        /// <summary>Optional: picks a free spawn point for each respawn. The sandbox leaves it empty.</summary>
        public Func<Transform> SpawnPointChooser { get; set; }

        public event Action<float> Damaged;
        public event Action HealthChanged;
        public event Action RespawnStarted;
        public event Action Respawned;

        void Awake()
        {
            Instance = this;
            health = maxHealth;
            timeSinceDamage = regenDelay;
            ResolveRefs();
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        void Update()
        {
            if (GamePauseState.IsMatchOver)
            {
                return;
            }

            if (respawning)
            {
                TickRespawn();
                return;
            }

            timeSinceDamage += Time.deltaTime;
            if (timeSinceDamage >= regenDelay && health < maxHealth)
            {
                health = Mathf.Min(maxHealth, health + regenPerSecond * Time.deltaTime);
                HealthChanged?.Invoke();
            }
        }

        public bool ApplyDamage(float amount, Vector3 hitPoint)
        {
            if (respawning || amount <= 0f || health <= 0f || GamePauseState.IsMatchOver)
            {
                return false;
            }

            health = Mathf.Max(0f, health - amount);
            timeSinceDamage = 0f;
            Damaged?.Invoke(amount);
            HealthChanged?.Invoke();
            _ = hitPoint;

            if (health <= 0f)
            {
                BeginRespawn();
            }

            return true;
        }

        /// <summary>Healing from a teammate. Never above the maximum, and never brings back a knocked-out hero.</summary>
        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f || health >= maxHealth || GamePauseState.IsMatchOver)
            {
                return;
            }

            health = Mathf.Min(maxHealth, health + amount);
            HealthChanged?.Invoke();
        }

        /// <summary>Match override for where and how fast heroes come back. The sandbox keeps its own values.</summary>
        public void SetTeamSpawn(Transform spawnPoint, float delay)
        {
            heroSpawnPoint = spawnPoint;
            respawnDelay = delay;
        }

        /// <summary>Health of the character being played. Starts full. The sandbox keeps its own value.</summary>
        public void SetMaxHealth(float amount)
        {
            maxHealth = Mathf.Max(1f, amount);
            RestoreFull();
        }

        /// <summary>Delay for the next knockout. A respawn that is already running keeps the one it started with.</summary>
        public void SetRespawnDelay(float delay)
        {
            respawnDelay = delay;
        }

        public void RestoreFull()
        {
            health = maxHealth;
            timeSinceDamage = regenDelay;
            respawning = false;
            respawnTimer = 0f;
            HealthChanged?.Invoke();
        }

        void BeginRespawn()
        {
            respawning = true;
            respawnTimer = respawnDelay;
            lastCountdown = -1;
            SetPlayersLocked(true);
            RespawnStarted?.Invoke();
        }

        void TickRespawn()
        {
            respawnTimer -= Time.deltaTime;
            int countdown = RespawnCountdown;
            if (countdown != lastCountdown)
            {
                lastCountdown = countdown;
            }

            if (respawnTimer > 0f)
            {
                return;
            }

            FinishRespawn();
        }

        void FinishRespawn()
        {
            ResolveRefs();
            if (SpawnPointChooser != null)
            {
                heroSpawnPoint = SpawnPointChooser();
            }

            Vector3 spawnPosition = ResolveSpawnPosition();
            Quaternion spawnRotation = ResolveSpawnRotation();

            GameObject active = ResolveActivePlayer();
            ResetPlayer(GameObject.Find("Player_Torque_Greybox"), active, spawnPosition, spawnRotation);
            GameObject kestrel = GameObject.Find("Player_Kestrel_Greybox");
            ResetPlayer(kestrel, active, spawnPosition, spawnRotation);

            if (active != null)
            {
                CharacterFormController form = active.GetComponent<CharacterFormController>();
                if (form != null)
                {
                    form.ForceRobotGrounded(spawnPosition, spawnRotation);
                }
                else
                {
                    active.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
                }
            }

            RefillAllMagazines();
            health = maxHealth;
            timeSinceDamage = regenDelay;
            respawning = false;
            respawnTimer = 0f;
            SetPlayersLocked(false);
            HealthChanged?.Invoke();
            Respawned?.Invoke();
        }

        void ResetPlayer(GameObject player, GameObject active, Vector3 spawnPosition, Quaternion spawnRotation)
        {
            if (player == null)
            {
                return;
            }

            bool isActive = player == active;
            CharacterFormController form = player.GetComponent<CharacterFormController>();
            if (form != null)
            {
                form.ForceRobotGrounded(spawnPosition, spawnRotation);
            }
            else
            {
                player.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            }

            if (!isActive)
            {
                player.SetActive(false);
            }
        }

        void SetPlayersLocked(bool locked)
        {
            SetPlayerLocked(GameObject.Find("Player_Torque_Greybox"), locked);
            SetPlayerLocked(GameObject.Find("Player_Kestrel_Greybox"), locked);
            if (characterSwitcher == null)
            {
                characterSwitcher = FindAnyObjectByType<SandboxCharacterSwitcher>();
            }

            if (characterSwitcher != null)
            {
                characterSwitcher.SetSwapLocked(locked);
            }
        }

        static void SetPlayerLocked(GameObject player, bool locked)
        {
            if (player == null)
            {
                return;
            }

            PlayerInputRouter input = player.GetComponent<PlayerInputRouter>();
            if (input != null)
            {
                input.SetGameplayEnabled(!locked);
            }

            RobotWeaponController weapon = player.GetComponent<RobotWeaponController>();
            if (weapon != null)
            {
                weapon.SetCombatEnabled(!locked);
            }

            BasicLocomotion locomotion = player.GetComponent<BasicLocomotion>();
            GroundVehicleController vehicle = player.GetComponent<GroundVehicleController>();
            AirVehicleController air = player.GetComponent<AirVehicleController>();
            CharacterFormController form = player.GetComponent<CharacterFormController>();

            if (locked)
            {
                if (locomotion != null)
                {
                    locomotion.SetSimulationEnabled(false);
                    locomotion.SetPlanarVelocity(Vector3.zero);
                    locomotion.SetVerticalVelocity(0f);
                }

                if (vehicle != null)
                {
                    vehicle.SetSimulationEnabled(false);
                    vehicle.SetPlanarVelocity(Vector3.zero);
                }

                if (air != null)
                {
                    air.SetSimulationEnabled(false);
                    air.SetWorldVelocity(Vector3.zero);
                }
            }
            else if (form != null)
            {
                form.ForceRobotGrounded(player.transform.position, player.transform.rotation);
            }
        }

        static void RefillAllMagazines()
        {
            RobotWeaponController[] weapons = FindObjectsByType<RobotWeaponController>(FindObjectsInactive.Include);
            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i] != null)
                {
                    weapons[i].RefillMagazines();
                }
            }
        }

        GameObject ResolveActivePlayer()
        {
            if (characterSwitcher != null && characterSwitcher.ActivePlayer != null)
            {
                return characterSwitcher.ActivePlayer;
            }

            PlayerInputRouter input = FindAnyObjectByType<PlayerInputRouter>();
            return input != null ? input.gameObject : GameObject.Find("Player_Torque_Greybox");
        }

        Vector3 ResolveSpawnPosition()
        {
            if (heroSpawnPoint != null)
            {
                return heroSpawnPoint.position;
            }

            GameObject marker = GameObject.Find("HeroSpawnPoint");
            if (marker != null)
            {
                return marker.transform.position;
            }

            return new Vector3(0f, 0.05f, 0f);
        }

        Quaternion ResolveSpawnRotation()
        {
            if (heroSpawnPoint != null)
            {
                return heroSpawnPoint.rotation;
            }

            GameObject marker = GameObject.Find("HeroSpawnPoint");
            return marker != null ? marker.transform.rotation : Quaternion.identity;
        }

        void ResolveRefs()
        {
            if (characterSwitcher == null)
            {
                characterSwitcher = FindAnyObjectByType<SandboxCharacterSwitcher>();
            }

            if (heroSpawnPoint == null)
            {
                GameObject marker = GameObject.Find("HeroSpawnPoint");
                if (marker != null)
                {
                    heroSpawnPoint = marker.transform;
                }
            }
        }
    }
}
