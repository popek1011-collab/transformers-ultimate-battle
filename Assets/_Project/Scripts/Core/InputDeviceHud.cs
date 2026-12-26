using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Minimal corner readout so the active input device is obvious while hot-swapping.
    /// </summary>
    public sealed class InputDeviceHud : MonoBehaviour
    {
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] CharacterFormController form = null;
        [SerializeField] RobotWeaponController weapon = null;
        [SerializeField] Text label = null;

        void Awake()
        {
            if (input == null)
            {
                input = FindAnyObjectByType<PlayerInputRouter>();
            }

            if (form == null && input != null)
            {
                form = input.GetComponent<CharacterFormController>();
            }

            if (form == null)
            {
                form = FindAnyObjectByType<CharacterFormController>();
            }

            if (weapon == null && input != null)
            {
                weapon = input.GetComponent<RobotWeaponController>();
            }

            if (weapon == null)
            {
                weapon = FindAnyObjectByType<RobotWeaponController>();
            }

            if (label == null)
            {
                label = BuildCornerLabel();
            }
        }

        void OnEnable()
        {
            if (input != null)
            {
                input.ActiveDeviceChanged += OnDeviceChanged;
            }

            Refresh();
        }

        void OnDisable()
        {
            if (input != null)
            {
                input.ActiveDeviceChanged -= OnDeviceChanged;
            }
        }

        void Update()
        {
            Refresh();
        }

        void OnDeviceChanged(ActiveInputDeviceKind _)
        {
            Refresh();
        }

        void Refresh()
        {
            if (label == null)
            {
                return;
            }

            if (form == null || !form.isActiveAndEnabled)
            {
                form = FindAnyObjectByType<CharacterFormController>();
            }

            if (weapon == null || !weapon.isActiveAndEnabled)
            {
                weapon = FindAnyObjectByType<RobotWeaponController>();
            }

            if (input == null || !input.isActiveAndEnabled)
            {
                input = form != null ? form.GetComponent<PlayerInputRouter>() : FindAnyObjectByType<PlayerInputRouter>();
            }

            bool gamepad = input != null && input.IsGamepadActive;
            string device = gamepad ? "Input: Gamepad" : "Input: Keyboard & Mouse";
            string characterLabel = form != null ? form.CharacterHudLabel : "Character: Torque (Ground)";
            string formLabel = form != null ? form.FormHudLabel : "Form: Robot";
            string weaponLabel = weapon != null ? weapon.WeaponModeLabel : (form != null && form.IsAirVehicle ? "JET BLASTERS" : (form != null && form.IsVehicle ? "CAR BLASTERS" : "ROBOT CANNON"));
            label.text = characterLabel + "\n" + formLabel + "\n" + weaponLabel + "\n" + device;
        }

        Text BuildCornerLabel()
        {
            var canvasObject = new GameObject("InputDeviceHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var textObject = new GameObject("DeviceLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textObject.transform.SetParent(canvasObject.transform, false);

            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(24f, -24f);
            rect.sizeDelta = new Vector2(720f, 148f);

            Text text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (text.font == null)
            {
                text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            text.fontSize = 28;
            text.alignment = TextAnchor.UpperLeft;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;

            var outline = textObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }
    }
}
