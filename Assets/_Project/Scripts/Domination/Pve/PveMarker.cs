using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Floor ring and overhead health bar for one PvE unit. Neutral units get a white and amber hexagon, Vanguard
    /// troopers a blue circle, and Syndicate troopers a magenta diamond. The Warden takes the look of its current side.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class PveMarker : MonoBehaviour
    {
        const float Scale = 0.0115f;
        const float RefreshInterval = 0.15f;

        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);

        PveUnit unit;
        PveDirector director;
        Canvas canvas;
        Transform plate;
        Image rim;
        Image icon;
        Image fill;
        MeshFilter ringShape;
        Renderer ringRenderer;
        Camera view;
        ThirdPersonCameraRig rig;
        float timer;

        public void Setup(PveUnit owner, PveDirector source)
        {
            unit = owner;
            director = source;
            float size = owner.Kind == PveKind.Boss ? 2.6f : owner.Kind == PveKind.Guardian ? 1.7f : 1.15f;
            Transform ring = PveShapes.AddMesh(transform, "Ring", PveShapes.Ring(PveShapes.SidesFor(owner.Team)), source.AccentFor(owner.Team), false);
            ring.localPosition = new Vector3(0f, 0.09f, 0f);
            ring.localScale = new Vector3(size, 1f, size);
            ringShape = ring.GetComponent<MeshFilter>();
            ringRenderer = ring.GetComponent<Renderer>();

            var plateObject = new GameObject("Marker", typeof(RectTransform), typeof(Canvas));
            plate = plateObject.transform;
            plate.SetParent(transform, false);
            canvas = plateObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 11;
            canvas.enabled = false;
            plateObject.GetComponent<RectTransform>().sizeDelta = new Vector2(200f, 90f);
            // Amber rim around the white hexagon of a neutral unit.
            rim = ArenaUi.CreatePanel(plate, "IconRim", Color.white, new Vector2(0f, 18f), new Vector2(48f, 48f), Middle);
            icon = ArenaUi.CreatePanel(plate, "Icon", Color.white, new Vector2(0f, 18f), new Vector2(34f, 34f), Middle);
            Image back = ArenaUi.CreatePanel(plate, "HealthBack", new Color(0.05f, 0.06f, 0.09f, 0.9f), new Vector2(0f, -20f), new Vector2(128f, 16f), Middle);
            Image track = ArenaUi.CreatePanel(back.transform, "Track", new Color(0.2f, 0.22f, 0.27f, 1f), Vector2.zero, new Vector2(120f, 9f), Middle);
            fill = ArenaUi.CreatePanel(track.transform, "Fill", Color.white, Vector2.zero, Vector2.zero, Middle);
            ArenaUi.SetFill(fill, 1f);
            SetSide(owner.Team);
        }

        public void SetSide(Team? side)
        {
            int sides = PveShapes.SidesFor(side);
            Material accent = director.AccentFor(side);
            ringShape.sharedMesh = PveShapes.Ring(sides);
            ringRenderer.sharedMaterial = accent;
            rim.gameObject.SetActive(!side.HasValue);
            rim.sprite = PveShapes.Icon(sides);
            rim.color = accent.color;
            icon.sprite = rim.sprite;
            icon.color = side.HasValue ? accent.color : director.Config.neutralColor;
            fill.color = accent.color;
        }

        void LateUpdate()
        {
            if (unit == null)
            {
                return;
            }

            if (view == null)
            {
                view = Camera.main;
                rig = view != null ? view.GetComponent<ThirdPersonCameraRig>() : null;
                if (view == null)
                {
                    return;
                }
            }

            Vector3 position = transform.position + Vector3.up * (unit.Height + 0.9f);
            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                timer = RefreshInterval;
                Refresh(position);
            }

            if (canvas.enabled)
            {
                Vector3 fromCamera = position - view.transform.position;
                plate.SetPositionAndRotation(position, Quaternion.LookRotation(fromCamera, Vector3.up));
                // Grows with distance, so far markers stay readable.
                plate.localScale = Vector3.one * (Scale * Mathf.Clamp(fromCamera.magnitude / 22f, 0.8f, 2.4f));
            }
        }

        void Refresh(Vector3 position)
        {
            bool show = unit.IsAlive && Vector3.Distance(view.transform.position, position) <= director.Config.markerDistance;
            if (show)
            {
                // Looks past a bridge the camera is seeing through.
                Vector3 eye = rig != null ? rig.AimRay.origin : view.transform.position;
                show = !SquadWaypointGraph.IsBlocked(eye, position) || !SquadWaypointGraph.IsBlocked(eye, unit.AimPoint);
            }

            canvas.enabled = show;
            if (show)
            {
                ArenaUi.SetFill(fill, unit.HealthShare);
            }
        }
    }
}
