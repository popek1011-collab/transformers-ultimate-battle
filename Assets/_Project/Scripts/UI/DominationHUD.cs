using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Domination screen: team scores, clock, A / B / C status, direction markers, the start tip, and the result panel.
    /// Runs after the camera rig so markers never lag behind the view.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class DominationHUD : MonoBehaviour
    {
        const string GameTitle = "MetalShift: Ultimate Battle";
        const float NavRepeat = 0.18f;

        static readonly Vector2 Top = new Vector2(0.5f, 1f);
        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        static readonly Color PanelColor = new Color(0.05f, 0.06f, 0.09f, 0.78f);
        static readonly Color ButtonIdle = new Color(0.12f, 0.16f, 0.22f, 0.96f);
        static readonly Color ButtonSelected = new Color(0.86f, 0.52f, 0.12f, 0.98f);

        [SerializeField] DominationMatchController match = null;

        sealed class CacheView
        {
            public FluxCoreCache cache;
            public Image frame;
            public Image fill;
            public Text letter;
            public Text status;
            public RectTransform marker;
            public Image markerPlate;
            public Text markerLabel;
        }

        RectTransform canvasRect;
        Text vanguardScore;
        Text syndicateScore;
        Text clock;
        Text target;
        GameObject intro;
        float introTimer;
        CacheView[] views = new CacheView[0];
        SandboxCharacterSwitcher switcher;

        GameObject resultRoot;
        Text resultTitle;
        Text resultLine;
        Text resultScore;
        Text resultDetail;
        Image[] buttonImages;
        Text[] buttonLabels;
        int selectedButton;
        float acceptInputAt;
        float nextNavTime;
        bool navReleased;
        bool leaving;

        void Awake()
        {
            if (match == null)
            {
                match = FindAnyObjectByType<DominationMatchController>();
            }

            if (match == null || match.Config == null)
            {
                enabled = false;
                return;
            }

            BuildHud();
            BuildResult();
            gameObject.AddComponent<MatchFlowBanner>().Setup(match);
        }

        void OnEnable()
        {
            if (match != null)
            {
                match.MatchEnded += ShowResult;
            }
        }

        void OnDisable()
        {
            if (match != null)
            {
                match.MatchEnded -= ShowResult;
            }
        }

        void Update()
        {
            RefreshScores();
            RefreshCaches();
            // The countdown has its own tip, so this one waits for GO.
            bool playing = match.Phase == MatchPhase.Playing;
            introTimer -= playing ? Time.deltaTime : 0f;
            intro.SetActive(playing && introTimer > 0f);

            if (resultRoot.activeSelf)
            {
                TickResultInput();
            }
        }

        void LateUpdate()
        {
            RefreshMarkers();
        }

        void RefreshScores()
        {
            vanguardScore.text = match.ScoreFor(Team.Vanguard).ToString();
            syndicateScore.text = match.ScoreFor(Team.Syndicate).ToString();
            target.text = "FIRST TO " + match.Config.targetScore;
            if (!match.Config.useMatchTimer)
            {
                clock.text = string.Empty;
                return;
            }

            int seconds = Mathf.CeilToInt(match.TimeRemaining);
            clock.text = ClockText(seconds);
        }

        static string ClockText(int seconds)
        {
            return (seconds / 60) + ":" + (seconds % 60).ToString("00");
        }

        void RefreshCaches()
        {
            for (int i = 0; i < views.Length; i++)
            {
                CacheView view = views[i];
                Color color = view.cache.StatusColor;
                view.frame.color = color;
                view.letter.color = color;
                view.status.color = color;
                view.status.text = view.cache.StatusText;
                view.fill.color = view.cache.IsContested ? match.Config.contestedColor : view.cache.ProgressColor;
                ArenaUi.SetFill(view.fill, view.cache.Progress);
            }
        }

        /// <summary>Points at each cache. Off-screen caches slide along the edge; the one you stand in is hidden.</summary>
        void RefreshMarkers()
        {
            Camera cam = Camera.main;
            if (switcher == null)
            {
                switcher = FindAnyObjectByType<SandboxCharacterSwitcher>();
            }

            Transform hero = switcher != null && switcher.ActivePlayer != null ? switcher.ActivePlayer.transform : null;
            bool visible = cam != null && hero != null && !resultRoot.activeSelf;
            Vector2 size = canvasRect.rect.size;
            // Keeps markers clear of the score panel above and the health and ammo readouts below.
            var limit = new Vector2(size.x * 0.5f - 90f, size.y * 0.5f - 290f);
            for (int i = 0; i < views.Length; i++)
            {
                CacheView view = views[i];
                bool show = visible && !view.cache.Contains(hero.position);
                view.marker.gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                Vector3 point = cam.WorldToViewportPoint(view.cache.transform.position + Vector3.up * 3f);
                var offset = new Vector2((point.x - 0.5f) * size.x, (point.y - 0.5f) * size.y);
                if (point.z < 0f)
                {
                    offset = -offset;
                    offset.y = -Mathf.Abs(offset.y) - 1f;
                }

                float overshoot = Mathf.Max(Mathf.Abs(offset.x) / limit.x, Mathf.Abs(offset.y) / limit.y);
                if (point.z < 0f || overshoot > 1f)
                {
                    offset /= Mathf.Max(0.001f, overshoot);
                }

                Vector3 toCache = view.cache.transform.position - hero.position;
                toCache.y = 0f;
                view.marker.anchoredPosition = offset;
                view.markerLabel.text = view.cache.Letter + "  " + Mathf.RoundToInt(toCache.magnitude) + "m";
                Color color = view.cache.StatusColor;
                // Fades near the crosshair so it never hides a target.
                color.a = offset.magnitude < 190f ? 0.25f : 0.95f;
                view.markerLabel.color = color;
                view.markerPlate.color = new Color(PanelColor.r, PanelColor.g, PanelColor.b, color.a * 0.6f);
            }
        }

        void ShowResult(MatchOutcome outcome)
        {
            if (resultRoot.activeSelf)
            {
                return;
            }

            DominationConfig config = match.Config;
            if (outcome == MatchOutcome.Draw)
            {
                resultTitle.text = "DRAW";
                resultTitle.color = config.contestedColor;
                resultLine.text = "So close! Nobody wins this time.";
            }
            else
            {
                Team winner = outcome == MatchOutcome.VanguardWins ? Team.Vanguard : Team.Syndicate;
                bool won = winner == PlayerTeam();
                resultTitle.text = won ? "VICTORY!" : "DEFEAT";
                resultTitle.color = config.ColorFor(winner);
                resultLine.text = won ? "Great job! Your team wins." : "Good fight! Try again.";
            }

            resultScore.text = "VANGUARD  " + match.ScoreFor(Team.Vanguard) + "   -   " + match.ScoreFor(Team.Syndicate) + "  SYNDICATE";
            string reason = match.EndReason == MatchEndReason.TimeUp ? "Time is up" : "Target score of " + config.targetScore + " reached";
            resultDetail.text = reason + "      Match time  " + ClockText(Mathf.FloorToInt(match.ElapsedTime));
            intro.SetActive(false);
            resultRoot.SetActive(true);
            acceptInputAt = Time.unscaledTime + config.resultInputDelay;
            navReleased = false;
            SelectButton(0);
        }

        Team PlayerTeam()
        {
            GameObject hero = switcher != null ? switcher.ActivePlayer : null;
            return hero != null && hero.TryGetComponent(out TeamMember member) ? member.Team : Team.Vanguard;
        }

        void TickResultInput()
        {
            if (leaving || Time.unscaledTime < acceptInputAt)
            {
                return;
            }

            int move = PauseControlsOverlay.ReadNavMove();
            // A stick still held from driving must be let go first, or it would walk away from REMATCH.
            navReleased |= move == 0;
            if (navReleased && Time.unscaledTime >= nextNavTime)
            {
                if (move != 0)
                {
                    nextNavTime = Time.unscaledTime + NavRepeat;
                    SelectButton((selectedButton + move + buttonImages.Length) % buttonImages.Length);
                }
            }

            bool confirmed = PauseControlsOverlay.ConfirmPressedThisFrame();
            if (Mouse.current != null)
            {
                Vector2 pointer = Mouse.current.position.ReadValue();
                bool moved = Mouse.current.delta.ReadValue().sqrMagnitude > 0f;
                bool clicked = Mouse.current.leftButton.wasPressedThisFrame;
                for (int i = 0; i < buttonImages.Length && (moved || clicked); i++)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(buttonImages[i].rectTransform, pointer, null))
                    {
                        SelectButton(i);
                        confirmed |= clicked;
                    }
                }
            }

            if (!confirmed)
            {
                return;
            }

            leaving = true;
            if (selectedButton == 0)
            {
                match.RequestRematch();
            }
            else if (selectedButton == 1)
            {
                SquadMatchSetup.ChangeHero();
            }
            else
            {
                ArenaSession.Quit();
            }
        }

        void SelectButton(int index)
        {
            selectedButton = index;
            for (int i = 0; i < buttonImages.Length; i++)
            {
                bool selected = i == index;
                buttonImages[i].color = selected ? ButtonSelected : ButtonIdle;
                buttonLabels[i].color = selected ? new Color(0.08f, 0.07f, 0.05f, 1f) : Color.white;
            }
        }

        void BuildHud()
        {
            DominationConfig config = match.Config;
            // Under the pause overlay (220) and beside the existing combat HUDs.
            Canvas canvas = ArenaUi.CreateCanvas(transform, "DominationHudCanvas", 92);
            canvasRect = canvas.GetComponent<RectTransform>();

            FluxCoreCache[] caches = match.Caches;
            views = new CacheView[caches.Length];
            for (int i = 0; i < caches.Length; i++)
            {
                views[i] = new CacheView { cache = caches[i] };
                BuildMarker(views[i]);
            }

            // Narrow enough to clear the device panel, which ends 744 units from the left edge.
            Transform panel = ArenaUi.CreatePanel(canvas.transform, "ScorePanel", PanelColor, new Vector2(0f, -14f), new Vector2(430f, 150f), Top).transform;
            BuildTeam(panel, "VANGUARD", -134f, config.vanguardColor, out vanguardScore);
            BuildTeam(panel, "SYNDICATE", 134f, config.syndicateColor, out syndicateScore);
            clock = ArenaUi.CreateLabel(panel, "Clock", 38, TextAnchor.MiddleCenter, new Vector2(0f, -56f), new Vector2(110f, 48f), Top);
            target = ArenaUi.CreateLabel(panel, "Target", 20, TextAnchor.MiddleCenter, new Vector2(0f, -116f), new Vector2(240f, 28f), Top);

            for (int i = 0; i < views.Length; i++)
            {
                BuildCache(canvas.transform, views[i], (i - (views.Length - 1) * 0.5f) * 244f);
            }

            intro = new GameObject("Intro", typeof(RectTransform));
            intro.transform.SetParent(canvas.transform, false);
            ArenaUi.Stretch(intro.GetComponent<RectTransform>());
            Text title = ArenaUi.CreateLabel(intro.transform, "Title", 46, TextAnchor.MiddleCenter, new Vector2(0f, -286f), new Vector2(1200f, 56f), Top);
            title.text = GameTitle;
            title.fontStyle = FontStyle.Bold;
            Text tip = ArenaUi.CreateLabel(intro.transform, "Tip", 32, TextAnchor.MiddleCenter, new Vector2(0f, -344f), new Vector2(1200f, 44f), Top);
            tip.text = "Stand in a Flux Core ring to capture it.";
            tip.color = config.contestedColor;
            introTimer = config.introSeconds;
            intro.SetActive(false);
        }

        static void BuildTeam(Transform panel, string teamName, float x, Color color, out Text scoreLabel)
        {
            Text nameLabel = ArenaUi.CreateLabel(panel, teamName, 24, TextAnchor.MiddleCenter, new Vector2(x, -10f), new Vector2(160f, 30f), Top);
            nameLabel.text = teamName;
            nameLabel.fontStyle = FontStyle.Bold;
            nameLabel.color = color;
            scoreLabel = ArenaUi.CreateLabel(panel, teamName + "Score", 64, TextAnchor.MiddleCenter, new Vector2(x, -42f), new Vector2(160f, 72f), Top);
            scoreLabel.fontStyle = FontStyle.Bold;
        }

        static void BuildCache(Transform parent, CacheView view, float x)
        {
            string letter = view.cache.Letter;
            view.frame = ArenaUi.CreatePanel(parent, "Cache_" + letter, Color.white, new Vector2(x, -176f), new Vector2(236f, 84f), Top);
            Image body = ArenaUi.CreatePanel(view.frame.transform, "Body", new Color(0.05f, 0.06f, 0.09f, 0.95f), Vector2.zero, new Vector2(228f, 76f), Middle);
            view.letter = ArenaUi.CreateLabel(body.transform, "Letter", 44, TextAnchor.MiddleCenter, new Vector2(-88f, 8f), new Vector2(48f, 52f), Middle);
            view.letter.text = letter;
            view.letter.fontStyle = FontStyle.Bold;
            view.status = ArenaUi.CreateLabel(body.transform, "Status", 17, TextAnchor.MiddleCenter, new Vector2(24f, 10f), new Vector2(170f, 26f), Middle);
            view.status.fontStyle = FontStyle.Bold;
            Image track = ArenaUi.CreatePanel(body.transform, "Track", new Color(0.2f, 0.22f, 0.27f, 1f), new Vector2(0f, -27f), new Vector2(212f, 14f), Middle);
            view.fill = ArenaUi.CreatePanel(track.transform, "Fill", Color.white, Vector2.zero, Vector2.zero, Middle);
            ArenaUi.SetFill(view.fill, 0f);
        }

        void BuildMarker(CacheView view)
        {
            view.markerPlate = ArenaUi.CreatePanel(canvasRect, "Marker_" + view.cache.Letter, PanelColor, Vector2.zero, new Vector2(112f, 38f), Middle);
            view.marker = view.markerPlate.rectTransform;
            view.markerLabel = ArenaUi.CreateLabel(view.marker, "Label", 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(112f, 38f), Middle);
            view.markerLabel.fontStyle = FontStyle.Bold;
        }

        void BuildResult()
        {
            Canvas canvas = ArenaUi.CreateCanvas(transform, "DominationResultCanvas", 210);
            resultRoot = new GameObject("Result", typeof(RectTransform));
            resultRoot.transform.SetParent(canvas.transform, false);
            ArenaUi.Stretch(resultRoot.GetComponent<RectTransform>());
            Image dim = ArenaUi.CreatePanel(resultRoot.transform, "Dim", new Color(0.02f, 0.03f, 0.05f, 0.78f), Vector2.zero, Vector2.zero, Middle);
            ArenaUi.Stretch(dim.rectTransform);
            Transform panel = ArenaUi.CreatePanel(resultRoot.transform, "Panel", new Color(0.07f, 0.09f, 0.13f, 0.97f), Vector2.zero, new Vector2(900f, 720f), Middle).transform;
            resultTitle = ArenaUi.CreateLabel(panel, "Title", 92, TextAnchor.MiddleCenter, new Vector2(0f, 270f), new Vector2(860f, 110f), Middle);
            resultTitle.fontStyle = FontStyle.Bold;
            resultLine = ArenaUi.CreateLabel(panel, "Line", 34, TextAnchor.MiddleCenter, new Vector2(0f, 188f), new Vector2(860f, 44f), Middle);
            resultScore = ArenaUi.CreateLabel(panel, "Score", 42, TextAnchor.MiddleCenter, new Vector2(0f, 124f), new Vector2(860f, 54f), Middle);
            resultScore.fontStyle = FontStyle.Bold;
            resultDetail = ArenaUi.CreateLabel(panel, "Detail", 26, TextAnchor.MiddleCenter, new Vector2(0f, 72f), new Vector2(860f, 36f), Middle);

            string[] labels = { "REMATCH", "CHANGE HERO", "QUIT GAME" };
            buttonImages = new Image[labels.Length];
            buttonLabels = new Text[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                bool big = i == 0;
                Vector2 size = big ? new Vector2(560f, 110f) : new Vector2(440f, 70f);
                buttonImages[i] = ArenaUi.CreatePanel(panel, labels[i], ButtonIdle, new Vector2(0f, big ? -32f : -60f - i * 82f), size, Middle);
                buttonLabels[i] = ArenaUi.CreateLabel(buttonImages[i].transform, "Label", big ? 48 : 30, TextAnchor.MiddleCenter, Vector2.zero, size, Middle);
                buttonLabels[i].text = labels[i];
                buttonLabels[i].fontStyle = FontStyle.Bold;
            }

            ArenaUi.CreateLabel(panel, "Footer", 18, TextAnchor.MiddleCenter, new Vector2(0f, -318f), new Vector2(860f, 28f), Middle).text = "Arrows / D-Pad to choose    Enter / A to confirm    or click";
            resultRoot.SetActive(false);
        }
    }
}
