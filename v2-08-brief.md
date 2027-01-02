# Brief: slice v2-08 — Roster models in game and character select

> **Paste to Claude:** `Build slice v2-08 from GitHub issue #25 (roster models in game and character select). Fetch origin and create branch slice/v2-08-roster-models-in-game in a separate worktree at D:\tub-v2-08 off a combined branch containing finished v2-06 and v2-07, pull in the model files from art PRs #9, #12 and #16 if missing, save the brief as v2-08-brief.md, and open a PR with the what-to-try list.`

## Goal
Replace placeholder character bodies with the Blender FBX models at the correct in-game sizes, and let the player choose any of the 10 fixed roster characters before a Domination match.

## Prerequisites
- Art PRs **#12** (`art/blender-02-torque-kestrel`: Torque, Kestrel) and **#16** (`art/blender-03-roster-models`: Clank, Razorwing, Dreadnought, Mossback; stacked on #12) must be merged or pulled in first. Also bring in **#9** (`art/blender-01-fox-scout`) for Flicker.
- If they aren't merged, bring only their needed model assets and materials/import metadata into this slice branch, preserving existing GUIDs. Don't merge those PRs on GitHub yourself.
- v2-06 and v2-07 share character, setup, combat and UI files with this slice. Start v2-08 after both are finished, on a branch that contains both. v2-08 may run alongside v2-05 only if it leaves all melee files untouched.

- If no combined branch exists yet, create this slice's own branch from the finished v2-06 branch and merge the finished v2-07 branch into **this new branch only**. Stop if there are conflicts that change gameplay behavior.

## Scope
1. **Swap visuals** for both the player and bots, in robot and alt-mode. Use `Art/Models/<Name>/<Name>_Robot.fbx` and `_Alt.fbx`; Flicker uses `Art/Models/FoxScout/FoxScout_Robot.fbx` and `FoxScout_Car.fbx`. Models face +Z with feet or wheels at ground level. Keep existing team foot rings and nameplates.

| Faction | Character and role | Alt-mode | Robot height |
|---|---|---|---|
| Vanguard | Mossback, Tank | Battle tank | 4.9 m |
| Vanguard | Flicker, Speedster | Sports car | **4.4 m** (set from the current 4.2 m) |
| Vanguard | Torque, Brawler | Muscle car | 4.8 m |
| Vanguard | Clank, Support | Ambulance | 4.4 m |
| Vanguard | Kestrel, Marksman | Hover VTOL gunship | 4.4 m |
| Syndicate | Dreadnought, Tank | Siege tank | 5.0 m |
| Syndicate | Shredline, Speedster | Street bike | 4.3 m |
| Syndicate | Grindstone, Brawler | Wrecking rig | 4.8 m |
| Syndicate | Siphon, Support | Armored tow truck | 4.4 m |
| Syndicate | Razorwing, Marksman | Hover attack helicopter | 4.4 m |

2. **Missing models.** Shredline, Grindstone and Siphon have no models yet. Keep their greybox bodies and label them **PLACEHOLDER** on the character-select card and on their nameplate. They remain playable. Also use a clearly marked fallback if only one form of a model is missing.
3. **Look and motion.** Use shared URP cel-shaded materials with outlines. Keep robots tall, lean and serious like Kestrel, with a little wear; vehicles stay mostly clean. Clank shows a **green plus**; its ambulance heal beam comes from the front headlight. Siphon's tow truck uses a winch-beam that drains enemies to heal allies. Keep transformations free, instant in gameplay, and momentum-preserving, with a 0.15–0.20 s visual blend. Add simple procedural limb motion using the existing pivoted parts for walking, and spin wheels and rotors. Preserve incoming melee visual hooks in `SquadBody` so existing melee calls still animate the new model.
4. **Playable roster.** Extend the existing player setup: reuse the Torque player as the base for ground characters and the Kestrel player as the base for air characters. Apply each character's existing `SquadCharacterConfig` health, speed, size and weapons at runtime without rewriting those assets. Alt-mode weapons remain weaker than robot weapons. Only Kestrel and Razorwing fly, as hovering VTOL craft.
5. **Support characters.** Give the player a simple support action on the existing secondary-fire control: Clank heals the lowest-health visible ally in range; Siphon drains a visible enemy and heals the lowest-health ally. Use existing Clank/Siphon rates and ranges, halved in alt-mode. Add green support feedback.
6. **Character select.** Replace the two-button hero panel with two faction tabs and five large cards per faction, each showing name, role and alt-mode, plus a rotating 3D preview. All 10 are available; no locks. Defaults: Torque, Easy. Controller D-Pad/left stick and A, mouse clicks, and keyboard arrows and Enter all work.
7. **Team setup.** The player joins the chosen character's faction. Remove that character from the allied bots and fill the remaining four slots, keeping one character per role: always 5v5. Spawn the player at their own base. Shots, healing, captures, camera, aim assist, KO counter, HUD and win/lose screen must respect the player's faction. Keep difficulty behavior for the opposing faction; when the player is Syndicate, Easy should soften Vanguard opponents in the same way. Lock the chosen character until the match ends, and keep it through rematches.

The locked roster above overrides older entries in `docs/ROSTER.md`. Preserve existing player object names used by lookups, or update every lookup within the allowed files.

## File ownership
- Allowed: new `Scripts/Roster/`, `Data/Roster/`, `Prefabs/Roster/`, `Art/` materials and shaders; `Scripts/Domination/Squad/` except melee logic; `Scripts/Transform/`; `Scripts/Core/SandboxCharacterSwitcher.cs`, `Scripts/Core/ArenaSession.cs`; `Scripts/Combat/PlayerHealth.cs`, `RobotWeaponController.cs`, `EnemyProjectile.cs`; `Scripts/Domination/TeamMember.cs`; `Scripts/UI/SquadSelectPanel.cs`, `SquadNameplate.cs`, and minimal HUD/result changes for the player's faction; `Scripts/Editor/` arena and sandbox builders as needed; Flicker's `robotHeight` in `Data/Domination/Squad/Squad_Flicker.asset`.
- If a separate editor menu can wire the models, **MetalShift > Apply Roster Models** is fine, but **Build Domination Arena** should also leave everything wired.
- Don't re-export or remodel the FBX files.
**Melee files (do not edit; v2-05, issue #22, may run in parallel):** `Scripts/Combat/RobotMeleeController.cs`, `Scripts/Combat/MeleeConfig.cs`, any `MeleeMove` files, `Data/Combat/Melee_*.asset`, `Scripts/Combat/HitReaction.cs`, and any melee-related bot logic added by v2-05.
Every playable character reuses the existing melee component on its base prefab (Torque for ground, Kestrel for air). Don't change melee timings, damage, inputs or hitboxes. If adapting a melee component would require editing a melee file, leave that part working with the base prefab's existing setup and list the integration needed in the PR.

## Tunables (`Data/Roster/RosterVisualConfig.asset`, plus per-character entries)
| Setting | Default |
|---|---|
| Robot height per character | Values in the table above; uniform scale, ±2% tolerance |
| Alt-mode scale multiplier | 1.0 for every character (keep exported sizes; car scale versus robots is still an open question for Ryan) |
| Gameplay collider | Match robot controller height to the visual height; keep existing alt-mode colliders unless the model clearly clips |
| Transform visual blend | 0.18 s |
| Walk limb swing | 25° at full robot speed; blend to idle in 0.15 s |
| Outline width | 0.025 m in world-scaled terms; shared materials |
| Character preview rotation | 20° per second |
| Nameplate offset | 1.0 m above the character |

Store roster visual references in this new ScriptableObject and link them from the player and bot setup. Adjust Flicker's collider to 4.4 m. List before/after sizes in the PR, including Mossback (5.0 m export → 4.9 m) and Razorwing (4.6 m export → 4.4 m).

## Exclusions
- No new Blender models for the remaining characters, no rigged animation overhaul, no new abilities beyond basic support play, no unlocks, skins or progression.
- No melee changes.
- Don't change driving or flight tuning.

## Rules
- Unity 6000.7.1f1, URP, Input System. Read `CLAUDE.md`. Relative paths below start at `Assets/_Project/`.
- Changes only inside `Assets/_Project/`, except saving this brief as `v2-08-brief.md` at the repo root. Keep `"com.unity.modules.particlesystem": "1.0.0"` in `Packages/manifest.json`. Don't commit local Unity settings, `ProjectSettings/`, `Packages/`, `Builds/` or `Library/`.
- Work only in your own worktree `D:\tub-v2-08` on your own branch. Don't change another session's checkout in the main local working copy, and never work in the `-old` backup folder. Don't rename the repo. One Claude session per slice; never edit a file owned by another active session. If an extra file seems necessary, stop and list it in the PR instead.
- All new tuning values go in ScriptableObject configs with Inspector tooltips. The numbers here are starting values. Preserve existing tuned values, especially Ryan's local `Torque_VehicleConfig` (Brake Time, Lateral Grip, Drift Grip) and the flight ceiling (11 m soft / 11.5 m hard).
- Every config and scene reference must be linked and validated (see issue #19). Rebuilding with **MetalShift > Build Domination Arena** must not duplicate objects or overwrite tuned assets. Keep SandboxArena working as before.
- Use the official names: MetalShift: Ultimate Battle, Vanguard, Syndicate, Flux Cores. Never use the names listed as off-limits in `CLAUDE.md`, or Hasbro faction symbols. No red cross symbol; healing uses a green plus.
- Family-friendly for a 6-year-old: cartoon sparks, no gore, and every screen and action works with both controller and keyboard & mouse.
- Open a PR against the branch you started from, and link this issue. List exact files touched, tuning knobs, whether Ryan must rebuild the arena, and the what-to-try list. Check off only what you verified. **Leave Unity compile, playtest and Windows .exe build boxes unchecked; Ryan tests those himself.** Merge game changes before art.

## Acceptance
### Claude Code — static checks
- [ ] Models from #9, #12 and #16 replace placeholders for players and bots in both forms, at the listed heights, facing forward and standing on the ground.
- [ ] Shredline, Grindstone and Siphon keep clearly marked placeholders.
- [ ] All 10 characters can be selected with controller or keyboard & mouse; each choice creates an even 5v5 match on the correct faction.
- [ ] Spawning, respawning, healing, capturing and win/lose results work for a player on either faction.
- [ ] Clank uses a green plus and no model or UI shows a red cross.
- [ ] No melee files changed.
- [ ] Only the files assigned to this slice changed; configs are linked; no off-limits names.

### Ryan — Unity verification
- [ ] Compiles with 0 errors in Unity 6000.7.1f1.
- [ ] Playtest on controller and keyboard & mouse.
- [ ] Windows .exe builds and runs.

## What to try (put in PR)
1. Build Domination Arena and browse all 10 characters with a controller. Check the preview and the PLACEHOLDER labels on Shredline, Grindstone and Siphon.
2. Play as Torque, then Flicker, and compare their heights with nearby bots. Transform back and forth while moving forward and while running backwards and shooting.
3. Play as Kestrel and Razorwing: hover, move sideways, and check the flight ceiling.
4. Play as Clank and heal a teammate in both forms. Play as Siphon for Syndicate and drain an enemy to heal an ally.
5. Finish or test a match as a Syndicate character: check spawning, capturing, respawning and the win/lose screen, then rematch.
6. Use keyboard & mouse to select Mossback and Dreadnought and confirm no pink materials, floating feet, doubled bodies or stuck wheels.


## Addition to v2-08 (Ryan, Jan 1): every character gets its own melee settings

- Give each of the 10 characters its own `Melee_<Name>.asset` (MeleeConfig). Only Torque and Kestrel have one today.
- All of them keep the **same input rhythm** so controls stay identical and kid-friendly: tap Side Swipe, Down Chop, then Rising Cut on the third successful hit; hold and release for Overhead Slam; airborne targets get Rising Cut. Only the feel changes, by role:
  - **Tank** (Mossback, Dreadnought): slow and heavy. About 1.3x startup and recovery, high damage, the biggest slam.
  - **Brawler** (Torque, Grindstone): the hardest hitters at medium speed. This is today's Torque baseline.
  - **Speedster** (Flicker, Shredline): fast and light. About 0.75x startup and recovery, lower damage.
  - **Support** (Clank, Siphon): medium speed, lower damage.
  - **Marksman** (Kestrel, Razorwing): light, with a short reach.
- Bots use their own character's MeleeConfig.
- **Later, not Prototype v1:** truly unique signature melee moves per character, such as Siphon's winch grab or Grindstone's wrecking-ball swing. This is logged in the design docs as a planned feature.
- This runs after v2-05 (#27) is merged, so it doesn't conflict with the melee session.
