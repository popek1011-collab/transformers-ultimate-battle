# Brief: slice v2-06 — PvE guardians, trooper waves and mid-match boss

> **Paste to Claude:** `Build slice v2-06 from GitHub issue #23 (PvE guardians, trooper waves and mid-match boss). Fetch origin and create branch slice/v2-06-pve-guardians-waves-boss in a separate worktree at D:\tub-v2-06 off the newest slice branch that includes v2-04 and the #19 fix (currently origin/slice/v2-04-lane-walls), save the brief as v2-06-brief.md, and open a PR with the what-to-try list.`

**Branch:** `slice/v2-06-pve-guardians-waves-boss`. Depends on v2-04 (lane walls, bridges and updated bot waypoints, PR #21). Use `git merge-base --is-ancestor` to confirm the base contains v2-04.

## Goal
Add a light PvE layer to the existing 5v5 Domination match so Vanguard and Syndicate fight the same neutral and rival AI units while they fight each other over the 3 Flux Core caches. Holding caches remains the only way to score points.

## Scope
1. **Neutral Cache Guardians.** One Guardian stands at each uncaptured cache (A, B, C) at match start. It attacks either team's participants inside its aggro range, preferring whoever attacked it last. Capture still progresses while it is alive. When a team captures the cache, the Guardian shuts down with a small flash. If the cache becomes neutral again, a new Guardian appears after a delay. A destroyed Guardian does not return while that cache stays owned.
2. **Light Trooper Waves.** Both teams send matching waves from their bases. Waves follow the v2-04 `SquadWaypointGraph` toward the next cache their team doesn't own (Vanguard A → B → C, Syndicate C → B → A). If the team owns all three, troopers spread across owned caches and hold. Troopers prioritize enemy troopers, then nearby enemy participants, then hostile Guardians. Guardians and enemy troopers fight back as appropriate.
3. **Mid-Match Boss.** One neutral **Flux Core Warden** appears once per match at cache B. Warn both teams first. The team that lands the final hit gets a 45-second damage and speed buff for all five participants, including dead teammates when they respawn; the timer keeps running while anyone is dead. Award it exactly once. If nobody defeats it in time, it leaves without a buff.
4. **Squad bots.** Both teams' bots destroy Guardians at their assigned cache, shoot hostile troopers nearby, and send at most 2 bots per team to the boss. Defending an owned cache stays the top priority. Keep the existing 5v5 squad setup and role behavior.
5. **Feedback.** Add a separate `Scripts/UI/PveHud.cs` canvas on the right side, clear of the score bar and center countdown: boss warning, boss health bar, and buff timer in team colors. World markers: neutral units white/amber with a hexagon marker; team troopers use blue circles or magenta diamonds. Show a floor telegraph before the boss slam. No new control buttons.
6. **Wiring.** New scripts in `Scripts/Domination/Pve/`, prefabs in `Prefabs/Pve/`, config asset `Data/Domination/Pve/PveConfig.asset`. Use simple greybox visuals. Wire through `DominationArenaBuilder` and `DominationArenaCheck`. Pool units and projectiles. If the match ends, all PvE activity stops; a restarted match starts clean.

PvE units never capture caches, don't count toward the 5v5 team size, and don't add points. Friendly fire stays off. Don't add neutral units to the two-team `TeamMember.Active` list; keep a separate PvE registry and make PvE units implement `IDamageableTarget` and `IMeleeReactive` so existing guns and melee can hit them. Keep paths through the v2-04 lanes, doorways and under bridges.

## File ownership
Runs in parallel with v2-07 (match flow). This slice may edit the new files above plus `Scripts/Domination/Squad/` (except melee logic), `Scripts/Domination/TeamMember.cs`, `Scripts/Domination/FluxCoreCache.cs`, `Scripts/Combat/RobotWeaponController.cs`, `Scripts/Combat/EnemyProjectile.cs`, `Scripts/Core/ControllerAimAssist.cs`, `Scripts/Editor/DominationArenaBuilder.cs`, `Scripts/Editor/DominationArenaCheck.cs`, and movement scripts only as needed to apply a runtime speed multiplier.
**Do not edit:** `DominationMatchController.cs`, `DominationRules.cs`, `DominationConfig` (script or asset), `ArenaSession.cs`, `GamePauseState.cs`, `PlayerHealth.cs`, existing HUD/UI files, `DominationArenaLayout.cs`, or movement config assets.
**Melee files (do not edit; v2-05, issue #22, may run in parallel):** `Scripts/Combat/RobotMeleeController.cs`, `Scripts/Combat/MeleeConfig.cs`, any `MeleeMove` files, `Data/Combat/Melee_*.asset`, `Scripts/Combat/HitReaction.cs`, and any melee-related bot logic added by v2-05.
Apply the boss damage bonus once per hit. Bot attacks can scale in `TeamMember.TakeHit`. Player gun and melee hits both call `IDamageableTarget.ApplyDamage`; scale those on the receiving side in `SquadBot` and the PvE targets, without also scaling them in `RobotWeaponController`. Don't boost healing or support drains. PvE units can damage the player through the existing `PlayerHealth.ApplyDamage`.

## Tunables (`Data/Domination/Pve/PveConfig.asset`)
| Setting | Default |
|---|---|
| `enabled` | true |
| Guardian | 100 HP, 3.2 m tall, aggro 14 m, leash 18 m, 5 damage every 1.2 s, returns 20 s after its cache becomes neutral again |
| Trooper | 40 HP, 2.6 m tall, 5.5 m/s, 3 damage every 1.0 s, range 12 m |
| Waves | First wave at 20 s, then every 30 s; 2 troopers per team; max 6 living troopers per team; lifetime 75 s |
| Boss trigger | Warning starts when either 80 s of active match time has passed or the leading team reaches 40% of the target score; boss spawns 10 s later |
| Boss | 700 HP, 6.5 m tall, stays within 10 m of B; shot 8 damage every 1.5 s at range 20 m; ground slam 20 damage, 7 m radius, every 6 s, with a 1.2 s floor telegraph; leaves after 90 s |
| Boss buff | 45 s; damage ×1.25; movement speed ×1.20 in robot and alt-mode; no stacking |
| Easy difficulty | PvE damage ×0.35 to the player and ×0.70 to Vanguard bots; attack telegraph 1.0 s. Normal: full damage, telegraph 0.5 s |
| Boss bots | 2 per team |

Use active match time only: pause, pre-match and countdown must not advance PvE timers. For example, start the PvE clock only after `SquadMatchSetup` begins and treat frozen time as stopped. Respect existing respawn grace. Speed buffs must not change shared movement config assets.

## Exclusions
- No item shop, currency, loot drops, XP, upgrades or unlocks.
- No additional bosses, PvE scoring, new arena layout, new packages or NavMesh.
- No changes to capture times, scoring or match-flow screens.

## Rules
- Unity 6000.7.1f1, URP, Input System. Read `CLAUDE.md`. Relative paths below start at `Assets/_Project/`.
- Changes only inside `Assets/_Project/`, except saving this brief as `v2-06-brief.md` at the repo root. Keep `"com.unity.modules.particlesystem": "1.0.0"` in `Packages/manifest.json`. Don't commit local Unity settings, `ProjectSettings/`, `Packages/`, `Builds/` or `Library/`.
- Work only in your own worktree `D:\tub-v2-06` on your own branch. Don't change another session's checkout in the main local working copy, and never work in the `-old` backup folder. Don't rename the repo. One Claude session per slice; never edit a file owned by another active session. If an extra file seems necessary, stop and list it in the PR instead.
- All new tuning values go in ScriptableObject configs with Inspector tooltips. The numbers here are starting values. Preserve existing tuned values, especially Ryan's local `Torque_VehicleConfig` (Brake Time, Lateral Grip, Drift Grip) and the flight ceiling (11 m soft / 11.5 m hard).
- Every config and scene reference must be linked and validated (see issue #19). Rebuilding with **MetalShift > Build Domination Arena** must not duplicate objects or overwrite tuned assets. Keep SandboxArena working as before.
- Use the official names: MetalShift: Ultimate Battle, Vanguard, Syndicate, Flux Cores. Never use the names listed as off-limits in `CLAUDE.md`, or Hasbro faction symbols. No red cross symbol; healing uses a green plus.
- Family-friendly for a 6-year-old: cartoon sparks, no gore, and every screen and action works with both controller and keyboard & mouse.
- Open a PR against the branch you started from, and link this issue. List exact files touched, tuning knobs, whether Ryan must rebuild the arena, and the what-to-try list. Check off only what you verified. **Leave Unity compile, playtest and Windows .exe build boxes unchecked; Ryan tests those himself.** Merge game changes before art.

## Acceptance
### Claude Code — static checks
- [ ] Three neutral Guardians, symmetric trooper waves and one timed boss run during the same 5v5 match.
- [ ] Guardians leave or shut down on capture and return only when a cache is neutral again.
- [ ] Troopers and bots follow v2-04 lanes; unit caps hold; PvE units don't capture or score.
- [ ] The team that lands the boss's final hit gets exactly one 45 s buff; damage and speed return to normal afterward.
- [ ] Both teams' bots engage PvE units without abandoning cache defense.
- [ ] PvE can be disabled through the config, restoring the previous Domination behavior.
- [ ] Only the files assigned to this slice changed; configs are linked; no off-limits names.

### Ryan — Unity verification
- [ ] Compiles with 0 errors in Unity 6000.7.1f1.
- [ ] Playtest on controller and keyboard & mouse.
- [ ] Windows .exe builds and runs.

## What to try (put in PR)
1. Build Domination Arena, start a 5v5 match as Torque on Easy, and go to cache A. The Guardian should attack you; shoot it or melee it and capture the cache.
2. Watch the other team meet its own Guardian at C. Confirm Guardians fight both teams.
3. Wait 20 seconds and follow a trooper wave between caches. Meet the opposing wave and watch them fight.
4. Wait for the boss warning, go to B, and step out of the marked floor area before its slam. Help defeat the boss and check that your team shoots harder and moves faster for 45 seconds.
5. Play as Kestrel with a controller: shoot PvE units from hover and confirm nothing flies or walks through lane walls.
6. Turn off `enabled` in `PveConfig`, restart, and confirm a normal match still plays.

