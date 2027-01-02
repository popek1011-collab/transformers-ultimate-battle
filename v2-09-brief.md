# Brief: slice v2-09 — Automated PlayMode QA suite

> **Paste to Claude:** `Build slice v2-09 from GitHub issue #26 (automated PlayMode QA suite). Fetch origin and create branch slice/v2-09-playmode-qa-suite in a separate worktree at D:\tub-v2-09 off a combined branch that includes v2-05, v2-06, v2-07 and v2-08, save the brief as v2-09-brief.md, and open a PR with the what-to-try list.`

**Branch:** `slice/v2-09-playmode-qa-suite`. Runs last. If the base doesn't contain all four slices, stop and report which are missing rather than writing tests against an incomplete game.

If no combined branch exists yet but all four prerequisites are finished, create this slice's own branch from v2-08 and merge any missing prerequisite branches into **this new branch only**. Stop and report conflicts that change gameplay behavior.

## Goal
Add automated Unity PlayMode tests that catch regressions in Domination, transformations, melee, bot spawns and match flow.

## Scope
Put tests in `Assets/_Project/Tests/PlayMode/` with their own assembly definition, and add a short test README there.

1. **Arena links.** The generated Domination arena has non-null links for the match controller, `DominationConfig`, caches A/B/C and squad setup (regression for #19).
2. **Cache capture.** A neutral cache is captured after 5 s. Opposing participants contest and pause capture. An enemy-owned cache becomes neutral after 3 s and can then be captured by the other team. Dead participants and PvE units don't capture. A participant inside the air column above a cache can capture.
3. **Scoring tick rate.** For 0, 1, 2 and 3 held caches, a team gains 0, 1, 2 and 3 points per second by default. Check both teams, and check that scoring stops when paused or ended.
4. **Transforming.** Ground characters switch Robot ↔ ground vehicle only; Kestrel and Razorwing switch Robot ↔ air only. Switch twice in quick succession with no cooldown or cost. Forward momentum is preserved, the correct form and collider are active, and transforming gives no invincibility.
5. **Three melee moves** (v2-05):
   - Tap Melee performs **Side Swipe**, hitting a target in front within its wide arc.
   - Hold Melee for at least 0.3 s and release performs **Overhead Slam**, hitting a low car-height target, dealing more damage than Side Swipe and breaking armor.
   - Melee + Jump performs **Uppercut**, hitting an airborne target within its reach.
   - Each move deals damage only once per target per swing, doesn't damage allies, and can't be canceled into another swing during startup, active or recovery. Use Input System test input for move selection, not only direct calls that force a move.
6. **Bot spawns.** Starting as a Vanguard character and as a Syndicate character creates exactly 5 participants per team, one per role, with no duplicate characters. The player's choice isn't duplicated by an allied bot. Only Marksmen can fly.
7. **Match end and rematch.** Countdown holds the match until GO. Reaching the target score ends the match once and shows the right result; the existing timeout produces a draw on equal scores. Respawn delays are 3, 4 and 5 s for the player and bots. Pressing **REMATCH** resets scores, caches and participants, keeps the chosen hero and difficulty, and starts a new countdown. Changing hero returns to selection.

Run these against the real game components. The Domination scene is generated locally by **MetalShift > Build Domination Arena**; add an editor test hook or setup step that builds or loads a test arena without depending on Ryan's local machine. Unity Test Framework editor callbacks (for example, a prebuild setup) may be used. Tests must be independent, clean up spawned objects, restore time scale and static session state, and produce no unexpected errors.

## File ownership
- Allowed: new `Assets/_Project/Tests/` and its data.
- The project currently has no assembly definitions, and test assemblies can't reference predefined `Assembly-CSharp`. If needed, add minimal runtime and editor assembly definitions under `Assets/_Project/Scripts/`, preserving all script `.meta` GUIDs. List this clearly in the PR.
- Prefer existing public APIs. If a test needs a missing hook, make only a minimal additive change to gameplay code after all other sessions have finished, and list each such file in the PR.
- Unity Test Framework 1.9.0 is already in `Packages/packages-lock.json`, but not directly in `Packages/manifest.json`. Use the installed package if possible. If a manifest change is required, don't make it; explain the exact needed change in the PR for Ryan.

## Tunables (`Assets/_Project/Tests/Data/QaTestConfig.asset`)
| Setting | Default |
|---|---|
| `testTargetScore` | 12 points in the runtime copy used by match-end tests |
| `timeTolerance` | 0.15 s |
| `scoreTolerance` | 0.25 points |
| `perTestTimeout` | 30 s real time |
| `fixedTestDeltaTime` | 0.02 s (`Time.captureDeltaTime`, restored after each test) |
| `meleeHoldSeconds` | 0.40 s for Overhead Slam; 0.05 s for a tap |
| `defaultCharacter` | Torque; air character Kestrel |

Tests should clone configs for runtime changes and never save changes to production assets. Use the cloned config's values for expected results where practical, and separately assert the documented defaults only through dedicated default checks that are easy to update after tuning.

## Exclusions
- No new gameplay features or balance changes.
- No visual screenshot tests, performance benchmarks, CI service setup or new external packages.
- Don't rewrite gameplay code just to make tests easier.

## Rules
- Unity 6000.7.1f1, URP, Input System. Read `CLAUDE.md`. Relative paths below start at `Assets/_Project/`.
- Changes only inside `Assets/_Project/`, except saving this brief as `v2-09-brief.md` at the repo root. Keep `"com.unity.modules.particlesystem": "1.0.0"` in `Packages/manifest.json`. Don't commit local Unity settings, `ProjectSettings/`, `Packages/`, `Builds/` or `Library/`.
- Work only in your own worktree `D:\tub-v2-09` on your own branch. Don't change another session's checkout in the main local working copy, and never work in the `-old` backup folder. Don't rename the repo. One Claude session per slice; never edit a file owned by another active session. If an extra file seems necessary, stop and list it in the PR instead.
- All new tuning values go in ScriptableObject configs with Inspector tooltips. The numbers here are starting values. Preserve existing tuned values, especially Ryan's local `Torque_VehicleConfig` (Brake Time, Lateral Grip, Drift Grip) and the flight ceiling (11 m soft / 11.5 m hard).
- Every config and scene reference must be linked and validated (see issue #19). Rebuilding with **MetalShift > Build Domination Arena** must not duplicate objects or overwrite tuned assets. Keep SandboxArena working as before.
- Use the official names: MetalShift: Ultimate Battle, Vanguard, Syndicate, Flux Cores. Never use the names listed as off-limits in `CLAUDE.md`, or Hasbro faction symbols. No red cross symbol; healing uses a green plus.
- Family-friendly for a 6-year-old: cartoon sparks, no gore, and every screen and action works with both controller and keyboard & mouse.
- Open a PR against the branch you started from, and link this issue. List exact files touched, tuning knobs, whether Ryan must rebuild the arena, and the what-to-try list. Check off only what you verified. **Leave Unity compile, playtest and Windows .exe build boxes unchecked; Ryan tests those himself.** Merge game changes before art.

## Acceptance
### Claude Code — static checks
- [ ] Tests cover cache capture, scoring tick rate, transforming, all three melee moves, bot spawns for both factions, and match end/rematch.
- [ ] Tests are independent and restore time, input devices and static state.
- [ ] No production config asset is modified by running the tests.
- [ ] The README explains how to run the suite from Window > General > Test Runner > PlayMode and from the Unity command line, and says which tests have not yet been run.
- [ ] Only the files assigned to this slice changed; configs are linked; no off-limits names.

### Ryan — Unity verification
- [ ] Compiles with 0 errors in Unity 6000.7.1f1.
- [ ] Playtest on controller and keyboard & mouse.
- [ ] Windows .exe builds and runs.

## What to try (put in PR)
1. Open Unity, run **MetalShift > Build Domination Arena**, then open **Window > General > Test Runner > PlayMode** and click **Run All**.
2. Run the melee tests alone and check that Side Swipe, Overhead Slam and Uppercut each have a passing test.
3. Run the full suite twice in a row to check for leftover state.
4. Play a short Domination match on controller and keyboard & mouse to confirm the game still behaves normally.
5. Build the Windows .exe and confirm test assemblies aren't included as game features.

