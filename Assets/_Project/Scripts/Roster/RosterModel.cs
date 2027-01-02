using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// One imported model in one form, sized to its config and moved through its pivoted parts: legs and arms walk,
    /// wheels and rotors spin. There are no animation clips and no colliders.
    /// </summary>
    public sealed class RosterModel
    {
        /// <summary>A hanging arm turned straight ahead.</summary>
        static readonly Quaternion ArmForward = Quaternion.Euler(-90f, 0f, 0f);
        static readonly Dictionary<Material, Material> CleanCopies = new Dictionary<Material, Material>();
        static readonly int Wear = Shader.PropertyToID("_Wear");

        enum SpinKind
        {
            Wheel,
            MainRotor,
            TailRotor
        }

        struct Spinner
        {
            public Transform part;
            public SpinKind kind;
            public float radius;
        }

        struct Glow
        {
            public Renderer renderer;
            public int slot;
            public Color color;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        readonly RosterVisualConfig config;
        readonly Transform root;
        readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        readonly List<Spinner> spinners = new List<Spinner>();
        readonly List<Glow> glows = new List<Glow>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Limb left;
        readonly Limb right;
        readonly Transform pelvis;
        readonly Transform torso;
        readonly Vector3 pelvisRest;
        readonly float hipHeight;

        float walk;
        float phase;
        Quaternion swingPose = Quaternion.identity;
        float swingWeight;

        /// <summary>One side of a robot: a leg, an arm, and the tool it may hold.</summary>
        sealed class Limb
        {
            public Transform leg;
            public Transform shin;
            public Transform foot;
            public Transform arm;
            public Transform forearm;
            public Renderer gun;
            public bool aims;
        }

        /// <summary>Returns null if the config has no model for this form.</summary>
        public static RosterModel Create(Transform parent, RosterVisualConfig config, RosterEntry entry, bool alt)
        {
            GameObject source = entry == null ? null : alt ? entry.altModel : entry.robotModel;
            return source != null ? new RosterModel(parent, config, entry, source, alt) : null;
        }

        RosterModel(Transform parent, RosterVisualConfig config, RosterEntry entry, GameObject source, bool alt)
        {
            this.config = config;
            root = Object.Instantiate(source).transform;
            root.name = source.name;
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            MeshFilter[] meshes = root.GetComponentsInChildren<MeshFilter>(true);
            Bounds bounds = Measure(meshes);
            float scale = alt ? entry.altScale : entry.robotHeight / Mathf.Max(0.01f, bounds.size.y);
            Vector3 importScale = root.localScale;
            root.SetParent(parent, false);
            root.localScale = importScale * scale;
            root.localRotation = Quaternion.identity;
            // Soles and wheels stand exactly on the character's feet.
            root.localPosition = new Vector3(0f, -bounds.min.y * scale, 0f);

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                parts[all[i].name] = all[i];
            }

            for (int i = 0; i < meshes.Length; i++)
            {
                PrepareMaterials(meshes[i].GetComponent<Renderer>(), alt);
            }

            if (alt)
            {
                FindSpinners(meshes, scale);
                GunLeft = AddMuzzle(entry.altGunLeft, true);
                GunRight = AddMuzzle(entry.altGunRight, true);
                GunRight = GunRight != null ? GunRight : GunLeft;
                GunLeft = GunLeft != null ? GunLeft : GunRight;
                Beam = AddMuzzle(entry.altBeam, true);
                return;
            }

            pelvis = Part("Pelvis");
            torso = Part("Torso");
            left = FindLimb("_L", entry);
            right = FindLimb("_R", entry);
            pelvisRest = pelvis != null ? pelvis.localPosition : Vector3.zero;
            hipHeight = left.leg != null ? root.InverseTransformPoint(left.leg.position).y : 0f;
            GunLeft = AddMuzzle(entry.robotGun, !IsHeld(entry.robotGun));
            GunRight = GunLeft;
            Beam = AddMuzzle(entry.robotBeam, !IsHeld(entry.robotBeam));
            Pose(0f, 0f);
        }

        /// <summary>Tips of the guns and of the healing tool. Null when the model has no such part.</summary>
        public Transform GunLeft { get; }
        public Transform GunRight { get; }
        public Transform Beam { get; }

        /// <summary>Swings the right arm for a melee move. The weight eases from the normal pose into the swing.</summary>
        public void SetArmSwing(Quaternion raise, float weight)
        {
            swingPose = raise;
            swingWeight = weight;
        }

        /// <summary>Same arm path as the player's melee: wind up, sweep through the hit window, pull back.</summary>
        public void PoseSwing(MeleeMove move, float time)
        {
            Vector2 angles = move.swingStart;
            float weight = 1f;
            if (time < move.startupTime)
            {
                weight = Mathf.SmoothStep(0f, 1f, time / move.startupTime);
            }
            else
            {
                float t = 1f - Mathf.Clamp01((time - move.startupTime) / Mathf.Max(0.01f, move.activeTime));
                angles = Vector2.Lerp(move.swingStart, move.swingEnd, 1f - t * t);
                if (time >= move.ActiveEnd)
                {
                    weight = 1f - Mathf.SmoothStep(0f, 1f, (time - move.ActiveEnd) / Mathf.Max(0.01f, move.recoveryTime));
                }
            }

            SetArmSwing(Quaternion.Euler(angles.x, angles.y, 0f) * ArmForward, weight);
        }

        /// <summary>Walks the robot. Fold is 0 standing and 1 tucked in for the transform.</summary>
        public void TickRobot(float dt, Vector3 localVelocity, float fullSpeed, float fold)
        {
            localVelocity.y = 0f;
            float speed = localVelocity.magnitude;
            walk = Mathf.MoveTowards(walk, Mathf.Clamp01(speed / Mathf.Max(0.1f, fullSpeed)), dt / Mathf.Max(0.01f, config.walkBlendTime));
            // One full cycle covers four leg swings of ground, so feet do not slide. Backing up runs it in reverse.
            float cycle = 4f * hipHeight * root.lossyScale.y * Mathf.Sin(Mathf.Max(5f, config.walkSwingDegrees) * Mathf.Deg2Rad);
            float direction = localVelocity.z < -0.2f * speed ? -1f : 1f;
            phase = Mathf.Repeat(phase + direction * speed * dt / Mathf.Max(0.5f, cycle) * 2f * Mathf.PI, 2f * Mathf.PI);
            Pose(walk, fold);
        }

        public void TickAlt(float dt, float forwardSpeed)
        {
            for (int i = 0; i < spinners.Count; i++)
            {
                Spinner spinner = spinners[i];
                switch (spinner.kind)
                {
                    case SpinKind.MainRotor:
                        spinner.part.Rotate(0f, config.rotorTurnsPerSecond * 360f * dt, 0f, Space.Self);
                        break;
                    case SpinKind.TailRotor:
                        spinner.part.Rotate(config.rotorTurnsPerSecond * 360f * dt, 0f, 0f, Space.Self);
                        break;
                    default:
                        spinner.part.Rotate(forwardSpeed * dt / spinner.radius * Mathf.Rad2Deg, 0f, 0f, Space.Self);
                        break;
                }
            }
        }

        /// <summary>Brightens the lit parts while an attack charges.</summary>
        public void SetGlow(float amount)
        {
            for (int i = 0; i < glows.Count; i++)
            {
                if (amount <= 0f)
                {
                    glows[i].renderer.SetPropertyBlock(null, glows[i].slot);
                    continue;
                }

                block.SetColor(BaseColor, Color.Lerp(glows[i].color, new Color(1f, 0.95f, 0.6f), amount) * (1f + amount * 2f));
                glows[i].renderer.SetPropertyBlock(block, glows[i].slot);
            }
        }

        void Pose(float amount, float fold)
        {
            float swing = Mathf.Sin(phase) * config.walkSwingDegrees * amount;
            float lift = Mathf.Cos(phase) * config.walkSwingDegrees * 1.3f * amount;
            PoseLeg(left, swing, Mathf.Max(0f, lift), fold);
            PoseLeg(right, -swing, Mathf.Max(0f, -lift), fold);
            if (pelvis != null)
            {
                // Spread legs are shorter, so the hips drop and the standing foot stays on the ground.
                float drop = hipHeight * (1f - Mathf.Cos(swing * Mathf.Deg2Rad)) + hipHeight * 0.4f * fold;
                pelvis.localPosition = pelvisRest + Vector3.down * drop;
            }

            if (torso != null)
            {
                torso.localRotation = Quaternion.Euler(4f * amount + 40f * fold, 0f, 0f);
            }

            PoseArm(left, swing, fold, 0f);
            PoseArm(right, -swing, fold, swingWeight);
        }

        static void PoseLeg(Limb limb, float swing, float knee, float fold)
        {
            float hip = -swing - 70f * fold;
            float bend = knee + 120f * fold;
            Turn(limb.leg, hip);
            Turn(limb.shin, bend);
            // The standing foot stays level with the ground; the lifted one lets its toes hang a little.
            Turn(limb.foot, -(hip + bend) + knee * 0.4f);
        }

        void PoseArm(Limb limb, float legSwing, float fold, float meleeWeight)
        {
            if (limb.arm == null)
            {
                return;
            }

            // A gun arm is bent at the elbow so the barrel points straight ahead. A free arm swings against its leg.
            Quaternion arm = Quaternion.Euler(limb.aims ? -35f - 30f * fold : legSwing * 0.8f - 50f * fold, 0f, 0f);
            Quaternion forearm = Quaternion.Euler(limb.aims ? -55f : -12f - 60f * fold, 0f, 0f);
            limb.arm.localRotation = Quaternion.Slerp(arm, swingPose, meleeWeight);
            if (limb.forearm != null)
            {
                limb.forearm.localRotation = Quaternion.Slerp(forearm, Quaternion.identity, meleeWeight);
            }

            if (limb.gun != null)
            {
                limb.gun.forceRenderingOff = meleeWeight > 0.3f;
            }
        }

        static void Turn(Transform part, float pitch)
        {
            if (part != null)
            {
                part.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        Transform Part(string name)
        {
            return !string.IsNullOrEmpty(name) && parts.TryGetValue(name, out Transform found) ? found : null;
        }

        Limb FindLimb(string side, RosterEntry entry)
        {
            Transform arm = Part("Arm" + side);
            Transform gun = Part(entry.robotGun);
            Transform beam = Part(entry.robotBeam);
            bool holdsGun = arm != null && gun != null && gun.IsChildOf(arm);
            return new Limb
            {
                leg = Part("Leg" + side),
                shin = Part("Shin" + side),
                foot = Part("Foot" + side),
                arm = arm,
                forearm = Part("Forearm" + side),
                gun = holdsGun ? gun.GetComponent<Renderer>() : null,
                aims = holdsGun || arm != null && beam != null && beam.IsChildOf(arm)
            };
        }

        bool IsHeld(string partName)
        {
            Transform part = Part(partName);
            return part != null && (left.arm != null && part.IsChildOf(left.arm) || right.arm != null && part.IsChildOf(right.arm));
        }

        /// <summary>Marks the tip of a gun: its front end, or its lower end when it hangs from a lowered hand.</summary>
        Transform AddMuzzle(string partName, bool pointsForward)
        {
            Transform part = Part(partName);
            MeshFilter mesh = part != null ? part.GetComponent<MeshFilter>() : null;
            if (mesh == null || mesh.sharedMesh == null)
            {
                return null;
            }

            Bounds bounds = mesh.sharedMesh.bounds;
            Transform muzzle = new GameObject("RosterMuzzle").transform;
            muzzle.SetParent(part, false);
            muzzle.localPosition = pointsForward
                ? new Vector3(bounds.center.x, bounds.center.y, bounds.max.z)
                : new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return muzzle;
        }

        void FindSpinners(MeshFilter[] meshes, float scale)
        {
            for (int i = 0; i < meshes.Length; i++)
            {
                Transform part = meshes[i].transform;
                bool wheel = part.name.StartsWith("Wheel_") || part.name.StartsWith("RoadWheel_") || part.name.StartsWith("DriveWheel_");
                if (wheel || part.name == "MainRotor" || part.name == "TailRotor")
                {
                    spinners.Add(new Spinner
                    {
                        part = part,
                        kind = wheel ? SpinKind.Wheel : part.name == "MainRotor" ? SpinKind.MainRotor : SpinKind.TailRotor,
                        radius = Mathf.Max(0.05f, meshes[i].sharedMesh.bounds.extents.y * scale)
                    });
                }
            }
        }

        void PrepareMaterials(Renderer renderer, bool alt)
        {
            if (renderer == null)
            {
                return;
            }

            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null)
                {
                    continue;
                }

                if (materials[i].name.Contains("Emissive"))
                {
                    glows.Add(new Glow { renderer = renderer, slot = i, color = materials[i].GetColor(BaseColor) });
                }
                else if (alt)
                {
                    materials[i] = Clean(materials[i]);
                }
            }

            renderer.sharedMaterials = materials;
        }

        /// <summary>Less worn copy of a shared material. Made once and shared by every alt-mode.</summary>
        Material Clean(Material source)
        {
            if (!source.HasProperty(Wear))
            {
                return source;
            }

            if (!CleanCopies.TryGetValue(source, out Material copy) || copy == null)
            {
                copy = new Material(source) { name = source.name + "_Clean", hideFlags = HideFlags.DontSave };
                CleanCopies[source] = copy;
            }

            copy.SetFloat(Wear, source.GetFloat(Wear) * config.altWearShare);
            return copy;
        }

        /// <summary>Size in the model's own space. Parts are unrotated at rest, so their mesh bounds are exact.</summary>
        static Bounds Measure(MeshFilter[] meshes)
        {
            var bounds = new Bounds();
            bool any = false;
            for (int i = 0; i < meshes.Length; i++)
            {
                if (meshes[i].sharedMesh == null)
                {
                    continue;
                }

                Bounds local = meshes[i].sharedMesh.bounds;
                Transform part = meshes[i].transform;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    Vector3 point = part.TransformPoint(local.center + Vector3.Scale(local.extents, sign));
                    if (any)
                    {
                        bounds.Encapsulate(point);
                    }
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                }
            }

            return bounds;
        }
    }
}
