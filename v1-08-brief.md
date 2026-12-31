# Slice v1-08 Brief — Melee, Secondary Weapons & Transform-to-Attack Cancel

**Branch:** `slice/v1-08-melee-and-secondary` (cut from `main`)  
**Engine:** Unity 6 LTS (`6000.7.1f1`, URP) | **Target:** Windows 64-bit PC (Controller + KBM)

## Objective
Add crisp War-for-Cybertron-style close-range combat and weapon swapping to Robot Mode for both playable greybox characters (**Torque** and **Kestrel**):
1. A **secondary weapon** with instant swap.
2. A **pop-out role melee attack** with a generous downward/forward hitbox.
3. **Transform-to-attack cancel** so pressing Fire or Melee during a transform transitions smoothly into attacking without eating the input.

*(Optional toggle—ask Ryan before starting: include Kestrel's Hover Gunship control rework in this slice, or save it for `v1-09`?)*

## In-Scope Requirements

### 1. Input Bindings (`Assets/_Project/Input/PlayerControls.inputactions` + `PlayerInputRouter.cs`)
- **Melee:** Right Stick Click (`R3`) on Gamepad; `F` or `V` on Keyboard.
- **SwapWeapon:** `X` or `D-Pad Up/Down` on Gamepad (check existing bindings in `PlayerControls.inputactions` so nothing collides); `1`/`2`, `Q`, or Mouse Wheel on KBM.
- Update `PauseControlsOverlay.cs` so the Controls overlay lists the new Melee and Swap Weapon bindings.

### 2. Secondary Weapons (Data-Driven via `WeaponConfig`)
Extend `RobotWeaponController.cs` to hold **Primary** + **Secondary** `WeaponConfig` slots in Robot Mode with snappy swap feedback and separate/clean ammo tracking:
- **Torque Secondary:** `Assets/_Project/Data/Weapons/Weapon_Torque_Secondary.asset` — **Heavy Scatter Cannon** (short-range, punchy pellet spread, high close-up damage, slower fire rate).
- **Kestrel Secondary:** `Assets/_Project/Data/Weapons/Weapon_Kestrel_Secondary.asset` — **Burst Sidearm Pistol** (fast 3-round burst, reliable close-to-mid backup when enemies rush her).
- Update `CrosshairHUD.cs` / `CombatStatusHUD.cs` to show the active weapon name/slot and ammo clearly.
- Alt-Mode weapons (`Weapon_Torque_Vehicle.asset`, `Weapon_Kestrel_Air.asset`) remain unchanged and weaker than Robot Mode.

### 3. Pop-Out Role Melee Attack
Create a reusable `MeleeConfig` ScriptableObject (`Assets/_Project/Scripts/Combat/MeleeConfig.cs`) and `RobotMeleeController.cs`:
- **Assets:** `Assets/_Project/Data/Combat/Melee_Torque.asset` (heavy piston slam/arc, wider reach, higher damage, slightly slower recovery) and `Melee_Kestrel.asset` (fast energy-blade slash, quicker recovery).
- **Hitbox & Feel:**
  - Brief lunge/step-in toward aim direction, short active swing window, and a **forgiving forward + downward hitbox** so hitting shorter or slightly lower targets feels reliable for a 6-year-old on controller.
  - Pop-out placeholder melee mesh/VFX arc on the arm during the swing, brief hitstop/flash feedback on `IDamageableTarget` (`TargetDummy` and `EnemyBotController`).
  - Only usable in Robot Mode (pressing Melee in Alt-Mode triggers Transform-to-Attack Cancel into Robot Mode + melee swing).

### 4. Transform-to-Attack Cancel
Update `CharacterFormController.cs` (and weapon/melee controllers):
- Pressing **Primary Fire** or **Melee** while mid-transform (or pressing **Melee** while in Alt-Mode) cleanly cancels/completes into Robot Mode and buffers the attack so it fires/swings immediately without feeling sluggish or dropping input.
- Preserve the **no i-frames** and **0 cooldown / 0 energy cost** rules.

## Out of Scope
- No Domination capture points, Flux Cores, or 5v5 squads yet (saved for `v2-01` / `v2-02`).
- No new playable characters (Fox scout, Clank, Razorwing, Dreadnought come after their Blender models).
- No final cel-shading materials or audio.

## Acceptance Criteria
- [ ] Both Torque and Kestrel can swap smoothly between Primary and Secondary weapons in Robot Mode on Controller and KBM, with HUD updating cleanly.
- [ ] Pressing Melee triggers a punchy pop-out arm melee swing that damages `TargetDummy` and `EnemyBotController` reliably, including slightly below eye level.
- [ ] Pressing Fire or Melee mid-transform (or Melee from Vehicle/Air mode) cancels cleanly into Robot Mode and executes the attack with no stuck states, even when spammed.
- [ ] `PauseControlsOverlay` reflects the new bindings.
- [ ] Compiles with 0 errors in Unity 6 LTS (`6000.7.1f1`) and passes a clean Windows `.exe` build check.
