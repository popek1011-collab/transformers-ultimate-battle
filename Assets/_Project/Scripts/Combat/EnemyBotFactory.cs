using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Builds the purple / dark-slate / crimson greybox villain silhouette used by sandbox AI bots.
    /// </summary>
    public static class EnemyBotFactory
    {
        public static GameObject Create(string name, EnemyBotRole role, Vector3 position, EnemyBotConfig config, Vector3[] patrolPoints)
        {
            var root = new GameObject(name);
            root.transform.position = position;
            root.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);

            Material bodyMat = CreateLitMaterial(new Color(0.16f, 0.17f, 0.22f), 0.28f);
            Material accentMat = CreateLitMaterial(new Color(0.46f, 0.16f, 0.62f), 0.42f);
            Material visorMat = CreateLitMaterial(new Color(1f, 0.16f, 0.22f), 0.78f);
            Material darkMat = CreateLitMaterial(new Color(0.08f, 0.08f, 0.1f), 0.2f);

            if (role == EnemyBotRole.AirSkirmisher)
            {
                CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
                capsule.radius = 0.72f;
                capsule.height = 1.7f;
                capsule.center = new Vector3(0f, 0.7f, 0f);
                CreateVisual(root.transform, "Fuselage", PrimitiveType.Cube, new Vector3(0f, 0.7f, 0f), new Vector3(0.85f, 0.38f, 2.15f), bodyMat);
                CreateVisual(root.transform, "Canopy", PrimitiveType.Cube, new Vector3(0f, 0.98f, 0.28f), new Vector3(0.48f, 0.22f, 0.7f), accentMat);
                CreateVisual(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.78f, 1.05f), new Vector3(0.42f, 0.12f, 0.1f), visorMat);
                CreateVisual(root.transform, "Wing_L", PrimitiveType.Cube, new Vector3(-1.15f, 0.68f, -0.05f), new Vector3(1.45f, 0.08f, 0.55f), accentMat);
                CreateVisual(root.transform, "Wing_R", PrimitiveType.Cube, new Vector3(1.15f, 0.68f, -0.05f), new Vector3(1.45f, 0.08f, 0.55f), accentMat);
                CreateVisual(root.transform, "Thruster", PrimitiveType.Cube, new Vector3(0f, 0.68f, -1.15f), new Vector3(0.38f, 0.22f, 0.32f), visorMat);
                CreateVisual(root.transform, "Fin", PrimitiveType.Cube, new Vector3(0f, 1.05f, -0.85f), new Vector3(0.08f, 0.48f, 0.32f), darkMat);
            }
            else
            {
                CharacterController controller = root.AddComponent<CharacterController>();
                controller.height = 2.7f;
                controller.radius = 0.58f;
                controller.center = new Vector3(0f, 1.35f, 0f);
                controller.slopeLimit = 45f;
                controller.stepOffset = 0.35f;
                controller.skinWidth = 0.08f;
                controller.minMoveDistance = 0f;

                CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
                capsule.radius = 0.58f;
                capsule.height = 2.7f;
                capsule.center = new Vector3(0f, 1.35f, 0f);

                CreateVisual(root.transform, "Pelvis", PrimitiveType.Cube, new Vector3(0f, 1.05f, 0f), new Vector3(0.95f, 0.42f, 0.62f), darkMat);
                CreateVisual(root.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.72f, 0f), new Vector3(1.15f, 0.95f, 0.7f), accentMat);
                CreateVisual(root.transform, "Head", PrimitiveType.Cube, new Vector3(0f, 2.42f, 0.04f), new Vector3(0.58f, 0.48f, 0.55f), bodyMat);
                CreateVisual(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 2.44f, 0.3f), new Vector3(0.46f, 0.12f, 0.08f), visorMat);
                CreateVisual(root.transform, "Shoulder_L", PrimitiveType.Cube, new Vector3(-0.78f, 2.05f, 0f), new Vector3(0.42f, 0.32f, 0.5f), bodyMat);
                CreateVisual(root.transform, "Shoulder_R", PrimitiveType.Cube, new Vector3(0.78f, 2.05f, 0f), new Vector3(0.42f, 0.32f, 0.5f), bodyMat);
                CreateVisual(root.transform, "Arm_L", PrimitiveType.Cube, new Vector3(-0.82f, 1.42f, 0f), new Vector3(0.26f, 0.95f, 0.26f), bodyMat);
                CreateVisual(root.transform, "Arm_R", PrimitiveType.Cube, new Vector3(0.82f, 1.42f, 0f), new Vector3(0.26f, 0.95f, 0.26f), bodyMat);
                CreateVisual(root.transform, "Leg_L", PrimitiveType.Cube, new Vector3(-0.26f, 0.48f, 0f), new Vector3(0.3f, 0.96f, 0.34f), bodyMat);
                CreateVisual(root.transform, "Leg_R", PrimitiveType.Cube, new Vector3(0.26f, 0.48f, 0f), new Vector3(0.3f, 0.96f, 0.34f), bodyMat);
                CreateVisual(root.transform, "Cannon", PrimitiveType.Cube, new Vector3(0.82f, 1.58f, 0.42f), new Vector3(0.18f, 0.18f, 0.85f), accentMat);
            }

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = role == EnemyBotRole.AirSkirmisher
                ? new Vector3(0f, 0.72f, 1.2f)
                : new Vector3(0.82f, 1.62f, 0.9f);

            EnemyBotController bot = root.AddComponent<EnemyBotController>();
            bot.Configure(config, role, patrolPoints, muzzle.transform);
            return root;
        }

        public static void EnsureAirPresentation(GameObject root)
        {
            if (root == null || root.transform.Find("Fuselage") != null)
            {
                return;
            }

            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (child.name == "Muzzle" || child.name == "HealthBar")
                {
                    continue;
                }

                Object.DestroyImmediate(child.gameObject);
            }

            Material bodyMat = CreateLitMaterial(new Color(0.16f, 0.17f, 0.22f), 0.28f);
            Material accentMat = CreateLitMaterial(new Color(0.46f, 0.16f, 0.62f), 0.42f);
            Material visorMat = CreateLitMaterial(new Color(1f, 0.16f, 0.22f), 0.78f);
            Material darkMat = CreateLitMaterial(new Color(0.08f, 0.08f, 0.1f), 0.2f);
            CreateVisual(root.transform, "Fuselage", PrimitiveType.Cube, new Vector3(0f, 0.7f, 0f), new Vector3(0.85f, 0.38f, 2.15f), bodyMat);
            CreateVisual(root.transform, "Canopy", PrimitiveType.Cube, new Vector3(0f, 0.98f, 0.28f), new Vector3(0.48f, 0.22f, 0.7f), accentMat);
            CreateVisual(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.78f, 1.05f), new Vector3(0.42f, 0.12f, 0.1f), visorMat);
            CreateVisual(root.transform, "Wing_L", PrimitiveType.Cube, new Vector3(-1.15f, 0.68f, -0.05f), new Vector3(1.45f, 0.08f, 0.55f), accentMat);
            CreateVisual(root.transform, "Wing_R", PrimitiveType.Cube, new Vector3(1.15f, 0.68f, -0.05f), new Vector3(1.45f, 0.08f, 0.55f), accentMat);
            CreateVisual(root.transform, "Thruster", PrimitiveType.Cube, new Vector3(0f, 0.68f, -1.15f), new Vector3(0.38f, 0.22f, 0.32f), visorMat);
            CreateVisual(root.transform, "Fin", PrimitiveType.Cube, new Vector3(0f, 1.05f, -0.85f), new Vector3(0.08f, 0.48f, 0.32f), darkMat);

            CharacterController controller = root.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();
            if (capsule == null)
            {
                capsule = root.AddComponent<CapsuleCollider>();
            }

            capsule.radius = 0.72f;
            capsule.height = 1.7f;
            capsule.center = new Vector3(0f, 0.7f, 0f);

            Transform muzzle = root.transform.Find("Muzzle");
            if (muzzle != null)
            {
                muzzle.localPosition = new Vector3(0f, 0.72f, 1.2f);
            }
        }

        public static Vector3[] DefaultPatrol(EnemyBotRole role, Vector3 spawn)
        {
            if (role == EnemyBotRole.AirSkirmisher)
            {
                return new[]
                {
                    spawn,
                    spawn + new Vector3(7.5f, 0.6f, -3.5f),
                    spawn + new Vector3(-6.5f, -0.4f, -5.5f),
                    spawn + new Vector3(2.5f, 0.8f, 4.5f)
                };
            }

            return new[]
            {
                spawn,
                spawn + new Vector3(4.2f, 0f, 1.6f),
                spawn + new Vector3(-3.4f, 0f, 3.1f),
                spawn + new Vector3(1.2f, 0f, -3.8f)
            };
        }

        static void CreateVisual(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject visual = GameObject.CreatePrimitive(type);
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPosition;
            visual.transform.localScale = localScale;
            Collider collider = visual.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Material CreateLitMaterial(Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

            return material;
        }
    }
}
