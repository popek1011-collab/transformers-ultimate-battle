using System;
using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Greybox shooting target with world-space health, hit punch, clean break, and timed respawn.
    /// </summary>
    public sealed class TargetDummy : MonoBehaviour, IDamageableTarget, IMeleeReactive
    {
        public static event Action<TargetDummy, bool> AnyDamaged;

        [SerializeField] float maxHealth = 60f;
        [SerializeField] float respawnDelay = 3f;
        [SerializeField] bool strafing = false;
        [SerializeField] float strafeAmplitude = 4.5f;
        [SerializeField] float strafeSpeed = 1.35f;
        [SerializeField] Color healthyColor = new Color(0.86f, 0.28f, 0.22f, 1f);
        [SerializeField] Color hitFlashColor = new Color(1f, 0.95f, 0.55f, 1f);
        [SerializeField] float hitFlashDuration = 0.08f;
        [SerializeField] float hitPunchScale = 1.12f;
        [SerializeField] float hitPunchRecover = 14f;

        readonly HitReaction reaction = new HitReaction();

        float health;
        float flashTimer;
        float punch = 1f;
        float respawnTimer;
        bool alive = true;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        Vector3 baseScale;
        float strafePhase;
        Renderer[] renderers;
        Collider[] colliders;
        MaterialPropertyBlock propertyBlock;
        Canvas healthCanvas;
        Image healthFill;
        Text healthLabel;
        Transform healthBarRoot;

        public bool IsAlive => alive;
        public float HealthNormalized => maxHealth <= 0f ? 0f : Mathf.Clamp01(health / maxHealth);
        public Vector3 AimPoint => transform.position + Vector3.up * 1.55f;

        void Awake()
        {
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            baseScale = transform.localScale;
            health = maxHealth;
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            propertyBlock = new MaterialPropertyBlock();
            BuildHealthBar();
            ApplyAliveVisuals(true);
            RefreshHealthBar();
        }

        void Update()
        {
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

            reaction.Tick(Time.deltaTime);
            if (strafing && !reaction.Stunned)
            {
                strafePhase += Time.deltaTime * strafeSpeed;
                Vector3 offset = spawnRotation * Vector3.right * (Mathf.Sin(strafePhase) * strafeAmplitude);
                transform.position = spawnPosition + offset;
            }

            Vector3 position = transform.position;
            position.y = spawnPosition.y + reaction.LiftHeight;
            transform.position = position;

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
            FaceHealthBar();
        }

        void LateUpdate()
        {
            if (alive)
            {
                reaction.ApplyPose(transform);
            }
        }

        /// <summary>Dummies flinch and freeze like bots, and hop when uppercut, but never slide away.</summary>
        public void ApplyMeleeHit(MeleeImpact impact)
        {
            if (!alive)
            {
                return;
            }

            reaction.Begin(impact);
            flashTimer = Mathf.Max(flashTimer, impact.flashTime);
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
                BreakApart();
            }

            return true;
        }

        void BreakApart()
        {
            reaction.RestorePose(transform);
            reaction.Clear();
            alive = false;
            respawnTimer = respawnDelay;
            ApplyAliveVisuals(false);
            if (healthCanvas != null)
            {
                healthCanvas.enabled = false;
            }
        }

        void Respawn()
        {
            health = maxHealth;
            alive = true;
            flashTimer = 0f;
            punch = 1f;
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
            canvasObject.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            canvasObject.transform.localScale = Vector3.one * 0.012f;

            healthBarRoot = canvasObject.transform;
            healthCanvas = canvasObject.GetComponent<Canvas>();
            healthCanvas.renderMode = RenderMode.WorldSpace;
            healthCanvas.sortingOrder = 20;

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(140f, 22f);

            var background = CreateUiImage(canvasObject.transform, "Background", new Color(0.05f, 0.05f, 0.07f, 0.85f));
            Stretch(background.rectTransform);

            healthFill = CreateUiImage(canvasObject.transform, "Fill", new Color(0.28f, 0.86f, 0.42f, 0.95f));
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
                healthFill.color = Color.Lerp(new Color(0.9f, 0.22f, 0.18f), new Color(0.28f, 0.86f, 0.42f), HealthNormalized);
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
    }
}
