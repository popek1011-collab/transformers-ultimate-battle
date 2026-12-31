using UnityEngine;
using UnityEngine.UI;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// One Flux Core cache. Stand in the ring to capture it, in any form.
    /// Nothing here has a collider, so it never blocks movement, shots, sight or the camera.
    /// Runs after the camera rig so the floating letter always faces the player.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public sealed class FluxCoreCache : MonoBehaviour
    {
        const int RingSegments = 96;
        const float RingWidth = 0.7f;
        const float ProgressWidth = 1.3f;

        [SerializeField] string letter = "A";
        [SerializeField] DominationConfig config = null;

        readonly CaptureState state = new CaptureState();

        Material ringMaterial;
        Material progressMaterial;
        Mesh ringMesh;
        Mesh progressMesh;
        int[] progressTriangles;
        int shownSegments = -1;
        Transform core;
        Transform labelRoot;
        Canvas labelCanvas;
        Text letterLabel;
        Text statusLabel;

        public string Letter => letter;
        public Team? Owner => state.Owner;
        public float Progress => state.Progress;
        public bool IsContested => state.Activity == CaptureActivity.Contested;
        public Color StatusColor => IsContested ? config.contestedColor : config.ColorFor(state.Owner);
        public Color ProgressColor => config.ColorFor(state.Holder);

        /// <summary>Short words for the HUD and the world label, so color is never the only cue.</summary>
        public string StatusText
        {
            get
            {
                int percent = Mathf.FloorToInt(state.Progress * 100f + 0.01f);
                switch (state.Activity)
                {
                    case CaptureActivity.Contested:
                        return "CONTESTED";
                    case CaptureActivity.Capturing:
                        return "CAPTURING " + letter + " " + percent + "%";
                    case CaptureActivity.Clearing:
                    case CaptureActivity.Neutralizing:
                        return "CLEARING " + letter + " " + percent + "%";
                    case CaptureActivity.Restoring:
                        return "RESTORING " + letter + " " + percent + "%";
                    default:
                        return state.Owner.HasValue ? NameOf(state.Owner.Value) : "NEUTRAL";
                }
            }
        }

        public static string NameOf(Team team)
        {
            return team == Team.Vanguard ? "VANGUARD" : "SYNDICATE";
        }

        void Awake()
        {
            if (config == null)
            {
                Debug.LogError("Flux Core cache " + letter + " has no DominationConfig. Run MetalShift > Build Domination Arena.", this);
                enabled = false;
                return;
            }

            BuildVisuals();
            RefreshVisuals();
        }

        void OnDestroy()
        {
            Destroy(ringMaterial);
            Destroy(progressMaterial);
            Destroy(ringMesh);
            Destroy(progressMesh);
        }

        /// <summary>Called by the match controller, so a finished match stops every capture at once.</summary>
        public void Tick(float deltaTime)
        {
            if (config == null)
            {
                return;
            }

            bool vanguard = false;
            bool syndicate = false;
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember member = TeamMember.Active[i];
                if (Contains(member.transform.position) && member.CanCapture)
                {
                    vanguard |= member.Team == Team.Vanguard;
                    syndicate |= member.Team == Team.Syndicate;
                }
            }

            state.Tick(vanguard, syndicate, deltaTime, config.captureTime, config.neutralizeTime);
        }

        public bool Contains(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            float height = offset.y;
            offset.y = 0f;
            return height >= -config.captureDepth
                && height <= config.captureHeight + 0.1f
                && offset.sqrMagnitude <= config.captureRadius * config.captureRadius;
        }

        void LateUpdate()
        {
            RefreshVisuals();
        }

        void RefreshVisuals()
        {
            Color color = StatusColor;
            if (IsContested)
            {
                color = Color.Lerp(color, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 9f));
            }

            ringMaterial.color = color;
            progressMaterial.color = IsContested ? config.contestedColor : ProgressColor;
            ShowProgress(state.Progress);
            core.localRotation = Quaternion.Euler(0f, Time.time * 40f, 45f);

            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 fromCamera = labelRoot.position - cam.transform.position;
            labelCanvas.enabled = fromCamera.magnitude > config.labelHideDistance;
            if (labelCanvas.enabled)
            {
                labelRoot.rotation = Quaternion.LookRotation(fromCamera, Vector3.up);
                letterLabel.color = StatusColor;
                statusLabel.color = StatusColor;
                statusLabel.text = StatusText;
            }
        }

        void ShowProgress(float progress)
        {
            int segments = Mathf.Clamp(Mathf.RoundToInt(progress * RingSegments), 0, RingSegments);
            if (segments == shownSegments)
            {
                return;
            }

            shownSegments = segments;
            progressMesh.SetTriangles(progressTriangles, 0, segments * 6, 0, false);
        }

        void BuildVisuals()
        {
            float radius = config.captureRadius;
            ringMaterial = RobotWeaponController.CreateUnlitMaterial(config.neutralColor);
            progressMaterial = RobotWeaponController.CreateUnlitMaterial(config.neutralColor);
            ringMesh = CreateRing("Ring", radius - RingWidth, radius, 0.05f, ringMaterial, out _);
            progressMesh = CreateRing("ProgressRing", radius - RingWidth - 0.25f - ProgressWidth, radius - RingWidth - 0.25f, 0.06f, progressMaterial, out progressTriangles);

            // The Flux Core: a floating crystal with a thin beam, readable from the ground and from the air.
            core = CreateProp("FluxCore", PrimitiveType.Cube, new Vector3(0f, 2.2f, 0f), Vector3.one * 1.1f);
            CreateProp("Beam", PrimitiveType.Cylinder, new Vector3(0f, 4f, 0f), new Vector3(0.12f, 4f, 0.12f));

            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Canvas));
            labelRoot = labelObject.transform;
            labelRoot.SetParent(transform, false);
            labelRoot.localPosition = new Vector3(0f, 10f, 0f);
            labelRoot.localScale = Vector3.one * 0.03f;
            labelCanvas = labelObject.GetComponent<Canvas>();
            labelCanvas.renderMode = RenderMode.WorldSpace;
            labelCanvas.sortingOrder = 10;
            labelObject.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 180f);
            letterLabel = ArenaUi.CreateLabel(labelRoot, "Letter", 130, TextAnchor.MiddleCenter, new Vector2(0f, 22f), new Vector2(400f, 140f), new Vector2(0.5f, 0.5f));
            letterLabel.text = letter;
            letterLabel.fontStyle = FontStyle.Bold;
            statusLabel = ArenaUi.CreateLabel(labelRoot, "Status", 34, TextAnchor.MiddleCenter, new Vector2(0f, -66f), new Vector2(400f, 44f), new Vector2(0.5f, 0.5f));
            statusLabel.fontStyle = FontStyle.Bold;
        }

        Transform CreateProp(string propName, PrimitiveType type, Vector3 position, Vector3 scale)
        {
            GameObject prop = GameObject.CreatePrimitive(type);
            prop.name = propName;
            Collider propCollider = prop.GetComponent<Collider>();
            propCollider.enabled = false;
            Destroy(propCollider);
            prop.transform.SetParent(transform, false);
            prop.transform.localPosition = position;
            prop.transform.localScale = scale;
            SetUp(prop.GetComponent<Renderer>(), ringMaterial);
            return prop.transform;
        }

        Mesh CreateRing(string ringName, float inner, float outer, float height, Material material, out int[] triangles)
        {
            var ring = new GameObject(ringName, typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, height, 0f);

            var vertices = new Vector3[(RingSegments + 1) * 2];
            triangles = new int[RingSegments * 6];
            for (int i = 0; i <= RingSegments; i++)
            {
                float angle = i * 2f * Mathf.PI / RingSegments;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                vertices[i * 2] = direction * Mathf.Max(0f, inner);
                vertices[i * 2 + 1] = direction * outer;
                if (i == RingSegments)
                {
                    break;
                }

                // Clockwise seen from above, so the ring faces up.
                int v = i * 2;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 3;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }

            var mesh = new Mesh { name = ringName };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            ring.GetComponent<MeshFilter>().sharedMesh = mesh;
            SetUp(ring.GetComponent<Renderer>(), material);
            return mesh;
        }

        static void SetUp(Renderer target, Material material)
        {
            target.sharedMaterial = material;
            target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            target.receiveShadows = false;
        }

        void OnDrawGizmos()
        {
            // The ring is built at Play time; this shows its size while editing.
            float radius = config != null ? config.captureRadius : 9f;
            Gizmos.color = Color.yellow;
            Vector3 previous = transform.position + Vector3.forward * radius;
            for (int i = 1; i <= 48; i++)
            {
                float angle = i * 2f * Mathf.PI / 48f;
                Vector3 next = transform.position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
    }
}
