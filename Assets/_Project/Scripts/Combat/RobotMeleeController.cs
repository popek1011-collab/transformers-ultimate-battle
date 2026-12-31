using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Pop-out arm melee for Robot Mode: three-hit combo, tracked lunge, and a hit area that sweeps with the arm.
    /// Pressing Melee in alt-mode or mid-transform cancels into Robot Mode and swings on the same frame.
    /// Runs after CharacterFormController (40) and before BasicLocomotion (60) so the lunge starts at once.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class RobotMeleeController : MonoBehaviour
    {
        const int MaxOverlaps = 48;
        const float SweepStepDegrees = 15f;
        const float CrosshairDegrees = 7f;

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
        readonly RaycastHit[] sweepHits = new RaycastHit[MaxOverlaps];

        MeleeConfig runtimeConfig;
        bool swinging;
        float swingTime;
        float hitstopTimer;
        float bufferTimer;
        int comboIndex;
        float comboTimer;
        bool impactPlayed;
        IDamageableTarget lungeTarget;
        Vector3 swingAim;
        Vector3 swingForward;
        Vector2 currentAngles;
        float currentExtend;
        Vector2 poseFromAngles;
        float poseFromExtend;
        float settleTimer;
        Quaternion settleFrom;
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
        /// <summary>True while a swing still has to finish its hit window before a transform may start.</summary>
        public bool HoldsTransform => swinging && Config.transformCancelAfterHit && !CanCancel;
        MeleeHit Hit => Config.GetHit(comboIndex);
        bool CanCancel => hitstopTimer <= 0f && swingTime >= Hit.ActiveEnd + Config.cancelDelay;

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

            float dt = Time.deltaTime;
            if (input.MeleePressedThisFrame)
            {
                bufferTimer = Mathf.Max(Config.inputBufferTime, 0.01f);
            }
            else if (hitstopTimer <= 0f)
            {
                bufferTimer = Mathf.Max(0f, bufferTimer - dt);
            }

            if (swinging)
            {
                TickSwing(dt);
            }
            else
            {
                comboTimer = Mathf.Max(0f, comboTimer - dt);
                TickArmSettle(dt);
            }

            if (bufferTimer <= 0f)
            {
                return;
            }

            if (!swinging)
            {
                int next = comboTimer > 0f ? NextHit() : 0;
                float entrySpeed = form.IsAltMode || form.IsTransforming ? form.PlanarVelocity.magnitude : 0f;
                form.CancelIntoRobot();
                StartSwing(next, entrySpeed);
            }
            else if (hitstopTimer <= 0f && swingTime >= Hit.ActiveEnd + Hit.recoveryTime * Config.comboChainStart)
            {
                StartSwing(NextHit(), 0f);
            }
        }

        int NextHit()
        {
            return (comboIndex + 1) % Config.ComboLength;
        }

        /// <summary>Fire or Reload cuts recovery short. A queued melee press wins, so mashing keeps the combo going.</summary>
        public bool TryCancelForGun()
        {
            if (!swinging || !Config.fireCancel || !CanCancel || bufferTimer > 0f)
            {
                return false;
            }

            EndSwing();
            return true;
        }

        /// <summary>Drops the current swing and any queued one. Safe to call at any time.</summary>
        public void CancelSwing()
        {
            bufferTimer = 0f;
            comboTimer = 0f;
            if (swinging)
            {
                EndSwing();
                comboTimer = 0f;
            }

            if (locomotion != null)
            {
                locomotion.ClearAttackMotion();
            }

            RestoreArm();
        }

        void OnFormChanged(CharacterForm next)
        {
            // Also covers respawn and hero swap, which both force Robot Mode through this event.
            CancelSwing();
        }

        void StartSwing(int index, float entrySpeed)
        {
            // Each swing starts from wherever the arm is now, so chained hits never snap back to idle.
            poseFromAngles = currentAngles;
            poseFromExtend = swinging ? currentExtend : 0f;
            settleTimer = 0f;
            bufferTimer = 0f;
            comboIndex = index;
            if (!swinging)
            {
                poseFromAngles = Hit.swingStart;
            }

            swinging = true;
            if (TryGetComponent(out TeamMember teamMember))
            {
                teamMember.NotifyAttacked();
            }

            impactPlayed = false;
            swingTime = 0f;
            hitstopTimer = 0f;
            struckThisSwing.Clear();

            swingAim = AimForward();
            swingForward = swingAim;
            StartLunge(entrySpeed);
            if (locomotion != null)
            {
                locomotion.MoveScale = Config.meleeMoveScale;
                locomotion.SetFacingOverride(swingForward, Config.meleeTurnSpeed);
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
            comboTimer = Config.comboResetTime;
            lungeTarget = null;
            struckThisSwing.Clear();
            ReleaseBody();
            if (arm != null)
            {
                settleFrom = arm.localRotation * Quaternion.Inverse(armRestRotation);
                settleTimer = Config.weaponBlendTime;
                TickArmSettle(0f);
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

        /// <summary>Hands movement and facing back to the player once the hit window is over.</summary>
        void ReleaseBody()
        {
            if (locomotion != null)
            {
                locomotion.MoveScale = 1f;
                locomotion.SetForcedVerticalVelocity(null);
                locomotion.ClearFacingOverride(Config.facingReturnTime);
            }
        }

        void TickArmSettle(float dt)
        {
            if (arm == null || settleTimer <= 0f && dt > 0f)
            {
                return;
            }

            settleTimer = Mathf.Max(0f, settleTimer - dt);
            if (settleTimer <= 0f)
            {
                RestoreArm();
                return;
            }

            PoseArm(Quaternion.Slerp(Quaternion.identity, settleFrom, settleTimer / Config.weaponBlendTime));
        }

        void RestoreArm()
        {
            settleTimer = 0f;
            if (arm != null)
            {
                arm.localPosition = armRestPosition;
                arm.localRotation = armRestRotation;
            }
        }

        void PoseArm(Quaternion raise)
        {
            arm.localPosition = pivot.localPosition + raise * (armRestPosition - pivot.localPosition);
            arm.localRotation = raise * armRestRotation;
        }

        void TickSwing(float dt)
        {
            if (hitstopTimer > 0f)
            {
                hitstopTimer -= dt;
                return;
            }

            MeleeHit hit = Hit;
            float previous = swingTime;
            swingTime += dt;
            if (previous < hit.ActiveEnd)
            {
                TrackTarget();
            }

            // Interval test, so a slow frame can never step over the whole active window.
            if (swingTime >= hit.windupTime && previous < hit.ActiveEnd)
            {
                StrikeTargets(Sweep(hit, previous), Sweep(hit, swingTime));
            }

            if (previous < hit.ActiveEnd && swingTime >= hit.ActiveEnd)
            {
                ReleaseBody();
            }

            if (swingTime >= hit.TotalTime && hitstopTimer <= 0f)
            {
                EndSwing();
                return;
            }

            ApplyPose();
        }

        /// <summary>Swing progress through the hit window: fast at the start, easing out at the end.</summary>
        static float Sweep(MeleeHit hit, float time)
        {
            float t = 1f - Mathf.Clamp01((time - hit.windupTime) / hit.activeTime);
            return 1f - t * t;
        }

        /// <summary>
        /// Pushes an upright capsule out along several angles between the last and current arm positions.
        /// It reaches below the feet, so cars and other low targets are covered too.
        /// </summary>
        void StrikeTargets(float fromSweep, float toSweep)
        {
            MeleeHit hit = Hit;
            float fromYaw = Mathf.Lerp(hit.swingStart.y, hit.swingEnd.y, fromSweep);
            float toYaw = Mathf.Lerp(hit.swingStart.y, hit.swingEnd.y, toSweep);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(toYaw - fromYaw) / SweepStepDegrees));
            float radius = Config.meleeSweepRadius;
            float top = Mathf.Max(Config.heightAboveFeet - radius, radius - Config.depthBelowFeet);
            Vector3 low = transform.position + Vector3.up * (radius - Config.depthBelowFeet);
            Vector3 high = transform.position + Vector3.up * top;
            float distance = Mathf.Max(0.01f, Config.reach - radius);
            bool landed = false;
            for (int i = 0; i <= steps; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, Mathf.Lerp(fromYaw, toYaw, i / (float)steps), 0f) * swingForward;
                int count = Physics.CapsuleCastNonAlloc(low, high, radius, direction, sweepHits, distance, hitMask, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < count; h++)
                {
                    landed |= TryStrike(sweepHits[h].collider, hit);
                }
            }

            if (landed)
            {
                PlayImpact(hit);
            }
        }

        bool TryStrike(Collider candidate, MeleeHit hit)
        {
            IDamageableTarget target = candidate.GetComponentInParent<IDamageableTarget>();
            if (target == null || !target.IsAlive || struckThisSwing.Contains(target) || TeamMember.AreAllies(this, candidate))
            {
                return false;
            }

            // The capsule also touches what stands right behind the hero; only count the front half.
            Vector3 toTarget = target.AimPoint - transform.position;
            toTarget.y = 0f;
            if ((toTarget.sqrMagnitude > 0.25f && Vector3.Dot(toTarget, swingForward) < -0.1f * toTarget.magnitude) || !HasClearPath(target))
            {
                return false;
            }

            struckThisSwing.Add(target);
            if (!target.ApplyDamage(Config.damage * hit.damageScale))
            {
                return false;
            }

            if (target is IMeleeReactive reactive)
            {
                reactive.ApplyMeleeHit(new MeleeImpact
                {
                    direction = FeelMath.Flatten(toTarget, swingForward),
                    hitstopTime = hit.hitstopTime,
                    reactionTime = Config.hitReactionTime,
                    flinchDegrees = Config.hitFlinchDegrees,
                    flashTime = Config.hitFlashTime,
                    knockbackSpeed = hit.knockbackSpeed,
                    knockbackTime = Config.knockbackTime
                });
            }

            return true;
        }

        /// <summary>Hitstop, lunge stop, and camera feedback. Once per swing, however many targets it catches.</summary>
        void PlayImpact(MeleeHit hit)
        {
            if (impactPlayed)
            {
                return;
            }

            impactPlayed = true;
            hitstopTimer = hit.hitstopTime;
            if (locomotion != null)
            {
                locomotion.FreezeThenEaseLunge(hit.hitstopTime, Config.lungeHitEaseTime);
            }

            if (weapon != null)
            {
                weapon.KickCamera(Config.cameraKickPitch, Config.cameraKickYaw);
                weapon.ShakeCamera(hit.meleeTrauma, Config.traumaDecay, Config.shakeMaxDegrees * Config.shakeAmount, Config.shakeFrequency);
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

        void StartLunge(float entrySpeed)
        {
            float distance = Config.lungeDistance
                + Config.transformMeleeLungeBonus * Mathf.Clamp01(entrySpeed / Mathf.Max(1f, Config.transformMeleeBonusSpeed));
            lungeTarget = FindLungeTarget();
            if (lungeTarget != null)
            {
                Vector3 toTarget = PlanarTo(lungeTarget);
                float gap = toTarget.magnitude;
                swingAim = toTarget / gap;
                swingForward = swingAim;
                distance = Mathf.Clamp(gap - Config.lungeStopDistance, 0f, distance);
            }

            if (locomotion == null)
            {
                return;
            }

            locomotion.StartLunge(swingForward, distance, Config.lungeDuration);
            bool dive = lungeTarget != null && !locomotion.IsGrounded && lungeTarget.AimPoint.y < transform.position.y;
            locomotion.SetForcedVerticalVelocity(dive ? Config.airMeleeVerticalSpeed : (float?)null);
        }

        /// <summary>Follows a moving target a little, so strafing bots do not slip past a good swing.</summary>
        void TrackTarget()
        {
            if (lungeTarget == null || !lungeTarget.IsAlive)
            {
                return;
            }

            Vector3 toTarget = PlanarTo(lungeTarget);
            float gap = toTarget.magnitude;
            if (gap < 0.05f)
            {
                return;
            }

            swingForward = Vector3.RotateTowards(swingAim, toTarget / gap, Config.lungeTrackDegrees * Mathf.Deg2Rad, 0f);
            if (locomotion != null)
            {
                locomotion.SetFacingOverride(swingForward, Config.meleeTurnSpeed);
                locomotion.SteerLunge(swingForward, gap - Config.lungeStopDistance);
            }
        }

        Vector3 PlanarTo(IDamageableTarget target)
        {
            Vector3 planar = target.AimPoint - transform.position;
            planar.y = 0f;
            return planar;
        }

        /// <summary>Scores targets by angle and distance. The one under the crosshair wins close calls.</summary>
        IDamageableTarget FindLungeTarget()
        {
            float maxAngle = input.IsGamepadActive ? Config.lungeAssistAngle : Config.lungeAssistAngleMouse;
            float range = Config.lungeAssistRange;
            if (maxAngle <= 0f || range <= 0f)
            {
                return null;
            }

            Vector3 search = SearchDirection();
            Camera cam = Camera.main;
            IDamageableTarget best = null;
            float bestScore = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 1.5f, range, overlaps, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageableTarget target = overlaps[i].GetComponentInParent<IDamageableTarget>();
                if (target == null || !target.IsAlive || TeamMember.AreAllies(this, overlaps[i]))
                {
                    continue;
                }

                Vector3 planar = PlanarTo(target);
                float distance = planar.magnitude;
                float angle = Vector3.Angle(search, planar);
                if (distance < 0.05f || distance > range || angle > maxAngle)
                {
                    continue;
                }

                float score = angle / maxAngle + distance / range;
                if (cam != null && Vector3.Angle(cam.transform.forward, target.AimPoint - cam.transform.position) < CrosshairDegrees)
                {
                    score -= 0.75f;
                }

                if (score < bestScore && HasClearPath(target))
                {
                    bestScore = score;
                    best = target;
                }
            }

            return best;
        }

        /// <summary>Usually where the camera looks. Pushing clearly another way bends the search toward the stick.</summary>
        Vector3 SearchDirection()
        {
            Vector2 move = input.Move;
            if (move.magnitude < 0.5f)
            {
                return swingAim;
            }

            Vector3 wish = swingAim * move.y + Vector3.Cross(Vector3.up, swingAim) * move.x;
            return Vector3.Angle(swingAim, wish) > 60f
                ? FeelMath.Flatten(Vector3.RotateTowards(swingAim, wish.normalized, Vector3.Angle(swingAim, wish) * 0.6f * Mathf.Deg2Rad, 0f), swingAim)
                : swingAim;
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
            MeleeHit hit = Hit;
            if (swingTime < hit.windupTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, swingTime / hit.windupTime);
                currentAngles = Vector2.Lerp(poseFromAngles, hit.swingStart, t);
                currentExtend = Mathf.Lerp(poseFromExtend, 1f, t);
            }
            else
            {
                currentAngles = Vector2.Lerp(hit.swingStart, hit.swingEnd, Sweep(hit, swingTime));
                currentExtend = swingTime < hit.ActiveEnd || hit.recoveryTime <= 0f
                    ? 1f
                    : 1f - Mathf.SmoothStep(0f, 1f, (swingTime - hit.ActiveEnd) / hit.recoveryTime);
            }

            float extend = currentExtend;
            Quaternion swing = Quaternion.Euler(currentAngles.x, currentAngles.y, 0f);
            pivot.localRotation = swing;

            float armLength = 0f;
            if (arm != null)
            {
                armLength = arm.localScale.y;
                PoseArm(Quaternion.Slerp(Quaternion.identity, swing * ArmForward, extend));
            }

            Vector3 size = Config.popOutSize;
            size.z = Mathf.Max(0.01f, size.z * extend);
            popOut.localScale = size;
            popOut.localPosition = new Vector3(0f, 0f, armLength + size.z * 0.5f);
            trail.transform.localPosition = new Vector3(0f, 0f, armLength + size.z);
            trail.emitting = swingTime >= hit.windupTime && swingTime < hit.ActiveEnd + 0.02f;
        }

        void BuildPopOut()
        {
            arm = transform.Find("Arm_R");
            if (arm != null)
            {
                armRestPosition = arm.localPosition;
                armRestRotation = arm.localRotation;
            }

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
            trail.time = Config.slashTrailTime;
            trail.minVertexDistance = 0.05f;
            trail.startWidth = Config.slashTrailWidth;
            trail.endWidth = 0f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            pivot.gameObject.SetActive(false);
        }
    }
}
