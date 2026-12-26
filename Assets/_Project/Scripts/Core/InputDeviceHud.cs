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
        [SerializeField] Text label = null;

        void Awake()
        {
            if (input == null)
            {
                input = FindAnyObjectByType<PlayerInputRouter>();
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

            bool gamepad = input != null && input.IsGamepadActive;
            label.text = gamepad ? "Input: Gamepad" : "Input: Keyboard & Mouse";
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
            rect.sizeDelta = new Vector2(640f, 48f);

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
