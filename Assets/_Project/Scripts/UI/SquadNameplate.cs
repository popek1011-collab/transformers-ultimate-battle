using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Name, health bar, and team mark above one bot, plus a matching ring at its feet. Vanguard is a blue circle and
    /// Syndicate a magenta diamond, so color is never the only cue.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class SquadNameplate : MonoBehaviour
    {
        const float Scale = 0.0135f;

        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        static readonly Mesh[] RingMeshes = new Mesh[2];
        static Sprite circle;

        SquadBot bot;
        SquadMatchSetup squad;
        Canvas canvas;
        Transform plate;
        Image fill;
        Text roleLabel;
        GameObject ring;
        Camera view;
        ThirdPersonCameraRig rig;
        float timer;

        public void Setup(SquadBot owner, SquadMatchSetup setup)
        {
            bot = owner;
            squad = setup;
            Color color = setup.Rules.ColorFor(owner.Team);
            RosterEntry entry = setup.Roster.EntryFor(owner.Character);
            BuildPlate(owner.Character.displayName, color, entry == null || entry.IsPlaceholder);
            BuildRing(setup.MaterialFor(owner.Team));
            // Spread out like the bot decisions.
            timer = Random.Range(0f, setup.Config.nameplateInterval);
        }

        void LateUpdate()
        {
            if (bot == null)
            {
                return;
            }

            if (view == null)
            {
                view = Camera.main;
                rig = view != null ? view.GetComponent<ThirdPersonCameraRig>() : null;
            }

            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                timer = squad.Config.nameplateInterval;
                Refresh();
            }

            if (canvas.enabled && view != null)
            {
                plate.position = PlatePosition;
                Vector3 fromCamera = plate.position - view.transform.position;
                plate.rotation = Quaternion.LookRotation(fromCamera, Vector3.up);
                // Grows with distance, so far names stay readable.
                plate.localScale = Vector3.one * (Scale * Mathf.Clamp(fromCamera.magnitude / 22f, 0.8f, 2.4f));
            }
        }

        Vector3 PlatePosition => bot.transform.position + Vector3.up * (bot.Height + squad.Roster.nameplateOffset);

        void Refresh()
        {
            ring.SetActive(bot.IsAlive);
            bool show = bot.IsAlive && view != null;
            if (show)
            {
                Vector3 eye = view.transform.position;
                show = Vector3.Distance(eye, PlatePosition) <= squad.Config.nameplateDistance;
                // Looks past a bridge the camera is seeing through.
                eye = rig != null ? rig.AimRay.origin : eye;
                show = show
                    && (!SquadWaypointGraph.IsBlocked(eye, PlatePosition) || !SquadWaypointGraph.IsBlocked(eye, bot.AimPoint));
            }

            canvas.enabled = show;
            if (show)
            {
                ArenaUi.SetFill(fill, bot.HealthNormalized);
                roleLabel.enabled = squad.Roles.showRoleLabels && bot.Assigned != null;
                if (roleLabel.enabled)
                {
                    roleLabel.text = SquadRoleConfig.LetterFor(bot.LaneRole);
                }
            }
        }

        void BuildPlate(string displayName, Color color, bool placeholder)
        {
            var plateObject = new GameObject("Nameplate", typeof(RectTransform), typeof(Canvas));
            plate = plateObject.transform;
            plate.SetParent(transform, false);
            canvas = plateObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 12;
            canvas.enabled = false;
            plateObject.GetComponent<RectTransform>().sizeDelta = new Vector2(300f, 80f);

            Text label = ArenaUi.CreateLabel(plate, "Name", 34, TextAnchor.MiddleCenter, new Vector2(18f, 16f), new Vector2(240f, 42f), Middle);
            label.text = displayName.ToUpperInvariant();
            label.fontStyle = FontStyle.Bold;
            label.color = color;
            // Debug only: the bot's lane job, switched on in the Squad Role Config.
            roleLabel = ArenaUi.CreateLabel(plate, "LaneRole", 40, TextAnchor.MiddleCenter, new Vector2(18f, placeholder ? 80f : 58f), new Vector2(60f, 46f), Middle);
            roleLabel.fontStyle = FontStyle.Bold;
            roleLabel.enabled = false;
            if (placeholder)
            {
                Text note = ArenaUi.CreateLabel(plate, "Placeholder", 18, TextAnchor.MiddleCenter, new Vector2(18f, 44f), new Vector2(240f, 24f), Middle);
                note.text = "PLACEHOLDER";
                note.fontStyle = FontStyle.Bold;
                note.color = new Color(1f, 0.86f, 0.4f, 1f);
            }

            Image back = ArenaUi.CreatePanel(plate, "HealthBack", new Color(0.05f, 0.06f, 0.09f, 0.9f), new Vector2(18f, -16f), new Vector2(176f, 18f), Middle);
            Image track = ArenaUi.CreatePanel(back.transform, "Track", new Color(0.2f, 0.22f, 0.27f, 1f), Vector2.zero, new Vector2(168f, 10f), Middle);
            fill = ArenaUi.CreatePanel(track.transform, "Fill", color, Vector2.zero, Vector2.zero, Middle);
            ArenaUi.SetFill(fill, 1f);
            Image mark = ArenaUi.CreatePanel(plate, "TeamMark", color, new Vector2(-94f, -2f), new Vector2(30f, 30f), Middle);
            if (bot.Team == Team.Vanguard)
            {
                mark.sprite = Circle();
            }
            else
            {
                mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }

        void BuildRing(Material material)
        {
            ring = new GameObject("TeamRing", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            ring.GetComponent<MeshFilter>().sharedMesh = RingMesh(bot.Team);
            MeshRenderer ringRenderer = ring.GetComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = material;
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
        }

        /// <summary>A round ring for Vanguard, a four-sided one for Syndicate. Shared by all bots.</summary>
        static Mesh RingMesh(Team team)
        {
            int index = (int)team;
            if (RingMeshes[index] != null)
            {
                return RingMeshes[index];
            }

            int sides = team == Team.Vanguard ? 32 : 4;
            var vertices = new Vector3[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * 2f * Mathf.PI / sides;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                vertices[i * 2] = direction * 1.45f;
                vertices[i * 2 + 1] = direction * 1.8f;
                int v = i * 2;
                int next = (i + 1) % sides * 2;
                int t = i * 6;
                // Clockwise seen from above, so the ring faces up.
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = next + 1;
                triangles[t + 3] = v;
                triangles[t + 4] = next + 1;
                triangles[t + 5] = next;
            }

            var mesh = new Mesh { name = "TeamRing_" + team, hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            RingMeshes[index] = mesh;
            return mesh;
        }

        static Sprite Circle()
        {
            if (circle != null)
            {
                return circle;
            }

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "TeamCircle", hideFlags = HideFlags.DontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = new Vector2(x - (size - 1) * 0.5f, y - (size - 1) * 0.5f).magnitude;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(size * 0.5f - 1f - distance));
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            circle = Sprite.Create(texture, new Rect(0f, 0f, size, size), Middle);
            circle.hideFlags = HideFlags.DontSave;
            return circle;
        }
    }
}
