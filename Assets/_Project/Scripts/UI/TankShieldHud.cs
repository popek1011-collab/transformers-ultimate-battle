using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Shield icon beside the health bar, for a player Tank only. Ready: full and bright, with the button to press.
    /// Active: empties with the wall's health and counts its time. Cooldown: gray, and fills up again.
    /// </summary>
    public sealed class TankShieldHud : MonoBehaviour
    {
        const int IconSize = 64;

        static readonly Color EmptyColor = new Color(0.05f, 0.05f, 0.07f, 0.82f);
        static readonly Color CooldownColor = new Color(0.55f, 0.58f, 0.64f, 0.9f);

        TankShield shield;
        PlayerInputRouter input;
        Color teamColor;
        Image fill;
        Text number;
        Text caption;
        Texture2D texture;
        Sprite sprite;
        TankShieldState shownState;
        int shownSeconds = -1;
        bool shownGamepad;

        public void Setup(TankShield tankShield, Color color)
        {
            shield = tankShield;
            teamColor = color;
            input = GetComponent<PlayerInputRouter>();
            CreateSprite();
            Canvas canvas = ArenaUi.CreateCanvas(transform, "TankShieldHudCanvas", 95);
            Image back = ArenaUi.CreatePanel(canvas.transform, "ShieldBack", EmptyColor, new Vector2(322f, 24f), new Vector2(62f, 62f), Vector2.zero);
            back.sprite = sprite;
            fill = ArenaUi.CreatePanel(back.transform, "ShieldFill", color, Vector2.zero, new Vector2(54f, 54f), new Vector2(0.5f, 0.5f));
            fill.sprite = sprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            number = ArenaUi.CreateLabel(back.transform, "ShieldSeconds", 24, TextAnchor.MiddleCenter, new Vector2(0f, 4f), new Vector2(62f, 30f), new Vector2(0.5f, 0.5f));
            caption = ArenaUi.CreateLabel(canvas.transform, "ShieldCaption", 18, TextAnchor.MiddleLeft, new Vector2(394f, 40f), new Vector2(200f, 28f), Vector2.zero);
        }

        void OnDestroy()
        {
            Destroy(sprite);
            Destroy(texture);
        }

        void LateUpdate()
        {
            if (shield == null)
            {
                return;
            }

            TankShieldState state = shield.State;
            float cooldown = Mathf.Max(0.01f, shield.Config.cooldown);
            fill.fillAmount = state == TankShieldState.Ready ? 1f
                : state == TankShieldState.Active ? shield.WallHealthShare
                : 1f - Mathf.Clamp01(shield.CooldownLeft / cooldown);
            fill.color = state == TankShieldState.Cooldown ? CooldownColor
                : state == TankShieldState.Active ? Color.Lerp(teamColor, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 6f))
                : teamColor;

            int seconds = state == TankShieldState.Ready ? 0 : Mathf.CeilToInt(state == TankShieldState.Active ? shield.WallTimeLeft : shield.CooldownLeft);
            bool gamepad = input != null && input.IsGamepadActive;
            if (state == shownState && seconds == shownSeconds && gamepad == shownGamepad)
            {
                return;
            }

            shownState = state;
            shownSeconds = seconds;
            shownGamepad = gamepad;
            number.text = state == TankShieldState.Ready ? string.Empty : seconds.ToString();
            string button = gamepad ? "RB" : "LEFT ALT";
            caption.text = state == TankShieldState.Ready ? "SHIELD  " + button
                : state == TankShieldState.Active ? "PACK UP  " + button
                : "RECHARGING";
        }

        /// <summary>A plain shield shape: flat top, straight sides, rounded point.</summary>
        void CreateSprite()
        {
            texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[IconSize * IconSize];
            for (int y = 0; y < IconSize; y++)
            {
                float up = (y + 0.5f) / IconSize;
                float half = up > 0.97f ? 0f : 0.44f * (up >= 0.5f ? 1f : Mathf.Sqrt(Mathf.Clamp01((up - 0.03f) / 0.47f)));
                for (int x = 0; x < IconSize; x++)
                {
                    float inside = (half - Mathf.Abs((x + 0.5f) / IconSize - 0.5f)) * IconSize + 0.5f;
                    pixels[y * IconSize + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(inside)));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            sprite = Sprite.Create(texture, new Rect(0f, 0f, IconSize, IconSize), new Vector2(0.5f, 0.5f));
        }
    }
}
