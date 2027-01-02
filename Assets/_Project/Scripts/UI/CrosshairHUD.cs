using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Center crosshair that blooms with weapon spread, plus hitmarkers and a compact ammo readout.
    /// Robot Mode stays tight and bright; Car Mode opens into a wider amber reticle.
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
        const float HeightBarLength = 120f;

        Image centerPip;
        Image heightTrack;
        Image heightNotch;
        AirVehicleController air;
        Text ammoLabel;
        Text weaponModeLabel;
        Text stowedLabel;
        int shownSlot = -1;
        string shownWeapon;
        float swapPulse;
        float hitmarkerTimer;
        float killmarkerTimer;
        Color idleColor = new Color(0.95f, 0.97f, 1f, 0.92f);
        Color vehicleColor = new Color(1f, 0.7f, 0.28f, 0.7f);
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
            EnemyBotController.AnyDamaged += OnEnemyDamaged;
            SquadBot.HitByPlayer += OnSquadBotHit;
        }

        void OnDisable()
        {
            TargetDummy.AnyDamaged -= OnDummyDamaged;
            EnemyBotController.AnyDamaged -= OnEnemyDamaged;
            SquadBot.HitByPlayer -= OnSquadBotHit;
        }

        void Update()
        {
            if (weapon == null || !weapon.isActiveAndEnabled)
            {
                weapon = FindAnyObjectByType<RobotWeaponController>();
            }

            if (form == null || !form.isActiveAndEnabled)
            {
                form = weapon != null ? weapon.GetComponent<CharacterFormController>() : FindAnyObjectByType<CharacterFormController>();
            }

            UpdateCrosshair();
            UpdateHeightMarker();
            UpdateHitmarker();
            UpdateAmmo();
        }

        void OnDummyDamaged(TargetDummy dummy, bool eliminated)
        {
            FlashHitmarker(eliminated);
        }

        void OnEnemyDamaged(EnemyBotController bot, bool eliminated)
        {
            FlashHitmarker(eliminated);
        }

        void OnSquadBotHit(SquadBot bot, bool eliminated)
        {
            FlashHitmarker(eliminated);
        }

        void FlashHitmarker(bool eliminated)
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
            bool vehicle = (form != null && form.IsAltMode) || (weapon != null && weapon.IsVehicleWeapon);
            float gap = vehicle
                ? 22f + 30f * spread
                : baseGap + maxExtraGap * spread;
            if (weapon != null && weapon.IsSecondaryActive)
            {
                gap += Mathf.Min(18f, weapon.CurrentSpreadDegrees * 3f);
            }

            if (arms == null)
            {
                return;
            }

            Color color = vehicle ? vehicleColor : idleColor;
            Vector2 verticalSize = vehicle ? new Vector2(5f, 16f) : new Vector2(3f, 12f);
            Vector2 horizontalSize = vehicle ? new Vector2(16f, 5f) : new Vector2(12f, 3f);

            for (int i = 0; i < 4; i++)
            {
                armImages[i].enabled = true;
                armImages[i].color = color;
            }

            arms[0].sizeDelta = verticalSize;
            arms[1].sizeDelta = verticalSize;
            arms[2].sizeDelta = horizontalSize;
            arms[3].sizeDelta = horizontalSize;
            arms[0].anchoredPosition = new Vector2(0f, gap);
            arms[1].anchoredPosition = new Vector2(0f, -gap);
            arms[2].anchoredPosition = new Vector2(-gap, 0f);
            arms[3].anchoredPosition = new Vector2(gap, 0f);

            if (centerPip != null)
            {
                centerPip.enabled = !vehicle;
                centerPip.color = idleColor;
            }
        }

        /// <summary>Small bar beside the crosshair while hovering. The notch turns amber at the soft ceiling.</summary>
        void UpdateHeightMarker()
        {
            if (heightTrack == null)
            {
                return;
            }

            bool show = form != null && form.IsAirVehicle;
            if (show && (air == null || air.gameObject != form.gameObject))
            {
                air = form.GetComponent<AirVehicleController>();
            }

            show = show && air != null && air.Config != null && air.Config.showHeightMarker;
            heightTrack.enabled = show;
            heightNotch.enabled = show;
            if (show)
            {
                heightNotch.rectTransform.anchoredPosition = new Vector2(150f, (air.Height01 - 0.5f) * HeightBarLength);
                heightNotch.color = air.AtSoftCeiling ? vehicleColor : idleColor;
            }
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

            bool vehicle = (form != null && form.IsAltMode) || weapon.IsVehicleWeapon;
            string mode = weapon.WeaponModeLabel;
            if (weaponModeLabel != null)
            {
                bool showSlot = weapon.HasSecondary && weapon.ActiveSlot > 0;
                weaponModeLabel.text = showSlot ? "[" + weapon.ActiveSlot + "]  " + mode : mode;
                PulseOnSwap(mode);
                weaponModeLabel.color = vehicle
                    ? new Color(1f, 0.72f, 0.32f, 0.95f)
                    : new Color(0.92f, 0.96f, 1f, 0.95f);
            }

            if (stowedLabel != null)
            {
                bool showStowed = weapon.HasSecondary && weapon.ActiveSlot > 0;
                stowedLabel.text = showStowed
                    ? "[" + (3 - weapon.ActiveSlot) + "]  " + weapon.StowedWeaponLabel + (weapon.HasBeam ? string.Empty : "   " + weapon.StowedAmmo)
                    : string.Empty;
            }

            if (weapon.IsBeamActive)
            {
                ammoLabel.text = "HOLD FIRE";
                ammoLabel.color = new Color(0.45f, 1f, 0.58f, 1f);
                return;
            }

            if (weapon.IsReloading)
            {
                ammoLabel.text = "RELOADING";
                ammoLabel.color = new Color(1f, 0.78f, 0.28f, 0.95f);
                return;
            }

            ammoLabel.color = vehicle ? new Color(1f, 0.86f, 0.62f, 1f) : Color.white;
            ammoLabel.text = weapon.Ammo + "  /  " + weapon.MagazineSize;
        }

        void PulseOnSwap(string mode)
        {
            if (weapon.ActiveSlot != shownSlot || mode != shownWeapon)
            {
                shownSlot = weapon.ActiveSlot;
                shownWeapon = mode;
                swapPulse = 1f;
            }

            swapPulse = Mathf.MoveTowards(swapPulse, 0f, Time.deltaTime * 6f);
            weaponModeLabel.rectTransform.localScale = Vector3.one * (1f + 0.3f * swapPulse);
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

            RectTransform track = CreateArm(root.transform, "HeightTrack", new Vector2(2f, HeightBarLength));
            track.anchoredPosition = new Vector2(150f, 0f);
            heightTrack = track.GetComponent<Image>();
            heightTrack.color = new Color(0.95f, 0.97f, 1f, 0.25f);
            heightTrack.enabled = false;
            heightNotch = CreateArm(root.transform, "HeightNotch", new Vector2(14f, 4f)).GetComponent<Image>();
            heightNotch.enabled = false;

            hitmarkerImages = new Image[4];
            hitmarkerImages[0] = CreateHitTick(root.transform, "Hit_NE", new Vector2(10f, 10f), 45f);
            hitmarkerImages[1] = CreateHitTick(root.transform, "Hit_NW", new Vector2(-10f, 10f), -45f);
            hitmarkerImages[2] = CreateHitTick(root.transform, "Hit_SE", new Vector2(10f, -10f), -45f);
            hitmarkerImages[3] = CreateHitTick(root.transform, "Hit_SW", new Vector2(-10f, -10f), 45f);

            var pipObject = new GameObject("CenterPip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pipObject.transform.SetParent(root.transform, false);
            RectTransform pipRect = pipObject.GetComponent<RectTransform>();
            pipRect.anchorMin = new Vector2(0.5f, 0.5f);
            pipRect.anchorMax = new Vector2(0.5f, 0.5f);
            pipRect.pivot = new Vector2(0.5f, 0.5f);
            pipRect.sizeDelta = new Vector2(3f, 3f);
            centerPip = pipObject.GetComponent<Image>();
            centerPip.color = idleColor;
            centerPip.raycastTarget = false;

            var modeObject = new GameObject("WeaponModeLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            modeObject.transform.SetParent(canvasObject.transform, false);
            RectTransform modeRect = modeObject.GetComponent<RectTransform>();
            modeRect.anchorMin = new Vector2(0.5f, 0f);
            modeRect.anchorMax = new Vector2(0.5f, 0f);
            modeRect.pivot = new Vector2(0.5f, 0f);
            modeRect.anchoredPosition = new Vector2(0f, 72f);
            modeRect.sizeDelta = new Vector2(420f, 28f);
            weaponModeLabel = modeObject.GetComponent<Text>();
            weaponModeLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (weaponModeLabel.font == null)
            {
                weaponModeLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            weaponModeLabel.fontSize = 20;
            weaponModeLabel.alignment = TextAnchor.MiddleCenter;
            weaponModeLabel.color = Color.white;
            weaponModeLabel.raycastTarget = false;
            var modeOutline = modeObject.AddComponent<Outline>();
            modeOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            modeOutline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject stowedObject = Instantiate(modeObject, canvasObject.transform, false);
            stowedObject.name = "StowedWeaponLabel";
            stowedObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 104f);
            stowedLabel = stowedObject.GetComponent<Text>();
            stowedLabel.fontSize = 15;
            stowedLabel.color = new Color(0.78f, 0.84f, 0.92f, 0.7f);
            stowedLabel.text = string.Empty;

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
