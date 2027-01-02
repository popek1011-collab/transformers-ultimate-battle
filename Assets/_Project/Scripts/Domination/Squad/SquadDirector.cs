using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Plans for one team: who defends, who captures, and who attacks. It only hands out caches;
    /// each bot decides how to get there and how to fight.
    /// </summary>
    public sealed class SquadDirector
    {
        enum Job
        {
            Defend,
            Capture,
            Attack,
            Hold
        }

        struct Order
        {
            public Job job;
            public int cache;
            public int need;
        }

        readonly Team team;
        readonly SquadMatchConfig config;
        readonly FluxCoreCache[] caches;
        readonly List<SquadBot> bots;
        readonly List<Order> orders = new List<Order>();
        readonly List<SquadBot> free = new List<SquadBot>();

        readonly int[] count;
        readonly int[] enemies;
        readonly float[] enemyHealth;
        readonly bool[] wasOurs;
        readonly bool[] wasAttacked;

        float timer;
        bool opened;
        Vector3 teamCenter;

        public SquadDirector(Team team, SquadMatchConfig config, FluxCoreCache[] caches, List<SquadBot> bots)
        {
            this.team = team;
            this.config = config;
            this.caches = caches;
            this.bots = bots;
            count = new int[caches.Length];
            enemies = new int[caches.Length];
            enemyHealth = new float[caches.Length];
            wasOurs = new bool[caches.Length];
            wasAttacked = new bool[caches.Length];
        }

        public void Tick(float dt)
        {
            timer -= dt;
            if (timer > 0f || caches.Length == 0)
            {
                return;
            }

            timer = config.planInterval;
            Look();
            if (!opened)
            {
                opened = true;
                Open();
            }
            else
            {
                Plan();
            }
        }

        /// <summary>True if one more bot may go to this cache.</summary>
        public bool HasRoom(FluxCoreCache cache)
        {
            int index = System.Array.IndexOf(caches, cache);
            return index < 0 || count[index] < config.maxPerCache;
        }

        /// <summary>The cache with the fewest teammates, for a bot with nobody to follow.</summary>
        public FluxCoreCache LeastCrowded()
        {
            int best = 0;
            for (int i = 1; i < caches.Length; i++)
            {
                if (count[i] < count[best])
                {
                    best = i;
                }
            }

            return caches[best];
        }

        void Look()
        {
            Vector3 sum = Vector3.zero;
            int living = 0;
            for (int c = 0; c < caches.Length; c++)
            {
                count[c] = 0;
                enemies[c] = 0;
                enemyHealth[c] = 0f;
            }

            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember member = TeamMember.Active[i];
                if (!member.IsAlive)
                {
                    continue;
                }

                Vector3 position = member.transform.position;
                if (member.Team == team)
                {
                    sum += position;
                    living++;
                }

                for (int c = 0; c < caches.Length; c++)
                {
                    if (member.Team == team)
                    {
                        count[c] += member.IsPlayer && caches[c].Contains(position) ? 1 : 0;
                    }
                    else if (Planar(position, caches[c].transform.position) <= config.cacheWatchRadius)
                    {
                        enemies[c]++;
                        enemyHealth[c] += member.Health;
                    }
                }
            }

            teamCenter = living > 0 ? sum / living : caches[HomeIndex].transform.position;
        }

        int HomeIndex => team == Team.Vanguard ? 0 : caches.Length - 1;

        /// <summary>Tank to the home cache, Brawler to the middle, Speedster to whatever nobody is on.</summary>
        void Open()
        {
            int middle = caches.Length / 2;
            free.Clear();
            for (int i = 0; i < bots.Count; i++)
            {
                if (bots[i].Role == SquadRole.Tank)
                {
                    Assign(bots[i], HomeIndex);
                }
                else if (bots[i].Role == SquadRole.Brawler)
                {
                    Assign(bots[i], middle);
                }
                else if (bots[i].Role != SquadRole.Support)
                {
                    free.Add(bots[i]);
                }
            }

            for (int i = 0; i < free.Count; i++)
            {
                Assign(free[i], free[i].Role == SquadRole.Speedster ? EmptiestCache() : middle);
            }

            Remember();
        }

        int EmptiestCache()
        {
            int best = -1;
            for (int c = 0; c < caches.Length; c++)
            {
                if (c != HomeIndex && (best < 0 || count[c] + enemies[c] < count[best] + enemies[best]))
                {
                    best = c;
                }
            }

            return Mathf.Max(0, best);
        }

        void Plan()
        {
            BuildOrders();
            free.Clear();
            for (int i = 0; i < bots.Count; i++)
            {
                SquadBot bot = bots[i];
                if (bot.Role == SquadRole.Support || !bot.IsAlive)
                {
                    continue;
                }

                int current = System.Array.IndexOf(caches, bot.Assigned);
                if (current >= 0 && MustStay(bot, current))
                {
                    count[current]++;
                }
                else
                {
                    free.Add(bot);
                }
            }

            bool raidersPicked = false;
            for (int i = 0; i < orders.Count; i++)
            {
                Order order = orders[i];
                if (order.job != Job.Defend && !raidersPicked)
                {
                    // Defenders are chosen first, so the Warden never costs the team a cache.
                    raidersPicked = true;
                    PickRaiders();
                }

                while (count[order.cache] < order.need && TakeBest(free, order, out SquadBot bot))
                {
                    Assign(bot, order.cache);
                }

                // Defending is the one job worth pulling somebody off another cache for.
                if (order.job == Job.Defend && count[order.cache] == 0)
                {
                    Recall(order);
                }
            }

            if (!raidersPicked)
            {
                PickRaiders();
            }

            for (int i = 0; i < free.Count; i++)
            {
                Assign(free[i], SpareCache(free[i]));
            }

            Remember();
        }

        /// <summary>
        /// Lets a few bots go after the Warden. Bots already working at its cache come first, then the nearest free
        /// ones. Everybody else keeps to the caches. A Warden on this team's side is left alone.
        /// </summary>
        void PickRaiders()
        {
            PveDirector pve = PveDirector.Instance;
            bool active = pve != null && pve.Boss != null && pve.Boss.Team != team;
            int slots = active ? pve.Config.bossBotsPerTeam : 0;
            int cache = active ? System.Array.IndexOf(caches, pve.BossCache) : -1;
            for (int i = 0; i < bots.Count; i++)
            {
                SquadBot bot = bots[i];
                bool there = cache >= 0 && slots > 0 && bot.IsAlive && bot.Role != SquadRole.Support && bot.Assigned == caches[cache] && !free.Contains(bot);
                bot.RaidsBoss = there;
                slots -= there ? 1 : 0;
            }

            if (cache < 0)
            {
                return;
            }

            var order = new Order { job = Job.Attack, cache = cache, need = config.maxPerCache };
            while (slots > 0 && count[cache] < order.need && TakeBest(free, order, out SquadBot raider))
            {
                Assign(raider, cache);
                raider.RaidsBoss = true;
                slots--;
            }
        }

        /// <summary>
        /// Bots keep a job for a while, finish captures they are standing in, and a Tank holds what it took.
        /// A finished capture, or a cache that has just come under attack, frees everyone else to be moved.
        /// </summary>
        bool MustStay(SquadBot bot, int cache)
        {
            if (count[cache] >= config.maxPerCache)
            {
                return false;
            }

            bool ours = caches[cache].Owner == team;
            if (!ours && caches[cache].Contains(bot.transform.position))
            {
                return true;
            }

            if (ours && enemies[cache] > 0)
            {
                return true;
            }

            if (ours && bot.Role == SquadRole.Tank)
            {
                return true;
            }

            bool justCaptured = ours && !wasOurs[cache];
            return !justCaptured && !NewAttack() && Time.time - bot.AssignedAt < config.minAssignmentTime;
        }

        bool NewAttack()
        {
            for (int c = 0; c < caches.Length; c++)
            {
                if (caches[c].Owner == team && enemies[c] > 0 && !wasAttacked[c])
                {
                    return true;
                }
            }

            return false;
        }

        void BuildOrders()
        {
            orders.Clear();
            for (int c = 0; c < caches.Length; c++)
            {
                if (caches[c].Owner == team && enemies[c] > 0)
                {
                    orders.Add(new Order { job = Job.Defend, cache = c, need = Mathf.Min(config.maxPerCache, enemies[c] + 1) });
                }
            }

            for (int c = 0; c < caches.Length; c++)
            {
                if (!caches[c].Owner.HasValue)
                {
                    orders.Add(new Order { job = Job.Capture, cache = c, need = Mathf.Min(config.maxPerCache, enemies[c] + 1) });
                }
            }

            int weakest = WeakestEnemyCache();
            if (weakest >= 0)
            {
                orders.Add(new Order { job = Job.Attack, cache = weakest, need = Mathf.Min(config.maxPerCache, enemies[weakest] + 1) });
            }

            for (int c = 0; c < caches.Length; c++)
            {
                if (caches[c].Owner == team && enemies[c] == 0)
                {
                    orders.Add(new Order { job = Job.Hold, cache = c, need = 1 });
                }
            }
        }

        /// <summary>Fewest living defenders, then lowest defender health, then nearest to the team.</summary>
        int WeakestEnemyCache()
        {
            int best = -1;
            for (int c = 0; c < caches.Length; c++)
            {
                if (!caches[c].Owner.HasValue || caches[c].Owner == team)
                {
                    continue;
                }

                if (best < 0 || IsWeaker(c, best))
                {
                    best = c;
                }
            }

            return best;
        }

        bool IsWeaker(int a, int b)
        {
            if (enemies[a] != enemies[b])
            {
                return enemies[a] < enemies[b];
            }

            if (Mathf.Abs(enemyHealth[a] - enemyHealth[b]) > 1f)
            {
                return enemyHealth[a] < enemyHealth[b];
            }

            return Planar(caches[a].transform.position, teamCenter) < Planar(caches[b].transform.position, teamCenter);
        }

        bool TakeBest(List<SquadBot> pool, Order order, out SquadBot best)
        {
            best = null;
            float bestCost = float.MaxValue;
            for (int i = 0; i < pool.Count; i++)
            {
                float cost = Cost(pool[i], order);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = pool[i];
                }
            }

            pool.Remove(best);
            return best != null;
        }

        float Cost(SquadBot bot, Order order)
        {
            float cost = Planar(bot.transform.position, caches[order.cache].transform.position);
            if (bot.Assigned == caches[order.cache])
            {
                cost -= 12f;
            }

            bool guarding = order.job == Job.Defend || order.job == Job.Hold;
            switch (bot.Role)
            {
                case SquadRole.Tank:
                    return guarding ? cost - 20f : cost + 10f;
                case SquadRole.Speedster:
                    // Made for empty caches; a poor choice for a crowded one.
                    return cost + enemies[order.cache] * 15f + (order.job == Job.Hold ? 20f : -10f);
                case SquadRole.Brawler:
                    return cost - Mathf.Min(2, enemies[order.cache]) * 8f;
                default:
                    return cost;
            }
        }

        void Recall(Order order)
        {
            SquadBot nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < bots.Count; i++)
            {
                SquadBot bot = bots[i];
                int current = System.Array.IndexOf(caches, bot.Assigned);
                if (bot.Role == SquadRole.Support || !bot.IsAlive || current < 0 || current == order.cache || (caches[current].Owner == team && enemies[current] > 0))
                {
                    continue;
                }

                float distance = Planar(bot.transform.position, caches[order.cache].transform.position);
                if (distance < best)
                {
                    best = distance;
                    nearest = bot;
                }
            }

            if (nearest != null)
            {
                count[System.Array.IndexOf(caches, nearest.Assigned)]--;
                Assign(nearest, order.cache);
            }
        }

        /// <summary>Nothing urgent left: join the attack if there is one, otherwise even out the defense.</summary>
        int SpareCache(SquadBot bot)
        {
            int best = -1;
            float bestCost = float.MaxValue;
            for (int c = 0; c < caches.Length; c++)
            {
                if (count[c] >= config.maxPerCache)
                {
                    continue;
                }

                float cost = Planar(bot.transform.position, caches[c].transform.position)
                    + count[c] * 30f
                    + (caches[c].Owner == team ? 45f : 0f)
                    - (bot.Assigned == caches[c] ? 12f : 0f);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = c;
                }
            }

            return Mathf.Max(0, best);
        }

        void Assign(SquadBot bot, int cache)
        {
            count[cache]++;
            if (bot.Assigned != caches[cache])
            {
                bot.Assign(caches[cache], Time.time);
            }
        }

        void Remember()
        {
            for (int c = 0; c < caches.Length; c++)
            {
                wasOurs[c] = caches[c].Owner == team;
                wasAttacked[c] = wasOurs[c] && enemies[c] > 0;
            }
        }

        static float Planar(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
