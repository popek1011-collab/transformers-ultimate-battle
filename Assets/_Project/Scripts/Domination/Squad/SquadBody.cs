using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// The look of one character: a robot and an alt-mode built once, then switched with a short fold. Each form uses
    /// its roster model, or greybox parts from the config when there is no model. Bots, the player, and the
    /// character-select preview all share it.
    /// </summary>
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
        readonly RosterModel robotModel;
        readonly RosterModel altModel;
        readonly float blendTime;
        readonly bool leansInFlight;
        readonly List<Renderer> glowParts = new List<Renderer>();
        readonly List<Color> glowColors = new List<Color>();
        readonly List<Spinner> spinners = new List<Spinner>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        bool alt;
        bool visible;
        /// <summary>0 at the start of a transform, 1 once the new form stands.</summary>
        float blend = 1f;
        float shownGlow;

        /// <param name="altOwner">Set when something else already leans the alt-mode, as the player's driving does.</param>
        public SquadBody(Transform owner, SquadCharacterConfig character, RosterVisualConfig roster, Transform altOwner = null)
        {
            this.character = character;
            robotRoot = CreateRoot(owner, "RobotForm");
            altRoot = CreateRoot(altOwner != null ? altOwner : owner, "AltForm");
            leansInFlight = altOwner == null && character.flies;
            if (roster != null)
            {
                RosterEntry entry = roster.EntryFor(character);
                blendTime = roster.transformBlendTime;
                robotModel = RosterModel.Create(robotRoot, roster, entry, false);
                altModel = RosterModel.Create(altRoot, roster, entry, true);
            }

            if (character.visualSource != null && (robotModel == null || altModel == null))
            {
                CopyVisuals(character.visualSource.transform);
            }

            // A hero prefab may build one of its forms at run time, so the parts list fills whatever is missing.
            if (robotModel == null && robotRoot.childCount == 0)
            {
                Build(robotRoot, character.robotParts);
            }

            if (altModel == null && altRoot.childCount == 0)
            {
                Build(altRoot, character.altParts);
            }

            Show(false);
        }

        /// <summary>Where shots start. Supports have no alt-mode gun of their own, so theirs leave from the beam light.</summary>
        public Vector3 Muzzle => alt ? MuzzleOf(altModel, altRoot, character.altMuzzle) : MuzzleOf(robotModel, robotRoot, character.robotMuzzle);

        /// <summary>Where the support beam starts: the healing tool, the headlight, or the winch.</summary>
        public Vector3 BeamOrigin
        {
            get
            {
                RosterModel model = alt ? altModel : robotModel;
                return model != null && model.Beam != null ? model.Beam.position : Muzzle;
            }
        }

        public RosterModel RobotModel => robotModel;

        /// <summary>Gun tips for the player's weapons. Made from the config when a form has no model.</summary>
        public void GetMuzzles(out Transform robot, out Transform altLeft, out Transform altRight)
        {
            robot = robotModel != null && robotModel.GunLeft != null ? robotModel.GunLeft : CreateMuzzle(robotRoot, character.robotMuzzle);
            altLeft = altModel != null ? altModel.GunLeft : null;
            altRight = altModel != null ? altModel.GunRight : null;
            if (altLeft == null)
            {
                altLeft = CreateMuzzle(altRoot, character.altMuzzle);
                altRight = altLeft;
            }
        }

        /// <summary>Switches form. The new form counts at once; only the picture takes a moment to fold over.</summary>
        public void Show(bool altForm)
        {
            bool folds = visible && altForm != alt && blendTime > 0f;
            alt = altForm;
            visible = true;
            robotRoot.localRotation = Quaternion.identity;
            altRoot.localRotation = Quaternion.identity;
            blend = folds ? 0f : 1f;
            ApplyBlend();
        }

        /// <summary>Skips the rest of a fold, for attacks that cancel a transform.</summary>
        public void FinishBlend()
        {
            if (visible && blend < 1f)
            {
                blend = 1f;
                ApplyBlend();
            }
        }

        public void Hide()
        {
            visible = false;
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

            if (robotModel != null)
            {
                // The arm does the striking, so the body only leans into it.
                pose = Quaternion.Slerp(Quaternion.identity, pose, 0.5f);
                robotModel.PoseSwing(move, time);
            }

            robotRoot.localRotation = pose;
        }

        public void ClearSwing()
        {
            if (robotModel != null)
            {
                robotModel.SetArmSwing(Quaternion.identity, 0f);
            }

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
            robotModel?.SetGlow(amount);
            altModel?.SetGlow(amount);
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

        /// <summary>Folding, walking, wheels, rotor blades, and hover lean.</summary>
        public void Animate(float dt, Vector3 localVelocity)
        {
            if (!visible)
            {
                return;
            }

            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + dt / Mathf.Max(0.01f, blendTime));
                ApplyBlend();
            }

            robotModel?.TickRobot(dt, localVelocity, character.robotSpeed, Fold(false));
            if (alt)
            {
                altModel?.TickAlt(dt, localVelocity.z);
                for (int i = 0; i < spinners.Count; i++)
                {
                    spinners[i].part.Rotate(0f, spinners[i].speed * 360f * dt, 0f, Space.Self);
                }

                if (leansInFlight)
                {
                    Quaternion lean = Quaternion.Euler(localVelocity.z * 0.8f, 0f, -localVelocity.x * 1f);
                    altRoot.localRotation = Quaternion.Slerp(altRoot.localRotation, lean, Mathf.Clamp01(6f * dt));
                }
            }
        }

        static Vector3 MuzzleOf(RosterModel model, Transform root, Vector3 fallback)
        {
            return model != null && model.GunLeft != null ? model.GunLeft.position : root.TransformPoint(fallback);
        }

        /// <summary>How tucked in a form is: the old one folds in the first half, the new one unfolds in the second.</summary>
        float Fold(bool altForm)
        {
            float t = altForm == alt ? 2f - blend * 2f : blend * 2f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        }

        void ApplyBlend()
        {
            bool showAlt = blend >= 0.5f ? alt : !alt;
            robotRoot.gameObject.SetActive(!showAlt);
            altRoot.gameObject.SetActive(showAlt);
            robotRoot.localScale = FoldScale(Fold(false));
            altRoot.localScale = FoldScale(Fold(true));
        }

        static Vector3 FoldScale(float fold)
        {
            return new Vector3(1f - 0.25f * fold, 1f - 0.6f * fold, 1f - 0.25f * fold);
        }

        static Transform CreateMuzzle(Transform root, Vector3 position)
        {
            Transform muzzle = new GameObject("RosterMuzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = position;
            return muzzle;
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

                bool altPart = IsAltPart(part, source);
                if (altPart ? altModel != null : robotModel != null)
                {
                    continue;
                }

                Quaternion toLocal = Quaternion.Inverse(source.rotation);
                AddPart(altPart ? altRoot : robotRoot, part.name, filters[i].sharedMesh, Recolor(original.sharedMaterial),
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
