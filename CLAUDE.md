# MetalShift: Ultimate Battle — Claude Code Guide

## Project Overview
- **Official Title:** MetalShift: Ultimate Battle *(repo folder/name is legacy `transformers-ultimate-battle`; do not rename the repo yet)*
- **Genre:** PC 5v5 third-person transforming-mech shooter with hybrid PvE + PvP Domination (capture & hold Flux Cores).
- **Visual Vibe:** Stylized cel-shaded cartoon look (*Hi-Fi Rush* inspired), serious tall/sleek mecha proportions (not chibi/goofy).
- **Target & Controls:** Windows 64-bit PC, seamless **Controller + Keyboard & Mouse** support. Keep controls family-friendly so a 6-year-old can play comfortably on controller.
- **Engine:** Unity 6 LTS (`6000.7.1f1`), Universal 3D (URP), Unity Input System (`com.unity.inputsystem`).
- **GitHub Repo:** `popek1011-collab/transformers-ultimate-battle` (local on Windows PC: `D:\transformers-ultimate-battle`).

## IP & Naming Guardrails (Required for All New Code/UI/Text)
- **Official Names:** Game: **MetalShift: Ultimate Battle** | Factions: **Vanguard** (heroes) vs **Syndicate** (villains) | Resource/Objectives: **Flux Cores**.
- **Off-Limits Marks:** Never use *Transformers*, *Autobot*, *Decepticon*, *Cybertron*, *Energon*, or Hasbro faction symbols in any new user-facing text, UI, or asset names.

## Core Gameplay Rules (Do Not Break)
- **Free Transformation:** Switching between Robot Mode and Alt-Mode has **0 cooldown and 0 energy cost**, preserves forward momentum, and has **no invincibility frames (i-frames)**.
- **One Alt-Mode per Character:** Each character has Robot Mode + **either** a Ground Vehicle alt-mode **or** an Air (Hover Gunship / VTOL) alt-mode—never both.
- **Power Tradeoff:** Alt-modes can shoot, but are weaker than Robot Mode (Robot Mode has better weapons and accuracy).
- **Combat Feel (War for Cybertron inspired):**
  - Player can run backwards while shooting forward.
  - Camera is slightly top-down over-the-shoulder with smooth wall collision.
  - Air flight is capped (`11m` soft / `11.5m` hard ceiling) and should behave like a hovering VTOL gunship (forward/back/strafe), not a fixed-wing jet.
  - Transform-to-attack cancel: pressing Fire or Melee mid-transform cancels cleanly into the attack.
  - Keep tuning values in ScriptableObject config assets (`Assets/_Project/Data/`) so feel can be tweaked without code edits.

## Repo Layout (`Assets/_Project/`)
- `Scenes/SandboxArena.unity` — main playable test arena
- `Input/PlayerControls.inputactions` — unified Gamepad + KBM Input System asset
- `Prefabs/` — `Player_Torque_Greybox.prefab`, `Player_Kestrel_Greybox.prefab`, `EnemyBot_Greybox.prefab`, `TargetDummy_Greybox.prefab`
- `Data/Characters/` — `Torque_VehicleConfig.asset`, `Kestrel_FlightConfig.asset`
- `Data/Weapons/` — `Weapon_Torque_Robot.asset`, `Weapon_Torque_Vehicle.asset`, `Weapon_Kestrel_Robot.asset`, `Weapon_Kestrel_Air.asset`
- `Data/Combat/` — `EnemyBotConfig.asset`
- `Scripts/Core/` — `PlayerInputRouter.cs`, `ThirdPersonCameraRig.cs`, `ControllerAimAssist.cs`, `SandboxCharacterSwitcher.cs`, `GamePauseState.cs`, `InputDeviceHud.cs`
- `Scripts/Character/` — `BasicLocomotion.cs`
- `Scripts/Combat/` — `WeaponConfig.cs`, `RobotWeaponController.cs`, `PlayerHealth.cs`, `IDamageableTarget.cs`, `TargetDummy.cs`, `EnemyBotController.cs`, `EnemyBotConfig.cs`, `EnemyBotFactory.cs`, `EnemyProjectile.cs`, `CombatSandboxBootstrap.cs`
- `Scripts/Transform/` — `CharacterForm.cs`, `CharacterFormController.cs`, `GroundVehicleController.cs`, `VehicleMovementConfig.cs`, `AirVehicleController.cs`, `AirFlightConfig.cs`, `TransformVisualBlend.cs`
- `Scripts/UI/` — `CrosshairHUD.cs`, `CombatStatusHUD.cs`, `PauseControlsOverlay.cs`
- `Scripts/Editor/` — `PrototypeBuildTool.cs`, `SandboxArenaBuilder.cs`, `SandboxProjectBootstrap.cs`

## Current State (Main Branch)
All 7 Prototype v1 slices are merged on `main`:
1. `v1-01` Sandbox scaffold, third-person camera, dual input
2. `v1-02` Fluid robot shooting & target dummies
3. `v1-03` Instant Robot <-> Car transformation (Torque)
4. `v1-04` Vehicle shooting & power tradeoff
5. `v1-05` Air transformation & flight ceiling (Kestrel)
6. `v1-06` AI combat loop (3 Ground Troopers 84 HP + 1 Air Skirmisher 72 HP; PlayerHealth 120 HP, 4s regen delay, 18 HP/s regen, 3s respawn; HP bar + KO counter)
7. `v1-07` Retuned car physics (`Torque_VehicleConfig.asset`), Pause/Controls overlay (`Esc` / `Start`), and Windows `.exe` build tool

## Build & Workflow Rules
- **Branching:** Always cut a new feature branch from `main` (e.g., `slice/v1-08-melee-and-secondary`) and open a Pull Request—never push directly to `main`.
- **Scope Discipline:** Keep changes strictly under `Assets/_Project/` unless a slice explicitly requires a project setting change. Never commit `Builds/`, `Library/`, or unrelated scene/settings churn.
- **Windows Build Tool:** Unity menu `Transformers > Build Windows Prototype (.exe)` or CLI method `TransformersUltimateBattle.Editor.PrototypeBuildTool.BuildWindowsCLI` -> outputs `Builds/Windows/TransformersUltimateBattle.exe`. *(Note: headless Unity CLI build requires Unity Editor to be closed first.)*
- **Git on Windows PC:** If `git` is not on PATH, use `"C:\Program Files\Git\cmd\git.exe"`.
- **PR Summary:** List exact files touched, new/updated ScriptableObject tuning knobs, and short manual playtest steps for both Controller and KBM.
## Design Docs

- `docs/GDD.md` — full pre-production design: gameplay, controls, art rules, IP guardrails, and design decisions.
- `docs/ROADMAP.md` — completed and planned slices.
- `docs/ROSTER.md` — characters and kits.
- `docs/concept-art/` — approved concept sheets; see `docs/concept-art/README.md` for an index and pending art fixes.

Slice briefs live at the repo root as `vX-YY-brief.md` (for example, `v1-08-brief.md`).
