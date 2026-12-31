# Slice v2-01 Brief — Domination Arena: 3 Flux Core Caches + MetalShift HUD Rebrand

**Branch:** `slice/v2-01-domination-arena` (cut from `main`, after `v1-08` / `slice/v1-08-melee-and-secondary` is merged; open a Pull Request)  
**Engine:** Unity 6 LTS (`6000.7.1f1`, URP) | **Target:** Windows 64-bit PC (Controller + KBM)

## Objective
Build the first playable **Domination** match for **MetalShift: Ultimate Battle**: a symmetric greybox arena sized for 5v5, with **Vanguard** (heroes) vs **Syndicate** (villains) capturing and holding three **Flux Core caches (A/B/C)**. Add the matching score and capture HUD, a simple match result screen, and replace legacy user-facing branding with MetalShift naming.

- Read `CLAUDE.md` and this brief before starting. This brief was written against `main`; reuse the merged `v1-08` melee, secondary weapons, and input changes rather than overwriting them.
- Capture must be obvious to a 6-year-old: **walk into the big colored ring and stay there**. No new capture button.
- This slice is a local solo test of a 5v5-sized arena. Spaces below are sized for future squads; full squad AI arrives in `v2-02`.
- All paths marked **(new)** are files to create. All numeric values below are starting defaults and should be tunable.

## In-Scope Requirements

### 1. Tuning Data (`Assets/_Project/Scripts/Domination/DominationConfig.cs` (new))
- Create the `DominationConfig` ScriptableObject under the Create Asset menu `MetalShift/Domination Config`, with asset `Assets/_Project/Data/Domination/DominationConfig.asset` (new).
- Include at least these values:
  - **Capture radius:** `9 m`; capture height from just below the floor up through `11.5 m`, so Robot, Car, and hovering Air modes all count.
  - **Capture time:** `5 s` from neutral to fully captured.
  - **Neutralize time:** `3 s` to turn an enemy-owned cache neutral.
  - **Scoring:** base rate `1 point/s`; multipliers `0x / 1x / 2x / 3x` for 0 / 1 / 2 / 3 held caches.
  - **Target score:** `200`.
  - **Optional match timer:** enabled by default, `8 minutes` (`480 s`). When disabled, only the target score ends the match.
  - **Respawn delay:** player `3 s` (range 3–5 s). Syndicate bots keep their existing `5 s` from `EnemyBotConfig.asset`.
  - **Team colors:** Vanguard bright blue, Syndicate bright magenta (matching the existing enemy bots), neutral white/light gray, contested yellow.
  - **Enable Syndicate Bots:** on by default; can be turned off before Play to test captures without interference.
- Rebuilding the arena must preserve values Ryan has already tuned in this asset.

### 2. Capture Rules (`Assets/_Project/Scripts/Domination/FluxCoreCache.cs` (new), `TeamMember.cs` (new))
- Add a small `TeamMember` component identifying **Vanguard** or **Syndicate**. Each cache zone is a non-solid cylinder and does not block movement, camera, line of sight, or projectiles. Use a simple distance check to detect participants; do not add a navigation package.
- The match starts immediately with all three caches **neutral** and both scores at **0**.
- Any living participant standing in a zone, in any form, captures automatically.
  - Only one team present: capture progresses for that team. Multiple teammates do not speed it up in this slice.
  - Both teams present: the zone is **CONTESTED** and all capture progress freezes.
  - Empty zone: progress pauses and keeps its current value.
  - An opposing team first neutralizes an owned cache, then captures it from neutral. The previous owner loses ownership when neutralization completes.
  - If the owner returns before neutralization finishes, it restores its control. If the opposing team enters a partially captured neutral zone, reverse the existing progress before building its own.
  - A captured cache stays owned after its capturers leave.
- Count only the active, living player via `Assets/_Project/Scripts/Core/SandboxCharacterSwitcher.cs` and `Assets/_Project/Scripts/Combat/PlayerHealth.cs`. Torque and Kestrel share health; do not count the inactive hero. Dead or respawning bots (`EnemyBotController.IsAlive == false`) do not count.
- **World visuals:** each cache gets a big flat colored ring on the ground, a small non-blocking greybox Flux Core prop or beacon, and a large floating **A**, **B**, or **C** label visible from a distance.
  - Ring and label use the team colors above.
  - Show capture progress both in the world (a filling ring or large bar) and on the HUD.
  - Show short status text: **CAPTURING B 60%**, **CONTESTED**, **VANGUARD**, **SYNDICATE**. Color must not be the only cue.
  - Keep visuals readable from the ground and from hover height without blocking the crosshair.

### 3. Scoring & Match End (`Assets/_Project/Scripts/Domination/DominationMatchController.cs` (new))
- Each team scores independently for as long as it holds caches. Holding 1, 2, or 3 caches scores at 1x, 2x, or 3x the base rate. No points while holding zero. Kills do not award match points in this slice.
- A contested cache keeps scoring for its current owner until that owner is neutralized.
- The first team to reach the target score wins. Clamp the displayed score to the target.
- If the optional timer expires first, the higher score wins; equal scores are a **Draw**. If both happen in the same frame, the team reaching the target score wins.
- On match end, freeze scores, captures, timer, player combat, and AI, and show the result screen once.
- Use scaled game time for captures, scoring, and the timer so pausing freezes the whole match. Reset `Time.timeScale` and pause state whenever restarting or switching scenes, and make sure a pending `v1-08` melee hitstop cannot unfreeze a finished match.
- The same rules apply to both teams (symmetric).

### 4. Teams, Existing AI & Respawns
- Add `Assets/_Project/Scripts/Domination/TeamSpawnZone.cs` (new). Create one spawn zone at each end of the arena, facing inward, with **5 spawn points** per team for future 5v5 squads.
- **Player:** Torque and Kestrel are Vanguard (`Assets/_Project/Prefabs/Player_Torque_Greybox.prefab`, `Assets/_Project/Prefabs/Player_Kestrel_Greybox.prefab`). Start at the Vanguard base.
- Reuse the existing respawn flow in `Assets/_Project/Scripts/Combat/PlayerHealth.cs` with a small optional team-spawn override. Wire `heroSpawnPoint` to the Vanguard spawn, and let `DominationMatchController` supply the respawn delay from `DominationConfig`. Keep the 3-second countdown, Robot Mode return, full health, and refilled magazines.
- **AI decision for this slice (simpler option):** keep the existing AI patrol and combat behavior as-is. Full 5v5 squad AI, including bots that travel between and contest caches, comes in `v2-02`.
  - Place only the existing four bots in `Assets/_Project/Scenes/DominationArena.unity` (new): 3 Ground Troopers + 1 Air Skirmisher, using `Assets/_Project/Scripts/Combat/EnemyBotFactory.cs` or `Assets/_Project/Prefabs/EnemyBot_Greybox.prefab`, with `Assets/_Project/Data/Combat/EnemyBotConfig.asset`.
  - Assign these Domination bots to **Syndicate** so they capture a cache when inside it and contest it when the player is also there.
  - Place A empty. Put one Ground Trooper and the Air Skirmisher at **B**, and two Ground Troopers at **C**. Give them custom patrol waypoints inside their cache rings.
  - For this slice only, these bots start and respawn at their assigned patrol locations, as they do today. The Syndicate spawn zone is built and ready for `v2-02`. Do not add pathfinding, objective selection, or allied bots.
- Keep any changes to `Assets/_Project/Scripts/Combat/EnemyBotController.cs` limited to optional Domination overrides (team, spawn data, bounds, end-of-match freeze). Leave `Assets/_Project/Scenes/SandboxArena.unity` behavior unchanged.

### 5. Greybox Arena (`Assets/_Project/Scripts/Editor/DominationArenaBuilder.cs` (new))
- Add a separate editor builder with menu `MetalShift/Build Domination Arena` that creates `Assets/_Project/Scenes/DominationArena.unity` (new), following the pattern of `Assets/_Project/Scripts/Editor/SandboxArenaBuilder.cs`. Optionally add a matching CLI entry point.
- **Layout:** about **100 m × 100 m**, rotationally symmetric for both teams (the existing sandbox is 48 m × 48 m). Suggested positions, with y as ground height:
  - Vanguard base: `(0, z = -42)`; Syndicate base: `(0, z = +42)`.
  - **A:** `(x = -18, z = -22)`, nearer Vanguard.
  - **B:** `(x = 0, z = 0)`, central, with multiple approaches from every lane.
  - **C:** `(x = +18, z = +22)`, nearer Syndicate.
- **Lanes:** three main lanes (left, center, right) plus cross-connections. Keep lanes at least **10 m** wide with wide turns for Torque's car (top speed about 17 m/s). Mark both bases in team colors.
- **Cover:** use existing greybox materials in `Assets/_Project/Art/Materials/`. Place low and high cover along lanes and around each cache, and block direct sightlines between the two bases. Leave each capture ring open enough for several mechs; Torque and Kestrel robots are roughly 4.4–4.8 m tall.
- **Hover-air:** keep open sky above all three caches. Some high cover can reach 5–7 m to give flyers cover. Add optional low platforms (2–3 m) with gentle drivable ramps. Avoid solid roofs over caches.
- **Boundaries & flight:** add perimeter walls that contain ground and air units above the flight ceiling. Keep Kestrel's **11 m soft / 11.5 m hard ceiling** from `Assets/_Project/Data/Characters/Kestrel_FlightConfig.asset`.
  - `Assets/_Project/Scripts/Transform/AirVehicleController.cs` currently clamps Kestrel to `arenaHalfExtent = 22.4 m`, and `EnemyBotController.cs` clamps the Air Skirmisher to `airArenaHalfExtent = 18.5 m`. Add scene-specific overrides (about **48 m** horizontal limit, inset from the new walls) for Domination only. Do not change the shared sandbox values or the vertical flight ceiling, and do not alter Kestrel's flight controls.
- **Wiring:** instantiate the existing player prefabs and keep their exact names `Player_Torque_Greybox` and `Player_Kestrel_Greybox`, which existing scripts look up by name. Reuse the wiring approach in `SandboxArenaBuilder.WireCameraAndPlayer()`: camera, aim assist, `SandboxCharacterSwitcher`, `PlayerHealth`, and existing HUDs. Extracting a small shared helper is fine.
  - Building Domination must **not** call `SandboxArenaBuilder.BuildAll()`, which regenerates shared prefabs and the sandbox scene.
  - Rebuilding Domination must not create duplicates.
- **Sandbox bootstrap isolation:** `Assets/_Project/Scripts/Combat/CombatSandboxBootstrap.cs` auto-creates sandbox objects whenever `Player_Torque_Greybox` exists and no bootstrap is found. It would place the four sandbox bots at old coordinates.
  - Make this bootstrap skip `DominationArena` (identify the scene by name or a reliable marker), and fully wire the new scene instead.
  - Keep its existing behavior when playing `SandboxArena`.
- **Play Mode start scene:** `SandboxArenaBuilder.ConfigurePlayModeStartScene()` forces Editor Play Mode to start in `SandboxArena`. Add `MetalShift/Open Domination Arena` and `MetalShift/Open Sandbox Arena` menu items that open the requested scene and set `EditorSceneManager.playModeStartScene` accordingly, without rebuilding it. Building Domination should likewise open Domination and set Play Mode to start there.

### 6. Domination HUD & MetalShift Rebrand
- Create `Assets/_Project/Scripts/UI/DominationHUD.cs` (new) using the existing uGUI style (see `Assets/_Project/Scripts/UI/CombatStatusHUD.cs`). Show it only in Domination.
  - **Top center:** large team scores, **VANGUARD vs SYNDICATE**, the target score, and the remaining time when the timer is enabled.
  - Below the scores: three large **A / B / C** indicators with owner colors, owner/status labels, and clear fill bars for capture progress. Show **CONTESTED** in yellow when contested.
  - Add simple on-screen or edge direction markers with the cache letter and distance so the player can find A, B, and C.
  - Add a short temporary instruction at match start: **Stand in a Flux Core ring to capture it.**
  - Keep the existing HP bar, KO counter, respawn banner, weapon/ammo HUD, crosshair, and input-device HUD working and unobstructed at 1920×1080.
- **Rebrand:** replace legacy user-facing text with **MetalShift: Ultimate Battle**, **Vanguard**, **Syndicate**, and **Flux Cores**.
  - Change `productName` in `ProjectSettings/ProjectSettings.asset` from `Transformers Ultimate Battle` to `MetalShift: Ultimate Battle`, so the Windows window title is correct. Keep `companyName` as `Popek Games`. Also update the root `README.md` title and add a short Domination section.
  - Set the pause overlay subtitle in `Assets/_Project/Scripts/UI/PauseControlsOverlay.cs` to **MetalShift: Ultimate Battle — Controls**, and show the same title briefly on the Domination HUD at match start.
  - Search scripts, scenes, prefabs, and data for case-insensitive legacy terms, including anything added by `v1-08`. New debug logs and new asset-creation menus should use MetalShift names.
  - These project-setting and `README.md` changes are explicitly allowed exceptions to the usual `Assets/_Project/` scope limit. Commit only the specific lines needed.
- **Optional, leave unchanged by default:** do not rename the GitHub repo, the `TransformersUltimateBattle` namespace/assembly, the existing build menu `Transformers > Build Windows Prototype (.exe)`, `TransformersUltimateBattle.Editor.PrototypeBuildTool.BuildWindowsCLI`, or `Builds/Windows/TransformersUltimateBattle.exe`. Existing internal identifiers may remain. Renaming them later is optional and separate.
- **IP guardrail:** never use *Transformers*, *Autobot*, *Decepticon*, *Cybertron*, *Energon*, or Hasbro faction symbols in new user-facing text, UI, code names, or asset names.

### 7. Match Result Screen & Pause (`Assets/_Project/Scripts/UI/DominationHUD.cs`, `Assets/_Project/Scripts/UI/PauseControlsOverlay.cs`)
- Show a simple result panel when the match ends: **VICTORY!**, **DEFEAT**, or **DRAW**, plus the winning faction and final scores. This is a basic functional panel; full match-flow and menu polish remain in `v2-04`.
- Result buttons: **PLAY AGAIN** (reloads Domination with a fresh match) and **QUIT GAME**. Support Controller (D-Pad / A) and KBM (Arrow keys or WASD / Enter, plus mouse click). Unlock the cursor while the result screen is shown.
- Use a short input delay before accepting result-screen input so a jump or attack cannot immediately restart the match.
- **Pause must keep working** with `Esc` / `Start`: Resume, Reset Arena, Quit Game, and the controls overlay, including the `v1-08` Melee and Swap Weapon entries.
  - `ResetArena()` in `PauseControlsOverlay.cs` currently always loads `SandboxArena`. Change it to reload the **current** arena.
  - Serialize a pause overlay into the new scene or otherwise ensure exactly one overlay exists on first load and after every reload. Its automatic setup only runs for the initial scene load.
  - Keep the pause overlay above the Domination HUD (pause canvas sorting order is currently `220`).
  - While the result screen is visible, pausing must not resume gameplay or steal focus from the result buttons.

### 8. Windows Build (`Assets/_Project/Scripts/Editor/PrototypeBuildTool.cs`, `Assets/_Project/Scripts/Editor/SandboxArenaBuilder.cs`)
- Register both `SandboxArena.unity` and `DominationArena.unity` as enabled scenes in `ProjectSettings/EditorBuildSettings.asset` and `Assets/Settings/Build Profiles/Windows.asset`; the Windows profile overrides the global scene list.
- `SandboxArenaBuilder.ConfigureBuildScenes()` currently rewrites the scene list without Domination. Update it to preserve both arenas, including when `Assets/_Project/Scripts/Editor/SandboxProjectBootstrap.cs` runs on Editor open. Keep `Assets/Scenes/SampleScene.unity` disabled.
- `PrototypeBuildTool` currently builds only `SandboxArena`. Add a separate menu `MetalShift/Build Domination Windows Prototype (.exe)` and CLI method `TransformersUltimateBattle.Editor.PrototypeBuildTool.BuildDominationWindowsCLI`, outputting `Builds/Windows/Domination/MetalShift.exe` with Domination as the first scene. Keep the existing build menu and CLI launching the sandbox.
## Out of Scope
- No 5v5 squad AI behaviors, allied bots, or objective-seeking AI (`v2-02`).
- No PvE Cache Guardians, Trooper Waves, or mid-match boss (`v2-03`).
- No match flow polish, main menus, countdowns, or polished post-match screens (`v2-04`). Only the basic result screen and restart above are included.
- No automated PlayMode tests (`v2-05`).
- No networking or multiplayer.
- No final art or audio.
- No new playable characters, respawn-time scaling near match end, or Kestrel hover-control rework.

## Acceptance Criteria
Claude Code runs in the cloud without Unity. Check C# syntax, serialized field names, asset references, GUIDs, and legacy text by inspection, and report what was checked in the PR. Check off only the items you were able to verify. Leave the Unity compile, Windows build, and playtest items under **Ryan — Unity verification** unchecked for Ryan.

If Unity is unavailable to generate the scene, the builder script must be sufficient to create it. Commit compatible `.meta` files for new scripts and folders where practical, and do not commit hand-written scene data with broken references. State clearly in the PR whether Ryan needs to run `MetalShift > Build Domination Arena` before the first playtest.

**Claude Code — static checks**
- [ ] New and edited C# passes a syntax check; added serialized fields, component names, and asset paths match across scripts and any committed assets.
- [ ] Changes preserve the merged `v1-08` melee, secondary weapons, transform-to-attack cancel, and controls.
- [ ] No new text uses Transformers, Autobot, Decepticon, Cybertron, or Energon; remaining legacy identifiers are only the documented internal ones.
- [ ] The PR lists exact files touched, new/updated ScriptableObject tuning knobs, and playtest steps for Controller and KBM.

**Ryan — Unity verification**
- [ ] Compiles with 0 errors in Unity 6 LTS (`6000.7.1f1`); `MetalShift > Build Domination Arena` creates a complete, correctly wired scene, and rebuilding it creates no duplicates.
- [ ] The Windows Domination build starts directly in `DominationArena`; the existing Windows build still starts in `SandboxArena`.
- [ ] All three caches start neutral. Standing in a ring captures it in Robot, Car, and Air modes, and progress freezes when both teams occupy it.
- [ ] Holding more caches scores faster. A contested owned cache remains with its owner until neutralized, and the other team can then capture it.
- [ ] The match ends at the target score and when the optional timer expires; disabling the timer works. The result screen shows the correct winner and final scores.
- [ ] Player respawns in about 3 seconds at the Vanguard base in Robot Mode with full health and ammo.
- [ ] Torque can drive through all lanes and ramps, and Kestrel can fly across the whole arena, reaching every cache without exceeding the 11 m soft / 11.5 m hard ceiling.
- [ ] Cache rings, labels, and HUD progress are easy to read, and no user-facing legacy branding remains, including the Windows window title.
- [ ] Pause/controls overlay works during a match; Reset Arena and Play Again reload the current arena and fully reset the match.
- [ ] `SandboxArena` still plays as before.

## Ryan Playtest Steps
Open `Assets/_Project/Scenes/DominationArena.unity` through `MetalShift > Open Domination Arena` (run `MetalShift > Build Domination Arena` first if the scene is not present). For a quick full-match test, temporarily lower **Target Score** to 20 in `Assets/_Project/Data/Domination/DominationConfig.asset` before pressing Play, then restore it afterward.

**Controller**
1. Move with the Left Stick into the white **A** ring. Wait there and confirm the ring turns blue and Vanguard starts scoring.
2. Press `Y` / Triangle to switch Torque to Car Mode, drive to **B**, and share the ring with a Syndicate bot. Confirm **CONTESTED** and frozen progress. Defeat the bots, capture B, and confirm the score rises faster.
3. Use D-Pad Right to switch to **Kestrel**, transform to Air Mode, and fly to **C**. Capture it while hovering, then hold `A` / Cross to confirm the flight ceiling.
4. Stand in front of a Syndicate bot without fighting back until it knocks you out; confirm respawn at the Vanguard base after 3 seconds.
5. Press `Start` to check the controls overlay, then choose **Resume**. Finish the match and use D-Pad / `A` to select **PLAY AGAIN**.

**Keyboard & Mouse**
1. Use WASD to capture **A**, and confirm the world ring and HUD progress match.
2. Press `Left Shift` / `E` to drive Torque to **B** and **C**, and check contested, neutralized, and captured states.
3. Press `2` for **Kestrel**, transform, and fly around the arena boundaries at high altitude using `Space`.
4. Press `Esc`, confirm scores and the timer freeze, then choose **RESET ARENA**. Confirm Domination reloads with neutral caches and 0–0 scores.
5. Capture enough caches to win, check the result screen, and restart with the mouse or `Enter`. Optionally set the timer to a few seconds to check a timer ending.
