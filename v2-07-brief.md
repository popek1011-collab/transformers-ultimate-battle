# Brief: slice v2-07 — Match flow

> **Paste to Claude:** `Build slice v2-07 from GitHub issue #24 (match flow, countdown, respawns and rematch). Fetch origin and create branch slice/v2-07-match-flow in a separate worktree at D:\tub-v2-07 off the newest slice branch that includes v2-04 and the #19 fix (currently origin/slice/v2-04-lane-walls), save the brief as v2-07-brief.md, and open a PR with the what-to-try list.`

**Branch:** `slice/v2-07-match-flow`. Can run in parallel with v2-06 because the two slices edit different files.

## Goal
Give Domination a complete, easy-to-read match from selecting a hero to starting a rematch.

## Scope
1. **Pre-match countdown.** After START on the existing hero and difficulty panel, show a big centered **3, 2, 1, GO!** and one short line: "Capture Flux Cores. First to 200 wins." Use the actual target score. During the countdown, freeze movement, combat, bots, capture, spawning timers and the match clock. Players can look at the arena. Pausing pauses the countdown.
2. **Target score.** Keep the existing hold-time scoring: 0 / 1 / 2 / 3 held caches give 0 / 1 / 2 / 3 points per second. First team to the target score wins. Show both scores, the target, and the remaining time clearly. Show a single "almost there" notice when either team reaches 80% of the target.
3. **Match end.** Freeze the whole match immediately and fire the end event once. Show **VICTORY!**, **DEFEAT**, or **DRAW** based on the player's team, with final scores, match duration, and the reason (target reached or time up). Keep defeat wording friendly, such as "Good fight! Try again." Keep the existing 8-minute safety timer: when it expires, the higher score wins; equal displayed scores are a draw. Check the target score first.
4. **Respawns.** Player and all bots on both teams use the same delay: 3 s early, 4 s in the middle, 5 s near the end. Lock in the delay at the moment of knockout. Show the player's countdown. Respawn in robot mode at the team's base with full health, and keep the existing 1.5 s grace period.
5. **Rematch.** Replace the existing **PLAY AGAIN** with a large **REMATCH** button, preselected for controller users. One press reloads a clean match with the same hero and difficulty, skips hero selection, and runs the countdown again. Keep **CHANGE HERO** and **QUIT GAME**. Ignore result-screen input briefly so held or mashed buttons don't skip it.
6. **Reset.** A rematch resets scores, caches, timers, participants, projectiles, buffs and all other scene state. Time scale returns to normal. No duplicate HUDs or event subscriptions after repeated rematches.

## File ownership
This slice is limited to match-flow, HUD and UI files:
- New: `Scripts/Domination/MatchFlow/`, `Scripts/Editor/MatchFlowConfigBuilder.cs`, `Assets/_Project/Resources/MetalShift/MatchFlowConfig.asset`.
- Existing: `Scripts/Domination/DominationMatchController.cs`, `DominationRules.cs`, `DominationConfig.cs`, `Data/Domination/DominationConfig.asset` (only if needed; preserve values), `Scripts/Core/ArenaSession.cs`, `Scripts/Core/GamePauseState.cs`, `Scripts/Combat/PlayerHealth.cs`, `Scripts/UI/DominationHUD.cs`, `Scripts/UI/CombatStatusHUD.cs`, `Scripts/UI/PauseControlsOverlay.cs`, `Scripts/UI/ArenaUi.cs`.
- **Do not edit** `DominationArenaBuilder.cs`, `Squad/` scripts, `TeamMember.cs`, `FluxCoreCache.cs`, `SquadSelectPanel.cs`, any PvE files, or melee files.

Integration without touching those files:
- Start the countdown from `ArenaSession.LeavePreMatch()` only for Domination. Check every caller so other resets don't start an unwanted countdown. On a reload where the player already chose a hero, `SquadMatchSetup.Begin()` starts directly; start the countdown in that path too through the match controller, and make sure only one countdown runs when both paths occur.
- Bot respawns read `squad.Rules.playerRespawnDelay`, which comes from `DominationMatchController.Config`. For bot scaling, create a runtime-only copy of `DominationConfig` in the match controller and update that copy's `playerRespawnDelay` as the match progresses. Never write runtime values into the saved asset. Sync other values from the source asset so Inspector tuning still works, and destroy the copy when the scene unloads. Alternatively, document another approach that stays within your files.
- Create the match-flow config with a new editor menu, **MetalShift > Create Match Flow Config**, and load it at runtime with `Resources.Load`. Log a clear error if it is missing. Don't require changes to the arena builder.

## Tunables
Create `MatchFlowConfig` ScriptableObject.

| Setting | Default |
|---|---|
| `countdownSeconds` | 3 s (1-second steps) |
| `goBannerSeconds` | 0.8 s |
| `target score` | Keep `DominationConfig.targetScore` as the single source, default **200** |
| `nearWinThreshold` | 80% of target score |
| Early respawn | **3 s** below 50% match progress |
| Mid respawn | **4 s** from 50% to below 80% |
| Late respawn | **5 s** from 80% |
| `resultInputDelay` | Keep existing `DominationConfig.resultInputDelay`, default **0.8 s** |
| `respawn grace` | Keep existing `SquadMatchConfig.respawnGrace`, default **1.5 s** |

Match progress is the greater of (leading team's score / target score) and (elapsed active time / match duration). If the match timer is off, use score only. Match-flow values override the older `DominationConfig.playerRespawnDelay` only in Domination; leave that saved value unchanged and explain this in the PR. Sandbox respawns stay as they are.

Expose read-only match state (pre-match, countdown, playing, ended) and simple public methods for starting, reading scores and requesting a rematch, so v2-09 can test them.

## Exclusions
- No PvE changes, scoring-formula changes, new game modes, character-select redesign, online multiplayer, rewards or progression.
- No changes to vehicle, flight or melee behavior.

## Rules
- Unity 6000.7.1f1, URP, Input System. Read `CLAUDE.md`. Relative paths below start at `Assets/_Project/`.
- Changes only inside `Assets/_Project/`, except saving this brief as `v2-07-brief.md` at the repo root. Keep `"com.unity.modules.particlesystem": "1.0.0"` in `Packages/manifest.json`. Don't commit local Unity settings, `ProjectSettings/`, `Packages/`, `Builds/` or `Library/`.
- Work only in your own worktree `D:\tub-v2-07` on your own branch. Don't change another session's checkout in the main local working copy, and never work in the `-old` backup folder. Don't rename the repo. One Claude session per slice; never edit a file owned by another active session. If an extra file seems necessary, stop and list it in the PR instead.
- All new tuning values go in ScriptableObject configs with Inspector tooltips. The numbers here are starting values. Preserve existing tuned values, especially Ryan's local `Torque_VehicleConfig` (Brake Time, Lateral Grip, Drift Grip) and the flight ceiling (11 m soft / 11.5 m hard).
- Every config and scene reference must be linked and validated (see issue #19). Rebuilding with **MetalShift > Build Domination Arena** must not duplicate objects or overwrite tuned assets. Keep SandboxArena working as before.
- Use the official names: MetalShift: Ultimate Battle, Vanguard, Syndicate, Flux Cores. Never use the names listed as off-limits in `CLAUDE.md`, or Hasbro faction symbols. No red cross symbol; healing uses a green plus.
- Family-friendly for a 6-year-old: cartoon sparks, no gore, and every screen and action works with both controller and keyboard & mouse.
- Open a PR against the branch you started from, and link this issue. List exact files touched, tuning knobs, whether Ryan must rebuild the arena, and the what-to-try list. Check off only what you verified. **Leave Unity compile, playtest and Windows .exe build boxes unchecked; Ryan tests those himself.** Merge game changes before art.

## Acceptance
### Claude Code — static checks
- [ ] Starting a match runs a 3-second countdown; nothing in the match advances before GO.
- [ ] Reaching the target score ends the match once and shows the correct win, loss or draw screen.
- [ ] Player and bot respawns are 3, 4 and 5 seconds at the specified progress points, including pauses.
- [ ] Rematch starts a clean countdown with the same hero and difficulty; Change Hero returns to selection.
- [ ] No files owned by v2-06 or v2-05 changed.
- [ ] Only the files assigned to this slice changed; configs are linked; no off-limits names.

### Ryan — Unity verification
- [ ] Compiles with 0 errors in Unity 6000.7.1f1.
- [ ] Playtest on controller and keyboard & mouse.
- [ ] Windows .exe builds and runs.

## What to try (put in PR)
1. Start as Torque on Easy with a controller. Try to move and shoot during 3, 2, 1: nothing should happen until GO.
2. Get knocked out early and check the 3-second respawn. Pause during a respawn and confirm the timer stops.
3. Temporarily set Target Score to 60 in `Data/Domination/DominationConfig.asset` to move quickly through the match. Check 4- and 5-second respawns near the end.
4. Win a match and press **REMATCH** with A. You should get the same hero and difficulty and a fresh countdown.
5. Lose a match using keyboard & mouse, read the result, and choose **CHANGE HERO**.
6. Run three rematches in a row and check that scores, timers and HUD elements don't duplicate. Restore Target Score to 200.
