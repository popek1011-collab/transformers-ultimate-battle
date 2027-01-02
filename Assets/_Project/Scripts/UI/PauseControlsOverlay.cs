using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Kid-friendly Pause & Controls overlay. Esc / Start / Menu freezes the sandbox,
    /// shows a two-column cheat sheet, and offers Resume, Reset Arena, and Quit Game.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public sealed class PauseControlsOverlay : MonoBehaviour
    {
        Canvas overlayCanvas;
        GameObject overlayRoot;
        GameObject hintRoot;
        Button[] buttons;
        Image[] buttonImages;
        Text[] buttonLabels;
        int selectedIndex;
        float nextNavTime;
        bool overlayVisible;

        static readonly Color ButtonIdle = new Color(0.12f, 0.16f, 0.22f, 0.96f);
        static readonly Color ButtonSelected = new Color(0.86f, 0.52f, 0.12f, 0.98f);
        static readonly Color ButtonHover = new Color(0.22f, 0.42f, 0.62f, 0.98f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WatchSceneLoads()
        {
            // This runs once per launch, so also listen for reloads. Otherwise Reset Arena would lose the menu.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureOverlayExists();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureOverlayExists();
        }

        static void EnsureOverlayExists()
        {
            if (GameObject.Find("Player_Torque_Greybox") == null)
            {
                return;
            }

            if (FindAnyObjectByType<PauseControlsOverlay>() != null)
            {
                return;
            }

            var host = new GameObject("PauseControlsOverlay");
            host.AddComponent<PauseControlsOverlay>();
        }

        void Awake()
        {
            ArenaSession.ResetTime();
            BuildUi();
            SetPaused(false, true);
        }

        void OnDestroy()
        {
            if (GamePauseState.IsPaused)
            {
                ArenaSession.ResetTime();
            }
        }

        void Update()
        {
            if (GamePauseState.IsMatchOver || GamePauseState.IsPreMatch)
            {
                // The result screen or the pre-match panel owns the controls.
                hintRoot.SetActive(false);
                return;
            }

            if (PausePressedThisFrame())
            {
                SetPaused(!GamePauseState.IsPaused, false);
                return;
            }

            if (!GamePauseState.IsPaused)
            {
                hintRoot.SetActive(true);
                return;
            }

            TickMenuNavigation();
            TickPointer();
        }

        void SetPaused(bool paused, bool silent)
        {
            GamePauseState.SetPaused(paused);
            // Closing the menu during the countdown goes back to the countdown, not into the match.
            Time.timeScale = paused || GamePauseState.IsCountdown ? 0f : 1f;
            overlayVisible = paused;
            if (overlayRoot != null)
            {
                overlayRoot.SetActive(paused);
            }

            if (hintRoot != null)
            {
                hintRoot.SetActive(!paused);
            }

            ApplyGameplayLock(paused);
            ApplyCursor(paused);
            selectedIndex = 0;
            RefreshButtonVisuals();

            if (!silent && paused)
            {
                nextNavTime = Time.unscaledTime + 0.18f;
            }
        }

        void ApplyGameplayLock(bool paused)
        {
            bool respawning = PlayerHealth.Instance != null && PlayerHealth.Instance.IsRespawning;
            ArenaSession.SetHeroesLocked(paused || respawning || GamePauseState.IsCountdown);
        }

        void ApplyCursor(bool paused)
        {
            if (paused)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void TickMenuNavigation()
        {
            if (Time.unscaledTime < nextNavTime)
            {
                if (ConfirmPressedThisFrame())
                {
                    ActivateSelected();
                }

                return;
            }

            int move = ReadNavMove();
            if (move != 0)
            {
                selectedIndex = (selectedIndex + move + buttons.Length) % buttons.Length;
                nextNavTime = Time.unscaledTime + 0.18f;
                RefreshButtonVisuals();
            }

            if (ConfirmPressedThisFrame())
            {
                ActivateSelected();
            }
        }

        void TickPointer()
        {
            if (Mouse.current == null || buttons == null)
            {
                return;
            }

            Vector2 pointer = Mouse.current.position.ReadValue();
            int hover = -1;
            for (int i = 0; i < buttons.Length; i++)
            {
                RectTransform rect = buttons[i].transform as RectTransform;
                if (rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, pointer, null))
                {
                    hover = i;
                    break;
                }
            }

            if (hover >= 0 && hover != selectedIndex)
            {
                selectedIndex = hover;
                RefreshButtonVisuals();
            }

            if (hover >= 0 && Mouse.current.leftButton.wasPressedThisFrame)
            {
                selectedIndex = hover;
                ActivateSelected();
            }
        }

        void ActivateSelected()
        {
            if (selectedIndex == 0)
            {
                ResumeGame();
            }
            else if (selectedIndex == 1)
            {
                ResetArena();
            }
            else
            {
                QuitGame();
            }
        }

        public void ResumeGame()
        {
            SetPaused(false, false);
        }

        public void ResetArena()
        {
            ArenaSession.Reload();
        }

        public void QuitGame()
        {
            ArenaSession.Quit();
        }

        static bool PausePressedThisFrame()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                return true;
            }

            Gamepad pad = Gamepad.current;
            if (pad == null)
            {
                return false;
            }

            if (pad.startButton.wasPressedThisFrame)
            {
                return true;
            }

            ButtonControl menuButton = pad.TryGetChildControl<ButtonControl>("menu");
            return menuButton != null && menuButton.wasPressedThisFrame;
        }

        internal static bool ConfirmPressedThisFrame()
        {
            if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                return true;
            }

            Gamepad pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        internal static int ReadNavMove()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame)
                {
                    return -1;
                }

                if (Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.sKey.wasPressedThisFrame)
                {
                    return 1;
                }
            }

            Gamepad pad = Gamepad.current;
            if (pad == null)
            {
                return 0;
            }

            if (pad.dpad.up.wasPressedThisFrame)
            {
                return -1;
            }

            if (pad.dpad.down.wasPressedThisFrame)
            {
                return 1;
            }

            float stickY = pad.leftStick.ReadValue().y;
            if (stickY > 0.65f)
            {
                return -1;
            }

            if (stickY < -0.65f)
            {
                return 1;
            }

            return 0;
        }

        /// <summary>Left is -1, right is 1.</summary>
        internal static int ReadNavSide()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
                {
                    return -1;
                }

                if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
                {
                    return 1;
                }
            }

            Gamepad pad = Gamepad.current;
            if (pad == null)
            {
                return 0;
            }

            float stickX = pad.leftStick.ReadValue().x;
            if (pad.dpad.left.wasPressedThisFrame || stickX < -0.65f)
            {
                return -1;
            }

            return pad.dpad.right.wasPressedThisFrame || stickX > 0.65f ? 1 : 0;
        }

        void RefreshButtonVisuals()
        {
            if (buttonImages == null)
            {
                return;
            }

            for (int i = 0; i < buttonImages.Length; i++)
            {
                bool selected = i == selectedIndex;
                buttonImages[i].color = selected ? ButtonSelected : ButtonIdle;
                if (buttonLabels != null && buttonLabels[i] != null)
                {
                    buttonLabels[i].color = selected ? new Color(0.08f, 0.07f, 0.05f, 1f) : Color.white;
                }
            }

            _ = ButtonHover;
            _ = overlayCanvas;
            _ = overlayVisible;
        }

        void BuildUi()
        {
            var canvasObject = new GameObject("PauseControlsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            overlayCanvas = canvasObject.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 220;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            hintRoot = new GameObject("PauseHint", typeof(RectTransform));
            hintRoot.transform.SetParent(canvasObject.transform, false);
            RectTransform hintRect = hintRoot.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(1f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(1f, 0f);
            hintRect.anchoredPosition = new Vector2(-28f, 28f);
            hintRect.sizeDelta = new Vector2(360f, 32f);
            Text hint = CreateLabel(hintRoot.transform, "HintLabel", 18, TextAnchor.LowerRight, Vector2.zero, new Vector2(360f, 32f), new Vector2(1f, 0f));
            hint.text = "ESC / START: Controls";
            hint.color = new Color(0.92f, 0.94f, 0.98f, 0.72f);

            overlayRoot = new GameObject("PauseOverlay", typeof(RectTransform));
            overlayRoot.transform.SetParent(canvasObject.transform, false);
            Stretch(overlayRoot.GetComponent<RectTransform>());

            Image dim = CreateUiImage(overlayRoot.transform, "Dim", new Color(0.02f, 0.03f, 0.05f, 0.78f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(overlayRoot.transform, false);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(1180f, 880f);
            Image panelImage = panel.GetComponent<Image>();
            panelImage.color = new Color(0.07f, 0.09f, 0.13f, 0.97f);
            panelImage.raycastTarget = true;

            Text title = CreateLabel(panel.transform, "Title", 48, TextAnchor.MiddleCenter, new Vector2(0f, 380f), new Vector2(900f, 60f), new Vector2(0.5f, 0.5f));
            title.text = "PAUSED";
            title.fontStyle = FontStyle.Bold;

            Text subtitle = CreateLabel(panel.transform, "Subtitle", 26, TextAnchor.MiddleCenter, new Vector2(0f, 330f), new Vector2(900f, 36f), new Vector2(0.5f, 0.5f));
            subtitle.text = "MetalShift: Ultimate Battle — Controls";
            subtitle.color = new Color(1f, 0.82f, 0.32f, 1f);

            // A 5v5 match keeps the hero picked before the start.
            bool heroLocked = FindAnyObjectByType<SquadMatchSetup>() != null;
            CreateColumn(panel.transform, "KeyboardColumn", new Vector2(-270f, 50f), "Keyboard + Mouse", new[]
            {
                "Move                  WASD / Arrows",
                "Aim / Look            Mouse",
                "Jump / Hover Height   Space, Left Ctrl / C",
                "Drift (Car)           Turn hard at speed",
                "Fire                  Left Click",
                "Reload                R",
                "Melee                 F or V  (hold, release = Slam)",
                "Swap Weapon           Q or Mouse Wheel",
                "Transform             Left Shift or E",
                "Shield (Tanks)        Left Alt",
                "Swap Hero             " + (heroLocked ? "After the match" : "1 Torque  /  2 Kestrel"),
                "Pause                 Esc"
            });

            CreateColumn(panel.transform, "GamepadColumn", new Vector2(270f, 50f), "Controller", new[]
            {
                "Move                  Left Stick",
                "Aim / Look            Right Stick",
                "Jump / Hover Height   A / Cross, B / Circle",
                "Drift (Car)           Turn hard at speed",
                "Fire                  Right Trigger",
                "Reload                X / Square",
                "Melee                 R3  (hold, release = Slam)",
                "Swap Weapon           D-Pad Up / Down",
                "Transform             Y / Triangle",
                "Shield (Tanks)        RB / R1",
                "Swap Hero             " + (heroLocked ? "After the match" : "D-Pad Left / Right"),
                "Pause                 Start / Menu"
            });

            buttons = new Button[3];
            buttonImages = new Image[3];
            buttonLabels = new Text[3];
            buttons[0] = CreateMenuButton(panel.transform, "ResumeButton", "RESUME", new Vector2(0f, -230f), 0);
            buttons[1] = CreateMenuButton(panel.transform, "ResetButton", "RESET ARENA", new Vector2(0f, -302f), 1);
            buttons[2] = CreateMenuButton(panel.transform, "QuitButton", "QUIT GAME", new Vector2(0f, -374f), 2);

            Text footer = CreateLabel(panel.transform, "Footer", 18, TextAnchor.MiddleCenter, new Vector2(0f, -424f), new Vector2(1000f, 28f), new Vector2(0.5f, 0.5f));
            footer.text = "Arrows / D-Pad to choose    Enter / A to confirm    Esc / Start to resume";
            footer.color = new Color(0.82f, 0.86f, 0.92f, 0.9f);

            overlayRoot.SetActive(false);
        }

        void CreateColumn(Transform parent, string name, Vector2 position, string header, string[] lines)
        {
            var column = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            column.transform.SetParent(parent, false);
            RectTransform rect = column.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(500f, 430f);
            Image background = column.GetComponent<Image>();
            background.color = new Color(0.11f, 0.14f, 0.19f, 0.95f);
            background.raycastTarget = false;

            Text headerLabel = CreateLabel(column.transform, "Header", 24, TextAnchor.UpperCenter, new Vector2(0f, -18f), new Vector2(460f, 36f), new Vector2(0.5f, 1f));
            headerLabel.text = header;
            headerLabel.color = new Color(1f, 0.84f, 0.38f, 1f);
            headerLabel.fontStyle = FontStyle.Bold;

            for (int i = 0; i < lines.Length; i++)
            {
                Text line = CreateLabel(column.transform, "Line" + i, 20, TextAnchor.MiddleLeft, new Vector2(24f, -60f - i * 30f), new Vector2(452f, 36f), new Vector2(0f, 1f));
                line.text = lines[i];
            }
        }

        Button CreateMenuButton(Transform parent, string name, string label, Vector2 position, int index)
        {
            var buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(420f, 60f);

            Image image = buttonObject.GetComponent<Image>();
            image.color = ButtonIdle;
            image.raycastTarget = true;
            buttonImages[index] = image;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            Text text = CreateLabel(buttonObject.transform, "Label", 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(400f, 52f), new Vector2(0.5f, 0.5f));
            text.text = label;
            text.fontStyle = FontStyle.Bold;
            buttonLabels[index] = text;
            return button;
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
