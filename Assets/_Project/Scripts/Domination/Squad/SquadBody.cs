using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TransformersUltimateBattle
{
    /// <summary>The greybox look of one bot: a robot and an alt-mode built once from its config, then switched on and off.</summary>
    public sealed class SquadBody
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");
        static readonly Mesh[] Meshes = new Mesh[3];

        struct Spinner
        {
            public Transform part;
            public float speed;
        }

        readonly SquadCharacterConfig character;
        readonly Transform robotRoot;
        readonly Transform altRoot;
        readonly List<Renderer> glowParts = new List<Renderer>();
        readonly List<Color> glowColors = new List<Color>();
        readonly List<Spinner> spinners = new List<Spinner>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        bool alt;
        float shownGlow;

        public SquadBody(Transform owner, SquadCharacterConfig character)
        {
            this.character = character;
            robotRoot = CreateRoot(owner, "RobotForm");
            altRoot = CreateRoot(owner, "AltForm");
            if (character.visualSource != null)
            {
                CopyVisuals(character.visualSource.transform);
            }

            // A hero prefab may build one of its forms at run time, so the parts list fills whatever is missing.
            if (robotRoot.childCount == 0)
            {
                Build(robotRoot, character.robotParts);
            }

            if (altRoot.childCount == 0)
            {
                Build(altRoot, character.altParts);
            }

            Show(false);
        }

        public Vector3 Muzzle => alt
            ? altRoot.TransformPoint(character.altMuzzle)
            : robotRoot.TransformPoint(character.robotMuzzle);

        public void Show(bool altForm)
        {
            alt = altForm;
            robotRoot.localRotation = Quaternion.identity;
            altRoot.localRotation = Quaternion.identity;
            robotRoot.gameObject.SetActive(!altForm);
            altRoot.gameObject.SetActive(altForm);
        }

        public void Hide()
        {
            robotRoot.gameObject.SetActive(false);
            altRoot.gameObject.SetActive(false);
        }

        /// <summary>Poses the robot for one moment of a melee move, so each move can be told apart.</summary>
        public void PoseSwing(MeleeMoveKind kind, MeleeMove move, float time)
        {
            Quaternion windup;
            Quaternion strike;
            switch (kind)
            {
                case MeleeMoveKind.OverheadSlam:
                    windup = Quaternion.Euler(-24f, 0f, 0f);
                    strike = Quaternion.Euler(32f, 0f, 0f);
                    break;
                case MeleeMoveKind.DownChop:
                    windup = Quaternion.Euler(-14f, -14f, 0f);
                    strike = Quaternion.Euler(22f, 8f, 0f);
                    break;
                case MeleeMoveKind.Uppercut:
                    windup = Quaternion.Euler(26f, 18f, 0f);
                    strike = Quaternion.Euler(-24f, -12f, 0f);
                    break;
                default:
                    windup = Quaternion.Euler(4f, 42f, 0f);
                    strike = Quaternion.Euler(10f, -48f, 0f);
                    break;
            }

            Quaternion pose;
            if (time < move.startupTime)
            {
                pose = Quaternion.Slerp(Quaternion.identity, windup, Mathf.SmoothStep(0f, 1f, time / move.startupTime));
            }
            else if (time < move.ActiveEnd)
            {
                pose = Quaternion.Slerp(windup, strike, (time - move.startupTime) / move.activeTime);
            }
            else
            {
                pose = Quaternion.Slerp(strike, Quaternion.identity, Mathf.SmoothStep(0f, 1f, (time - move.ActiveEnd) / Mathf.Max(0.01f, move.recoveryTime)));
            }

            robotRoot.localRotation = pose;
        }

        public void ClearSwing()
        {
            robotRoot.localRotation = Quaternion.identity;
        }

        /// <summary>Visor and lights brighten as an attack charges, so every attack can be seen coming.</summary>
        public void SetGlow(float amount)
        {
            if (Mathf.Abs(amount - shownGlow) < 0.02f && amount > 0f || amount == shownGlow)
            {
                return;
            }

            shownGlow = amount;
            for (int i = 0; i < glowParts.Count; i++)
            {
                if (amount <= 0f)
                {
                    glowParts[i].SetPropertyBlock(null);
                    continue;
                }

                Color color = Color.Lerp(glowColors[i], new Color(1f, 0.95f, 0.6f), amount) * (1f + amount * 2f);
                block.SetColor(BaseColor, color);
                block.SetColor(LegacyColor, color);
                glowParts[i].SetPropertyBlock(block);
            }
        }

        /// <summary>Rotor blades and hover lean.</summary>
        public void Animate(float dt, Vector3 localVelocity)
        {
            if (alt)
            {
                for (int i = 0; i < spinners.Count; i++)
                {
                    spinners[i].part.Rotate(0f, spinners[i].speed * 360f * dt, 0f, Space.Self);
                }

                if (character.flies)
                {
                    Quaternion lean = Quaternion.Euler(localVelocity.z * 0.8f, 0f, -localVelocity.x * 1f);
                    altRoot.localRotation = Quaternion.Slerp(altRoot.localRotation, lean, Mathf.Clamp01(6f * dt));
                }
            }
        }

        static Transform CreateRoot(Transform owner, string name)
        {
            Transform root = new GameObject(name).transform;
            root.SetParent(owner, false);
            return root;
        }

        void Build(Transform root, SquadPart[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                SquadPart part = parts[i];
                Material material = part.material < character.materials.Length ? character.materials[part.material] : null;
                Transform made = AddPart(root, part.name, MeshFor(part.shape), material, part.position, Quaternion.Euler(part.rotation), part.scale);
                if (Mathf.Abs(part.spin) > 0f)
                {
                    spinners.Add(new Spinner { part = made, speed = part.spin });
                }
            }
        }

        /// <summary>Copies meshes only. No input, camera, weapon, or collider ever comes along.</summary>
        void CopyVisuals(Transform source)
        {
            MeshFilter[] filters = source.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Transform part = filters[i].transform;
                MeshRenderer original = part.GetComponent<MeshRenderer>();
                if (original == null)
                {
                    continue;
                }

                Quaternion toLocal = Quaternion.Inverse(source.rotation);
                AddPart(IsAltPart(part, source) ? altRoot : robotRoot, part.name, filters[i].sharedMesh, Recolor(original.sharedMaterial),
                    source.InverseTransformPoint(part.position), toLocal * part.rotation, part.lossyScale);
            }
        }

        static bool IsAltPart(Transform part, Transform source)
        {
            for (Transform current = part; current != null && current != source; current = current.parent)
            {
                if (current.name == "VehicleRig" || current.name == "AirRig")
                {
                    return true;
                }
            }

            return false;
        }

        Material Recolor(Material original)
        {
            for (int i = 0; i < character.recolors.Length; i++)
            {
                if (character.recolors[i].from == original && character.recolors[i].to != null)
                {
                    return character.recolors[i].to;
                }
            }

            return original;
        }

        Transform AddPart(Transform root, string name, Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            if (material != null && (name.StartsWith("Visor") || name.StartsWith("Headlight") || name.StartsWith("Cockpit")))
            {
                glowParts.Add(renderer);
                glowColors.Add(material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : material.color);
            }

            return part.transform;
        }

        static Mesh MeshFor(SquadShape shape)
        {
            int index = (int)shape;
            if (Meshes[index] == null)
            {
                PrimitiveType type = shape == SquadShape.Cylinder ? PrimitiveType.Cylinder : shape == SquadShape.Sphere ? PrimitiveType.Sphere : PrimitiveType.Cube;
                GameObject sample = GameObject.CreatePrimitive(type);
                Meshes[index] = sample.GetComponent<MeshFilter>().sharedMesh;
                sample.SetActive(false);
                Object.Destroy(sample);
            }

            return Meshes[index];
        }
    }
}
