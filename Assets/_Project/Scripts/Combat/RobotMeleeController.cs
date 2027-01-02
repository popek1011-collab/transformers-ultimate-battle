using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Pop-out arm melee for Robot Mode with a small move set. Landed taps go Side Swipe, Down Chop, Rising Cut,
    /// with a Rising Cut whenever the target is airborne. Hold and release = Overhead Slam, and Melee out of a fast alt-mode = Lunge Stab.
    /// Swings are commitments: nothing cancels one, and taking damage before its hit window closes staggers the hero.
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
        PlayerHealth health;
        MeleeMoveKind moveKind;
        bool swinging;
        float swingTime;
        float hitstopTimer;
        float staggerTimer;
        bool impactPlayed;

        // Input: a press becomes a move once it is clear which one is meant.
        bool pressing;
        float holdTime;
        bool moveQueued;
        /// <summary>Null is a tap: its move is picked when the swing starts.</summary>
        MeleeMoveKind? queuedMove;
        float queueTimer;
        /// <summary>Taps that landed in a row. Picks the next tap. Slams and Lunge Stabs never change it.</summary>
        int consecutiveHits;
        bool isTapSwing;
        float cycleTimer;
        IDamageableTarget airPick;
        float vehicleTimer;
        float vehicleSpeed;

        bool tilted;
        Quaternion tiltRest;
        Quaternion tiltPose;
        IDamageableTarget lungeTarget;
        Vector3 swingAim;
        Vector3 swingForward;
        float settleTimer;
        Quaternion settleFrom;
        Transform pivot;
        Transform popOut;
        TrailRenderer trail;
        Material popOutMaterial;
        Transform arm;
        Renderer gunRenderer;
        AudioSource hitAudio;
        AudioClip hitClip;
        Vector3 armRestPosition;
        Quaternion armRestRotation;

        public MeleeConfig Config => config != null ? config : runtimeConfig;
        public bool IsSwinging => swinging;
        public bool IsStaggered => staggerTimer > 0f;
        /// <summary>Swinging or staggered: no shooting, jumping, transforming, or second swing.</summary>
        public bool IsBusy => swinging || staggerTimer > 0f;
        /// <summary>True while a transform has to wait. The press is kept and runs as soon as the hero is free.</summary>
        public bool HoldsTransform => IsBusy;
        public MeleeMoveKind CurrentMove => moveKind;
        MeleeMove Move => Config.GetMove(moveKind);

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

            BindHealth(null);
            vehicleTimer = 0f;
            consecutiveHits = 0;
            CancelSwing();
        }

        void OnDestroy()
        {
            if (popOutMaterial != null)
            {
                Destroy(popOutMaterial);
            }

            if (hitClip != null)
            {
                Destroy(hitClip);
            }
        }

        void Update()
        {
            if (input == null || form == null)
            {
                return;
            }

            BindHealth(PlayerHealth.Instance);
            if (GamePauseState.IsPaused)
            {
                ClearInput();
                return;
            }

            if (!input.GameplayEnabled || (weapon != null && !weapon.CombatEnabled))
            {
                consecutiveHits = 0;
                CancelSwing();
                return;
            }

            float dt = Time.deltaTime;
            RestoreTilt();
            ReadMeleeInput(dt);
            if (staggerTimer > 0f)
            {
                TickStagger(dt);
            }

            if (swinging)
            {
                TickSwing(dt);
            }
            else
            {
                TickArmSettle(dt);
            }

            if (moveQueued && !IsBusy)
            {
                isTapSwing = !queuedMove.HasValue;
                StartSwing(queuedMove ?? PickTapMove());
            }
            else if (!IsBusy && cycleTimer > 0f)
            {
                cycleTimer -= dt;
                if (cycleTimer <= 0f)
                {
                    consecutiveHits = 0;
                }
            }
        }

        void LateUpdate()
        {
            if (staggerTimer > 0f && !tilted && !GamePauseState.IsPaused)
            {
                // Tips back at once, then eases upright by the time control returns.
                float amount = Mathf.Clamp01(staggerTimer / Mathf.Max(0.01f, Config.StaggerDuration));
                tiltRest = transform.rotation;
                tiltPose = Quaternion.AngleAxis(-Config.staggerTiltDegrees * amount, transform.right) * tiltRest;
                transform.rotation = tiltPose;
                tilted = true;
            }
        }

        /// <summary>The tilt only exists between LateUpdate and the next Update, so movement never sees it.</summary>
        void RestoreTilt()
        {
            if (!tilted)
            {
                return;
            }

            tilted = false;
            // Something else, such as a respawn, may have turned the hero since. That wins.
            if (Quaternion.Angle(transform.rotation, tiltPose) < 0.5f)
            {
                transform.rotation = tiltRest;
            }
        }

        // ---------------------------------------------------------------- Input

        /// <summary>
        /// A Lunge Stab is clear on the press. A tap and an Overhead Slam differ in how long the button
        /// was held, so they start on release. A move chosen while busy waits for a short buffer time.
        /// </summary>
        void ReadMeleeInput(float dt)
        {
            vehicleTimer = Mathf.Max(0f, vehicleTimer - dt);
            if (moveQueued && hitstopTimer <= 0f)
            {
                queueTimer -= dt;
                moveQueued = queueTimer > 0f;
            }

            if (input.MeleePressedThisFrame)
            {
                // Melee in alt-mode or mid-transform lands in Robot Mode at once. This also clears older input.
                form.CancelIntoRobot();
                pressing = true;
                holdTime = 0f;
            }
            else if (pressing)
            {
                holdTime += dt;
            }

            if (!pressing)
            {
                return;
            }

            if (input.MeleePressedThisFrame && vehicleTimer > 0f && vehicleSpeed >= Config.lungeStabMinSpeed)
            {
                QueueMove(MeleeMoveKind.LungeStab);
            }
            else if (!input.MeleeHeld)
            {
                QueueMove(holdTime >= Config.overheadHoldTime ? MeleeMoveKind.OverheadSlam : (MeleeMoveKind?)null);
            }
        }

        void QueueMove(MeleeMoveKind? kind)
        {
            pressing = false;
            moveQueued = true;
            queuedMove = kind;
            queueTimer = Mathf.Max(Config.InputBufferTime, 0.01f);
        }

        void ClearInput()
        {
            pressing = false;
            moveQueued = false;
        }

        /// <summary>
        /// A Rising Cut for an airborne target or as the finisher of a run of hits, and otherwise the ground move for
        /// this step of the rhythm. Hitting in a row gives no damage bonus; it only varies the swings.
        /// </summary>
        MeleeMoveKind PickTapMove()
        {
            airPick = PickAirTarget();
            if (airPick != null || consecutiveHits >= Config.hitsBeforeUppercut - 1)
            {
                return MeleeMoveKind.Uppercut;
            }

            MeleeMoveKind[] order = Config.cycleOrder;
            return order == null || order.Length == 0 ? MeleeMoveKind.SideSwipe : order[consecutiveHits % order.Length];
        }

        /// <summary>The last hit of the rhythm starts it over.</summary>
        void CountTapHit()
        {
            consecutiveHits++;
            if (consecutiveHits >= Config.hitsBeforeUppercut)
            {
                consecutiveHits = 0;
            }
        }

        /// <summary>The airborne enemy this tap is meant for. A grounded enemy closer to the crosshair wins.</summary>
        IDamageableTarget PickAirTarget()
        {
            swingAim = AimForward();
            IDamageableTarget locked = FindLungeTarget();
            if (locked != null && IsAirborne(locked))
            {
                return locked;
            }

            IDamageableTarget aimed = FindAirTarget();
            return aimed != null && (locked == null || CrosshairAngle(aimed) < CrosshairAngle(locked)) ? aimed : null;
        }

        /// <summary>Hovering, or standing clearly higher than the hero, and not above what a Rising Cut can reach.</summary>
        bool IsAirborne(IDamageableTarget target)
        {
            MeleeMove move = Config.uppercut;
            float hop = move.riseSpeed * move.riseSpeed / (2f * HitReaction.LaunchGravity);
            float aimRise = target.AimPoint.y - transform.position.y;
            if (aimRise < 0f || aimRise > move.heightAboveFeet + hop + 1f)
            {
                return false;
            }

            // Every target's root sits at its feet, so tall robots on the ground never count.
            bool hovering = target is SquadBot squadBot && squadBot.IsHovering
                || target is EnemyBotController bot && bot.Role == EnemyBotRole.AirSkirmisher;
            return hovering || target is Component body && body.transform.position.y - transform.position.y > Config.airAutoPickHeight;
        }

        static float CrosshairAngle(IDamageableTarget target)
        {
            Camera cam = Camera.main;
            return cam != null ? Vector3.Angle(cam.transform.forward, target.AimPoint - cam.transform.position) : 180f;
        }

        // ---------------------------------------------------------------- Stagger

        void BindHealth(PlayerHealth next)
        {
            if (health == next)
            {
                return;
            }

            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }

            health = next;
            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
        }

        void OnDamaged(float amount)
        {
            if (swinging && swingTime < Move.ActiveEnd && amount > Config.staggerDamageThreshold)
            {
                Stagger();
            }
        }

        /// <summary>Interrupts the swing and takes control away for a moment.</summary>
        void Stagger()
        {
            EndSwing();
            ClearInput();
            staggerTimer = Config.StaggerDuration;
            if (locomotion != null)
            {
                locomotion.ClearAttackMotion();
                if (staggerTimer > 0f)
                {
                    locomotion.MoveScale = 0f;
                    locomotion.JumpLocked = true;
                    locomotion.SetFacingOverride(transform.forward, Config.meleeTurnSpeed);
                }
            }
        }

        void TickStagger(float dt)
        {
            staggerTimer = Mathf.Max(0f, staggerTimer - dt);
            if (staggerTimer <= 0f)
            {
                ReleaseBody();
            }
        }

        // ---------------------------------------------------------------- Swing

        /// <summary>
        /// Drops the current swing, stagger, and any queued input. For resets only: respawn, hero swap, and match end.
        /// </summary>
        public void CancelSwing()
        {
            ClearInput();
            staggerTimer = 0f;
            RestoreTilt();
            if (swinging)
            {
                EndSwing();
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
            vehicleTimer = next == CharacterForm.Robot ? Config.lungeStabWindow : 0f;
            vehicleSpeed = form.PlanarVelocity.magnitude;
        }

        void StartSwing(MeleeMoveKind kind)
        {
            settleTimer = 0f;
            moveQueued = false;
            moveKind = kind;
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
            MeleeMove move = Move;
            StartLunge(move);
            if (locomotion != null)
            {
                locomotion.MoveScale = Config.meleeMoveScale;
                locomotion.JumpLocked = true;
                locomotion.SetFacingOverride(swingForward, Config.meleeTurnSpeed);
            }

            if (gunRenderer != null)
            {
                gunRenderer.enabled = false;
            }

            RobotWeaponController.ApplyMaterialColor(popOutMaterial, move.color);
            trail.startWidth = move.trailWidth;
            trail.time = Config.slashTrailTime;
            pivot.gameObject.SetActive(true);
            ApplyPose();
            trail.Clear();
        }

        void EndSwing()
        {
            swinging = false;
            hitstopTimer = 0f;
            lungeTarget = null;
            cycleTimer = Mathf.Max(Config.cycleResetTime, 0.01f);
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

        /// <summary>Hands movement and facing back to the player once the swing or stagger is over.</summary>
        void ReleaseBody()
        {
            if (locomotion != null)
            {
                locomotion.MoveScale = 1f;
                locomotion.JumpLocked = false;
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

            MeleeMove move = Move;
            float previous = swingTime;
            swingTime += dt;
            // Magnetism ends when the swing can hit, so a sidestep after that is a real dodge.
            if (previous < (move.lungeThroughActive ? move.ActiveEnd : move.startupTime))
            {
                TrackTarget();
            }

            // Interval test, so a slow frame can never step over the whole active window.
            if (swingTime >= move.startupTime && previous < move.ActiveEnd)
            {
                StrikeTargets(move, Sweep(move, previous), Sweep(move, swingTime));
                if (isTapSwing && !impactPlayed && swingTime >= move.ActiveEnd)
                {
                    // A miss. A swing interrupted before this point is neither a hit nor a miss.
                    consecutiveHits = 0;
                }
            }

            if (swingTime >= move.TotalTime && hitstopTimer <= 0f)
            {
                EndSwing();
                return;
            }

            ApplyPose();
        }

        /// <summary>Swing progress through the hit window: fast at the start, easing out at the end.</summary>
        static float Sweep(MeleeMove move, float time)
        {
            float t = 1f - Mathf.Clamp01((time - move.startupTime) / move.activeTime);
            return 1f - t * t;
        }

        /// <summary>
        /// Pushes an upright capsule out along several angles between the last and current arm positions.
        /// It reaches below the feet, so cars and other low targets are covered too.
        /// </summary>
        void StrikeTargets(MeleeMove move, float fromSweep, float toSweep)
        {
            float fromYaw = Mathf.Lerp(move.swingStart.y, move.swingEnd.y, fromSweep);
            float toYaw = Mathf.Lerp(move.swingStart.y, move.swingEnd.y, toSweep);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(toYaw - fromYaw) / SweepStepDegrees));
            float radius = move.sweepRadius * Config.HitboxScale;
            float top = Mathf.Max(move.heightAboveFeet - radius, radius - move.depthBelowFeet);
            Vector3 low = transform.position + Vector3.up * (radius - move.depthBelowFeet);
            Vector3 high = transform.position + Vector3.up * top;
            float distance = Mathf.Max(0.01f, Config.reach * move.reachScale - radius);
            bool landed = false;
            for (int i = 0; i <= steps; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, Mathf.Lerp(fromYaw, toYaw, i / (float)steps), 0f) * swingForward;
                int count = Physics.CapsuleCastNonAlloc(low, high, radius, direction, sweepHits, distance, hitMask, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < count; h++)
                {
                    landed |= TryStrike(sweepHits[h].collider, move);
                }
            }

            if (landed)
            {
                PlayImpact(move);
            }
        }

        bool TryStrike(Collider candidate, MeleeMove move)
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
            if (!target.ApplyDamage(Config.damage * move.damageScale))
            {
                return false;
            }

            if (target is IMeleeReactive reactive)
            {
                reactive.ApplyMeleeHit(new MeleeImpact
                {
                    direction = FeelMath.Flatten(toTarget, swingForward),
                    hitstopTime = move.hitstopTime,
                    reactionTime = Config.hitReactionTime,
                    flinchDegrees = Config.hitFlinchDegrees,
                    flashTime = Config.hitFlashTime,
                    knockbackSpeed = move.knockbackSpeed,
                    knockbackTime = Config.knockbackTime,
                    launchSpeed = move.launchSpeed,
                    armorBreak = move.armorBreak,
                    staggerTime = Config.armorStaggerTime
                });
            }

            return true;
        }

        /// <summary>Hitstop, lunge stop, and camera feedback. Once per swing, however many targets it catches.</summary>
        void PlayImpact(MeleeMove move)
        {
            if (impactPlayed)
            {
                return;
            }

            impactPlayed = true;
            if (isTapSwing)
            {
                CountTapHit();
            }

            hitstopTimer = move.hitstopTime;
            if (hitAudio != null)
            {
                hitAudio.pitch = move.hitSoundPitch;
                hitAudio.PlayOneShot(hitClip, Config.hitSoundVolume);
            }

            if (locomotion != null)
            {
                locomotion.FreezeThenEaseLunge(move.hitstopTime, Config.lungeHitEaseTime);
            }

            if (weapon != null)
            {
                weapon.KickCamera(Config.cameraKickPitch, Config.cameraKickYaw);
                weapon.ShakeCamera(move.cameraTrauma, Config.traumaDecay, Config.shakeMaxDegrees * Config.shakeAmount, Config.shakeFrequency);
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

        void StartLunge(MeleeMove move)
        {
            float distance = Config.lungeDistance * move.lungeScale;
            if (moveKind == MeleeMoveKind.LungeStab)
            {
                distance += Config.transformMeleeLungeBonus * Mathf.Clamp01(vehicleSpeed / Mathf.Max(1f, Config.transformMeleeBonusSpeed));
            }

            lungeTarget = airPick ?? FindLungeTarget();
            airPick = null;
            if (lungeTarget != null)
            {
                Vector3 toTarget = PlanarTo(lungeTarget);
                float gap = toTarget.magnitude;
                swingAim = FeelMath.Flatten(toTarget, swingAim);
                swingForward = swingAim;
                distance = Mathf.Clamp(gap - Config.lungeStopDistance, 0f, distance);
            }

            if (locomotion == null)
            {
                return;
            }

            float duration = move.lungeThroughActive ? move.ActiveEnd : Mathf.Min(Config.lungeDuration, move.startupTime);
            locomotion.StartLunge(swingForward, distance, duration);
            if (move.riseSpeed > 0f && locomotion.IsGrounded)
            {
                locomotion.SetVerticalVelocity(move.riseSpeed);
            }

            bool dive = move.riseSpeed <= 0f && lungeTarget != null && !locomotion.IsGrounded && lungeTarget.AimPoint.y < transform.position.y;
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

        /// <summary>The airborne enemy closest to the crosshair that a Rising Cut could reach, or null.</summary>
        IDamageableTarget FindAirTarget()
        {
            if (Camera.main == null)
            {
                return null;
            }

            MeleeMove move = Config.uppercut;
            float hop = move.riseSpeed * move.riseSpeed / (2f * HitReaction.LaunchGravity);
            float top = move.heightAboveFeet + hop + 1f;
            float range = Config.lungeAssistRange;
            IDamageableTarget best = null;
            float bestAngle = Config.aimUpAngle;
            int count = Physics.OverlapCapsuleNonAlloc(transform.position, transform.position + Vector3.up * top, range, overlaps, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageableTarget target = overlaps[i].GetComponentInParent<IDamageableTarget>();
                if (target == null || !target.IsAlive || TeamMember.AreAllies(this, overlaps[i]))
                {
                    continue;
                }

                float angle = CrosshairAngle(target);
                if (angle < bestAngle && PlanarTo(target).magnitude <= range && IsAirborne(target) && HasClearPath(target))
                {
                    bestAngle = angle;
                    best = target;
                }
            }

            return best;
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
            MeleeMove move = Move;
            Vector2 angles = move.swingStart;
            float extend = 1f;
            if (swingTime < move.startupTime)
            {
                extend = Mathf.SmoothStep(0f, 1f, swingTime / move.startupTime);
            }
            else
            {
                angles = Vector2.Lerp(move.swingStart, move.swingEnd, Sweep(move, swingTime));
                if (swingTime >= move.ActiveEnd && move.recoveryTime > 0f)
                {
                    extend = 1f - Mathf.SmoothStep(0f, 1f, (swingTime - move.ActiveEnd) / move.recoveryTime);
                }
            }

            Quaternion swing = Quaternion.Euler(angles.x, angles.y, 0f);
            pivot.localRotation = swing;

            float armLength = 0f;
            if (arm != null)
            {
                armLength = arm.localScale.y;
                PoseArm(Quaternion.Slerp(Quaternion.identity, swing * ArmForward, extend));
            }

            Vector3 size = Config.popOutSize * move.bladeScale;
            size.z = Mathf.Max(0.01f, size.z * extend);
            popOut.localScale = size;
            popOut.localPosition = new Vector3(0f, 0f, armLength + size.z * 0.5f);
            trail.transform.localPosition = new Vector3(0f, 0f, armLength + size.z);
            trail.emitting = swingTime >= move.startupTime && swingTime < move.ActiveEnd + 0.02f;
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

            popOutMaterial = RobotWeaponController.CreateUnlitMaterial(Config.sideSwipe.color);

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
            trail.startWidth = Config.sideSwipe.trailWidth;
            trail.endWidth = 0f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            pivot.gameObject.SetActive(false);
            BuildHitSound();
        }

        /// <summary>A short synthetic clang, so the greybox needs no audio files. Each move plays it at its own pitch.</summary>
        void BuildHitSound()
        {
            const int rate = 22050;
            const float seconds = 0.22f;
            var samples = new float[(int)(rate * seconds)];
            var noise = new System.Random(5);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float thump = Mathf.Sin(2f * Mathf.PI * (110f * t - 120f * t * t)) * Mathf.Exp(-14f * t);
                float ring = Mathf.Sin(2f * Mathf.PI * 740f * t) * Mathf.Exp(-26f * t);
                float crack = ((float)noise.NextDouble() * 2f - 1f) * Mathf.Exp(-70f * t);
                samples[i] = Mathf.Clamp(thump * 0.6f + ring * 0.2f + crack * 0.35f, -1f, 1f) * (1f - t / seconds);
            }

            hitClip = AudioClip.Create("MeleeHit", samples.Length, 1, rate, false);
            hitClip.SetData(samples, 0);
            hitAudio = gameObject.AddComponent<AudioSource>();
            hitAudio.playOnAwake = false;
            hitAudio.spatialBlend = 0f;
        }
    }
}
