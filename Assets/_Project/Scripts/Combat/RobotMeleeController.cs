using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Pop-out arm melee for Robot Mode: short lunge, forgiving forward + downward hitbox, local hitstop.
    /// Pressing Melee in alt-mode or mid-transform cancels into Robot Mode and swings on the same frame.
    /// Runs after CharacterFormController (40) and before BasicLocomotion (60) so the lunge starts at once.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class RobotMeleeController : MonoBehaviour
    {
        const int MaxOverlaps = 48;
        const float HitboxBackPadding = 0.4f;

        static readonly Quaternion ArmForward = Quaternion.Euler(-90f, 0f, 0f);

        [SerializeField] MeleeConfig config = null;
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] CharacterFormController form = null;
        [SerializeField] BasicLocomotion locomotion = null;
        [SerializeField] RobotWeaponController weapon = null;
        [SerializeField] LayerMask hitMask = ~0;

        readonly HashSet<IDamageableTarget> struckThisSwing = new HashSet<IDamageableTarget>();
        readonly Collider[] overlaps = new Collider[MaxOverlaps];
        readonly RaycastHit[] sightHits = new RaycastHit[MaxOverlaps];

        MeleeConfig runtimeConfig;
        bool swinging;
        float swingTime;
        float hitstopTimer;
        float bufferTimer;
        Transform pivot;
        Transform popOut;
        TrailRenderer trail;
        Material popOutMaterial;
        Transform arm;
        Renderer gunRenderer;
        Vector3 armRestPosition;
        Quaternion armRestRotation;

        public MeleeConfig Config => config != null ? config : runtimeConfig;
        public bool IsSwinging => swinging;

        void Awake()
        {
            if (input == null)
            {
                input = GetComponent<PlayerInputRouter>();
            }

            if (form == null)
            {
                form = GetComponent<CharacterFormController>();
            }

            if (locomotion == null)
            {
                locomotion = GetComponent<BasicLocomotion>();
            }

            if (weapon == null)
            {
                weapon = GetComponent<RobotWeaponController>();
            }

            if (config == null)
            {
                Debug.LogWarning("RobotMeleeController has no MeleeConfig; using default melee tuning.", this);
                runtimeConfig = ScriptableObject.CreateInstance<MeleeConfig>();
            }

            BuildPopOut();
        }

        void OnEnable()
        {
            if (form != null)
            {
                form.FormChanged += OnFormChanged;
            }
        }

        void OnDisable()
        {
            if (form != null)
            {
                form.FormChanged -= OnFormChanged;
            }

            CancelSwing();
        }

        void OnDestroy()
        {
            if (popOutMaterial != null)
            {
                Destroy(popOutMaterial);
            }
        }

        void Update()
        {
            if (input == null || form == null)
            {
                return;
            }

            if (GamePauseState.IsPaused)
            {
                bufferTimer = 0f;
                return;
            }

            if (!input.GameplayEnabled || (weapon != null && !weapon.CombatEnabled))
            {
                CancelSwing();
                return;
            }

            bufferTimer = input.MeleePressedThisFrame
                ? Mathf.Max(Config.inputBufferTime, 0.01f)
                : Mathf.Max(0f, bufferTimer - Time.deltaTime);

            if (swinging)
            {
                TickSwing();
            }

            if (!swinging && bufferTimer > 0f)
            {
                form.CancelIntoRobot();
                StartSwing();
            }
        }

        /// <summary>Drops the current swing and any queued one. Safe to call at any time.</summary>
        public void CancelSwing()
        {
            bufferTimer = 0f;
            if (swinging)
            {
                EndSwing();
            }
        }

        void OnFormChanged(CharacterForm next)
        {
            // Also covers respawn and hero swap, which both force Robot Mode through this event.
            CancelSwing();
        }

        void StartSwing()
        {
            bufferTimer = 0f;
            swinging = true;
            swingTime = 0f;
            hitstopTimer = 0f;
            struckThisSwing.Clear();

            Vector3 aim = AimForward();
            transform.rotation = Quaternion.LookRotation(aim, Vector3.up);
            StartLunge(aim);

            if (arm != null)
            {
                armRestPosition = arm.localPosition;
                armRestRotation = arm.localRotation;
            }

            if (gunRenderer != null)
            {
                gunRenderer.enabled = false;
            }

            pivot.gameObject.SetActive(true);
            ApplyPose();
            trail.Clear();
        }

        void EndSwing()
        {
            swinging = false;
            hitstopTimer = 0f;
            struckThisSwing.Clear();
            if (locomotion != null)
            {
                locomotion.ClearLunge();
            }

            if (arm != null)
            {
                arm.localPosition = armRestPosition;
                arm.localRotation = armRestRotation;
            }

            if (gunRenderer != null)
            {
                gunRenderer.enabled = true;
            }

            if (pivot != null)
            {
                trail.emitting = false;
                pivot.gameObject.SetActive(false);
            }
        }

        void TickSwing()
        {
            if (hitstopTimer > 0f)
            {
                hitstopTimer -= Time.deltaTime;
                return;
            }

            float previous = swingTime;
            swingTime += Time.deltaTime;

            // Interval test, so a slow frame can never step over the whole active window.
            float activeStart = Config.windupTime;
            float activeEnd = activeStart + Config.activeTime;
            if (swingTime >= activeStart && previous <= activeEnd)
            {
                StrikeTargets();
            }

            if (swingTime >= Config.TotalTime)
            {
                EndSwing();
                return;
            }

            ApplyPose();
        }

        void StrikeTargets()
        {
            Vector3 aim = AimForward();
            float length = Config.reach + HitboxBackPadding;
            float height = Config.heightAboveFeet + Config.depthBelowFeet;
            Vector3 center = transform.position
                + aim * (length * 0.5f - HitboxBackPadding)
                + Vector3.up * ((Config.heightAboveFeet - Config.depthBelowFeet) * 0.5f);
            Vector3 halfExtents = new Vector3(Config.width, height, length) * 0.5f;

            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlaps, Quaternion.LookRotation(aim, Vector3.up), hitMask, QueryTriggerInteraction.Ignore);
            bool landed = false;
            for (int i = 0; i < count; i++)
            {
                IDamageableTarget target = overlaps[i].GetComponentInParent<IDamageableTarget>();
                if (target == null || !target.IsAlive || struckThisSwing.Contains(target) || !HasClearPath(target))
                {
                    continue;
                }

                struckThisSwing.Add(target);
                landed |= target.ApplyDamage(Config.damage);
            }

            if (!landed)
            {
                return;
            }

            hitstopTimer = Config.hitstopTime;
            if (locomotion != null)
            {
                locomotion.ClearLunge();
            }

            if (weapon != null)
            {
                weapon.KickCamera(Config.cameraKickPitch, Config.cameraKickYaw);
            }
        }

        /// <summary>Blocks hits through walls. Tries chest and head height so low cover stays forgiving.</summary>
        bool HasClearPath(IDamageableTarget target)
        {
            return IsPathClear(transform.position + Vector3.up * 1.8f, target.AimPoint)
                || IsPathClear(transform.position + Vector3.up * 3.6f, target.AimPoint);
        }

        bool IsPathClear(Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            float distance = offset.magnitude;
            if (distance < 0.01f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(from, offset / distance, sightHits, distance, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = sightHits[i].transform;
                if (hit.IsChildOf(transform) || hit.GetComponentInParent<IDamageableTarget>() != null)
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        void StartLunge(Vector3 aim)
        {
            if (locomotion == null)
            {
                return;
            }

            Vector3 direction = aim;
            float distance = Config.lungeDistance;
            if (TryFindLungeTarget(aim, out Vector3 toTarget))
            {
                float gap = toTarget.magnitude;
                direction = toTarget / gap;
                distance = Mathf.Clamp(gap - Config.lungeStopDistance, 0f, distance);
            }

            float duration = Mathf.Max(0.02f, Config.lungeDuration);
            locomotion.StartLunge(direction * (distance / duration), duration);
        }

        bool TryFindLungeTarget(Vector3 aim, out Vector3 toTarget)
        {
            toTarget = Vector3.zero;
            if (Config.lungeAssistAngle <= 0f || Config.lungeAssistRange <= 0f)
            {
                return false;
            }

            float nearest = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 1.5f, Config.lungeAssistRange, overlaps, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageableTarget target = overlaps[i].GetComponentInParent<IDamageableTarget>();
                if (target == null || !target.IsAlive)
                {
                    continue;
                }

                Vector3 planar = target.AimPoint - transform.position;
                planar.y = 0f;
                float distance = planar.magnitude;
                if (distance < 0.05f || distance >= nearest || Vector3.Angle(aim, planar) > Config.lungeAssistAngle || !HasClearPath(target))
                {
                    continue;
                }

                nearest = distance;
                toTarget = planar;
            }

            return nearest < float.MaxValue;
        }

        Vector3 AimForward()
        {
            Camera cam = Camera.main;
            Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = transform.forward;
                forward.y = 0f;
            }

            return forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
        }

        void ApplyPose()
        {
            float activeEnd = Config.windupTime + Config.activeTime;
            float extend;
            float sweep;
            if (swingTime < Config.windupTime)
            {
                extend = swingTime / Config.windupTime;
                sweep = 0f;
            }
            else if (swingTime < activeEnd)
            {
                extend = 1f;
                sweep = (swingTime - Config.windupTime) / Config.activeTime;
            }
            else
            {
                extend = Config.recoveryTime <= 0f ? 0f : 1f - Mathf.Clamp01((swingTime - activeEnd) / Config.recoveryTime);
                sweep = 1f;
            }

            Vector2 angles = Vector2.Lerp(Config.swingStart, Config.swingEnd, Mathf.SmoothStep(0f, 1f, sweep));
            Quaternion swing = Quaternion.Euler(angles.x, angles.y, 0f);
            pivot.localRotation = swing;

            float armLength = 0f;
            if (arm != null)
            {
                armLength = arm.localScale.y;
                Quaternion raise = Quaternion.Slerp(Quaternion.identity, swing * ArmForward, extend);
                arm.localPosition = pivot.localPosition + raise * (armRestPosition - pivot.localPosition);
                arm.localRotation = raise * armRestRotation;
            }

            Vector3 size = Config.popOutSize;
            size.z = Mathf.Max(0.01f, size.z * extend);
            popOut.localScale = size;
            popOut.localPosition = new Vector3(0f, 0f, armLength + size.z * 0.5f);
            trail.transform.localPosition = new Vector3(0f, 0f, armLength + size.z);
            trail.emitting = swingTime >= Config.windupTime && swingTime < activeEnd;
        }

        void BuildPopOut()
        {
            arm = transform.Find("Arm_R");
            Transform gun = transform.Find("Weapon_R");
            gunRenderer = gun != null ? gun.GetComponent<Renderer>() : null;

            pivot = new GameObject("MeleePopOut").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = arm != null
                ? arm.localPosition + Vector3.up * (arm.localScale.y * 0.5f)
                : new Vector3(1f, 2.9f, 0f);

            popOutMaterial = RobotWeaponController.CreateUnlitMaterial(Config.color);

            GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "Blade";
            Collider bladeCollider = blade.GetComponent<Collider>();
            bladeCollider.enabled = false;
            Destroy(bladeCollider);
            Renderer bladeRenderer = blade.GetComponent<Renderer>();
            bladeRenderer.sharedMaterial = popOutMaterial;
            bladeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            popOut = blade.transform;
            popOut.SetParent(pivot, false);

            var trailObject = new GameObject("SwingArc");
            trailObject.transform.SetParent(pivot, false);
            trail = trailObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = popOutMaterial;
            trail.time = 0.12f;
            trail.minVertexDistance = 0.05f;
            trail.startWidth = Mathf.Max(0.12f, Config.popOutSize.x * 1.4f);
            trail.endWidth = 0f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            pivot.gameObject.SetActive(false);
        }
    }
}
