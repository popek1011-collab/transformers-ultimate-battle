using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Pre-match panel: pick a hero, pick a difficulty, start. Left and right change a choice, up and down change the
    /// row, and confirm always moves one step closer to START, so A, A, A is enough to play.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class SquadSelectPanel : MonoBehaviour
    {
        const float NavRepeat = 0.18f;
        const float InputDelay = 0.25f;
        const int StartRow = 2;

        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        static readonly Color Idle = new Color(0.12f, 0.16f, 0.22f, 0.96f);
        static readonly Color Chosen = new Color(0.16f, 0.42f, 0.66f, 0.98f);
        static readonly Color Selected = new Color(0.86f, 0.52f, 0.12f, 0.98f);
        static readonly Color FrameOff = new Color(0f, 0f, 0f, 0f);
        static readonly Color FrameOn = new Color(1f, 0.86f, 0.4f, 1f);

        sealed class Choice
        {
            public int row;
            public int side;
            public Image frame;
            public Image plate;
        }

        // Row 0: hero, row 1: difficulty, row 2: START.
        readonly Choice[] choices = new Choice[5];
        readonly int[] picked = new int[3];
        Text detail;
        Action<bool, bool> onStart;
        int row;
        float acceptInputAt;
        float nextNavTime;

        public void Open(bool kestrel, bool normal, Action<bool, bool> start)
        {
            onStart = start;
            picked[0] = kestrel ? 1 : 0;
            picked[1] = normal ? 1 : 0;
            Build();
            acceptInputAt = Time.unscaledTime + InputDelay;
            Refresh();
        }

        void Update()
        {
            if (onStart == null)
            {
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Time.unscaledTime < acceptInputAt)
            {
                return;
            }

            if (Time.unscaledTime >= nextNavTime)
            {
                int move = PauseControlsOverlay.ReadNavMove();
                int side = PauseControlsOverlay.ReadNavSide();
                if (move != 0 || side != 0)
                {
                    nextNavTime = Time.unscaledTime + NavRepeat;
                    row = Mathf.Clamp(row + move, 0, StartRow);
                    if (move == 0 && row < StartRow)
                    {
                        picked[row] = side > 0 ? 1 : 0;
                    }

                    Refresh();
                }
            }

            if (PauseControlsOverlay.ConfirmPressedThisFrame())
            {
                Confirm();
                return;
            }

            TickPointer();
        }

        void TickPointer()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            {
                return;
            }

            Vector2 pointer = Mouse.current.position.ReadValue();
            for (int i = 0; i < choices.Length; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(choices[i].plate.rectTransform, pointer, null))
                {
                    continue;
                }

                row = choices[i].row;
                picked[row] = choices[i].side;
                Refresh();
                if (row == StartRow)
                {
                    Confirm();
                }

                return;
            }
        }

        void Confirm()
        {
            if (row < StartRow)
            {
                row++;
                Refresh();
                return;
            }

            Action<bool, bool> start = onStart;
            onStart = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            start(picked[0] == 1, picked[1] == 1);
        }

        void Refresh()
        {
            for (int i = 0; i < choices.Length; i++)
            {
                Choice choice = choices[i];
                bool isPicked = choice.row != StartRow && picked[choice.row] == choice.side;
                bool isSelected = choice.row == row && (isPicked || choice.row == StartRow);
                choice.plate.color = isSelected ? Selected : isPicked ? Chosen : Idle;
                choice.frame.color = isPicked || isSelected ? FrameOn : FrameOff;
            }

            detail.text = (picked[0] == 0 ? "Torque: tough close-up fighter, turns into a car." : "Kestrel: long-range shooter, turns into a hover gunship.")
                + "\n" + (picked[1] == 0 ? "Easy: enemies are slower, miss more, and hit softly." : "Normal: enemies are quick and hit at full strength.");
        }

        void Build()
        {
            // Over the HUD (92) and under the pause overlay (220).
            Canvas canvas = ArenaUi.CreateCanvas(transform, "SquadSelectCanvas", 212);
            Image dim = ArenaUi.CreatePanel(canvas.transform, "Dim", new Color(0.02f, 0.03f, 0.05f, 0.72f), Vector2.zero, Vector2.zero, Middle);
            ArenaUi.Stretch(dim.rectTransform);
            Transform panel = ArenaUi.CreatePanel(canvas.transform, "Panel", new Color(0.07f, 0.09f, 0.13f, 0.97f), Vector2.zero, new Vector2(1000f, 760f), Middle).transform;
            Label(panel, "Title", "5v5 DOMINATION", 58, 310f).fontStyle = FontStyle.Bold;
            Label(panel, "HeroHeader", "CHOOSE YOUR HERO", 26, 232f).color = FrameOn;
            choices[0] = AddChoice(panel, "TORQUE", 0, 0, new Vector2(-220f, 164f), new Vector2(400f, 84f));
            choices[1] = AddChoice(panel, "KESTREL", 0, 1, new Vector2(220f, 164f), new Vector2(400f, 84f));
            Label(panel, "DifficultyHeader", "CHOOSE THE DIFFICULTY", 26, 84f).color = FrameOn;
            choices[2] = AddChoice(panel, "EASY", 1, 0, new Vector2(-220f, 16f), new Vector2(400f, 84f));
            choices[3] = AddChoice(panel, "NORMAL", 1, 1, new Vector2(220f, 16f), new Vector2(400f, 84f));
            detail = Label(panel, "Detail", string.Empty, 26, -90f);
            choices[4] = AddChoice(panel, "START", StartRow, 0, new Vector2(0f, -214f), new Vector2(480f, 100f));
            Label(panel, "Footer", "Arrows / D-Pad to choose    Enter / A to confirm    or click", 20, -326f);
        }

        static Text Label(Transform panel, string name, string text, int size, float y)
        {
            Text label = ArenaUi.CreateLabel(panel, name, size, TextAnchor.MiddleCenter, new Vector2(0f, y), new Vector2(940f, size * 2.6f), Middle);
            label.text = text;
            return label;
        }

        static Choice AddChoice(Transform panel, string label, int row, int side, Vector2 position, Vector2 size)
        {
            Image frame = ArenaUi.CreatePanel(panel, label + "_Frame", FrameOff, position, size + new Vector2(10f, 10f), Middle);
            Image plate = ArenaUi.CreatePanel(panel, label, Idle, position, size, Middle);
            Text text = ArenaUi.CreateLabel(plate.transform, "Label", 38, TextAnchor.MiddleCenter, Vector2.zero, size, Middle);
            text.text = label;
            text.fontStyle = FontStyle.Bold;
            return new Choice { row = row, side = side, frame = frame, plate = plate };
        }
    }
}
