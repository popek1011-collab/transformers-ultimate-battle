# Brief: slice v2-10: Bot lane roles (spread the fight across A, B and C)

> **Paste to Claude:** `Build slice v2-10 from GitHub issue #30 (bot lane roles). After PRs #21, #28, #29 and #27 are merged, create branch slice/v2-10-bot-lane-roles off the newest branch containing all of them, save the brief as v2-10-brief.md, and open a PR with the what-to-try list. Don't run alongside v2-08; both touch SquadBot.`

## Goal
Ryan's playtest (Jan 1): **every fight happens at B.** Cache B is dead center and each team's home cache is near its own spawn, so all ten bots pile onto B. Give bots lane jobs so fights happen at A and C too. This is Prototype v1 scope: bot logic only, with no map, art or cache position changes.

## Scope
- Add a **SquadRoleDirector**, one per team, that assigns each bot a role:
  - **Contest B:** 2 bots.
  - **Hold Home:** 1 bot guards the team's own nearest cache (Vanguard A, Syndicate C). It captures that cache if it's neutral or enemy-held, and stays within its radius when it's owned.
  - **Flank:** 1 bot goes for the enemy's home cache through the side lane (uses the v2-04 lane walls and bridges waypoints).
  - **Flex:** 1 bot reinforces whichever cache the team is losing or is contested. It starts at B.
- **Reassignment** happens every `reassignInterval` (4 s) and right away when any cache changes owner:
  - If the team owns all three caches, the Flank bot becomes Hold Home at the enemy home cache and Flex stays at B.
  - If the team owns none, both Flank and Flex go to the nearest cache that's neutral or enemy-held and not B.
  - When the **Warden** is active and allied to this team, one Contest B bot moves to Flank. The Warden holds B for them. If the Warden is hostile, the existing boss-priority logic decides whether Flex helps kill it.
  - Respawned bots take the role the team currently lacks, not their old one.
- Role-based targeting: bots engage enemies within `engageRadius` (18 m) of their path or their assigned cache, and don't chase past `leashDistance` (25 m) from the assigned point. This keeps bots from all drifting to B.
- The player never gets a role. The director only counts bots, so with the player on a team it runs 4 bots with the same priorities, filling Flex last.
- Tunables in `SquadRoleConfig` (ScriptableObject): role counts, `reassignInterval`, `engageRadius`, `leashDistance`, `wardenAllyFreesContester` (true).
- Debug: an optional small letter above each bot's head showing its role (B, H, F or X), toggled from the pause overlay or a `showRoleLabels` config bool (default off).
- Changes inside `Assets/_Project/` only. Don't change cache positions, arena size or PvE values.

## Exclusions
No map changes, no new caches, no player role prompts or pings, no difficulty rework.

## Acceptance
- In a bot-vs-bot match, at any moment after the first 20 s, at least one fight or capture is happening away from B most of the time.
- All three caches change hands at least once in a typical 8-minute match.
- No bot gets stuck at a lane wall or under a bridge on its flank route.
- Compiles in Unity 6000.7.1f1. Ryan checks compile, playtest and build himself, so leave those PR boxes unchecked.

## What to try
1. Turn on `showRoleLabels` and watch the opening: 2 bots per team head to B, 1 stays home and 1 flanks.
2. Take B and A, and watch the enemy Flank and Flex bots push A.
3. Lose your home cache and watch your Flex bot come back for it.
4. Hold B when the Warden spawns and watch one of your B bots peel off to flank.
5. Play a full match and check whether fights now happen at A and C, not just B.



## Addition (Ryan, Jan 1): team size options on the Domination menu

- Add **Enemy bots (1–5)** and **Ally bots (0–4)** selectors to the Domination pre-match menu, next to Easy/Normal and the hero pick. Defaults stay 5 enemies and 4 allies (a full 5v5).
- The SquadRoleDirector must handle any team size. Fill roles in this priority order: Contest B, then Hold Home, Flank, and Flex. With 1 bot, that bot is Contest B and switches to its home cache when B is owned.
- Spawns use the first N spawn points. The score and match flow are unchanged.
- Store the last choice for the session so Rematch keeps it.
- What to try: 1 enemy vs just you (0 allies); 3v3; a full 5v5 still works as before.

## Addition (Ryan, after the first PR version): 3v3 flanker

- In a team of three, counting the player, one Contest B bot flanks instead, so A and C see fights too.
