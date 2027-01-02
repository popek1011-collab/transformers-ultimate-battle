using UnityEngine;
using UnityEngine.InputSystem;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Live sandbox swap between Torque (Ground / Car) and Kestrel (Air / Recon Jet).
    /// Keyboard 1/2 and Gamepad D-Pad Left/Right. Preserves camera look and grounds flyers on swap.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class SandboxCharacterSwitcher : MonoBehaviour
    {
        [SerializeField] GameObject torquePlayer = null;
        [SerializeField] GameObject kestrelPrefab = null;
        [SerializeField] GameObject kestrelPlayer = null;
        [SerializeField] ThirdPersonCameraRig cameraRig = null;
        [SerializeField] Camera aimCamera = null;
        [SerializeField] ControllerAimAssist aimAssist = null;
        [SerializeField] InputDeviceHud deviceHud = null;
        [SerializeField] CrosshairHUD crosshairHud = null;

        GameObject activePlayer;
        bool kestrelActive;
        bool swapLocked;
        bool heroLocked;

        public GameObject ActivePlayer => activePlayer;
        public bool IsKestrelActive => kestrelActive;
        public bool SwapLocked => swapLocked || heroLocked;

        public void SetSwapLocked(bool locked)
        {
            swapLocked = locked;
        }

        /// <summary>Turns hero swapping off until the arena reloads. Respawning or pausing cannot turn it back on.</summary>
        public void LockHeroForMatch()
        {
            heroLocked = true;
        }

        void Awake()
        {
            ResolveSceneRefs();
            EnsureKestrel();
            ActivateTorque(true);
        }

        void Update()
        {
            if (SwapLocked || GamePauseState.IsPaused)
            {
                return;
            }

            if (WantsTorque())
            {
                SwitchToTorque();
            }
            else if (WantsKestrel())
            {
                SwitchToKestrel();
            }
        }

        public void SwitchToTorque()
        {
            if (!kestrelActive && activePlayer == torquePlayer)
            {
                return;
            }

            SwapTo(torquePlayer, false);
        }

        public void SwitchToKestrel()
        {
            EnsureKestrel();
            if (kestrelActive && activePlayer == kestrelPlayer)
            {
                return;
            }

            SwapTo(kestrelPlayer, true);
        }

        /// <summary>Puts the hero being played at a base, standing in Robot Mode, with the camera looking the same way.</summary>
        public void PlaceHero(Vector3 position, Quaternion rotation)
        {
            if (activePlayer == null || !activePlayer.TryGetComponent(out CharacterFormController form))
            {
                return;
            }

            form.ForceRobotGrounded(position, rotation);
            if (cameraRig != null)
            {
                cameraRig.GetLookAngles(out _, out float pitch);
                cameraRig.SetFollowTarget(activePlayer.transform);
                cameraRig.SetLookAngles(rotation.eulerAngles.y, pitch);
            }
        }

        void SwapTo(GameObject next, bool nextIsKestrel)
        {
            if (next == null)
            {
                return;
            }

            GameObject previous = activePlayer;
            Vector3 position = previous != null ? previous.transform.position : next.transform.position;
            Quaternion rotation = previous != null ? previous.transform.rotation : next.transform.rotation;
            bool wasFlying = IsFlying(previous);
            position = GroundedSwapPosition(position, wasFlying);

            float yaw = 0f;
            float pitch = 22f;
            if (cameraRig != null)
            {
                cameraRig.GetLookAngles(out yaw, out pitch);
            }

            if (previous != null && previous != next)
            {
                previous.SetActive(false);
            }

            next.SetActive(true);
            CharacterFormController form = next.GetComponent<CharacterFormController>();
            if (form != null)
            {
                form.ForceRobotGrounded(position, rotation);
                form.BindCameraRig(cameraRig);
            }
            else
            {
                next.transform.SetPositionAndRotation(position, rotation);
            }

            WireActivePlayer(next);
            activePlayer = next;
            kestrelActive = nextIsKestrel;

            if (cameraRig != null)
            {
                cameraRig.SetFollowTarget(next.transform);
                cameraRig.SetLookAngles(yaw, pitch);
                cameraRig.SetFormFraming(CharacterForm.Robot);
            }
        }

        void ActivateTorque(bool snapCamera)
        {
            EnsureKestrel();
            if (kestrelPlayer != null)
            {
                kestrelPlayer.SetActive(false);
            }

            if (torquePlayer != null)
            {
                torquePlayer.SetActive(true);
                WireActivePlayer(torquePlayer);
                activePlayer = torquePlayer;
                kestrelActive = false;
                if (snapCamera && cameraRig != null)
                {
                    cameraRig.SetFollowTarget(torquePlayer.transform);
                    cameraRig.SetFormFraming(CharacterForm.Robot);
                }
            }
        }

        void EnsureKestrel()
        {
            if (kestrelPlayer != null)
            {
                return;
            }

            GameObject existing = GameObject.Find("Player_Kestrel_Greybox");
            if (existing != null)
            {
                kestrelPlayer = existing;
                return;
            }

            if (kestrelPrefab == null)
            {
                return;
            }

            kestrelPlayer = Instantiate(kestrelPrefab);
            kestrelPlayer.name = "Player_Kestrel_Greybox";
            kestrelPlayer.SetActive(false);
        }

        void WireActivePlayer(GameObject player)
        {
            if (player == null)
            {
                return;
            }

            PlayerInputRouter input = player.GetComponent<PlayerInputRouter>();
            RobotWeaponController weapon = player.GetComponent<RobotWeaponController>();
            BasicLocomotion locomotion = player.GetComponent<BasicLocomotion>();
            GroundVehicleController vehicle = player.GetComponent<GroundVehicleController>();
            AirVehicleController air = player.GetComponent<AirVehicleController>();
            CharacterFormController form = player.GetComponent<CharacterFormController>();

            if (weapon != null)
            {
                weapon.BindCamera(aimCamera, cameraRig);
            }

            if (form != null)
            {
                form.BindCameraRig(cameraRig);
            }

            if (cameraRig != null && input != null)
            {
                cameraRig.SetFollowTarget(player.transform);
            }

            if (locomotion != null && aimCamera != null)
            {
                locomotion.enabled = true;
            }

            _ = vehicle;
            _ = air;
            _ = deviceHud;
            _ = crosshairHud;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureSwitcherExists()
        {
            if (FindAnyObjectByType<SandboxCharacterSwitcher>() != null)
            {
                return;
            }

            if (GameObject.Find("Player_Torque_Greybox") == null)
            {
                return;
            }

            var host = new GameObject("SandboxCharacterSwitcher");
            host.AddComponent<SandboxCharacterSwitcher>();
        }

        void ResolveSceneRefs()
        {
            if (torquePlayer == null)
            {
                GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                if (tagged != null && tagged.name.Contains("Torque"))
                {
                    torquePlayer = tagged;
                }
            }

            if (torquePlayer == null)
            {
                torquePlayer = GameObject.Find("Player_Torque_Greybox");
            }

            if (aimCamera == null)
            {
                aimCamera = Camera.main;
            }

            if (cameraRig == null && aimCamera != null)
            {
                cameraRig = aimCamera.GetComponent<ThirdPersonCameraRig>();
            }

            if (aimAssist == null && aimCamera != null)
            {
                aimAssist = aimCamera.GetComponent<ControllerAimAssist>();
            }

            if (deviceHud == null)
            {
                deviceHud = FindAnyObjectByType<InputDeviceHud>();
            }

            if (crosshairHud == null)
            {
                crosshairHud = FindAnyObjectByType<CrosshairHUD>();
            }
        }

        static bool IsFlying(GameObject player)
        {
            if (player == null)
            {
                return false;
            }

            CharacterFormController form = player.GetComponent<CharacterFormController>();
            if (form != null && form.IsAirVehicle)
            {
                return true;
            }

            return player.transform.position.y > 1.6f;
        }

        static Vector3 GroundedSwapPosition(Vector3 position, bool wasFlying)
        {
            Vector3 origin = position + Vector3.up * 2f;
            float groundY = 0.05f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 48f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null)
                {
                    groundY = hit.point.y + 0.05f;
                }
            }

            if (wasFlying || position.y > groundY + 0.35f)
            {
                return new Vector3(position.x, groundY, position.z);
            }

            return new Vector3(position.x, Mathf.Max(position.y, groundY), position.z);
        }

        static bool WantsTorque()
        {
            if (Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame)
            {
                return true;
            }

            return Gamepad.current != null && Gamepad.current.dpad.left.wasPressedThisFrame;
        }

        static bool WantsKestrel()
        {
            if (Keyboard.current != null && Keyboard.current.digit2Key.wasPressedThisFrame)
            {
                return true;
            }

            return Gamepad.current != null && Gamepad.current.dpad.right.wasPressedThisFrame;
        }
    }
}
