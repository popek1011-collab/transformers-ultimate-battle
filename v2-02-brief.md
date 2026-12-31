# Slice v2-02 Brief — Full 5v5 Domination with Bot Teams

**Branch:** `slice/v2-02-bot-teams` (cut from `slice/v2-01-domination-arena`; open a Pull Request against that branch)  
**Engine:** Unity 6 LTS (`6000.7.1f1`, URP) | **Target:** Windows 64-bit PC (Controller + KBM)

## Objective
Build the first full **5v5 Domination** match in `DominationArena`. The player picks **Torque** or **Kestrel** for Vanguard, gets 4 AI teammates, and fights 5 Syndicate AI bots, one per role.

- Read `CLAUDE.md`, `v2-01-brief.md`, `docs/GDD.md` and `docs/research-feel-driving-flight-melee.md`. The locked roster below (Dec 31) overrides older entries in `docs/ROSTER.md`.
- Keep v2-01 capture, scoring, HUD and result rules (`DominationMatchController`, `FluxCoreCache`, `Data/Domination/DominationConfig.asset`), SandboxArena, and the player's controls and feel.
- Relative paths start at `Assets/_Project/`; **(new)** = create.
- Family-friendly for a 6-year-old: cartoon sparks, no gore.

## In-Scope Requirements

### 1. Match Start
- Show a pre-match panel: **TORQUE** or **KESTREL**, **EASY** or **NORMAL**, then **START**. Defaults: Torque, Easy. Use `ArenaUi` with Controller and KBM support; freeze until START.
- Create the player, 4 Vanguard bots and 5 Syndicate bots, one per role per team. Lock mid-match hero switching (1/2, D-Pad) in Domination.
- **PLAY AGAIN** and **RESET ARENA** restart a full match with the same choices. Add **CHANGE HERO** to the result screen (`DominationHUD`) to return to the panel.

### 2. Roster and Role Kits
Give every character two primitive greybox forms and a `SquadCharacterConfig` (identity, role, team, appearance, HP, speeds, alt-mode, range, weapons). Torque and Kestrel bots copy existing player visuals only, without input or camera components. Never name a bot `Player_Torque_Greybox` or `Player_Kestrel_Greybox`; several scripts look those names up.

| Role | Vanguard | Syndicate | Alt-mode shapes (V / S) | HP |
|---|---|---|---|---|
| Tank | Mossback | Dreadnought | Battle tank / siege tank | 180 |
| Speedster | Flicker | Shredline | Sports car / narrow street bike | 85 |
| Brawler | Torque | Grindstone | Muscle car / wrecking rig | 125 |
| Support | Clank | Siphon | Ambulance / tow truck with boom | 95 |
| Marksman | Kestrel | Razorwing | Hover gunship / hover helicopter | 90 |

- Mossback, Flicker and Shredline are working names; only Marksmen fly.
- Tall, lean robot silhouettes: Mossback green/wide shield, Flicker orange/ear fins, Torque cobalt, Kestrel white/long rifle, Clank white-red/beacon, Dreadnought violet/horns, Shredline black-lime/slim, Grindstone rust-red/saw arm, Siphon purple/coils, Razorwing navy/long rifle.
- Starting speeds, robot / alt (m/s): Tank 6 / 13.5, Speedster 8.5 / 19.5, Brawler 7.5 / 17, Support 7 / 16, Marksman 7 / 18.
- Reuse `WeaponConfig` assets for bot weapons: Tank heavy mid-range cannon, Speedster rapid pistol/SMG, Brawler short-range rifle plus melee, Support light carbine plus support beam, Marksman long-range rifle. Use direct-hit shots at about 10–14 robot DPS. Alt-mode weapons deal 50% of robot damage with wider spread. Brawler bot melee: 4.5 m reach, 18 damage, 0.8 s interval.

### 3. Role Behavior
- **Tank:** stays inside its assigned cache while fighting and shoots intruders.
- **Speedster:** flanks through outer lanes to capture empty or undefended caches, then moves on. Backs off below 35% HP.
- **Brawler:** pushes into contested caches and melees in robot mode; shoots while closing in.
- **Support:** follows the other living ally with the lowest HP percentage. If everyone is healthy, follows the Tank or Brawler.
  - **Clank:** heals that ally directly at 10 HP/s, range 20 m, with line of sight. In ambulance mode the beam comes from the front headlight at 5 HP/s.
  - **Siphon:** drains a visible enemy at 6 HP/s, range 20 m, and gives the lowest-HP ally 10 HP/s. In tow-truck mode, show a winch-beam and halve both values. If none is visible, stay with the ally.
  - Use LineRenderer beams. Supports shoot only when no ally needs healing. Healing is capped at max HP, cannot revive, and works on the player through a new `PlayerHealth` heal method.
- **Marksman:** keeps 22–30 m from enemies and fights while strafing in an 8–9 m hover, like a VTOL, never a jet.
- Every bot must enter an unowned assigned ring (`FluxCoreCache.Contains`) and finish capturing before leaving, unless recalled to defend.

### 4. Transformations and Movement
- Switching is free and instant, with no energy cost or invincibility. AI holds each form for at least 1.5 s to stop flickering. Preserve momentum and adjust colliders.
- For travel over 15 m, use alt-mode. Return to robot mode within 10 m of the destination, or when a visible enemy is within 18 m if that enemy is near the assigned cache.
- Passing enemies do not divert traveling bots, which may fire weaker alt-mode weapons. Stop chasing more than 15 m from the assigned cache.
- Exception: Marksmen may fight hovering; they descend to 2 m before returning to robot mode.
- Flight: hold altitude, soft ceiling 11 m, hard ceiling 11.5 m, within `DominationConfig.airArenaHalfExtent`.

### 5. Team AI
- Each team has a `SquadDirector`. Opening: Tank takes its home cache (A for Vanguard, C for Syndicate), Brawler goes to B, Speedster seeks an empty cache.
- Every 1.5 s, in priority order: **defend** owned caches that have enemies in or within 12 m; **capture** neutral caches; **attack** the weakest enemy cache. Weakest = fewest living defenders within 12 m, then lowest defender HP, then nearest to the team.
- Keep assignments at least 6 s unless a held cache comes under attack or a capture finishes. After capturing, the Tank stays to defend unless needed elsewhere.
- Cap each cache at 3 assigned team members, counting the player when the player is inside a ring. A Support following an injured ally is the only allowed fourth. Spread spare bots to other caches; if the team holds all three, split into defenders.

### 6. Navigation
- No new packages or NavMesh. The arena builder creates a symmetric waypoint graph across the three lanes, cross-connections, both bases and all three caches, checking segments against `DominationArenaLayout` cover.
- Go directly when the ground path is clear; otherwise follow the shortest graph route. Use wall sliding, soft separation between bots, and a stuck check: after 1.5 s without progress, reroute.

### 7. Combat, Friendly Fire and Respawns
- `EnemyBotController` only targets the player, and `EnemyProjectile` only damages `PlayerHealth.Instance`. Preserve these for SandboxArena. Use separate 5v5 bots and extend `EnemyProjectile` with a team-aware, pooled path that damages opposing bots and the player.
- Friendly fire is off for shots, melee, lunges, knockback and drains. Shots pass through allies; update `RobotWeaponController` and `RobotMeleeController` too. `ControllerAimAssist` ignores allies.
- Implement `IDamageableTarget` and `IMeleeReactive` on squad bots, and extend `TeamMember.CanCapture` so only living squad bots capture. Bots must not be tagged `Player` or create extra `PlayerHealth` instances.
- Preserve hit markers and KO counter (`CrosshairHUD`, `CombatStatusHUD`); count only the player's Syndicate KOs.
- Everyone respawns after 3 s at their own `TeamSpawnZone`, Vanguard base or Syndicate base, choosing an unoccupied one of its 5 points. Return in robot mode with full health; the player keeps the existing ammo refill. Dead participants stop capturing. Bots ignore a respawned unit for 1.5 s unless it attacks.
- Bots regenerate 8 HP/s after 6 s without damage. Keep existing player regeneration.

### 8. Nameplates and Difficulty
- Show name and health over every participant except the player: Vanguard blue circle, Syndicate magenta diamond, using `DominationConfig` colors, plus a matching foot ring. Hide plates for dead units, beyond 60 m, or behind walls.
- Put **Easy** and **Normal** presets in one config asset:

| Syndicate setting | Easy | Normal |
|---|---:|---:|
| Reaction delay | 1.2 s | 0.5 s |
| Aim error | 7° | 3° |
| Damage to player | 35% | 100% |
| Damage to Vanguard bots | 70% | 100% |
| Syndicate bots targeting player at once | 2 | 3 |

- Keep the visible attack telegraph (Easy 0.7 s, Normal 0.4 s). Vanguard teammates use Normal values on both settings.

### 9. Performance
- Stagger individual decisions at 0.25 s. Use cached references and `TeamMember.Active`; no per-frame scene searches or LINQ allocations.
- Pre-create all bots at match start and reuse them on respawn. Pool projectiles (cap 120), share materials, and update nameplates every 0.1 s. Target 60 FPS with 10 participants.

## Deliverables
1. Scripts in `Scripts/Domination/Squad/` **(new):** `SquadCharacterConfig.cs`, `SquadMatchConfig.cs`, `SquadBot.cs`, `SquadDirector.cs`, `SquadWaypointGraph.cs`, `SquadMatchSetup.cs`.
2. `Data/Domination/Squad/SquadMatchConfig.asset` **(new)** for both difficulty presets and all shared tuning; in the same folder, 10 files `Squad_<Name>.asset` **(new)**, and bot weapon assets under `Data/Weapons/Squad/Weapon_Squad_<Role>_Robot.asset` and `Weapon_Squad_<Role>_Alt.asset` **(new)**.
3. `Prefabs/Squad/SquadBot_Greybox.prefab` **(new)**, plus shared materials under `Art/Materials/Squad/` **(new)**.
4. `Scripts/UI/SquadSelectPanel.cs` and `Scripts/UI/SquadNameplate.cs` **(new)**.
5. Update `Scripts/Editor/DominationArenaBuilder.cs` so **MetalShift > Build Domination Arena** creates and wires everything, replacing the four patrol bots from `PlaceBots()`. Honor the existing `enableSyndicateBots` toggle to test without enemies. Rebuilding must not duplicate objects or overwrite tuned assets. 

## Rules
- Change files only inside `Assets/_Project/`. Do not commit this brief or any local Unity settings files (`ProjectSettings/`, `Packages/`), `Builds/` or `Library/`.
- Expose all tunables in ScriptableObject config assets; preserve existing tuned values.
- No Transformers, Autobot, Decepticon, Cybertron or Energon names, or Hasbro faction symbols, in anything new.
- Check that scripts compile and scene references are wired before opening the PR.

## Save for later
- Real character models, unique abilities, online multiplayer, PvE creeps (Cache Guardians, Trooper Waves, boss), and limb damage.
- Additional playable characters, teammate command controls, and advanced squad tactics.

## Acceptance Criteria
Check compilation, serialized fields, references, GUIDs and IP text. Check off only what you verified. Commit compatible `.meta` files where practical, and do not commit hand-written scenes with broken references.

**Claude Code — static checks**
- [ ] Scripts compile or type-check; serialized fields and asset paths match; waypoint routes clear arena cover.
- [ ] All configs and presets are wired; no out-of-scope files or off-limits names.
- [ ] The PR lists exact files, tuning knobs, whether Ryan must rebuild the arena, and the test steps below.

**Ryan — Unity verification**
- [ ] Compiles with 0 errors in Unity 6000.7.1f1. Rebuilding the arena twice creates no duplicates.
- [ ] Both hero choices start a complete 5v5 match; all participants capture, fight, transform, spread out, defend and heal correctly, with no friendly damage.
- [ ] Pause, match end, Play Again, Reset Arena and Change Hero work. SandboxArena plays as before.

## What to try
Run **MetalShift > Build Domination Arena**, then press Play. For a quicker finish, temporarily set **Target Score** to 60 in `Data/Domination/DominationConfig.asset`, then restore it to 200.

**Controller**
1. Choose **Torque** and **Easy** with D-Pad / A. Watch teammates drive or fly to caches, then transform to fight.
2. Shoot through an ally at an enemy: only the enemy takes damage. Take some damage and wait for Clank to heal you.
3. Get knocked out: you and other units return to your bases after 3 seconds.
4. After the match, use **CHANGE HERO** to play **Kestrel** on **Normal**. Compare enemy accuracy and watch Razorwing.

**Keyboard & Mouse**
1. Start with the mouse. Stay at base for a minute: both teams should spread out and capture caches, including fighting each other.
2. Look at the blue and magenta nameplates. Watch both Supports' beams.
3. Press Esc to pause: all bots, beams and respawn timers stop. Choose **RESET ARENA**.
4. Confirm the Sandbox Arena's original four bots and hero switching still work.

## Open questions
- Default difficulty: this brief uses Easy because a 6-year-old is playing. Should Normal be the default instead?
- Hero choice: this brief locks the chosen hero for the whole match. Should players be allowed to switch heroes on respawn?

