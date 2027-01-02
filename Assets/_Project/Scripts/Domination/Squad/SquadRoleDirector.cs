using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Gives every bot of one team a lane job, so fights spread over all caches. Each bot fills one post until it is
    /// knocked out; what a post asks for follows the state of the match. It only hands out caches: each bot decides
    /// how to get there and how to fight. The player is never counted and never gets a job.
    /// </summary>
    public sealed class SquadRoleDirector
    {
        // Which characters suit a job best, best first. Only matters when several bots could take the same post.
        static readonly SquadRole[] ContestFit = { SquadRole.Brawler, SquadRole.Support, SquadRole.Marksman, SquadRole.Speedster, SquadRole.Tank };
        static readonly SquadRole[] HomeFit = { SquadRole.Tank, SquadRole.Brawler, SquadRole.Marksman, SquadRole.Support, SquadRole.Speedster };
        static readonly SquadRole[] FlankFit = { SquadRole.Speedster, SquadRole.Marksman, SquadRole.Brawler, SquadRole.Support, SquadRole.Tank };
        static readonly SquadRole[] FlexFit = { SquadRole.Marksman, SquadRole.Brawler, SquadRole.Speedster, SquadRole.Support, SquadRole.Tank };

        readonly Team team;
        readonly SquadRoleConfig config;
        readonly float watchRadius;
        readonly FluxCoreCache[] caches;
        readonly List<SquadBot> bots;

        /// <summary>One post per bot, most important first.</summary>
        readonly LaneRole[] posts;
        readonly SquadBot[] holders;
        readonly Team?[] owners;
        readonly int middle;
        readonly int home;
        readonly int enemyHome;

        float timer;
        bool hasHeldAny;
        bool hasHeldHome;
        /// <summary>Contest B post that guards home in a team too small for a Hold Home bot, or -1.</summary>
        int homeGuard = -1;
        /// <summary>Contest B post sent to flank while the Warden holds B for this team, or -1.</summary>
        int freed = -1;

        public SquadRoleDirector(Team team, SquadRoleConfig config, float watchRadius, FluxCoreCache[] caches, List<SquadBot> bots, int teamSize, Vector3 ownBase, Vector3 enemyBase)
        {
            this.team = team;
            this.config = config;
            this.watchRadius = watchRadius;
            this.caches = caches;
            this.bots = bots;
            posts = BuildPosts(config, bots.Count, teamSize);
            holders = new SquadBot[bots.Count];
            owners = new Team?[caches.Length];
            middle = caches.Length / 2;
            home = Nearest(ownBase);
            enemyHome = Nearest(enemyBase);
        }

        /// <summary>
        /// Fills Contest B, Hold Home, Flank, and Flex in that order. Bots left over are Flex too. A team of three,
        /// counting the player, trades its last Contest B post for a Flank post, so its fights spread out as well.
        /// </summary>
        static LaneRole[] BuildPosts(SquadRoleConfig config, int count, int teamSize)
        {
            var posts = new LaneRole[count];
            int contest = config.contestB;
            int hold = contest + config.holdHome;
            int flank = hold + config.flank;
            for (int i = 0; i < count; i++)
            {
                posts[i] = i < contest ? LaneRole.ContestB : i < hold ? LaneRole.HoldHome : i < flank ? LaneRole.Flank : LaneRole.Flex;
            }

            bool canSpare = count > 1 && contest > 1 && System.Array.IndexOf(posts, LaneRole.Flank) < 0;
            if (config.flankInTeamsOfThree && teamSize == 3 && canSpare)
            {
                for (int i = Mathf.Min(contest, count) - 1; i < count - 1; i++)
                {
                    posts[i] = posts[i + 1];
                }

                posts[count - 1] = LaneRole.Flank;
            }

            return posts;
        }

        public void Tick(float dt)
        {
            if (caches.Length == 0 || posts.Length == 0)
            {
                return;
            }

            timer -= dt;
            bool newFaces = FillPosts();
            if (OwnersChanged() || newFaces || timer <= 0f)
            {
                timer = config.reassignInterval;
                Plan();
            }
        }

        // ---------------------------------------------------------------- Posts

        /// <summary>Opens the posts of knocked-out bots and gives newcomers the most important open one.</summary>
        bool FillPosts()
        {
            int waiting = 0;
            for (int i = 0; i < holders.Length; i++)
            {
                if (holders[i] != null && !holders[i].IsAlive)
                {
                    holders[i] = null;
                }
            }

            for (int i = 0; i < bots.Count; i++)
            {
                waiting += IsWaiting(bots[i]) ? 1 : 0;
            }

            if (waiting == 0)
            {
                return false;
            }

            int last = -1;
            for (int post = 0; post < posts.Length && waiting > 0; post++)
            {
                if (holders[post] == null)
                {
                    last = post;
                    waiting--;
                }
            }

            // The most important posts get filled, but the special ones choose first: almost anyone can fight at B.
            for (int post = last; post >= 0; post--)
            {
                if (holders[post] == null)
                {
                    holders[post] = BestWaiting(posts[post]);
                }
            }

            return true;
        }

        bool IsWaiting(SquadBot bot)
        {
            return bot.IsAlive && System.Array.IndexOf(holders, bot) < 0;
        }

        SquadBot BestWaiting(LaneRole role)
        {
            SquadBot best = null;
            for (int i = 0; i < bots.Count; i++)
            {
                if (IsWaiting(bots[i]) && (best == null || Fit(bots[i], role) < Fit(best, role)))
                {
                    best = bots[i];
                }
            }

            return best;
        }

        /// <summary>0 is the best fit.</summary>
        static int Fit(SquadBot bot, LaneRole role)
        {
            SquadRole[] order = role == LaneRole.ContestB ? ContestFit : role == LaneRole.HoldHome ? HomeFit : role == LaneRole.Flank ? FlankFit : FlexFit;
            return System.Array.IndexOf(order, bot.Role);
        }

        // ---------------------------------------------------------------- Jobs

        bool OwnersChanged()
        {
            bool changed = false;
            for (int c = 0; c < caches.Length; c++)
            {
                changed |= owners[c] != caches[c].Owner;
                owners[c] = caches[c].Owner;
                hasHeldAny |= owners[c] == team;
            }

            hasHeldHome |= owners[home] == team;
            return changed;
        }

        void Plan()
        {
            int held = 0;
            for (int c = 0; c < caches.Length; c++)
            {
                held += owners[c] == team ? 1 : 0;
            }

            // Before its first capture a team holds nothing either, but that is the opening, not a comeback.
            bool lostAll = held == 0 && hasHeldAny;
            bool wonAll = held == caches.Length;
            PickSpareContesters();
            for (int post = 0; post < posts.Length; post++)
            {
                SquadBot bot = holders[post];
                if (bot == null)
                {
                    continue;
                }

                LaneRole role = post == homeGuard ? LaneRole.HoldHome : post == freed ? LaneRole.Flank : posts[post];
                int cache;
                switch (role)
                {
                    case LaneRole.ContestB:
                        cache = middle;
                        break;
                    case LaneRole.HoldHome:
                        cache = home;
                        break;
                    case LaneRole.Flank:
                        cache = lostAll ? NearestOpen(bot) : enemyHome;
                        role = wonAll ? LaneRole.HoldHome : role;
                        break;
                    default:
                        cache = lostAll ? NearestOpen(bot) : wonAll ? middle : FlexCache(bot);
                        break;
                }

                bot.Assign(role, caches[cache]);
            }

            PickRaiders();
        }

        /// <summary>
        /// Once B is safe, a team without a Hold Home bot sends one contester home. While the Warden fights for this
        /// team, one more contester is free to flank. Each choice stays the same for as long as its reason lasts.
        /// </summary>
        void PickSpareContesters()
        {
            bool needsGuard = owners[middle] == team && System.Array.IndexOf(posts, LaneRole.HoldHome) < 0;
            homeGuard = !needsGuard ? -1 : homeGuard >= 0 ? homeGuard : BestContester(LaneRole.HoldHome);

            PveBoss boss = PveDirector.Instance != null ? PveDirector.Instance.Boss : null;
            bool wardenHelps = config.wardenAllyFreesContester && boss != null && boss.Team == team;
            freed = !wardenHelps ? -1 : freed >= 0 ? freed : BestContester(LaneRole.Flank);
        }

        int BestContester(LaneRole role)
        {
            int best = -1;
            for (int post = 0; post < posts.Length; post++)
            {
                if (posts[post] == LaneRole.ContestB && post != homeGuard && holders[post] != null
                    && (best < 0 || Fit(holders[post], role) < Fit(holders[best], role)))
                {
                    best = post;
                }
            }

            return best;
        }

        /// <summary>
        /// Where help is needed most: home first, then any other cache of this team under attack, then a fight over
        /// somebody else's cache away from B. A team that is behind pushes the enemy home. Otherwise B.
        /// </summary>
        int FlexCache(SquadBot bot)
        {
            if ((hasHeldHome && owners[home] != team) || IsAttacked(home))
            {
                return home;
            }

            int current = System.Array.IndexOf(caches, bot.Assigned);
            if (current >= 0 && current != middle && (owners[current] != team || IsAttacked(current)))
            {
                // Sees a push through instead of turning around every few seconds. A knockout ends it too.
                return current;
            }

            int contested = middle;
            int ours = 0;
            int theirs = 0;
            for (int c = 0; c < caches.Length; c++)
            {
                if (IsAttacked(c))
                {
                    return c;
                }

                if (caches[c].IsContested && c != middle)
                {
                    contested = c;
                }

                ours += owners[c] == team ? 1 : 0;
                theirs += owners[c].HasValue && owners[c] != team ? 1 : 0;
            }

            if (contested != middle)
            {
                return contested;
            }

            return ours < theirs && owners[enemyHome] != team && owners[enemyHome].HasValue ? enemyHome : middle;
        }

        /// <summary>A cache of this team with a living enemy in or near its ring.</summary>
        bool IsAttacked(int cache)
        {
            if (owners[cache] != team)
            {
                return false;
            }

            for (int i = 0; i < TeamMember.Active.Count; i++)
            {
                TeamMember member = TeamMember.Active[i];
                if (member.Team != team && member.IsAlive && Planar(member.transform.position, caches[cache].transform.position) <= watchRadius)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Lets a few bots go after a hostile Warden: first the ones already working at B, then Flex, unless Flex is
        /// saving one of the team's caches. Everybody else keeps their job, so the Warden never empties a lane.
        /// </summary>
        void PickRaiders()
        {
            PveDirector pve = PveDirector.Instance;
            bool active = pve != null && pve.Boss != null && pve.Boss.Team != team;
            int slots = active ? pve.Config.bossBotsPerTeam : 0;
            for (int post = 0; post < posts.Length; post++)
            {
                SquadBot bot = holders[post];
                if (bot != null)
                {
                    bot.RaidsBoss = slots > 0 && bot.Role != SquadRole.Support && bot.Assigned == caches[middle];
                    slots -= bot.RaidsBoss ? 1 : 0;
                }
            }

            for (int post = 0; post < posts.Length && slots > 0; post++)
            {
                SquadBot bot = holders[post];
                if (posts[post] != LaneRole.Flex || bot == null || bot.RaidsBoss || bot.Role == SquadRole.Support)
                {
                    continue;
                }

                int cache = System.Array.IndexOf(caches, bot.Assigned);
                if (IsAttacked(cache) || (cache == home && owners[home] != team))
                {
                    continue;
                }

                bot.Assign(LaneRole.Flex, caches[middle]);
                bot.RaidsBoss = true;
                slots--;
            }
        }

        /// <summary>The nearest cache this team does not own, leaving B to the contesters.</summary>
        int NearestOpen(SquadBot bot)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int c = 0; c < caches.Length; c++)
            {
                float distance = Planar(bot.transform.position, caches[c].transform.position);
                if (c != middle && owners[c] != team && distance < bestDistance)
                {
                    bestDistance = distance;
                    best = c;
                }
            }

            return best >= 0 ? best : middle;
        }

        int Nearest(Vector3 point)
        {
            int best = 0;
            for (int c = 1; c < caches.Length; c++)
            {
                if (Planar(caches[c].transform.position, point) < Planar(caches[best].transform.position, point))
                {
                    best = c;
                }
            }

            return best;
        }

        static float Planar(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
