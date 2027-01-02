using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Readable magenta/crimson energy bolt fired by AI combat bots.
    /// Travels at a dodgeable arcade speed and damages the shared player health pool on hit.
    /// </summary>
    public sealed class EnemyProjectile : MonoBehaviour
    {
        Vector3 velocity;
        float damage;
        float radius;
        float lifeRemaining;
        Transform owner;
        bool spent;

        static readonly List<EnemyProjectile> TeamPool = new List<EnemyProjectile>();
        static readonly RaycastHit[] TeamHits = new RaycastHit[24];
        static int nextTeamBolt;

        TeamMember attacker;
        PveUnit pveAttacker;
        LineRenderer teamTrail;
        Renderer bodyRenderer;
        bool pooled;

        /// <summary>Forgets bolts from the last match. Their objects went away with the old scene.</summary>
        public static void ClearPool()
        {
            TeamPool.Clear();
            nextTeamBolt = 0;
        }

        /// <summary>
        /// A reused bolt for 5v5 matches. It hits anyone on the other team, player or bot, and flies through allies.
        /// At the limit the oldest bolt is taken over.
        /// </summary>
        public static void SpawnForTeam(Vector3 origin, Vector3 direction, float speed, float damage, float radius, float lifetime, TeamMember attacker, Material material, int limit)
        {
            EnemyProjectile bolt = TakeFromPool(limit);
            bolt.attacker = attacker;
            bolt.pveAttacker = null;
            bolt.Launch(origin, direction, speed, damage, radius, lifetime, material);
            bolt.StopAtShield(attacker.AimPoint, origin);
        }

        /// <summary>A bolt from a PvE unit, out of the same pool. Neutral bolts hit both teams but no neutral unit.</summary>
        public static void SpawnForPve(Vector3 origin, Vector3 direction, float speed, float damage, float radius, float lifetime, PveUnit attacker, Material material, int limit)
        {
            EnemyProjectile bolt = TakeFromPool(limit);
            bolt.attacker = null;
            bolt.pveAttacker = attacker;
            bolt.Launch(origin, direction, speed, damage, radius, lifetime, material);
            bolt.StopAtShield(attacker.AimPoint, origin);
        }

        void Launch(Vector3 origin, Vector3 direction, float speed, float damage, float radius, float lifetime, Material material)
        {
            velocity = direction.normalized * speed;
            this.damage = damage;
            this.radius = radius;
            lifeRemaining = lifetime;
            spent = false;
            bodyRenderer.sharedMaterial = material;
            teamTrail.sharedMaterial = material;
            teamTrail.startWidth = radius * 1.3f;
            teamTrail.endWidth = radius * 0.2f;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction, Vector3.up));
            transform.localScale = Vector3.one * (radius * 1.8f);
            gameObject.SetActive(true);
            ShowTeamTrail();
        }

        /// <summary>
        /// Spends the bolt on an enemy Tank's wall between two points. Also called from the shooter to its muzzle, so a gun
        /// poking through the wall cannot shoot past it.
        /// </summary>
        bool StopAtShield(Vector3 from, Vector3 to)
        {
            Team? side = attacker != null ? attacker.Team : pveAttacker != null ? pveAttacker.Team : null;
            float boosted = attacker != null ? damage * PveDirector.DamageScale(attacker.Team) : damage;
            if (!TankShieldWall.TryBlockShot(side, from, to, boosted, out _))
            {
                return false;
            }

            gameObject.SetActive(false);
            return true;
        }

        static EnemyProjectile TakeFromPool(int limit)
        {
            for (int i = 0; i < TeamPool.Count; i++)
            {
                int index = (nextTeamBolt + i) % TeamPool.Count;
                if (!TeamPool[index].gameObject.activeSelf)
                {
                    nextTeamBolt = index + 1;
                    return TeamPool[index];
                }
            }

            if (TeamPool.Count >= Mathf.Max(1, limit))
            {
                return TeamPool[nextTeamBolt++ % TeamPool.Count];
            }

            var made = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            made.name = "TeamBolt";
            Collider madeCollider = made.GetComponent<Collider>();
            madeCollider.enabled = false;
            Destroy(madeCollider);
            var trailObject = new GameObject("BoltTrail");
            trailObject.transform.SetParent(made.transform, false);
            EnemyProjectile bolt = made.AddComponent<EnemyProjectile>();
            bolt.pooled = true;
            bolt.bodyRenderer = made.GetComponent<Renderer>();
            bolt.bodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bolt.bodyRenderer.receiveShadows = false;
            bolt.teamTrail = trailObject.AddComponent<LineRenderer>();
            bolt.teamTrail.positionCount = 2;
            bolt.teamTrail.useWorldSpace = true;
            bolt.teamTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bolt.teamTrail.receiveShadows = false;
            TeamPool.Add(bolt);
            return bolt;
        }

        void TickForTeam()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float step = velocity.magnitude * dt;
            Vector3 direction = velocity.normalized;
            int count = Physics.SphereCastNonAlloc(transform.position, radius, direction, TeamHits, step, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            TeamMember victim = null;
            PveUnit pveVictim = null;
            Team? side = attacker != null ? attacker.Team : pveAttacker != null ? pveAttacker.Team : null;
            Vector3 point = transform.position;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = TeamHits[i];
                TeamMember unit = hit.collider.GetComponentInParent<TeamMember>();
                PveUnit pveUnit = unit == null ? hit.collider.GetComponentInParent<PveUnit>() : null;
                if (hit.distance >= nearest || (unit != null && unit.Team == side) || (pveUnit != null && pveUnit.Team == side))
                {
                    continue;
                }

                nearest = hit.distance;
                victim = unit;
                pveVictim = pveUnit;
                // Unity reports no point when the bolt already starts inside something.
                point = hit.distance > 0f ? hit.point : transform.position;
            }

            if (StopAtShield(transform.position, transform.position + direction * Mathf.Min(step, nearest)))
            {
                return;
            }

            if (nearest < float.MaxValue)
            {
                Strike(victim, pveVictim, point);
                if (SquadMatchSetup.Instance != null)
                {
                    SquadMatchSetup.Instance.Sparks(point, victim != null || pveVictim != null ? 5 : 2);
                }

                gameObject.SetActive(false);
                return;
            }

            transform.position += direction * step;
            ShowTeamTrail();
            lifeRemaining -= dt;
            if (lifeRemaining <= 0f)
            {
                gameObject.SetActive(false);
            }
        }

        void Strike(TeamMember victim, PveUnit pveVictim, Vector3 point)
        {
            if (victim != null)
            {
                _ = attacker != null
                    ? victim.TakeHit(damage, attacker, point)
                    : pveAttacker != null && victim.TakePveHit(damage, pveAttacker.Team, point);
            }
            else if (pveVictim != null)
            {
                _ = attacker != null ? pveVictim.TakeHit(damage, attacker) : pveVictim.TakePveHit(damage, pveAttacker);
            }
        }

        void ShowTeamTrail()
        {
            teamTrail.SetPosition(0, transform.position);
            teamTrail.SetPosition(1, transform.position - velocity.normalized * 1.1f);
        }

        public static EnemyProjectile Spawn(Vector3 origin, Vector3 direction, float speed, float damage, float radius, float lifetime, Transform owner, Color color)
        {
            var bolt = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bolt.name = "EnemyBolt";
            bolt.transform.position = origin;
            bolt.transform.localScale = Vector3.one * Mathf.Max(0.12f, radius * 1.7f);

            Collider primitiveCollider = bolt.GetComponent<Collider>();
            if (primitiveCollider != null)
            {
                Object.Destroy(primitiveCollider);
            }

            Renderer renderer = bolt.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = CreateUnlitMaterial(color);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            var trailObject = new GameObject("BoltTrail");
            trailObject.transform.SetParent(bolt.transform, false);
            LineRenderer trail = trailObject.AddComponent<LineRenderer>();
            trail.positionCount = 2;
            trail.startWidth = radius * 1.15f;
            trail.endWidth = radius * 0.2f;
            trail.useWorldSpace = true;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.material = CreateUnlitMaterial(color);
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0.08f);

            EnemyProjectile projectile = bolt.AddComponent<EnemyProjectile>();
            projectile.velocity = direction.normalized * speed;
            projectile.damage = damage;
            projectile.radius = radius;
            projectile.lifeRemaining = lifetime;
            projectile.owner = owner;
            bolt.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            return projectile;
        }

        void Update()
        {
            if (spent || GamePauseState.IsMatchOver)
            {
                return;
            }

            if (pooled)
            {
                TickForTeam();
                return;
            }

            float step = velocity.magnitude * Time.deltaTime;
            Vector3 origin = transform.position;
            Vector3 direction = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : transform.forward;

            if (Physics.SphereCast(origin, radius, direction, out RaycastHit hit, step + 0.02f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!IsOwner(hit.collider))
                {
                    ResolveHit(hit);
                    return;
                }
            }

            transform.position = origin + direction * step;
            lifeRemaining -= Time.deltaTime;
            UpdateTrail();
            if (lifeRemaining <= 0f)
            {
                Destroy(gameObject);
            }
        }

        void UpdateTrail()
        {
            LineRenderer trail = GetComponentInChildren<LineRenderer>();
            if (trail == null)
            {
                return;
            }

            Vector3 back = transform.position - velocity.normalized * 0.85f;
            trail.SetPosition(0, transform.position);
            trail.SetPosition(1, back);
        }

        void ResolveHit(RaycastHit hit)
        {
            spent = true;
            PlayerHealth health = PlayerHealth.Instance;
            if (health != null && IsPlayerCollider(hit.collider))
            {
                health.ApplyDamage(damage, hit.point);
            }

            Destroy(gameObject);
        }

        bool IsOwner(Collider collider)
        {
            if (collider == null || owner == null)
            {
                return false;
            }

            return collider.transform == owner || collider.transform.IsChildOf(owner);
        }

        static bool IsPlayerCollider(Collider collider)
        {
            if (collider == null)
            {
                return false;
            }

            if (collider.CompareTag("Player"))
            {
                return true;
            }

            Transform root = collider.transform;
            while (root != null)
            {
                if (root.CompareTag("Player"))
                {
                    return true;
                }

                root = root.parent;
            }

            return collider.GetComponentInParent<PlayerInputRouter>() != null;
        }

        static Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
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

            return material;
        }
    }
}
