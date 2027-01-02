using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TransformersUltimateBattle
{
    /// <summary>Shared greybox meshes and marker shapes for PvE units.</summary>
    static class PveShapes
    {
        public const int Hexagon = 6;
        public const int Circle = 40;
        public const int Diamond = 4;

        static readonly Dictionary<int, Mesh> Rings = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Sprite> Sprites = new Dictionary<int, Sprite>();
        static readonly Dictionary<PrimitiveType, Mesh> Primitives = new Dictionary<PrimitiveType, Mesh>();
        static Mesh disc;

        /// <summary>Hexagon for neutral units, circle for Vanguard, diamond for Syndicate, so color is never the only cue.</summary>
        public static int SidesFor(Team? team)
        {
            return !team.HasValue ? Hexagon : team.Value == Team.Vanguard ? Circle : Diamond;
        }

        public static Transform AddMesh(Transform parent, string name, Mesh mesh, Material material, bool castsShadow)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = castsShadow;
            return part.transform;
        }

        public static Mesh Primitive(PrimitiveType type)
        {
            if (!Primitives.TryGetValue(type, out Mesh mesh) || mesh == null)
            {
                GameObject sample = GameObject.CreatePrimitive(type);
                mesh = sample.GetComponent<MeshFilter>().sharedMesh;
                sample.SetActive(false);
                Object.Destroy(sample);
                Primitives[type] = mesh;
            }

            return mesh;
        }

        /// <summary>Flat ring with an outer radius of 1.</summary>
        public static Mesh Ring(int sides)
        {
            if (Rings.TryGetValue(sides, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }

            var vertices = new Vector3[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                Vector3 direction = Direction(i, sides);
                vertices[i * 2] = direction * 0.8f;
                vertices[i * 2 + 1] = direction;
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

            mesh = Build("PveRing_" + sides, vertices, triangles);
            Rings[sides] = mesh;
            return mesh;
        }

        /// <summary>Flat filled circle with a radius of 1.</summary>
        public static Mesh Disc()
        {
            if (disc != null)
            {
                return disc;
            }

            var vertices = new Vector3[Circle + 1];
            var triangles = new int[Circle * 3];
            for (int i = 0; i < Circle; i++)
            {
                vertices[i + 1] = Direction(i, Circle);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % Circle + 1;
            }

            disc = Build("PveDisc", vertices, triangles);
            return disc;
        }

        static Vector3 Direction(int index, int sides)
        {
            float angle = index * 2f * Mathf.PI / sides;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        static Mesh Build(string name, Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>White marker for the screen and the overhead plates. Tint it with the image color.</summary>
        public static Sprite Icon(int sides)
        {
            if (Sprites.TryGetValue(sides, out Sprite sprite) && sprite != null)
            {
                return sprite;
            }

            const int size = 64;
            const float reach = size * 0.5f - 1f;
            float inner = reach * Mathf.Cos(Mathf.PI / sides);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "PveIcon_" + sides, hideFlags = HideFlags.DontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var point = new Vector2(x - (size - 1) * 0.5f, y - (size - 1) * 0.5f);
                    // Farthest past any edge of the shape. Corners point up, so edges sit half a step to the side.
                    float outside = float.MinValue;
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = (i + 0.5f) * 2f * Mathf.PI / sides;
                        outside = Mathf.Max(outside, point.x * Mathf.Sin(angle) + point.y * Mathf.Cos(angle) - inner);
                    }

                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - outside));
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[sides] = sprite;
            return sprite;
        }
    }

    /// <summary>The marked floor area before a slam: a full-size ring, and a circle that grows until the slam lands.</summary>
    sealed class PveTelegraph
    {
        const float FloorHeight = 0.1f;

        readonly Transform root;
        readonly Transform fill;
        float radius = 1f;

        public PveTelegraph(Transform parent, Material material)
        {
            root = new GameObject("SlamWarning").transform;
            root.SetParent(parent, false);
            PveShapes.AddMesh(root, "Edge", PveShapes.Ring(PveShapes.Circle), material, false);
            fill = PveShapes.AddMesh(root, "Fill", PveShapes.Disc(), material, false);
            Hide();
        }

        public void Show(Vector3 position, float size)
        {
            radius = size;
            root.position = position + Vector3.up * FloorHeight;
            root.localScale = new Vector3(radius, 1f, radius);
            root.gameObject.SetActive(true);
            Fill(0f);
        }

        public void Fill(float amount)
        {
            float size = Mathf.Max(0.01f, amount);
            fill.localScale = new Vector3(size, 1f, size);
        }

        public void Hide()
        {
            root.gameObject.SetActive(false);
        }
    }

    /// <summary>Greybox body of one PvE unit, built once from simple blocks. Nothing here has a collider.</summary>
    public sealed class PveBody
    {
        const float HitFlashTime = 0.09f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");

        readonly Transform root;
        readonly List<Renderer> shell = new List<Renderer>();
        readonly List<Renderer> lights = new List<Renderer>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Vector3 muzzle;

        Material main;
        Color lightColor;
        Transform leftLeg;
        Transform rightLeg;
        Transform arms;
        float stride;
        float shownGlow;
        float hitFlash;

        public PveBody(Transform owner, PveKind kind, float height, PveDirector director, Team? team)
        {
            root = new GameObject("Body").transform;
            root.SetParent(owner, false);
            root.localScale = Vector3.one * (height / ModelHeight(kind));
            main = director.ShellFor(team);
            Material dark = director.DarkMaterial;
            Material accent = director.AccentFor(team);
            lightColor = accent.color;
            switch (kind)
            {
                case PveKind.Guardian:
                    muzzle = new Vector3(0f, 2.15f, 1.15f);
                    Shell(root, PrimitiveType.Cylinder, dark, 0f, 0.2f, 0f, 1.7f, 0.2f, 1.7f);
                    Shell(root, PrimitiveType.Cylinder, main, 0f, 0.85f, 0f, 0.9f, 0.5f, 0.9f);
                    Shell(root, PrimitiveType.Cube, main, 0f, 2f, 0f, 1.5f, 1.3f, 1.2f);
                    Shell(root, PrimitiveType.Cube, dark, -0.95f, 2.1f, 0.1f, 0.35f, 0.9f, 1.1f);
                    Shell(root, PrimitiveType.Cube, dark, 0.95f, 2.1f, 0.1f, 0.35f, 0.9f, 1.1f);
                    Shell(root, PrimitiveType.Cube, main, 0f, 2.9f, 0f, 0.8f, 0.6f, 0.8f);
                    Light(root, PrimitiveType.Sphere, accent, 0f, 2.15f, 0.62f, 0.6f, 0.6f, 0.35f);
                    Light(root, PrimitiveType.Cube, accent, 0f, 2.95f, 0.4f, 0.55f, 0.16f, 0.08f);
                    break;
                case PveKind.Trooper:
                    muzzle = new Vector3(0.45f, 1.55f, 0.95f);
                    leftLeg = Pivot("LeftLeg", -0.24f, 1f);
                    rightLeg = Pivot("RightLeg", 0.24f, 1f);
                    Shell(leftLeg, PrimitiveType.Cube, dark, 0f, -0.5f, 0f, 0.28f, 1f, 0.34f);
                    Shell(rightLeg, PrimitiveType.Cube, dark, 0f, -0.5f, 0f, 0.28f, 1f, 0.34f);
                    Shell(root, PrimitiveType.Cube, main, 0f, 1.5f, 0f, 0.85f, 0.95f, 0.5f);
                    Shell(root, PrimitiveType.Cube, main, 0f, 2.3f, 0f, 0.45f, 0.5f, 0.45f);
                    Shell(root, PrimitiveType.Cube, dark, -0.55f, 1.5f, 0.1f, 0.22f, 0.8f, 0.28f);
                    Shell(root, PrimitiveType.Cube, dark, 0.5f, 1.55f, 0.4f, 0.22f, 0.26f, 1f);
                    Light(root, PrimitiveType.Cube, accent, 0f, 2.33f, 0.24f, 0.38f, 0.13f, 0.06f);
                    Light(root, PrimitiveType.Cube, accent, 0f, 1.7f, 0.27f, 0.26f, 0.26f, 0.06f);
                    break;
                default:
                    muzzle = new Vector3(0f, 4.25f, 1.5f);
                    leftLeg = Pivot("LeftLeg", -0.75f, 2.4f);
                    rightLeg = Pivot("RightLeg", 0.75f, 2.4f);
                    Shell(leftLeg, PrimitiveType.Cube, dark, 0f, -1.1f, 0f, 0.8f, 2.2f, 0.9f);
                    Shell(rightLeg, PrimitiveType.Cube, dark, 0f, -1.1f, 0f, 0.8f, 2.2f, 0.9f);
                    Shell(leftLeg, PrimitiveType.Cube, main, 0f, -2.2f, 0.2f, 1f, 0.4f, 1.5f);
                    Shell(rightLeg, PrimitiveType.Cube, main, 0f, -2.2f, 0.2f, 1f, 0.4f, 1.5f);
                    Shell(root, PrimitiveType.Cube, dark, 0f, 2.7f, 0f, 1.8f, 0.7f, 1.1f);
                    Shell(root, PrimitiveType.Cube, main, 0f, 4.1f, 0f, 2.6f, 2.2f, 1.6f);
                    Shell(root, PrimitiveType.Cube, main, 0f, 5.95f, 0.1f, 0.95f, 1f, 0.95f);
                    arms = Pivot("Arms", 0f, 4.8f);
                    Shell(arms, PrimitiveType.Cube, main, -1.75f, 0.1f, 0f, 0.95f, 1f, 1.2f);
                    Shell(arms, PrimitiveType.Cube, main, 1.75f, 0.1f, 0f, 0.95f, 1f, 1.2f);
                    Shell(arms, PrimitiveType.Cube, dark, -1.8f, -1.2f, 0.1f, 0.6f, 1.8f, 0.7f);
                    Shell(arms, PrimitiveType.Cube, dark, 1.8f, -1.2f, 0.1f, 0.6f, 1.8f, 0.7f);
                    Shell(arms, PrimitiveType.Cube, main, -1.8f, -2.4f, 0.2f, 1f, 0.9f, 1.1f);
                    Shell(arms, PrimitiveType.Cube, main, 1.8f, -2.4f, 0.2f, 1f, 0.9f, 1.1f);
                    Light(root, PrimitiveType.Sphere, accent, 0f, 4.25f, 0.8f, 1f, 1f, 0.5f);
                    Light(root, PrimitiveType.Cube, accent, 0f, 6f, 0.6f, 0.75f, 0.2f, 0.08f);
                    break;
            }
        }

        /// <summary>Recolors the plating and the lights for another side.</summary>
        public void SetSide(PveDirector director, Team? team)
        {
            Material shellMaterial = director.ShellFor(team);
            for (int i = 0; i < shell.Count; i++)
            {
                if (shell[i].sharedMaterial == main)
                {
                    shell[i].sharedMaterial = shellMaterial;
                }
            }

            main = shellMaterial;
            Material accent = director.AccentFor(team);
            lightColor = accent.color;
            for (int i = 0; i < lights.Count; i++)
            {
                lights[i].sharedMaterial = accent;
            }

            // Draws the current glow again in the new color.
            float glow = shownGlow;
            shownGlow = -1f;
            SetGlow(glow);
        }

        public Vector3 Muzzle => root.TransformPoint(muzzle);

        /// <summary>Height the blocks below are measured for. The body scales to the height in the config.</summary>
        public static float ModelHeight(PveKind kind)
        {
            return kind == PveKind.Guardian ? 3.2f : kind == PveKind.Trooper ? 2.6f : 6.5f;
        }

        public static float ModelRadius(PveKind kind)
        {
            return kind == PveKind.Guardian ? 0.85f : kind == PveKind.Trooper ? 0.5f : 1.5f;
        }

        public void ResetPose()
        {
            stride = 0f;
            hitFlash = 0f;
            SwingLegs(0f);
            PoseSlam(0f, 0f);
            shownGlow = 1f;
            SetGlow(0f);
            SetShellFlash(false);
        }

        public void FlashHit()
        {
            hitFlash = HitFlashTime;
            SetShellFlash(true);
        }

        /// <summary>Eyes and lights brighten as an attack charges, so every attack can be seen coming.</summary>
        public void SetGlow(float amount)
        {
            if (amount == shownGlow || (amount > 0f && Mathf.Abs(amount - shownGlow) < 0.02f))
            {
                return;
            }

            shownGlow = amount;
            Color color = Color.Lerp(lightColor, new Color(1f, 0.95f, 0.6f), amount) * (1f + amount * 2f);
            for (int i = 0; i < lights.Count; i++)
            {
                Tint(lights[i], amount > 0f, color);
            }
        }

        public void Animate(float dt, float speed)
        {
            if (hitFlash > 0f)
            {
                hitFlash -= dt;
                if (hitFlash <= 0f)
                {
                    SetShellFlash(false);
                }
            }

            if (leftLeg != null)
            {
                stride += speed * dt * 2f / root.localScale.x;
                SwingLegs(Mathf.Clamp01(speed / 2f));
            }
        }

        /// <summary>Arms rise while the slam charges, then drop past the rest pose when it lands.</summary>
        public void PoseSlam(float raise, float drop)
        {
            if (arms != null)
            {
                arms.localRotation = Quaternion.Euler(-150f * raise - 50f * drop, 0f, 0f);
                root.localPosition = Vector3.down * (0.15f * drop);
            }
        }

        void SwingLegs(float amount)
        {
            if (leftLeg != null)
            {
                float angle = Mathf.Sin(stride) * 28f * amount;
                leftLeg.localRotation = Quaternion.Euler(angle, 0f, 0f);
                rightLeg.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            }
        }

        void SetShellFlash(bool on)
        {
            for (int i = 0; i < shell.Count; i++)
            {
                Tint(shell[i], on, new Color(1f, 0.75f, 0.45f));
            }
        }

        void Tint(Renderer target, bool on, Color color)
        {
            if (!on)
            {
                target.SetPropertyBlock(null);
                return;
            }

            block.SetColor(BaseColor, color);
            block.SetColor(LegacyColor, color);
            target.SetPropertyBlock(block);
        }

        Transform Pivot(string name, float x, float y)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(x, y, 0f);
            return pivot;
        }

        void Shell(Transform parent, PrimitiveType shape, Material material, float x, float y, float z, float width, float height, float depth)
        {
            shell.Add(Part(parent, shape, material, new Vector3(x, y, z), new Vector3(width, height, depth)));
        }

        void Light(Transform parent, PrimitiveType shape, Material material, float x, float y, float z, float width, float height, float depth)
        {
            lights.Add(Part(parent, shape, material, new Vector3(x, y, z), new Vector3(width, height, depth)));
        }

        static Renderer Part(Transform parent, PrimitiveType shape, Material material, Vector3 position, Vector3 scale)
        {
            Transform part = PveShapes.AddMesh(parent, shape.ToString(), PveShapes.Primitive(shape), material, true);
            part.localPosition = position;
            part.localScale = scale;
            return part.GetComponent<Renderer>();
        }
    }
}
