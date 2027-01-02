using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Pre-match screen: pick a side, one of its five characters, a difficulty, and the team sizes. Left and right
    /// change a choice, up and down change the row, and confirm always moves one step closer to START, so pressing A
    /// alone is enough to play.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class SquadSelectPanel : MonoBehaviour
    {
        const float NavRepeat = 0.18f;
        const float InputDelay = 0.25f;
        const int TeamRow = 0;
        const int HeroRow = 1;
        const int DifficultyRow = 2;
        const int EnemyRow = 3;
        const int AllyRow = 4;
        const int StartRow = 5;
        const int CardsPerTeam = 5;
        const int PreviewWidth = 840;
        const int PreviewHeight = 560;

        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        static readonly Color Idle = new Color(0.12f, 0.16f, 0.22f, 0.96f);
        static readonly Color Chosen = new Color(0.16f, 0.42f, 0.66f, 0.98f);
        static readonly Color Selected = new Color(0.86f, 0.52f, 0.12f, 0.98f);
        static readonly Color FrameOff = new Color(0f, 0f, 0f, 0f);
        static readonly Color FrameOn = new Color(1f, 0.86f, 0.4f, 1f);
        static readonly Color SoftText = new Color(0.8f, 0.87f, 0.95f, 1f);

        sealed class Choice
        {
            public int row;
            public int index;
            public Image frame;
            public Image plate;
        }

        /// <summary>One row with a number between a minus and a plus button.</summary>
        sealed class Stepper
        {
            public int row;
            public int min;
            public int max;
            public Image minus;
            public Image plus;
            public Image plate;
            public Image frame;
            public Text value;
        }

        sealed class Card
        {
            public Text title;
            public Text role;
            public Text alt;
            public Text placeholder;
        }

        readonly List<Choice> choices = new List<Choice>();
        readonly Card[] cards = new Card[CardsPerTeam];
        readonly Stepper[] steppers = new Stepper[2];
        /// <summary>The value of each row: an index for the choices, a bot count for the team sizes.</summary>
        readonly int[] picked = new int[StartRow + 1];
        readonly List<SquadCharacterConfig>[] teams = { new List<SquadCharacterConfig>(), new List<SquadCharacterConfig>() };

        RosterVisualConfig roster;
        RosterPreview preview;
        SquadCharacterConfig shown;
        Text heroTitle;
        Text heroDetail;
        Text difficultyDetail;
        Text teamDetail;
        Action<SquadMatchChoices> onStart;
        int row = HeroRow;
        float acceptInputAt;
        float nextNavTime;

        SquadCharacterConfig Hero => teams[picked[TeamRow]][picked[HeroRow]];

        public void Open(SquadCharacterConfig[] characters, RosterVisualConfig rosterConfig, SquadMatchChoices last, Action<SquadMatchChoices> start)
        {
            onStart = start;
            roster = rosterConfig;
            for (int i = 0; i < characters.Length; i++)
            {
                List<SquadCharacterConfig> team = characters[i] != null ? teams[(int)characters[i].team] : null;
                if (team != null && team.Count < CardsPerTeam)
                {
                    team.Add(characters[i]);
                }
            }

            SquadCharacterConfig hero = Array.Find(characters, character => character != null && character.displayName == last.hero);
            picked[TeamRow] = (int)hero.team;
            picked[HeroRow] = Mathf.Max(0, teams[(int)hero.team].IndexOf(hero));
            picked[DifficultyRow] = last.normal ? 1 : 0;
            picked[EnemyRow] = last.enemyBots;
            picked[AllyRow] = last.allyBots;
            preview = RosterPreview.Create(transform, roster, PreviewWidth * 3 / 2, PreviewHeight * 3 / 2);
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
                    row = Mathf.Clamp(row + move, TeamRow, StartRow);
                    if (move == 0 && row < StartRow)
                    {
                        Pick(row, picked[row] + side);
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

        void Pick(int choiceRow, int index)
        {
            for (int i = 0; i < steppers.Length; i++)
            {
                if (steppers[i].row == choiceRow)
                {
                    picked[choiceRow] = Mathf.Clamp(index, steppers[i].min, steppers[i].max);
                    return;
                }
            }

            int last = choiceRow == HeroRow ? teams[picked[TeamRow]].Count - 1 : 1;
            picked[choiceRow] = Mathf.Clamp(index, 0, last);
            if (choiceRow == TeamRow)
            {
                // Keeps the same role when the side changes.
                picked[HeroRow] = Mathf.Clamp(picked[HeroRow], 0, Mathf.Max(0, teams[picked[TeamRow]].Count - 1));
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
                    Pick(row, picked[row] + step);
                    Refresh();
                    return;
                }
            }

            for (int i = 0; i < choices.Count; i++)
            {
                if (!IsOver(choices[i].plate, pointer))
                {
                    continue;
                }

                row = choices[i].row;
                if (row == StartRow)
                {
                    Confirm();
                    return;
                }

                Pick(row, choices[i].index);
                Refresh();
                return;
            }
        }

        static bool IsOver(Image plate, Vector2 pointer)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(plate.rectTransform, pointer, null);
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
                hero = Hero.displayName,
                normal = picked[DifficultyRow] == 1,
                enemyBots = picked[EnemyRow],
                allyBots = picked[AllyRow]
            });
        }

        void Refresh()
        {
            for (int i = 0; i < choices.Count; i++)
            {
                Choice choice = choices[i];
                bool isPicked = choice.row != StartRow && picked[choice.row] == choice.index;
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
                stepper.minus.color = value > stepper.min ? Chosen : Idle;
                stepper.plus.color = value < stepper.max ? Chosen : Idle;
            }

            List<SquadCharacterConfig> team = teams[picked[TeamRow]];
            for (int i = 0; i < cards.Length; i++)
            {
                SquadCharacterConfig character = i < team.Count ? team[i] : null;
                RosterEntry entry = character != null ? roster.EntryFor(character) : null;
                cards[i].title.text = character != null ? character.displayName.ToUpperInvariant() : string.Empty;
                cards[i].role.text = character != null ? character.role.ToString().ToUpperInvariant() : string.Empty;
                cards[i].alt.text = entry != null ? entry.altModeName : string.Empty;
                cards[i].placeholder.text = character != null && (entry == null || entry.IsPlaceholder) ? "PLACEHOLDER" : string.Empty;
            }

            if (shown != Hero)
            {
                shown = Hero;
                preview.Show(shown);
            }

            RosterEntry look = roster.EntryFor(shown);
            heroTitle.text = shown.displayName.ToUpperInvariant();
            heroDetail.text = shown.role.ToString().ToUpperInvariant() + "  -  " + (look != null ? look.altModeName : string.Empty) + "\n" + Describe(shown);
            difficultyDetail.text = picked[DifficultyRow] == 0 ? "Easy: enemies are slower, miss more, and hit softly." : "Normal: enemies are quick and hit at full strength.";
            teamDetail.text = TeamText();
        }

        string TeamText()
        {
            int allies = picked[AllyRow];
            string you = allies == 0 ? "Just you" : "You and " + allies + (allies == 1 ? " ally" : " allies");
            return you + " against " + picked[EnemyRow] + (picked[EnemyRow] == 1 ? " enemy." : " enemies.");
        }

        static string Describe(SquadCharacterConfig character)
        {
            switch (character.role)
            {
                case SquadRole.Tank:
                    return "Slow and very tough. Big, heavy hits.";
                case SquadRole.Speedster:
                    return "The fastest on the field. Quick, light hits.";
                case SquadRole.Brawler:
                    return "Tough close-up fighter. The hardest puncher.";
                case SquadRole.Support:
                    return character.Drains
                        ? "Press Swap Weapon for the winch beam. It drains an enemy and heals a teammate."
                        : "Press Swap Weapon for the heal beam. It fixes the weakest teammate.";
                default:
                    return "Long-range shooter. The only one that can fly.";
            }
        }

        void Build()
        {
            // Over the HUD (92) and under the pause overlay (220).
            Canvas canvas = ArenaUi.CreateCanvas(transform, "SquadSelectCanvas", 212);
            // Keeps everything on screen on narrow monitors too.
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Image dim = ArenaUi.CreatePanel(canvas.transform, "Dim", new Color(0.02f, 0.03f, 0.05f, 0.72f), Vector2.zero, Vector2.zero, Middle);
            ArenaUi.Stretch(dim.rectTransform);
            Transform panel = ArenaUi.CreatePanel(canvas.transform, "Panel", new Color(0.07f, 0.09f, 0.13f, 0.97f), Vector2.zero, new Vector2(1800f, 1040f), Middle).transform;
            Label(panel, "Title", "CHOOSE YOUR CHARACTER", 46, new Vector2(0f, 474f), 1700f).fontStyle = FontStyle.Bold;

            AddTeamTab(panel, Team.Vanguard, new Vector2(-300f, 398f));
            AddTeamTab(panel, Team.Syndicate, new Vector2(300f, 398f));
            for (int i = 0; i < CardsPerTeam; i++)
            {
                cards[i] = AddCard(panel, i, new Vector2((i - 2) * 346f, 254f));
            }

            var pictureObject = new GameObject("Preview", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            pictureObject.transform.SetParent(panel, false);
            RawImage picture = pictureObject.GetComponent<RawImage>();
            picture.texture = preview.Picture;
            picture.raycastTarget = false;
            picture.rectTransform.anchoredPosition = new Vector2(-443f, -137f);
            picture.rectTransform.sizeDelta = new Vector2(PreviewWidth, PreviewHeight);

            heroTitle = Label(panel, "HeroTitle", string.Empty, 46, new Vector2(443f, 114f), 820f);
            heroTitle.fontStyle = FontStyle.Bold;
            heroTitle.color = FrameOn;
            heroDetail = Label(panel, "HeroDetail", string.Empty, 26, new Vector2(443f, 32f), 800f);
            heroDetail.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddChoice(panel, "EASY", DifficultyRow, 0, new Vector2(238f, -66f), new Vector2(380f, 70f), 36);
            AddChoice(panel, "NORMAL", DifficultyRow, 1, new Vector2(648f, -66f), new Vector2(380f, 70f), 36);
            difficultyDetail = Label(panel, "DifficultyDetail", string.Empty, 22, new Vector2(443f, -122f), 800f);
            difficultyDetail.color = SoftText;
            steppers[0] = AddStepper(panel, "ENEMY BOTS", EnemyRow, -180f, SquadMatchChoices.MinEnemyBots, SquadMatchChoices.MaxEnemyBots);
            steppers[1] = AddStepper(panel, "ALLY BOTS", AllyRow, -256f, 0, SquadMatchChoices.MaxAllyBots);
            teamDetail = Label(panel, "TeamDetail", string.Empty, 22, new Vector2(443f, -310f), 800f);
            teamDetail.color = SoftText;
            AddChoice(panel, "START", StartRow, 0, new Vector2(443f, -382f), new Vector2(560f, 92f), 46);
            Label(panel, "Footer", "Arrows / D-Pad / Left Stick to choose      Enter / A to confirm      or click", 22, new Vector2(0f, -474f), 1700f).color = SoftText;
        }

        static Text Label(Transform parent, string name, string text, int size, Vector2 position, float width)
        {
            Text label = ArenaUi.CreateLabel(parent, name, size, TextAnchor.MiddleCenter, position, new Vector2(width, size * 1.4f), Middle);
            label.text = text;
            return label;
        }

        void AddTeamTab(Transform panel, Team team, Vector2 position)
        {
            Choice tab = AddChoice(panel, FluxCoreCache.NameOf(team), TeamRow, (int)team, position, new Vector2(560f, 76f), 36);
            DominationConfig rules = SquadMatchSetup.Instance.Rules;
            // Circle and diamond, the same marks as on the nameplates, so color is never the only cue.
            Image mark = ArenaUi.CreatePanel(tab.plate.transform, "TeamMark", rules.ColorFor(team), new Vector2(-220f, 0f), new Vector2(44f, 44f), Middle);
            mark.sprite = PveShapes.Icon(PveShapes.SidesFor(team));
        }

        static Stepper AddStepper(Transform panel, string label, int row, float y, int min, int max)
        {
            Text title = ArenaUi.CreateLabel(panel, label, 30, TextAnchor.MiddleLeft, new Vector2(238f, y), new Vector2(380f, 62f), Middle);
            title.text = label;
            title.fontStyle = FontStyle.Bold;
            title.color = FrameOn;
            // Same right-hand column as the difficulty above. Only the two small buttons react to the mouse.
            var size = new Vector2(190f, 62f);
            var stepper = new Stepper
            {
                row = row,
                min = min,
                max = max,
                frame = ArenaUi.CreatePanel(panel, label + "_Frame", FrameOff, new Vector2(648f, y), size + new Vector2(10f, 10f), Middle),
                plate = ArenaUi.CreatePanel(panel, label + "_Value", Idle, new Vector2(648f, y), size, Middle),
                minus = AddStepButton(panel, "-", new Vector2(501f, y)),
                plus = AddStepButton(panel, "+", new Vector2(795f, y))
            };
            stepper.value = Label(stepper.plate.transform, "Label", string.Empty, 36, Vector2.zero, size.x);
            stepper.value.fontStyle = FontStyle.Bold;
            return stepper;
        }

        static Image AddStepButton(Transform panel, string sign, Vector2 position)
        {
            Image plate = ArenaUi.CreatePanel(panel, sign, Idle, position, new Vector2(86f, 62f), Middle);
            Label(plate.transform, "Label", sign, 36, Vector2.zero, 86f).fontStyle = FontStyle.Bold;
            return plate;
        }

        Card AddCard(Transform panel, int index, Vector2 position)
        {
            Transform plate = AddChoice(panel, "Card_" + index, HeroRow, index, position, new Vector2(326f, 176f), 0).plate.transform;
            var card = new Card
            {
                title = Label(plate, "Name", string.Empty, 33, new Vector2(0f, 54f), 320f),
                role = Label(plate, "Role", string.Empty, 24, new Vector2(0f, 12f), 320f),
                alt = Label(plate, "AltMode", string.Empty, 22, new Vector2(0f, -24f), 320f),
                placeholder = Label(plate, "Placeholder", string.Empty, 20, new Vector2(0f, -62f), 320f)
            };
            card.title.fontStyle = FontStyle.Bold;
            card.placeholder.fontStyle = FontStyle.Bold;
            card.placeholder.color = FrameOn;
            return card;
        }

        Choice AddChoice(Transform panel, string label, int choiceRow, int index, Vector2 position, Vector2 size, int fontSize)
        {
            var choice = new Choice
            {
                row = choiceRow,
                index = index,
                frame = ArenaUi.CreatePanel(panel, label + "_Frame", FrameOff, position, size + new Vector2(10f, 10f), Middle),
                plate = ArenaUi.CreatePanel(panel, label, Idle, position, size, Middle)
            };
            choices.Add(choice);
            if (fontSize > 0)
            {
                Label(choice.plate.transform, "Label", label, fontSize, Vector2.zero, size.x).fontStyle = FontStyle.Bold;
            }

            return choice;
        }
    }
}
