using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Right side of the Domination screen: the Warden warning, its health bar, and the team boost timer.
    /// Sits between the KO counter and the cache markers, clear of the score panel and the middle of the screen.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class PveHud : MonoBehaviour
    {
        const float Width = 372f;

        static readonly Vector2 TopRight = new Vector2(1f, 1f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        static readonly Color PanelColor = new Color(0.05f, 0.06f, 0.09f, 0.78f);
        static readonly Color TrackColor = new Color(0.2f, 0.22f, 0.27f, 1f);

        [SerializeField] PveDirector director = null;

        GameObject bossPanel;
        Image bossIcon;
        Text bossTitle;
        Text bossDetail;
        GameObject bossTrack;
        Image bossFill;
        GameObject buffPanel;
        Image buffIcon;
        Text buffTitle;
        Text buffDetail;
        Image buffFill;

        void Awake()
        {
            if (director == null)
            {
                director = FindAnyObjectByType<PveDirector>();
            }

            if (director == null || director.Config == null)
            {
                enabled = false;
                return;
            }

            Build();
        }

        void Update()
        {
            RefreshBoss();
            RefreshBuff();
        }

        void RefreshBoss()
        {
            bool warning = director.IsRunning && director.BossState == PveBossState.Warning;
            PveBoss boss = director.Boss;
            bossPanel.SetActive(warning || boss != null);
            bossTrack.SetActive(boss != null);
            if (warning)
            {
                bossIcon.sprite = PveShapes.Icon(PveShapes.Hexagon);
                bossIcon.color = director.Config.neutralColor;
                bossTitle.text = "WARNING!";
                bossDetail.text = "FLUX CORE WARDEN AT " + director.BossCache.Letter + " IN " + Mathf.CeilToInt(director.BossArrivesIn);
                // Pulses gently. The words carry the message, so nothing depends on the color.
                bossTitle.color = Color.Lerp(director.Config.amberColor, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
            }
            else if (boss != null)
            {
                bossTitle.text = "FLUX CORE WARDEN";
                Team? side = boss.Team;
                Color color = side.HasValue ? director.Rules.ColorFor(side) : director.Config.amberColor;
                bossIcon.sprite = PveShapes.Icon(PveShapes.SidesFor(side));
                bossIcon.color = side.HasValue ? color : director.Config.neutralColor;
                bossTitle.color = color;
                bossFill.color = color;
                bossDetail.text = !side.HasValue ? "ATTACKS BOTH TEAMS" : side == SquadMatchSetup.PlayerTeam ? "FIGHTS FOR YOUR TEAM" : "FIGHTS FOR THE ENEMY";
                ArenaUi.SetFill(bossFill, boss.HealthShare);
            }
        }

        void RefreshBuff()
        {
            float left = director.BuffRemaining;
            buffPanel.SetActive(left > 0f);
            if (left <= 0f)
            {
                return;
            }

            Team team = director.BuffTeam;
            Color color = director.Rules.ColorFor(team);
            int seconds = Mathf.CeilToInt(left);
            buffIcon.sprite = PveShapes.Icon(PveShapes.SidesFor(team));
            buffIcon.color = color;
            buffTitle.color = color;
            buffTitle.text = FluxCoreCache.NameOf(team) + " BOOST  " + (seconds / 60) + ":" + (seconds % 60).ToString("00");
            buffDetail.text = team == SquadMatchSetup.PlayerTeam ? "YOUR TEAM: STRONGER AND FASTER" : "ENEMY TEAM: STRONGER AND FASTER";
            buffFill.color = color;
            ArenaUi.SetFill(buffFill, left / Mathf.Max(0.1f, director.Config.buffDuration));
        }

        void Build()
        {
            // Same layer as the Domination HUD: under the pause overlay and the result screen.
            Canvas canvas = ArenaUi.CreateCanvas(transform, "PveHudCanvas", 92);
            bossPanel = BuildPanel(canvas.transform, "WardenPanel", -76f, out bossIcon, out bossTitle, out bossDetail, out bossTrack, out bossFill);
            buffPanel = BuildPanel(canvas.transform, "BoostPanel", -178f, out buffIcon, out buffTitle, out buffDetail, out _, out buffFill);
        }

        static GameObject BuildPanel(Transform parent, string name, float y, out Image icon, out Text title, out Text detail, out GameObject track, out Image fill)
        {
            Transform panel = ArenaUi.CreatePanel(parent, name, PanelColor, new Vector2(-28f, y), new Vector2(Width, 92f), TopRight).transform;
            icon = ArenaUi.CreatePanel(panel, "Icon", Color.white, new Vector2(12f, -10f), new Vector2(34f, 34f), TopLeft);
            title = ArenaUi.CreateLabel(panel, "Title", 25, TextAnchor.MiddleLeft, new Vector2(56f, -10f), new Vector2(Width - 66f, 34f), TopLeft);
            title.fontStyle = FontStyle.Bold;
            detail = ArenaUi.CreateLabel(panel, "Detail", 16, TextAnchor.MiddleLeft, new Vector2(14f, -46f), new Vector2(Width - 28f, 20f), TopLeft);
            detail.fontStyle = FontStyle.Bold;
            Image back = ArenaUi.CreatePanel(panel, "Track", TrackColor, new Vector2(12f, -70f), new Vector2(Width - 24f, 13f), TopLeft);
            track = back.gameObject;
            fill = ArenaUi.CreatePanel(back.transform, "Fill", Color.white, Vector2.zero, Vector2.zero, Middle);
            ArenaUi.SetFill(fill, 1f);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }
    }
}
