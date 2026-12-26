using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Center crosshair that blooms with weapon spread, plus hitmarkers and a compact ammo readout.
    /// Leaves the existing corner input-device HUD untouched.
    /// </summary>
    public sealed class CrosshairHUD : MonoBehaviour
    {
        [SerializeField] RobotWeaponController weapon = null;
        [SerializeField] CharacterFormController form = null;
        [SerializeField] float baseGap = 10f;
        [SerializeField] float maxExtraGap = 22f;
        [SerializeField] float hitmarkerDuration = 0.12f;
        [SerializeField] float killmarkerDuration = 0.22f;

        RectTransform[] arms;
        Image[] armImages;
        Image[] hitmarkerImages;
        Text ammoLabel;
        float hitmarkerTimer;
        float killmarkerTimer;
        Color idleColor = new Color(0.95f, 0.97f, 1f, 0.92f);
        Color hitColor = new Color(1f, 0.92f, 0.35f, 1f);
        Color killColor = new Color(1f, 0.28f, 0.22f, 1f);

        void Awake()
        {
            if (weapon == null)
            {
                weapon = FindAnyObjectByType<RobotWeaponController>();
            }

            if (form == null && weapon != null)
            {
                form = weapon.GetComponent<CharacterFormController>();
            }

            BuildHud();
        }

        void OnEnable()
        {
            TargetDummy.AnyDamaged += OnDummyDamaged;
        }

        void OnDisable()
        {
            TargetDummy.AnyDamaged -= OnDummyDamaged;
        }

        void Update()
        {
            if (weapon == null)
            {
                weapon = FindAnyObjectByType<RobotWeaponController>();
            }

            if (form == null)
            {
                form = FindAnyObjectByType<CharacterFormController>();
            }

            UpdateCrosshair();
            UpdateHitmarker();
            UpdateAmmo();
        }

        void OnDummyDamaged(TargetDummy dummy, bool eliminated)
        {
            if (eliminated)
            {
                killmarkerTimer = killmarkerDuration;
                hitmarkerTimer = 0f;
            }
            else
            {
                hitmarkerTimer = hitmarkerDuration;
            }
        }

        void UpdateCrosshair()
        {
            float spread = weapon != null ? weapon.SpreadNormalized : 0f;
            float gap = baseGap + maxExtraGap * spread;
            if (arms == null)
            {
                return;
            }

            bool vehicle = form != null && form.IsVehicle;
            Color color = idleColor;
            if (vehicle)
            {
                color.a = 0.18f;
            }

            for (int i = 0; i < 4; i++)
            {
                armImages[i].enabled = !vehicle || color.a > 0.01f;
                armImages[i].color = color;
            }

            arms[0].anchoredPosition = new Vector2(0f, gap);
            arms[1].anchoredPosition = new Vector2(0f, -gap);
            arms[2].anchoredPosition = new Vector2(-gap, 0f);
            arms[3].anchoredPosition = new Vector2(gap, 0f);
        }

        void UpdateHitmarker()
        {
            if (hitmarkerImages == null)
            {
                return;
            }

            bool kill = killmarkerTimer > 0f;
            bool hit = hitmarkerTimer > 0f;
            Color color = kill ? killColor : hitColor;
            float alpha = 0f;
            if (kill)
            {
                killmarkerTimer -= Time.deltaTime;
                alpha = Mathf.Clamp01(killmarkerTimer / killmarkerDuration);
            }
            else if (hit)
            {
                hitmarkerTimer -= Time.deltaTime;
                alpha = Mathf.Clamp01(hitmarkerTimer / hitmarkerDuration);
            }

            color.a = alpha;
            for (int i = 0; i < hitmarkerImages.Length; i++)
            {
                hitmarkerImages[i].enabled = alpha > 0.01f;
                hitmarkerImages[i].color = color;
                hitmarkerImages[i].rectTransform.localScale = Vector3.one * (kill ? 1.25f : 1f);
            }
        }

        void UpdateAmmo()
        {
            if (ammoLabel == null)
            {
                return;
            }

            if (weapon == null)
            {
                ammoLabel.text = string.Empty;
                return;
            }

            if (form != null && form.IsVehicle)
            {
                ammoLabel.text = string.Empty;
                return;
            }

            if (weapon.IsReloading)
            {
                ammoLabel.text = "RELOADING";
                ammoLabel.color = new Color(1f, 0.78f, 0.28f, 0.95f);
                return;
            }

            ammoLabel.color = Color.white;
            ammoLabel.text = weapon.Ammo + "  /  " + weapon.MagazineSize;
        }

        void BuildHud()
        {
            var canvasObject = new GameObject("CrosshairHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var root = new GameObject("Crosshair", typeof(RectTransform));
            root.transform.SetParent(canvasObject.transform, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = new Vector2(80f, 80f);

            arms = new RectTransform[4];
            armImages = new Image[4];
            arms[0] = CreateArm(root.transform, "Arm_Up", new Vector2(3f, 12f));
            arms[1] = CreateArm(root.transform, "Arm_Down", new Vector2(3f, 12f));
            arms[2] = CreateArm(root.transform, "Arm_Left", new Vector2(12f, 3f));
            arms[3] = CreateArm(root.transform, "Arm_Right", new Vector2(12f, 3f));
            for (int i = 0; i < 4; i++)
            {
                armImages[i] = arms[i].GetComponent<Image>();
            }

            hitmarkerImages = new Image[4];
            hitmarkerImages[0] = CreateHitTick(root.transform, "Hit_NE", new Vector2(10f, 10f), 45f);
            hitmarkerImages[1] = CreateHitTick(root.transform, "Hit_NW", new Vector2(-10f, 10f), -45f);
            hitmarkerImages[2] = CreateHitTick(root.transform, "Hit_SE", new Vector2(10f, -10f), -45f);
            hitmarkerImages[3] = CreateHitTick(root.transform, "Hit_SW", new Vector2(-10f, -10f), 45f);

            var ammoObject = new GameObject("AmmoLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            ammoObject.transform.SetParent(canvasObject.transform, false);
            RectTransform ammoRect = ammoObject.GetComponent<RectTransform>();
            ammoRect.anchorMin = new Vector2(0.5f, 0f);
            ammoRect.anchorMax = new Vector2(0.5f, 0f);
            ammoRect.pivot = new Vector2(0.5f, 0f);
            ammoRect.anchoredPosition = new Vector2(0f, 36f);
            ammoRect.sizeDelta = new Vector2(420f, 42f);

            ammoLabel = ammoObject.GetComponent<Text>();
            ammoLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (ammoLabel.font == null)
            {
                ammoLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            ammoLabel.fontSize = 28;
            ammoLabel.alignment = TextAnchor.MiddleCenter;
            ammoLabel.color = Color.white;
            ammoLabel.raycastTarget = false;
            var outline = ammoObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        RectTransform CreateArm(Transform parent, string name, Vector2 size)
        {
            var armObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            armObject.transform.SetParent(parent, false);
            RectTransform rect = armObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            Image image = armObject.GetComponent<Image>();
            image.color = idleColor;
            image.raycastTarget = false;
            return rect;
        }

        Image CreateHitTick(Transform parent, string name, Vector2 position, float zRotation)
        {
            var tickObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            tickObject.transform.SetParent(parent, false);
            RectTransform rect = tickObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(12f, 3f);
            rect.localRotation = Quaternion.Euler(0f, 0f, zRotation);
            Image image = tickObject.GetComponent<Image>();
            image.color = hitColor;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }
    }
}
