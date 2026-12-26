using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Third-person robot blaster: camera-center aim, muzzle convergence, auto fire, reload, tracers, and recoil.
    /// </summary>
    [DefaultExecutionOrder(70)]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class RobotWeaponController : MonoBehaviour
    {
        [SerializeField] WeaponConfig config = null;
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] Transform muzzle = null;
        [SerializeField] Camera aimCamera = null;
        [SerializeField] ThirdPersonCameraRig cameraRig = null;
        [SerializeField] LayerMask hitMask = ~0;
        [SerializeField] Color tracerColor = new Color(1f, 0.82f, 0.28f, 1f);
        [SerializeField] Color muzzleFlashColor = new Color(1f, 0.72f, 0.22f, 1f);

        int ammo;
        float currentSpread;
        float nextFireTime;
        float reloadTimer;
        bool reloading;
        LineRenderer tracer;
        Transform muzzleFlash;
        Renderer muzzleFlashRenderer;
        float tracerTimer;
        float flashTimer;
        Material tracerMaterial;
        Material flashMaterial;
        bool combatEnabled = true;

        public WeaponConfig Config => config;
        public int Ammo => ammo;
        public int MagazineSize => config != null ? config.magazineSize : 0;
        public bool IsReloading => reloading;
        public float ReloadNormalized => config == null || config.reloadTime <= 0f ? 0f : 1f - Mathf.Clamp01(reloadTimer / config.reloadTime);
        public float CurrentSpreadDegrees => currentSpread;
        public bool CombatEnabled => combatEnabled;

        public void SetCombatEnabled(bool enabled)
        {
            combatEnabled = enabled;
            if (!enabled)
            {
                if (tracer != null)
                {
                    tracer.enabled = false;
                }

                if (muzzleFlashRenderer != null)
                {
                    muzzleFlashRenderer.enabled = false;
                }
            }
        }

        public float SpreadNormalized
        {
            get
            {
                if (config == null)
                {
                    return 0f;
                }

                float span = Mathf.Max(0.01f, config.maxSpreadDegrees - config.spreadDegrees);
                return Mathf.Clamp01((currentSpread - config.spreadDegrees) / span);
            }
        }

        void Awake()
        {
            if (input == null)
            {
                input = GetComponent<PlayerInputRouter>();
            }

            if (muzzle == null)
            {
                Transform found = transform.Find("Muzzle");
                muzzle = found != null ? found : transform;
            }

            ammo = config != null ? config.magazineSize : 0;
            currentSpread = config != null ? config.spreadDegrees : 0f;
            BuildPresentation();
        }

        void Start()
        {
            if (aimCamera == null && Camera.main != null)
            {
                aimCamera = Camera.main;
            }

            if (cameraRig == null && aimCamera != null)
            {
                cameraRig = aimCamera.GetComponent<ThirdPersonCameraRig>();
            }
        }

        void LateUpdate()
        {
            if (config == null || input == null)
            {
                return;
            }

            RecoverSpread();
            TickReload();
            TickPresentation();

            if (!combatEnabled)
            {
                return;
            }

            BasicLocomotion locomotion = GetComponent<BasicLocomotion>();
            if (locomotion != null)
            {
                locomotion.AlignToCameraNow();
            }

            if (input.ReloadPressedThisFrame)
            {
                TryStartReload();
            }

            if (reloading)
            {
                return;
            }

            if (ammo <= 0)
            {
                TryStartReload();
                return;
            }

            if (input.PrimaryFireHeld && Time.time >= nextFireTime)
            {
                Fire();
            }
        }

        void Fire()
        {
            nextFireTime = Time.time + (1f / Mathf.Max(0.1f, config.fireRate));
            ammo = Mathf.Max(0, ammo - 1);

            Camera cam = aimCamera != null ? aimCamera : Camera.main;
            Vector3 muzzleOrigin = muzzle != null ? muzzle.position : transform.position + Vector3.up * 2.4f;
            Vector3 aimPoint = muzzleOrigin + transform.forward * config.range;
            Vector3 shotDirection = transform.forward;
            RaycastHit hit = default;
            bool didHit = false;

            if (cam != null)
            {
                Ray cameraRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                shotDirection = ApplySpread(cameraRay.direction, currentSpread);
                didHit = RaycastIgnoringOwner(cameraRay.origin, shotDirection, config.range, out hit);
                aimPoint = didHit ? hit.point : cameraRay.origin + shotDirection * config.range;
            }

            Vector3 tracerEnd = aimPoint;
            Vector3 muzzleToAim = aimPoint - muzzleOrigin;
            if (muzzleToAim.sqrMagnitude > 0.0001f)
            {
                shotDirection = muzzleToAim.normalized;
            }

            if (didHit)
            {
                TargetDummy dummy = hit.collider != null ? hit.collider.GetComponentInParent<TargetDummy>() : null;
                if (dummy != null)
                {
                    dummy.ApplyDamage(config.damage);
                }
            }

            ShowTracer(muzzleOrigin, tracerEnd);
            ShowMuzzleFlash();
            currentSpread = Mathf.Min(config.maxSpreadDegrees, currentSpread + config.spreadIncreasePerShot);

            if (cameraRig != null)
            {
                cameraRig.AddRecoil(config.recoilPitchKick, config.recoilYawJitter);
            }

            if (ammo <= 0)
            {
                TryStartReload();
            }
        }

        void TryStartReload()
        {
            if (config == null || reloading || ammo >= config.magazineSize)
            {
                return;
            }

            reloading = true;
            reloadTimer = config.reloadTime;
        }

        void TickReload()
        {
            if (!reloading)
            {
                return;
            }

            reloadTimer -= Time.deltaTime;
            if (reloadTimer <= 0f)
            {
                ammo = config.magazineSize;
                reloading = false;
                reloadTimer = 0f;
                currentSpread = config.spreadDegrees;
            }
        }

        void RecoverSpread()
        {
            if (config == null)
            {
                return;
            }

            currentSpread = Mathf.MoveTowards(currentSpread, config.spreadDegrees, config.spreadRecoveryRate * Time.deltaTime);
        }

        bool RaycastIgnoringOwner(Vector3 origin, Vector3 direction, float range, out RaycastHit bestHit)
        {
            bestHit = default;
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, range, hitMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }

            return found;
        }

        static Vector3 ApplySpread(Vector3 direction, float spreadDegrees)
        {
            if (spreadDegrees <= 0.001f)
            {
                return direction.normalized;
            }

            Vector2 disk = Random.insideUnitCircle * spreadDegrees;
            Quaternion yaw = Quaternion.AngleAxis(disk.x, Vector3.up);
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            if (right.sqrMagnitude < 0.0001f)
            {
                right = Vector3.right;
            }

            Quaternion pitch = Quaternion.AngleAxis(disk.y, right.normalized);
            return (yaw * pitch * direction).normalized;
        }

        void BuildPresentation()
        {
            var tracerObject = new GameObject("WeaponTracer");
            tracerObject.transform.SetParent(transform, false);
            tracer = tracerObject.AddComponent<LineRenderer>();
            tracer.positionCount = 2;
            tracer.startWidth = 0.045f;
            tracer.endWidth = 0.012f;
            tracer.useWorldSpace = true;
            tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracer.receiveShadows = false;
            tracer.enabled = false;
            tracerMaterial = CreateUnlitMaterial(tracerColor);
            tracer.material = tracerMaterial;
            tracer.startColor = tracerColor;
            tracer.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0.15f);

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Collider flashCollider = flash.GetComponent<Collider>();
            if (flashCollider != null)
            {
                Destroy(flashCollider);
            }

            flash.transform.SetParent(muzzle != null ? muzzle : transform, false);
            flash.transform.localPosition = Vector3.zero;
            flash.transform.localScale = Vector3.one * 0.28f;
            muzzleFlash = flash.transform;
            muzzleFlashRenderer = flash.GetComponent<Renderer>();
            flashMaterial = CreateUnlitMaterial(muzzleFlashColor);
            muzzleFlashRenderer.sharedMaterial = flashMaterial;
            muzzleFlashRenderer.enabled = false;
        }

        void ShowTracer(Vector3 start, Vector3 end)
        {
            if (tracer == null)
            {
                return;
            }

            tracer.enabled = true;
            tracer.SetPosition(0, start);
            tracer.SetPosition(1, end);
            tracerTimer = config.tracerDuration;
        }

        void ShowMuzzleFlash()
        {
            if (muzzleFlashRenderer == null)
            {
                return;
            }

            muzzleFlashRenderer.enabled = true;
            if (muzzleFlash != null)
            {
                muzzleFlash.localScale = Vector3.one * Random.Range(0.22f, 0.34f);
            }

            flashTimer = config.muzzleFlashDuration;
        }

        void TickPresentation()
        {
            if (tracer != null && tracer.enabled)
            {
                tracerTimer -= Time.deltaTime;
                if (tracerTimer <= 0f)
                {
                    tracer.enabled = false;
                }
            }

            if (muzzleFlashRenderer != null && muzzleFlashRenderer.enabled)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                {
                    muzzleFlashRenderer.enabled = false;
                }
            }
        }

        static Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            var material = new Material(shader);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            return material;
        }
    }
}
