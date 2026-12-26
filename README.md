# Transformers Ultimate Battle

Prototype v1 combat sandbox for Unity 6 LTS (`6000.7.1f1`, Universal 3D / URP). Target: Windows PC 64-bit.

## Open the project

1. Install Unity Hub and Editor **6000.7.1f1**.
2. Add this folder as a project and open it.
3. Open `Assets/_Project/Scenes/SandboxArena.unity` and press Play.

`SandboxArena` is the startup scene in Build Settings and in the Windows Build Profile. The template `Assets/Scenes/SampleScene.unity` is kept in the project and left unmodified.

If the greybox scene or Torque prefab ever need a refresh, use **Transformers Ultimate Battle > Rebuild Sandbox Arena**.

## Playtest (Ryan)

Use both a gamepad and keyboard/mouse. The corner HUD should swap between `Input: Gamepad` and `Input: Keyboard & Mouse` as soon as you use the other device, and it should also show `Form: Robot` or `Form: Vehicle`.

| Action | Gamepad | Keyboard / Mouse |
| --- | --- | --- |
| Move | Left Stick | WASD |
| Look | Right Stick | Mouse delta |
| Jump | A / Cross | Space |
| Primary Fire | Right Trigger | Left Click |
| Reload | X / Square (West) | R |
| Transform | Y / Triangle | Left Shift or E |
| Ability 1 (stub) | RB | Q |
| Ability 2 (stub) | LB | F |

Checklist:

- Walk the courtyard, low cover, high cover, both raised platforms, and the boundary walls.
- Confirm the over-the-shoulder camera follows smoothly and pulls in when a wall is behind Torque.
- Confirm Robot Mode sits high and pitched down so Torque's torso/shoulders do not block close, mid-range, or elevated Target Dummies. Look up to aim at the high-platform dummy and down at close dummies.
- Confirm Car Mode uses an even higher chase camera so the courtyard stays readable while driving fast.
- Jump and land with a heavy, snappy arc: hold Jump to clear both raised platforms, tap Jump for a short hop, and confirm there is no leftover slide after releasing move.
- Confirm Torque faces camera aim: `W` / Left Stick up runs forward, `S` / Left Stick down backpedals, and `A`/`D` / Left Stick left-right strafes, all while the right-arm muzzle stays pointed at the reticle.
- Hold Primary Fire and confirm instant shot response, muzzle flash, glowing tracers, camera kick, and that tracers converge on the center crosshair.
- Watch the crosshair bloom while firing and recover when you stop. Confirm the hitmarker flashes on dummy hits and a distinct flash on elimination.
- Empty the magazine or press Reload and confirm the ammo readout shows `RELOADING`, then a full magazine.
- Shoot the 4 stationary dummies and 2 strafing dummies. Confirm world-space health bars, hit flash, punch scale, break at 0 HP, and respawn after 3 seconds.
- On Gamepad only, sweep the reticle across a dummy and confirm light aim slowdown / magnetism. Switch to Keyboard & Mouse and confirm assist turns off.
- Press Transform (`Left Shift` / `E` or `Y` / `Triangle`) and confirm an instant Robot <-> Car swap with a short part-shift animation, spark burst, and FOV punch. HUD should read `Form: Vehicle` in car mode.
- In Car Mode, confirm faster arcade driving, camera-guided steering, body lean, wall sliding, and that Primary Fire / crosshair are dimmed. Transforming back restores Robot shooting immediately.
- Transform mid-sprint and at full car speed. Confirm momentum carries across the swap instead of a dead stop.
- Mash Transform 10+ times and confirm Torque never falls through the floor, loses input, or corrupts facing.
- Hot-swap controller and keyboard/mouse and confirm the HUD label updates.
- Esc unlocks the mouse cursor; click the Game view to lock it again.

Weapon tuning lives on `Assets/_Project/Data/Weapons/Weapon_Torque_Robot.asset`.
Vehicle tuning lives on `Assets/_Project/Data/Characters/Torque_VehicleConfig.asset`.

Car Mode shooting, air/flight mode, special hero abilities, audio, and final art are out of scope for this slice.
