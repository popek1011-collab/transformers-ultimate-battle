using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Builds the simple placeholder effects used for speed and height feedback.</summary>
    public static class FeelVisuals
    {
        /// <summary>Chunky cartoon dust that stays behind in the world. Drive it by setting the emission rate.</summary>
        public static ParticleSystem CreateDust(Transform parent, Vector3 localPosition, Color color)
        {
            var dustObject = new GameObject("DriveDust");
            dustObject.transform.SetParent(parent, false);
            dustObject.transform.localPosition = localPosition;
            dustObject.transform.localRotation = Quaternion.Euler(-60f, 180f, 0f);
            ParticleSystem dust = dustObject.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = dust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.45f;
            main.startSpeed = 2.2f;
            main.startSize = 0.42f;
            main.gravityModifier = 0.15f;
            main.maxParticles = 80;

            ParticleSystem.ShapeModule shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.7f, 0.2f, 0.1f);

            ParticleSystem.SizeOverLifetimeModule size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = dustObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = RobotWeaponController.CreateUnlitMaterial(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            SetRate(dust, 0f);
            dust.Play();
            return dust;
        }

        public static void SetRate(ParticleSystem particles, float rate)
        {
            if (particles != null)
            {
                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = rate;
            }
        }

        /// <summary>Flat dark disc that marks the ground under a hovering craft.</summary>
        public static Transform CreateBlobShadow(Transform parent, Color color)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "HoverShadow";
            Collider collider = disc.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            disc.transform.SetParent(parent, false);
            Renderer renderer = disc.GetComponent<Renderer>();
            renderer.sharedMaterial = RobotWeaponController.CreateUnlitMaterial(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            disc.SetActive(false);
            return disc.transform;
        }
    }
}
