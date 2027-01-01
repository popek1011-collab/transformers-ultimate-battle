using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Ground routes around cover. The arena builder fills it in; bots ask it for the shortest way when they
    /// cannot go straight. Also holds the shared line-of-sight and clear-path checks.
    /// </summary>
    public sealed class SquadWaypointGraph : MonoBehaviour
    {
        const float BodyRadius = 0.85f;
        const float BodyHeight = 1.1f;
        const int NearbyNodes = 6;
        /// <summary>Nodes this far from the middle are in an outer lane.</summary>
        const float OuterLane = 33f;

        static readonly RaycastHit[] Hits = new RaycastHit[64];

        [SerializeField] Vector3[] nodes = new Vector3[0];
        [Tooltip("Pairs of node numbers that connect.")]
        [SerializeField] int[] links = new int[0];

        float[] cost;
        float[] toGoal;
        int[] previous;
        bool[] done;
        readonly int[] nearby = new int[NearbyNodes];

        public int NodeCount => nodes.Length;

        /// <summary>Anything solid between two points, ignoring units.</summary>
        public static bool IsBlocked(Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            float distance = offset.magnitude;
            if (distance < 0.01f)
            {
                return false;
            }

            return HitsWall(Physics.RaycastNonAlloc(from, offset / distance, Hits, distance, ~0, QueryTriggerInteraction.Ignore));
        }

        /// <summary>True if a bot can walk or drive straight to a point on the same level.</summary>
        public static bool IsPathClear(Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance < 0.05f)
            {
                return true;
            }

            Vector3 origin = from + Vector3.up * BodyHeight;
            // A wide cast skips a wall it already touches, so a thin one checks that the wall is not in the way.
            return !HitsWall(Physics.SphereCastNonAlloc(origin, BodyRadius, offset / distance, Hits, distance, ~0, QueryTriggerInteraction.Ignore))
                && !IsBlocked(origin, origin + offset);
        }

        /// <summary>True if a flyer can go straight to a point while staying at this height.</summary>
        public static bool IsAirPathClear(Vector3 from, Vector3 to, float height)
        {
            from.y = to.y = height - BodyHeight;
            return IsPathClear(from, to);
        }

        /// <summary>Underside of the nearest roof above a point, or float.MaxValue under open sky.</summary>
        public static float RoofAbove(Vector3 point, float reach)
        {
            int count = Physics.RaycastNonAlloc(point, Vector3.up, Hits, reach, ~0, QueryTriggerInteraction.Ignore);
            float roof = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.GetComponentInParent<TeamMember>() == null)
                {
                    roof = Mathf.Min(roof, point.y + Hits[i].distance);
                }
            }

            return roof;
        }

        static bool HitsWall(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.GetComponentInParent<TeamMember>() == null)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Fills the path with the shortest route. Outer routes cost less when asked for, so flankers
        /// swing wide. Flyers pass the height they fly at; everyone else passes 0. The goal is always the last point.
        /// </summary>
        public void FindPath(Vector3 from, Vector3 to, bool preferOuter, float airHeight, List<Vector3> path)
        {
            path.Clear();
            int count = nodes.Length;
            if (count == 0)
            {
                path.Add(to);
                return;
            }

            if (cost == null)
            {
                cost = new float[count];
                toGoal = new float[count];
                previous = new int[count];
                done = new bool[count];
            }

            for (int i = 0; i < count; i++)
            {
                cost[i] = float.MaxValue;
                toGoal[i] = float.MaxValue;
                previous[i] = -1;
                done[i] = false;
            }

            Connect(from, airHeight, cost);
            Connect(to, airHeight, toGoal);
            int best = -1;
            float bestTotal = float.MaxValue;
            for (int step = 0; step < count; step++)
            {
                int node = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!done[i] && cost[i] < float.MaxValue && (node < 0 || cost[i] < cost[node]))
                    {
                        node = i;
                    }
                }

                if (node < 0 || cost[node] >= bestTotal)
                {
                    break;
                }

                done[node] = true;
                if (toGoal[node] < float.MaxValue && cost[node] + toGoal[node] < bestTotal)
                {
                    bestTotal = cost[node] + toGoal[node];
                    best = node;
                }

                for (int i = 0; i + 1 < links.Length; i += 2)
                {
                    int other = links[i] == node ? links[i + 1] : links[i + 1] == node ? links[i] : -1;
                    if (other < 0 || done[other])
                    {
                        continue;
                    }

                    float length = Vector3.Distance(nodes[node], nodes[other]);
                    if (preferOuter && !(IsOuter(nodes[node]) && IsOuter(nodes[other])))
                    {
                        length *= 2.2f;
                    }

                    if (cost[node] + length < cost[other])
                    {
                        cost[other] = cost[node] + length;
                        previous[other] = node;
                    }
                }
            }

            path.Add(to);
            for (int node = best; node >= 0; node = previous[node])
            {
                path.Insert(0, nodes[node]);
            }
        }

        static bool IsOuter(Vector3 node)
        {
            return Mathf.Abs(node.x) >= OuterLane;
        }

        /// <summary>Gives the closest reachable nodes their straight-line cost. Falls back to the closest one.</summary>
        void Connect(Vector3 point, float airHeight, float[] costs)
        {
            int found = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                float distance = (nodes[i] - point).sqrMagnitude;
                int slot = found;
                while (slot > 0 && (nodes[nearby[slot - 1]] - point).sqrMagnitude > distance)
                {
                    if (slot < NearbyNodes)
                    {
                        nearby[slot] = nearby[slot - 1];
                    }

                    slot--;
                }

                if (slot < NearbyNodes)
                {
                    nearby[slot] = i;
                    found = Mathf.Min(found + 1, NearbyNodes);
                }
            }

            bool any = false;
            for (int i = 0; i < found; i++)
            {
                Vector3 node = nodes[nearby[i]];
                if (airHeight > 0f ? IsAirPathClear(node, point, airHeight) : Mathf.Abs(node.y - point.y) < 1.5f && IsPathClear(node, point))
                {
                    costs[nearby[i]] = Vector3.Distance(node, point);
                    any = true;
                }
            }

            if (!any && found > 0)
            {
                costs[nearby[0]] = Vector3.Distance(nodes[nearby[0]], point);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < nodes.Length; i++)
            {
                Gizmos.DrawWireSphere(nodes[i] + Vector3.up, 0.5f);
            }

            for (int i = 0; i + 1 < links.Length; i += 2)
            {
                Gizmos.DrawLine(nodes[links[i]] + Vector3.up, nodes[links[i + 1]] + Vector3.up);
            }
        }
    }
}
