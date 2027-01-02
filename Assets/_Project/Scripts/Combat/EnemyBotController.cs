using System;
using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Syndicate combat bot: patrols, strafes cover, telegraphs, and fires dodgeable energy bolts.
    /// Shares dummy targetability: hitmarkers, aim assist, world HP, hit punch, break pop, and timed respawn.
    /// </summary>
    public sealed class EnemyBotController : MonoBehaviour, IDamageableTarget, IMeleeReactive
    {
        public static event Action<EnemyBotController, bool> AnyDamaged;
        public static event Action<EnemyBotController> AnyEliminated;

        [SerializeField] EnemyBotConfig config = null;
        [SerializeField] EnemyBotRole role = EnemyBotRole.GroundTrooper;
        [SerializeField] Transform muzzle = null;
        [SerializeField] Vector3[] patrolPoints = Array.Empty<Vector3>();
        [SerializeField] Color hitFlashColor = new Color(1f, 0.95f, 0.55f, 1f);
        [SerializeField] float hitFlashDuration = 0.08f;
        [SerializeField] float hitPunchScale = 1.12f;
        [SerializeField] float hitPunchRecover = 14f;

        readonly HitReaction reaction = new HitReaction();

        float health;
        float maxHealth;
        float flashTimer;
        float punch = 1f;
        float respawnTimer;
        bool alive = true;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        Vector3 baseScale;
        int patrolIndex;
        float strafeTimer;
        float strafeSign = 1f;
        float loseSightTimer;
        bool playerVisible;
        BurstPhase burstPhase = BurstPhase.Idle;
        float burstTimer;
        int shotsRemaining;
        float bobPhase;
        Renderer[] renderers;
        Collider[] colliders;
        CharacterController characterController;
        MaterialPropertyBlock propertyBlock;
        Canvas healthCanvas;
        Image healthFill;
        Text healthLabel;
        Transform healthBarRoot;
        Transform visor;
        Color visorIdle = new Color(1f, 0.18f, 0.22f, 1f);
        EnemyBotConfig runtimeConfig;
        float arenaHalfExtentOverride;

        enum BurstPhase
        {
            Idle,
            Telegraph,
            Firing,
            Pause
        }

        public bool IsAlive => alive;
        public EnemyBotRole Role => role;
        public float HealthNormalized => maxHealth <= 0f ? 0f : Mathf.Clamp01(health / maxHealth);
        public Vector3 AimPoint => transform.position + Vector3.up * (role == EnemyBotRole.AirSkirmisher ? 0.85f : 1.7f);
        EnemyBotConfig Config => config != null ? config : runtimeConfig;

        float AirHalfExtent => arenaHalfExtentOverride > 0f ? arenaHalfExtentOverride : Config.airArenaHalfExtent;

        /// <summary>Lets a larger arena widen the flight area without changing the shared bot config.</summary>
        public void SetArenaHalfExtent(float halfExtent)
        {
            arenaHalfExtentOverride = halfExtent;
        }

        public void Configure(EnemyBotConfig botConfig, EnemyBotRole botRole, Vector3[] waypoints, Transform muzzleTransform)
        {
            config = botConfig;
            role = botRole;
            patrolPoints = waypoints ?? Array.Empty<Vector3>();
            muzzle = muzzleTransform;
        }

        void Awake()
        {
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            baseScale = transform.localScale;
            EnsureConfig();
            maxHealth = role == EnemyBotRole.AirSkirmisher ? Config.airMaxHealth : Config.groundMaxHealth;
            health = maxHealth;
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            characterController = GetComponent<CharacterController>();
            if (role == EnemyBotRole.AirSkirmisher)
            {
                EnemyBotFactory.EnsureAirPresentation(gameObject);
                if (characterController != null)
                {
                    characterController.enabled = false;
                }

                renderers = GetComponentsInChildren<Renderer>(true);
                colliders = GetComponentsInChildren<Collider>(true);
            }

            propertyBlock = new MaterialPropertyBlock();
            visor = transform.Find("Visor");
            if (muzzle == null)
            {
                muzzle = transform.Find("Muzzle");
            }

            BuildHealthBar();
            ApplyAliveVisuals(true);
            RefreshHealthBar();
        }

        void Update()
        {
            if (GamePauseState.IsMatchOver)
            {
                return;
            }

            reaction.RestorePose(transform);
            if (!alive)
            {
                respawnTimer -= Time.deltaTime;
                if (respawnTimer <= 0f)
                {
                    Respawn();
                }

                return;
            }

            TickHitPresentation();
            reaction.Tick(Time.deltaTime);
            if (reaction.Stunned)
            {
                MoveKnockback();
                FaceHealthBar();
                return;
            }

            Transform player = ResolvePlayer();
            bool playerAlive = PlayerHealth.Instance == null || PlayerHealth.Instance.IsAlive;
            playerVisible = playerAlive && player != null && HasLineOfSight(player);
            if (playerVisible)
            {
                loseSightTimer = Config.loseSightGrace;
            }
            else
            {
                loseSightTimer -= Time.deltaTime;
            }

            bool engaging = playerAlive && player != null && loseSightTimer > 0f;
            if (reaction.Sliding)
            {
                MoveKnockback();
            }
            else if (role == EnemyBotRole.AirSkirmisher)
            {
                TickAir(player, engaging);
            }
            else
            {
                TickGround(player, engaging);
            }

            TickCombat(player, engaging);
            FaceHealthBar();
        }

        void LateUpdate()
        {
            if (alive)
            {
                reaction.ApplyPose(transform);
            }
        }

        public void ApplyMeleeHit(MeleeImpact impact)
        {
            if (!alive)
            {
                return;
            }

            if (role == EnemyBotRole.AirSkirmisher)
            {
                impact.launchSpeed = 0f;
            }

            reaction.Begin(impact);
            flashTimer = Mathf.Max(flashTimer, impact.flashTime);
        }

        void MoveKnockback()
        {
            Vector3 push = reaction.KnockbackVelocity;
            if (role != EnemyBotRole.AirSkirmisher)
            {
                MoveGround(push);
                return;
            }

            Vector3 next = transform.position + push * Time.deltaTime;
            float limit = AirHalfExtent;
            transform.position = new Vector3(Mathf.Clamp(next.x, -limit, limit), next.y, Mathf.Clamp(next.z, -limit, limit));
        }

        public bool ApplyDamage(float amount)
        {
            if (!alive || amount <= 0f)
            {
                return false;
            }

            health = Mathf.Max(0f, health - amount);
            flashTimer = hitFlashDuration;
            punch = hitPunchScale;
            Tint(hitFlashColor);
            RefreshHealthBar();

            bool eliminated = health <= 0f;
            AnyDamaged?.Invoke(this, eliminated);
            if (eliminated)
            {
                AnyEliminated?.Invoke(this);
                BreakApart();
            }

            return true;
        }

        void TickGround(Transform player, bool engaging)
        {
            Vector3 wish = Vector3.zero;
            if (engaging && player != null)
            {
                FaceToward(player.position, Config.groundTurnSpeed);
                strafeTimer -= Time.deltaTime;
                if (strafeTimer <= 0f)
                {
                    strafeSign = -strafeSign;
                    strafeTimer = Config.strafeInterval;
                }

                Vector3 toPlayer = player.position - transform.position;
                toPlayer.y = 0f;
                Vector3 strafe = Vector3.Cross(Vector3.up, toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward) * strafeSign;
                float distance = toPlayer.magnitude;
                Vector3 advance = distance > 16f ? toPlayer.normalized : (distance < 9f ? -toPlayer.normalized : Vector3.zero);
                wish = (strafe * 0.85f + advance * 0.55f).normalized;
            }
            else
            {
                Vector3 waypoint = CurrentWaypoint();
                Vector3 toPoint = waypoint - transform.position;
                toPoint.y = 0f;
                if (toPoint.magnitude <= Config.waypointArriveDistance)
                {
                    AdvanceWaypoint();
                    toPoint = CurrentWaypoint() - transform.position;
                    toPoint.y = 0f;
                }

                if (toPoint.sqrMagnitude > 0.01f)
                {
                    wish = toPoint.normalized;
                    FaceToward(transform.position + wish, Config.groundTurnSpeed);
                }
            }

            MoveGround(wish * Config.groundMoveSpeed);
        }

        void TickAir(Transform player, bool engaging)
        {
            bobPhase += Time.deltaTime * Config.airBobSpeed;
            Vector3 target;
            if (engaging && player != null)
            {
                FaceToward(player.position, Config.airTurnSpeed);
                strafeTimer -= Time.deltaTime;
                if (strafeTimer <= 0f)
                {
                    strafeSign = -strafeSign;
                    strafeTimer = Config.strafeInterval * 0.85f;
                }

                Vector3 toPlayer = player.position - transform.position;
                Vector3 planar = toPlayer;
                planar.y = 0f;
                Vector3 strafe = Vector3.Cross(Vector3.up, planar.sqrMagnitude > 0.01f ? planar.normalized : transform.forward) * strafeSign;
                target = transform.position + strafe * 4.5f;
                float desiredAlt = Mathf.Clamp(player.position.y + 3.4f, Config.airMinAltitude, Config.airMaxAltitude);
                target.y = desiredAlt;
            }
            else
            {
                target = CurrentWaypoint();
                if ((target - transform.position).magnitude <= Config.waypointArriveDistance + 0.6f)
                {
                    AdvanceWaypoint();
                    target = CurrentWaypoint();
                }

                FaceToward(target, Config.airTurnSpeed);
            }

            target.y = Mathf.Clamp(target.y + Mathf.Sin(bobPhase) * Config.airBobAmplitude, Config.airMinAltitude, Config.airMaxAltitude);
            target.x = Mathf.Clamp(target.x, -AirHalfExtent, AirHalfExtent);
            target.z = Mathf.Clamp(target.z, -AirHalfExtent, AirHalfExtent);

            Vector3 next = Vector3.MoveTowards(transform.position, target, Config.airCruiseSpeed * Time.deltaTime);
            next.y = Mathf.Clamp(next.y, Config.airMinAltitude, Config.airMaxAltitude);
            transform.position = next;
        }

        void TickCombat(Transform player, bool engaging)
        {
            if (!engaging || player == null)
            {
                burstPhase = BurstPhase.Idle;
                SetVisorTelegraph(false);
                return;
            }

            float distance = Vector3.Distance(AimPoint, PlayerAimPoint(player));
            if (distance > Config.fireRange || !playerVisible)
            {
                if (burstPhase == BurstPhase.Firing)
                {
                    burstPhase = BurstPhase.Pause;
                    burstTimer = Config.burstPause * 0.45f;
                }

                SetVisorTelegraph(burstPhase == BurstPhase.Telegraph);
                if (burstPhase == BurstPhase.Pause)
                {
                    burstTimer -= Time.deltaTime;
                    if (burstTimer <= 0f)
                    {
                        burstPhase = BurstPhase.Idle;
                    }
                }

                return;
            }

            switch (burstPhase)
            {
                case BurstPhase.Idle:
                    burstPhase = BurstPhase.Telegraph;
                    burstTimer = Config.telegraphDuration;
                    SetVisorTelegraph(true);
                    break;
                case BurstPhase.Telegraph:
                    burstTimer -= Time.deltaTime;
                    SetVisorTelegraph(true);
                    FaceToward(player.position, role == EnemyBotRole.AirSkirmisher ? Config.airTurnSpeed : Config.groundTurnSpeed);
                    if (burstTimer <= 0f)
                    {
                        burstPhase = BurstPhase.Firing;
                        shotsRemaining = role == EnemyBotRole.AirSkirmisher ? Config.airBurstCount : Config.groundBurstCount;
                        burstTimer = 0f;
                    }

                    break;
                case BurstPhase.Firing:
                    burstTimer -= Time.deltaTime;
                    FaceToward(player.position, 420f);
                    if (burstTimer <= 0f && shotsRemaining > 0)
                    {
                        FireBolt(player);
                        shotsRemaining--;
                        burstTimer = Config.burstShotInterval;
                    }

                    if (shotsRemaining <= 0)
                    {
                        burstPhase = BurstPhase.Pause;
                        burstTimer = Config.burstPause;
                        SetVisorTelegraph(false);
                    }

                    break;
                case BurstPhase.Pause:
                    burstTimer -= Time.deltaTime;
                    SetVisorTelegraph(false);
                    if (burstTimer <= 0f)
                    {
                        burstPhase = BurstPhase.Idle;
                    }

                    break;
            }
        }

        void FireBolt(Transform player)
        {
            Vector3 origin = muzzle != null ? muzzle.position : AimPoint + transform.forward * 0.6f;
            Vector3 aim = PlayerAimPoint(player);
            Vector3 direction = (aim - origin).normalized;
            direction = ApplyAimError(direction, Config.aimErrorDegrees);
            float damage = role == EnemyBotRole.AirSkirmisher ? Config.airDamage : Config.groundDamage;
            Color color = role == EnemyBotRole.AirSkirmisher
                ? new Color(1f, 0.22f, 0.72f, 1f)
                : new Color(0.95f, 0.12f, 0.38f, 1f);
            EnemyProjectile.Spawn(origin, direction, Config.projectileSpeed, damage, Config.projectileRadius, Config.projectileLifetime, transform, color);
        }

        void MoveGround(Vector3 planarVelocity)
        {
            Vector3 motion = planarVelocity;
            motion.y = reaction.Launched ? reaction.LiftVelocity : -12f;
            if (characterController != null && characterController.enabled)
            {
                characterController.Move(motion * Time.deltaTime);
                return;
            }

            Vector3 next = transform.position + planarVelocity * Time.deltaTime;
            next.y = spawnPosition.y + reaction.LiftHeight;
            transform.position = next;
        }

        bool HasLineOfSight(Transform player)
        {
            Vector3 origin = AimPoint;
            Vector3 target = PlayerAimPoint(player);
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance > Config.sightRange || distance < 0.05f)
            {
                return false;
            }

            if (!Physics.Raycast(origin, delta.normalized, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            if (hit.collider == null)
            {
                return true;
            }

            if (hit.transform == transform || hit.transform.IsChildOf(transform))
            {
                return true;
            }

            return IsPlayerCollider(hit.collider);
        }

        void BreakApart()
        {
            reaction.RestorePose(transform);
            reaction.Clear();
            alive = false;
            respawnTimer = Config.respawnDelay;
            SpawnBreakPop();
            ApplyAliveVisuals(false);
            if (healthCanvas != null)
            {
                healthCanvas.enabled = false;
            }
        }

        void Respawn()
        {
            EnsureConfig();
            maxHealth = role == EnemyBotRole.AirSkirmisher ? Config.airMaxHealth : Config.groundMaxHealth;
            health = maxHealth;
            alive = true;
            flashTimer = 0f;
            punch = 1f;
            burstPhase = BurstPhase.Idle;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            transform.localScale = baseScale;
            ApplyAliveVisuals(true);
            ClearTint();
            if (healthCanvas != null)
            {
                healthCanvas.enabled = true;
            }

            RefreshHealthBar();
        }

        void SpawnBreakPop()
        {
            Color color = new Color(0.92f, 0.18f, 0.55f, 1f);
            for (int i = 0; i < 7; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "EnemyBreakShard";
                shard.transform.position = AimPoint + UnityEngine.Random.insideUnitSphere * 0.35f;
                shard.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.18f, 0.38f);
                Collider shardCollider = shard.GetComponent<Collider>();
                if (shardCollider != null)
                {
                    Destroy(shardCollider);
                }

                Renderer renderer = shard.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = CreateUnlitMaterial(color);
                }

                EnemyBreakShard mover = shard.AddComponent<EnemyBreakShard>();
                mover.Launch(UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(3.5f, 7.5f) + Vector3.up * 2.4f);
            }
        }

        void TickHitPresentation()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                {
                    ClearTint();
                }
            }

            punch = Mathf.MoveTowards(punch, 1f, hitPunchRecover * Time.deltaTime);
            transform.localScale = baseScale * punch;
        }

        void ApplyAliveVisuals(bool visible)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].enabled = visible;
                }
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].enabled = visible;
                }
            }

            if (characterController != null)
            {
                characterController.enabled = visible;
            }
        }

        void FaceToward(Vector3 worldPoint, float turnSpeed)
        {
            Vector3 planar = worldPoint - transform.position;
            planar.y = 0f;
            if (planar.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion target = Quaternion.LookRotation(planar.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        Vector3 CurrentWaypoint()
        {
            if (patrolPoints == null || patrolPoints.Length == 0)
            {
                return spawnPosition;
            }

            patrolIndex = Mathf.Clamp(patrolIndex, 0, patrolPoints.Length - 1);
            return patrolPoints[patrolIndex];
        }

        void AdvanceWaypoint()
        {
            if (patrolPoints == null || patrolPoints.Length == 0)
            {
                return;
            }

            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
        }

        void EnsureConfig()
        {
            if (config != null)
            {
                return;
            }

            if (runtimeConfig == null)
            {
                runtimeConfig = ScriptableObject.CreateInstance<EnemyBotConfig>();
                runtimeConfig.name = "EnemyBotConfig_Runtime";
            }
        }

        static Transform ResolvePlayer()
        {
            SandboxCharacterSwitcher switcher = FindAnyObjectByType<SandboxCharacterSwitcher>();
            if (switcher != null && switcher.ActivePlayer != null)
            {
                return switcher.ActivePlayer.transform;
            }

            GameObject tagged = GameObject.FindGameObjectWithTag("Player");
            return tagged != null ? tagged.transform : null;
        }

        static Vector3 PlayerAimPoint(Transform player)
        {
            if (player == null)
            {
                return Vector3.zero;
            }

            CharacterFormController form = player.GetComponent<CharacterFormController>();
            float height = 2.3f;
            if (form != null && form.IsAirVehicle)
            {
                height = 0.7f;
            }
            else if (form != null && form.IsGroundVehicle)
            {
                height = 0.85f;
            }

            return player.position + Vector3.up * height;
        }

        static bool IsPlayerCollider(Collider collider)
        {
            if (collider == null)
            {
                return false;
            }

            if (collider.CompareTag("Player") || collider.GetComponentInParent<PlayerInputRouter>() != null)
            {
                return true;
            }

            return false;
        }

        static Vector3 ApplyAimError(Vector3 direction, float errorDegrees)
        {
            if (errorDegrees <= 0.01f)
            {
                return direction.normalized;
            }

            Vector2 disk = UnityEngine.Random.insideUnitCircle * errorDegrees;
            Quaternion yaw = Quaternion.AngleAxis(disk.x, Vector3.up);
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            if (right.sqrMagnitude < 0.0001f)
            {
                right = Vector3.right;
            }

            Quaternion pitch = Quaternion.AngleAxis(disk.y, right.normalized);
            return (yaw * pitch * direction).normalized;
        }

        void SetVisorTelegraph(bool telegraph)
        {
            if (visor == null)
            {
                return;
            }

            Renderer renderer = visor.GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }

            renderer.GetPropertyBlock(propertyBlock);
            Color color = telegraph ? new Color(1f, 0.55f, 0.85f, 1f) : visorIdle;
            propertyBlock.SetColor("_BaseColor", color);
            propertyBlock.SetColor("_Color", color);
            renderer.SetPropertyBlock(propertyBlock);
        }

        void Tint(Color color)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor("_BaseColor", color);
                propertyBlock.SetColor("_Color", color);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        void ClearTint()
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].SetPropertyBlock(null);
                }
            }
        }

        void BuildHealthBar()
        {
            var canvasObject = new GameObject("HealthBar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.layer = 2;
            canvasObject.transform.SetParent(transform, false);
            canvasObject.transform.localPosition = new Vector3(0f, role == EnemyBotRole.AirSkirmisher ? 1.85f : 2.85f, 0f);
            canvasObject.transform.localScale = Vector3.one * 0.012f;

            healthBarRoot = canvasObject.transform;
            healthCanvas = canvasObject.GetComponent<Canvas>();
            healthCanvas.renderMode = RenderMode.WorldSpace;
            healthCanvas.sortingOrder = 20;

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(140f, 22f);

            var background = CreateUiImage(canvasObject.transform, "Background", new Color(0.05f, 0.05f, 0.07f, 0.85f));
            Stretch(background.rectTransform);

            healthFill = CreateUiImage(canvasObject.transform, "Fill", new Color(0.86f, 0.22f, 0.55f, 0.95f));
            RectTransform fillRect = healthFill.rectTransform;
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = new Vector2(3f, 3f);
            fillRect.offsetMax = new Vector2(-3f, -3f);
            healthFill.type = Image.Type.Filled;
            healthFill.fillMethod = Image.FillMethod.Horizontal;
            healthFill.fillOrigin = 0;

            var labelObject = new GameObject("HpLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelObject.layer = 2;
            labelObject.transform.SetParent(canvasObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            Stretch(labelRect);
            healthLabel = labelObject.GetComponent<Text>();
            healthLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (healthLabel.font == null)
            {
                healthLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            healthLabel.fontSize = 14;
            healthLabel.alignment = TextAnchor.MiddleCenter;
            healthLabel.color = Color.white;
            healthLabel.raycastTarget = false;
        }

        void RefreshHealthBar()
        {
            if (healthFill != null)
            {
                healthFill.fillAmount = HealthNormalized;
                healthFill.color = Color.Lerp(new Color(0.9f, 0.22f, 0.18f), new Color(0.86f, 0.28f, 0.72f), HealthNormalized);
            }

            if (healthLabel != null)
            {
                healthLabel.text = Mathf.CeilToInt(health).ToString();
            }
        }

        void FaceHealthBar()
        {
            if (healthBarRoot == null || Camera.main == null)
            {
                return;
            }

            healthBarRoot.rotation = Quaternion.LookRotation(healthBarRoot.position - Camera.main.transform.position, Vector3.up);
        }

        static Image CreateUiImage(Transform parent, string name, Color color)
        {
            var imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            imageObject.layer = 2;
            imageObject.transform.SetParent(parent, false);
            Image image = imageObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            var material = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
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

    sealed class EnemyBreakShard : MonoBehaviour
    {
        Vector3 velocity;
        float life = 0.45f;

        public void Launch(Vector3 launchVelocity)
        {
            velocity = launchVelocity;
        }

        void Update()
        {
            velocity += Vector3.down * 18f * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(velocity * 40f * Time.deltaTime, Space.World);
            life -= Time.deltaTime;
            float scale = Mathf.Max(0.02f, transform.localScale.x * (life / 0.45f));
            transform.localScale = Vector3.one * scale;
            if (life <= 0f)
            {
                Destroy(gameObject);
            }
        }
    }
}
