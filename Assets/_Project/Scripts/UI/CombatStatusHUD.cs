using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Player HP bar, eliminations counter, damage vignette, and respawn banner.
    /// Leaves the existing character HUD, crosshair, and ammo readout untouched.
    /// </summary>
    public sealed class CombatStatusHUD : MonoBehaviour
    {
        Image hpFill;
        Text hpLabel;
        Text koLabel;
        Text respawnLabel;
        Image[] vignette;
        float vignetteTimer;
        int eliminations;
        PlayerHealth health;

        void Awake()
        {
            BuildHud();
        }

        void OnEnable()
        {
            EnemyBotController.AnyEliminated += OnEnemyEliminated;
            SquadBot.HitByPlayer += OnSquadBotHit;
            BindHealth();
        }

        void OnDisable()
        {
            EnemyBotController.AnyEliminated -= OnEnemyEliminated;
            SquadBot.HitByPlayer -= OnSquadBotHit;
            UnbindHealth();
        }

        void Update()
        {
            if (health == null)
            {
                BindHealth();
            }

            RefreshHealth();
            RefreshRespawn();
            TickVignette();
        }

        void BindHealth()
        {
            UnbindHealth();
            health = PlayerHealth.Instance != null ? PlayerHealth.Instance : FindAnyObjectByType<PlayerHealth>();
            if (health != null)
            {
                health.Damaged += OnPlayerDamaged;
                health.HealthChanged += RefreshHealth;
            }
        }

        void UnbindHealth()
        {
            if (health == null)
            {
                return;
            }

            health.Damaged -= OnPlayerDamaged;
            health.HealthChanged -= RefreshHealth;
        }

        void OnPlayerDamaged(float _)
        {
            vignetteTimer = 0.28f;
        }

        void OnSquadBotHit(SquadBot _, bool eliminated)
        {
            if (eliminated)
            {
                CountKnockout();
            }
        }

        void OnEnemyEliminated(EnemyBotController _)
        {
            CountKnockout();
        }

        void CountKnockout()
        {
            eliminations++;
            if (koLabel != null)
            {
                koLabel.text = "KO: " + eliminations;
            }
        }

        void RefreshHealth()
        {
            if (hpFill == null || hpLabel == null)
            {
                return;
            }

            float normalized = health != null ? health.HealthNormalized : 1f;
            float current = health != null ? health.CurrentHealth : 120f;
            float max = health != null ? health.MaxHealth : 120f;
            hpFill.fillAmount = normalized;
            hpFill.color = Color.Lerp(new Color(0.9f, 0.18f, 0.16f, 0.95f), new Color(0.28f, 0.86f, 0.48f, 0.95f), normalized);
            hpLabel.text = "HP  " + Mathf.CeilToInt(current) + " / " + Mathf.CeilToInt(max);
        }

        void RefreshRespawn()
        {
            if (respawnLabel == null)
            {
                return;
            }

            bool show = health != null && health.IsRespawning && !GamePauseState.IsMatchOver;
            respawnLabel.enabled = show;
            if (show)
            {
                respawnLabel.text = "RESPAWNING IN " + health.RespawnCountdown + "...";
            }
        }

        void TickVignette()
        {
            if (vignette == null)
            {
                return;
            }

            float alpha = 0f;
            if (GamePauseState.IsMatchOver)
            {
                // Time has stopped, so the flash would never fade by itself.
                vignetteTimer = 0f;
            }

            if (vignetteTimer > 0f)
            {
                vignetteTimer -= Time.deltaTime;
                alpha = Mathf.Clamp01(vignetteTimer / 0.28f) * 0.72f;
            }

            for (int i = 0; i < vignette.Length; i++)
            {
                Color color = vignette[i].color;
                color.a = alpha;
                vignette[i].color = color;
                vignette[i].enabled = alpha > 0.01f;
            }
        }

        void BuildHud()
        {
            var canvasObject = new GameObject("CombatStatusHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            vignette = new Image[4];
            vignette[0] = CreateVignette(canvasObject.transform, "Vignette_Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 140f));
            vignette[1] = CreateVignette(canvasObject.transform, "Vignette_Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 140f));
            vignette[2] = CreateVignette(canvasObject.transform, "Vignette_Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(140f, 0f));
            vignette[3] = CreateVignette(canvasObject.transform, "Vignette_Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(140f, 0f));

            var hpRoot = new GameObject("PlayerHealthBar", typeof(RectTransform));
            hpRoot.transform.SetParent(canvasObject.transform, false);
            RectTransform hpRect = hpRoot.GetComponent<RectTransform>();
            hpRect.anchorMin = new Vector2(0f, 0f);
            hpRect.anchorMax = new Vector2(0f, 0f);
            hpRect.pivot = new Vector2(0f, 0f);
            hpRect.anchoredPosition = new Vector2(28f, 28f);
            hpRect.sizeDelta = new Vector2(280f, 54f);

            Image hpBackground = CreateUiImage(hpRoot.transform, "Background", new Color(0.05f, 0.05f, 0.07f, 0.82f));
            Stretch(hpBackground.rectTransform);

            hpFill = CreateUiImage(hpRoot.transform, "Fill", new Color(0.28f, 0.86f, 0.48f, 0.95f));
            RectTransform fillRect = hpFill.rectTransform;
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = new Vector2(6f, 22f);
            fillRect.offsetMax = new Vector2(-6f, -6f);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillOrigin = 0;

            hpLabel = CreateLabel(hpRoot.transform, "HpLabel", 18, TextAnchor.LowerLeft, new Vector2(10f, 4f), new Vector2(260f, 20f), new Vector2(0f, 0f));
            hpLabel.text = "HP  120 / 120";

            koLabel = CreateLabel(canvasObject.transform, "KoLabel", 28, TextAnchor.UpperRight, new Vector2(-28f, -24f), new Vector2(240f, 40f), new Vector2(1f, 1f));
            koLabel.alignment = TextAnchor.UpperRight;
            koLabel.text = "KO: 0";

            respawnLabel = CreateLabel(canvasObject.transform, "RespawnBanner", 42, TextAnchor.MiddleCenter, new Vector2(0f, 80f), new Vector2(720f, 64f), new Vector2(0.5f, 0.5f));
            respawnLabel.alignment = TextAnchor.MiddleCenter;
            respawnLabel.color = new Color(1f, 0.86f, 0.32f, 1f);
            respawnLabel.enabled = false;
        }

        static Image CreateVignette(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
        {
            Image image = CreateUiImage(parent, name, new Color(0.85f, 0.05f, 0.08f, 0f));
            RectTransform rect = image.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            image.enabled = false;
            return image;
        }

        static Text CreateLabel(Transform parent, string name, int fontSize, TextAnchor anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = pivot;
            rect.anchorMax = pivot;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Text text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (text.font == null)
            {
                text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = textObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        static Image CreateUiImage(Transform parent, string name, Color color)
        {
            var imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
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
