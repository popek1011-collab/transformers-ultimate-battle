using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// The planted wall. It has no collider, so the camera, bot sight, and allies ignore it. Enemy shots ask it directly
    /// whether they hit, and it pushes enemy units back out itself. Runs after every unit has moved.
    /// </summary>
    [DefaultExecutionOrder(80)]
    public sealed class TankShieldWall : MonoBehaviour
    {
        const float EdgeSize = 0.12f;

        static readonly List<TankShieldWall> Standing = new List<TankShieldWall>();

        TankShieldConfig config;
        Team team;
        Color color;
        Material glass;
        ParticleSystem shards;
        float health;
        float timeLeft;
        float age;
        float flickerPhase;
        float flash;

        public float HealthShare => Mathf.Clamp01(health / config.health);
        public float TimeLeft => timeLeft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetWalls()
        {
            Standing.Clear();
        }

        public static TankShieldWall Create(TankShieldConfig config, Team team, Material edge)
        {
            TankShieldWall wall = new GameObject("TankShieldWall_" + team).AddComponent<TankShieldWall>();
            wall.config = config;
            wall.team = team;
            wall.color = RobotWeaponController.ReadMaterialColor(edge);
            // Always part of a build, and see-through without extra shader variants.
            wall.glass = new Material(Shader.Find("Sprites/Default"));
            float width = config.width;
            float height = config.height;
            wall.AddPart("Glass", new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, config.thickness), wall.glass);
            wall.AddPart("EdgeTop", new Vector3(0f, height, 0f), new Vector3(width, EdgeSize, config.thickness + 0.02f), edge);
            wall.AddPart("EdgeBottom", new Vector3(0f, EdgeSize * 0.5f, 0f), new Vector3(width, EdgeSize, config.thickness + 0.02f), edge);
            wall.AddPart("EdgeLeft", new Vector3(-width * 0.5f, height * 0.5f, 0f), new Vector3(EdgeSize, height, config.thickness + 0.02f), edge);
            wall.AddPart("EdgeRight", new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(EdgeSize, height, config.thickness + 0.02f), edge);
            wall.shards = wall.CreateShards(edge);
            wall.gameObject.SetActive(false);
            return wall;
        }

        /// <summary>
        /// Checks a shot against every standing wall of the other side. The first wall in its way takes the damage.
        /// Shots without a side hit everyone's walls.
        /// </summary>
        public static bool TryBlockShot(Team? shooter, Vector3 from, Vector3 to, float damage, out Vector3 point)
        {
            TankShieldWall first = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < Standing.Count; i++)
            {
                TankShieldWall wall = Standing[i];
                if (wall.team != shooter && wall.Crosses(from, to, out float share) && share < nearest)
                {
                    nearest = share;
                    first = wall;
                }
            }

            point = first != null ? Vector3.Lerp(from, to, nearest) : to;
            if (first == null)
            {
                return false;
            }

            first.TakeHit(damage, point);
            return true;
        }

        public void Raise(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            health = config.health;
            timeLeft = config.duration;
            age = 0f;
            flickerPhase = 0f;
            flash = 0f;
            gameObject.SetActive(true);
            ShowLook();
        }

        public void PackUp()
        {
            gameObject.SetActive(false);
        }

        void OnEnable()
        {
            Standing.Add(this);
        }

        void OnDisable()
        {
            Standing.Remove(this);
        }

        void OnDestroy()
        {
            Destroy(glass);
            if (shards != null)
            {
                Destroy(shards.gameObject);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || GamePauseState.IsPaused)
            {
                return;
            }

            age += dt;
            timeLeft -= dt;
            flash = Mathf.MoveTowards(flash, 0f, dt * 6f);
            flickerPhase += dt * 2f * Mathf.PI * Mathf.Lerp(config.flickerRate.x, config.flickerRate.y, 1f - HealthShare);
            if (timeLeft <= 0f)
            {
                PackUp();
                return;
            }

            ShowLook();
            PushEnemiesOut();
        }

        void TakeHit(float amount, Vector3 point)
        {
            if (amount <= 0f || GamePauseState.IsMatchOver)
            {
                return;
            }

            health -= amount;
            flash = 1f;
            if (SquadMatchSetup.Instance != null)
            {
                SquadMatchSetup.Instance.Sparks(point, 3);
            }

            if (health <= 0f)
            {
                Shatter();
                PackUp();
            }
        }

        void ShowLook()
        {
            float rise = Mathf.Clamp01(age / config.riseTime);
            transform.localScale = new Vector3(1f, Mathf.Max(0.02f, rise), 1f);
            float dip = config.flickerStrength * (1f - HealthShare) * (0.5f - 0.5f * Mathf.Cos(flickerPhase));
            Color shown = Color.Lerp(color, Color.white, flash * 0.5f);
            shown.a = Mathf.Clamp01(config.opacity * (1f - dip) + flash * 0.15f);
            glass.color = shown;
        }

        // ---------------------------------------------------------------- Shape

        /// <summary>Where the line enters the wall, as a share of its length. 0 when it starts inside.</summary>
        bool Crosses(Vector3 from, Vector3 to, out float share)
        {
            Quaternion toLocal = Quaternion.Inverse(transform.rotation);
            Vector3 start = toLocal * (from - transform.position);
            Vector3 along = toLocal * (to - from);
            float enter = 0f;
            float exit = 1f;
            bool hit = Clip(start.x, along.x, -config.width * 0.5f, config.width * 0.5f, ref enter, ref exit)
                && Clip(start.y, along.y, 0f, config.height, ref enter, ref exit)
                && Clip(start.z, along.z, -config.thickness * 0.5f, config.thickness * 0.5f, ref enter, ref exit);
            share = enter;
            return hit;
        }

        static bool Clip(float start, float along, float low, float high, ref float enter, ref float exit)
        {
            if (Mathf.Abs(along) < 0.00001f)
            {
                return start >= low && start <= high;
            }

            float a = (low - start) / along;
            float b = (high - start) / along;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter <= exit;
        }

        void PushEnemiesOut()
        {
            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember unit = TeamMember.Active[i];
                if (unit.Team != team && unit.IsAlive)
                {
                    PushOut(unit);
                }
            }

            for (int i = 0; i < PveUnit.Living.Count; i++)
            {
                if (PveUnit.Living[i].Team != team)
                {
                    PushOut(PveUnit.Living[i]);
                }
            }
        }

        void PushOut(Component unit)
        {
            Vector3 offset = unit.transform.position - transform.position;
            if (offset.y > config.height || offset.y < -6f || new Vector2(offset.x, offset.z).magnitude > config.width * 0.5f + 5f
                || !unit.TryGetComponent(out CharacterController body) || !body.enabled || offset.y + body.height < 0f)
            {
                return;
            }

            Vector3 local = Quaternion.Inverse(transform.rotation) * offset;
            float halfWidth = config.width * 0.5f;
            float halfDepth = config.thickness * 0.5f;
            var gap = new Vector3(local.x - Mathf.Clamp(local.x, -halfWidth, halfWidth), 0f, local.z - Mathf.Clamp(local.z, -halfDepth, halfDepth));
            float distance = gap.magnitude;
            if (distance >= body.radius)
            {
                return;
            }

            Vector3 push = distance > 0.001f
                ? gap / distance * (body.radius - distance)
                : Vector3.forward * (Mathf.Sign(local.z) * (halfDepth + body.radius) - local.z);
            // The small step down keeps a walking unit grounded.
            body.Move(transform.rotation * push + (body.isGrounded ? Vector3.down * 0.05f : Vector3.zero));
        }

        // ---------------------------------------------------------------- Building

        void AddPart(string partName, Vector3 position, Vector3 size, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            Collider solid = part.GetComponent<Collider>();
            solid.enabled = false;
            Destroy(solid);
            part.transform.SetParent(transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            Renderer surface = part.GetComponent<Renderer>();
            surface.sharedMaterial = material;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
        }

        ParticleSystem CreateShards(Material material)
        {
            var shardObject = new GameObject("TankShieldShards");
            ParticleSystem made = shardObject.AddComponent<ParticleSystem>();
            made.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = made.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = config.shardTime;
            main.startSpeed = 0f;
            main.gravityModifier = 1.5f;
            main.maxParticles = 80;
            ParticleSystem.EmissionModule emission = made.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.SizeOverLifetimeModule size = made.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var surface = shardObject.GetComponent<ParticleSystemRenderer>();
            surface.renderMode = ParticleSystemRenderMode.Mesh;
            surface.mesh = transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
            surface.sharedMaterial = material;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            made.Play();
            return made;
        }

        void Shatter()
        {
            for (int i = 0; i < config.shardCount; i++)
            {
                var local = new Vector3(Random.Range(-0.5f, 0.5f) * config.width, Random.Range(0.1f, 1f) * config.height, 0f);
                shards.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.position + transform.rotation * local,
                    velocity = transform.rotation * new Vector3(Random.Range(-3f, 3f), Random.Range(1f, 5f), Random.Range(-4f, 4f)),
                    rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                    startSize3D = new Vector3(Random.Range(0.2f, 0.6f), Random.Range(0.2f, 0.6f), 0.05f)
                }, 1);
            }
        }
    }
}
