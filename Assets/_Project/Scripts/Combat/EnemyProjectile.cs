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
