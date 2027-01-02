using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Big centered 3, 2, 1, GO! and the "almost there" notice. Also turns the camera for controllers during the
    /// countdown: game time stands still then, and the camera's own stick speed depends on it.
    /// </summary>
    public sealed class MatchFlowBanner : MonoBehaviour
    {
        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        static readonly Vector2 Top = new Vector2(0.5f, 1f);
        static readonly Color Gold = new Color(1f, 0.86f, 0.32f, 1f);
        static readonly Color GoColor = new Color(0.45f, 1f, 0.55f, 1f);

        DominationMatchController match;
        ThirdPersonCameraRig rig;
        Text number;
        Text tip;
        Text notice;
        float noticeTimer;

        public void Setup(DominationMatchController owner)
        {
            match = owner;
            // Over the score HUD (92) and player HUD (95), under the result (210) and pause (220) screens.
            Canvas canvas = ArenaUi.CreateCanvas(transform, "MatchFlowCanvas", 97);
            number = CreateLine(canvas.transform, "Countdown", 260, new Vector2(0f, 90f), Middle);
            tip = CreateLine(canvas.transform, "CountdownTip", 40, new Vector2(0f, -90f), Middle);
            notice = CreateLine(canvas.transform, "AlmostThere", 44, new Vector2(0f, -284f), Top);
            match.NearWin += OnNearWin;
        }

        void OnDestroy()
        {
            if (match != null)
            {
                match.NearWin -= OnNearWin;
            }
        }

        void Update()
        {
            bool counting = match.Phase == MatchPhase.Countdown;
            bool go = match.Phase == MatchPhase.Playing && match.GoBannerRemaining > 0f;
            number.enabled = counting || go;
            tip.enabled = counting;
            if (counting)
            {
                number.text = match.CountdownNumber.ToString();
                number.color = Gold;
                tip.text = "Capture Flux Cores. First to " + match.Config.targetScore + " wins.";
                TickLook();
            }
            else if (go)
            {
                number.text = "GO!";
                number.color = GoColor;
            }

            noticeTimer = Mathf.Max(0f, noticeTimer - Time.deltaTime);
            notice.enabled = noticeTimer > 0f && match.Phase == MatchPhase.Playing;
        }

        void OnNearWin(Team team)
        {
            notice.text = FluxCoreCache.NameOf(team) + " IS ALMOST THERE!";
            notice.color = match.Config.ColorFor(team);
            noticeTimer = match.Flow.nearWinSeconds;
        }

        void TickLook()
        {
            if (GamePauseState.IsPaused)
            {
                return;
            }

            if (rig == null)
            {
                rig = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCameraRig>() : null;
            }

            PlayerInputRouter input = rig != null && rig.FollowTarget != null ? rig.FollowTarget.GetComponent<PlayerInputRouter>() : null;
            if (input == null || input.LookIsPointerDelta || input.Look.sqrMagnitude < 0.0001f)
            {
                return;
            }

            rig.GetLookAngles(out float yaw, out float pitch);
            float step = match.Flow.countdownLookSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            rig.SetLookAngles(yaw + input.Look.x * step, pitch - input.Look.y * step);
        }

        static Text CreateLine(Transform parent, string name, int size, Vector2 position, Vector2 anchor)
        {
            Text line = ArenaUi.CreateLabel(parent, name, size, TextAnchor.MiddleCenter, position, new Vector2(1400f, size * 1.3f), anchor);
            line.fontStyle = FontStyle.Bold;
            line.enabled = false;
            return line;
        }
    }
}
