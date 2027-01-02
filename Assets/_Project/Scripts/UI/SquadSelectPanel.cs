using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Pre-match panel: pick a hero, a difficulty, and the team sizes, then start. Left and right change a choice, up
    /// and down change the row, and confirm always moves one step closer to START, so pressing A alone is enough to play.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class SquadSelectPanel : MonoBehaviour
    {
        const float NavRepeat = 0.18f;
        const float InputDelay = 0.25f;
        const int HeroRow = 0;
        const int DifficultyRow = 1;
        const int EnemyRow = 2;
        const int AllyRow = 3;
        const int StartRow = 4;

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

        /// <summary>One row with a number between a minus and a plus button. Its side is the step: -1 or 1.</summary>
        sealed class Stepper
        {
            public int row;
            public int min;
            public int max;
            public Choice minus;
            public Choice plus;
            public Image plate;
            public Image frame;
            public Text value;
        }

        readonly Choice[] choices = new Choice[5];
        readonly Stepper[] steppers = new Stepper[2];
        /// <summary>The value of each row: 0 or 1 for hero and difficulty, a bot count for the team sizes.</summary>
        readonly int[] picked = new int[StartRow + 1];
        Text detail;
        Action<SquadMatchChoices> onStart;
        int row;
        float acceptInputAt;
        float nextNavTime;

        public void Open(SquadMatchChoices last, Action<SquadMatchChoices> start)
        {
            onStart = start;
            picked[HeroRow] = last.kestrel ? 1 : 0;
            picked[DifficultyRow] = last.normal ? 1 : 0;
            picked[EnemyRow] = last.enemyBots;
            picked[AllyRow] = last.allyBots;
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
                    if (move == 0)
                    {
                        Change(side);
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

        /// <summary>Left or right on the current row.</summary>
        void Change(int side)
        {
            for (int i = 0; i < steppers.Length; i++)
            {
                if (steppers[i].row == row)
                {
                    picked[row] = Mathf.Clamp(picked[row] + side, steppers[i].min, steppers[i].max);
                    return;
                }
            }

            if (row < StartRow)
            {
                picked[row] = side > 0 ? 1 : 0;
            }
        }

        void TickPointer()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            {
                return;
            }

            Vector2 pointer = Mouse.current.position.ReadValue();
            for (int i = 0; i < steppers.Length; i++)
            {
                int step = IsOver(steppers[i].minus, pointer) ? -1 : IsOver(steppers[i].plus, pointer) ? 1 : 0;
                if (step != 0)
                {
                    row = steppers[i].row;
                    Change(step);
                    Refresh();
                    return;
                }
            }

            for (int i = 0; i < choices.Length; i++)
            {
                if (!IsOver(choices[i], pointer))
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

        static bool IsOver(Choice choice, Vector2 pointer)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(choice.plate.rectTransform, pointer, null);
        }

        void Confirm()
        {
            if (row < StartRow)
            {
                row++;
                Refresh();
                return;
            }

            Action<SquadMatchChoices> start = onStart;
            onStart = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            start(new SquadMatchChoices
            {
                kestrel = picked[HeroRow] == 1,
                normal = picked[DifficultyRow] == 1,
                enemyBots = picked[EnemyRow],
                allyBots = picked[AllyRow]
            });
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

            for (int i = 0; i < steppers.Length; i++)
            {
                Stepper stepper = steppers[i];
                int value = picked[stepper.row];
                stepper.value.text = value.ToString();
                stepper.plate.color = stepper.row == row ? Selected : Chosen;
                stepper.frame.color = stepper.row == row ? FrameOn : FrameOff;
                // A dark button means the number cannot go further that way.
                stepper.minus.plate.color = value > stepper.min ? Chosen : Idle;
                stepper.plus.plate.color = value < stepper.max ? Chosen : Idle;
            }

            detail.text = (picked[HeroRow] == 0 ? "Torque: tough close-up fighter, turns into a car." : "Kestrel: long-range shooter, turns into a hover gunship.")
                + "\n" + (picked[DifficultyRow] == 0 ? "Easy: enemies are slower, miss more, and hit softly." : "Normal: enemies are quick and hit at full strength.")
                + "\n" + TeamText();
        }

        string TeamText()
        {
            int allies = picked[AllyRow];
            string you = allies == 0 ? "Just you" : "You and " + allies + (allies == 1 ? " ally" : " allies");
            return you + " against " + picked[EnemyRow] + (picked[EnemyRow] == 1 ? " enemy." : " enemies.");
        }

        void Build()
        {
            // Over the HUD (92) and under the pause overlay (220).
            Canvas canvas = ArenaUi.CreateCanvas(transform, "SquadSelectCanvas", 212);
            Image dim = ArenaUi.CreatePanel(canvas.transform, "Dim", new Color(0.02f, 0.03f, 0.05f, 0.72f), Vector2.zero, Vector2.zero, Middle);
            ArenaUi.Stretch(dim.rectTransform);
            Transform panel = ArenaUi.CreatePanel(canvas.transform, "Panel", new Color(0.07f, 0.09f, 0.13f, 0.97f), Vector2.zero, new Vector2(1000f, 980f), Middle).transform;
            Label(panel, "Title", "DOMINATION", 58, 420f).fontStyle = FontStyle.Bold;
            Label(panel, "HeroHeader", "CHOOSE YOUR HERO", 26, 346f).color = FrameOn;
            choices[0] = AddChoice(panel, "TORQUE", HeroRow, 0, new Vector2(-220f, 280f), new Vector2(400f, 84f));
            choices[1] = AddChoice(panel, "KESTREL", HeroRow, 1, new Vector2(220f, 280f), new Vector2(400f, 84f));
            Label(panel, "DifficultyHeader", "CHOOSE THE DIFFICULTY", 26, 204f).color = FrameOn;
            choices[2] = AddChoice(panel, "EASY", DifficultyRow, 0, new Vector2(-220f, 138f), new Vector2(400f, 84f));
            choices[3] = AddChoice(panel, "NORMAL", DifficultyRow, 1, new Vector2(220f, 138f), new Vector2(400f, 84f));
            steppers[0] = AddStepper(panel, "ENEMY BOTS", EnemyRow, 30f, SquadMatchChoices.MinEnemyBots, SquadMatchChoices.MaxEnemyBots);
            steppers[1] = AddStepper(panel, "ALLY BOTS", AllyRow, -62f, 0, SquadMatchChoices.MaxAllyBots);
            detail = Label(panel, "Detail", string.Empty, 26, -180f);
            choices[4] = AddChoice(panel, "START", StartRow, 0, new Vector2(0f, -314f), new Vector2(480f, 100f));
            Label(panel, "Footer", "Arrows / D-Pad to choose    Enter / A to confirm    or click", 20, -430f);
        }

        static Text Label(Transform panel, string name, string text, int size, float y)
        {
            Text label = ArenaUi.CreateLabel(panel, name, size, TextAnchor.MiddleCenter, new Vector2(0f, y), new Vector2(940f, size * 2.6f), Middle);
            label.text = text;
            return label;
        }

        static Stepper AddStepper(Transform panel, string label, int row, float y, int min, int max)
        {
            Text title = ArenaUi.CreateLabel(panel, label, 30, TextAnchor.MiddleLeft, new Vector2(-220f, y), new Vector2(400f, 72f), Middle);
            title.text = label;
            title.fontStyle = FontStyle.Bold;
            title.color = FrameOn;
            // Same right-hand column as the choices above.
            Choice value = AddChoice(panel, label + "_Value", row, 0, new Vector2(220f, y), new Vector2(200f, 72f));
            return new Stepper
            {
                row = row,
                min = min,
                max = max,
                minus = AddChoice(panel, "-", row, -1, new Vector2(64f, y), new Vector2(88f, 72f)),
                plus = AddChoice(panel, "+", row, 1, new Vector2(376f, y), new Vector2(88f, 72f)),
                plate = value.plate,
                frame = value.frame,
                value = value.plate.GetComponentInChildren<Text>()
            };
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
