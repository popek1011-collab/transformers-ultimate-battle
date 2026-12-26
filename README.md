# Transformers Ultimate Battle

Prototype v1 combat sandbox for Unity 6 LTS (`6000.7.1f1`, Universal 3D / URP). Target: Windows PC 64-bit.

## Open the project

1. Install Unity Hub and Editor **6000.7.1f1**.
2. Add this folder as a project and open it.
3. Open `Assets/_Project/Scenes/SandboxArena.unity` and press Play.

`SandboxArena` is the startup scene in Build Settings and in the Windows Build Profile. The template `Assets/Scenes/SampleScene.unity` is kept in the project and left unmodified.

If the greybox scene or player prefabs ever need a refresh, use **Transformers Ultimate Battle > Rebuild Sandbox Arena**.

## Playtest (Ryan)

Use both a gamepad and keyboard/mouse. The corner HUD should show the active character, form, weapon, and input device. It should swap between `Input: Gamepad` and `Input: Keyboard & Mouse` as soon as you use the other device.

Each hero has Robot Mode plus **one** alt-mode:
- **Torque** = Robot <-> Ground Muscle Interceptor Car
- **Kestrel** = Robot <-> Air Recon Jet

| Action | Gamepad | Keyboard / Mouse |
| --- | --- | --- |
| Move | Left Stick | WASD |
| Look | Right Stick | Mouse delta |
| Jump / Ascend (Air) | A / Cross | Space |
| Descend (Air) | B / Circle | Left Ctrl or C |
| Primary Fire | Right Trigger | Left Click |
| Reload | X / Square (West) | R |
| Transform | Y / Triangle | Left Shift or E |
| Switch Torque | D-Pad Left | 1 |
| Switch Kestrel | D-Pad Right | 2 |
| Ability 1 (stub) | RB | Q |
| Ability 2 (stub) | LB | F |

Checklist:

- Walk the courtyard, low cover, high cover, both raised platforms, and the boundary walls.
- Confirm the over-the-shoulder camera follows smoothly and pulls in when a wall is behind the hero.
- Confirm Robot Mode sits high and pitched down so the torso/shoulders do not block close, mid-range, or elevated targets.
- Confirm Torque Car Mode uses an even higher chase camera so the courtyard stays readable while driving fast.
- Jump and land with a heavy, snappy arc: hold Jump to clear both raised platforms, tap Jump for a short hop, and confirm there is no leftover slide after releasing move.
- Confirm Robot Mode faces camera aim: `W` / Left Stick up runs forward, `S` / Left Stick down backpedals, and `A`/`D` / Left Stick left-right strafes, all while the right-arm muzzle stays pointed at the reticle.
- Hold Primary Fire in Torque Robot Mode and confirm instant shot response, muzzle flash, glowing tracers, camera kick, and that tracers converge on the center crosshair.
- Watch the Robot crosshair stay tight and bright, bloom while firing, and recover when you stop. Confirm the hitmarker flashes on dummy and AI bot hits and a distinct flash on elimination.
- Empty the magazine or press Reload and confirm the ammo readout shows `RELOADING`, then a full magazine.
- Shoot the remaining Target Dummies on the courtyard. Confirm world-space health bars, hit flash, punch scale, break at 0 HP, and respawn after 3 seconds.
- Confirm 3 purple/slate Ground Troopers patrol the far/mid courtyard, strafe near cover, turn toward you when they see you, telegraph, then fire short bursts of glowing magenta/crimson bolts at about 28 m/s.
- Confirm 1 Hovering Air Skirmisher cruises at about 5–8 m so both Kestrel in Jet Mode and Torque from the ground can fight it.
- Confirm AI bots show world-space HP bars, hit flash, punch, break pop at 0 HP, and respawn after 5 seconds. `KO: 0` at top-right should increment on each bot elimination.
- Confirm the bottom-left Player HP bar starts at `120 / 120`. Taking fire should flash a red screen-edge vignette.
- Stop taking damage and confirm health regenerates after 4 seconds at 18 HP/sec.
- Let a bot knock you out in Robot, Car, and Air Mode. Confirm input/weapons disable, `RESPAWNING IN 3...` appears, then you return in Robot Mode at the Hero Spawn with full HP and full magazines.
- Swap Torque <-> Kestrel with `1` / `2` and confirm health stays shared.
- On Gamepad only, sweep the reticle across a dummy or AI bot and confirm light aim slowdown / magnetism. Switch to Keyboard & Mouse and confirm assist turns off.
- Press Transform (`Left Shift` / `E` or `Y` / `Triangle`) as Torque and confirm an instant Robot <-> Car swap with a short part-shift animation, spark burst, and FOV punch. HUD should read `Form: Vehicle` and `CAR BLASTERS` in car mode.
- In Car Mode, confirm faster arcade driving, camera-guided steering, body lean, and wall sliding.
- In Car Mode, hold Primary Fire and confirm twin hood blasters alternate left/right, thinner amber tracers converge on the crosshair, and camera kick stays gentle enough to keep driving smooth.
- Confirm Car Mode fire is weaker and looser than Torque Robot Mode.
- Transform mid-fire and mid-reload. Confirm shooting never jams, reload never sticks, and the new form can fire immediately if that form still has ammo.
- Mash Transform 10+ times and confirm Torque never falls through the floor, loses input, or corrupts facing.
- Press `2` / D-Pad Right to swap to Kestrel. HUD should read `Character: Kestrel (Air)`. Press `1` / D-Pad Left to return to Torque.
- As Kestrel, confirm the slimmer cyan/white marksman robot and `MARKSMAN RIFLE` label. Three solid hits should break a 60 HP dummy.
- Transform Kestrel to the Recon Jet on the ground, mid-jump, or later mid-flight. Confirm wing-fold choreography, cyan thruster burst, and FOV punch toward ~74°.
- Fly with Left Stick / WASD toward the camera aim: look up and push forward to climb, look down to dive. Use Space / A to ascend and Left Ctrl, C, or B to descend. Neutral stick should hover instead of stalling into the floor.
- Confirm the jet is clearly faster than Robot Mode, banks when steering, stays inside the courtyard, respects the ~11 m combat ceiling, and never clips through the ground.
- In Air Mode, confirm `JET BLASTERS`, a wider amber reticle, alternating wingtip shots, and weaker/looser fire than the Marksman Rifle.
- Transform Jet -> Robot mid-air and confirm Kestrel drops with gravity into grounded Robot Mode.
- Mash Transform 10+ times mid-air and near the ground. Confirm colliders stay valid and input never locks.
- Swap characters while flying. Confirm the incoming hero appears safely grounded and the camera keeps its look direction.
- Hot-swap controller and keyboard/mouse and confirm the HUD label updates.
- Esc unlocks the mouse cursor; click the Game view to lock it again.

Torque Robot weapon tuning lives on `Assets/_Project/Data/Weapons/Weapon_Torque_Robot.asset`.
Torque Car weapon tuning lives on `Assets/_Project/Data/Weapons/Weapon_Torque_Vehicle.asset`.
Torque driving tuning lives on `Assets/_Project/Data/Characters/Torque_VehicleConfig.asset`.
Kestrel Marksman Rifle tuning lives on `Assets/_Project/Data/Weapons/Weapon_Kestrel_Robot.asset`.
Kestrel Jet Blaster tuning lives on `Assets/_Project/Data/Weapons/Weapon_Kestrel_Air.asset`.
Kestrel flight tuning lives on `Assets/_Project/Data/Characters/Kestrel_FlightConfig.asset`.
AI combat bot tuning lives on `Assets/_Project/Data/Combat/EnemyBotConfig.asset`.
Player health defaults live on the `PlayerHealth` component in `SandboxArena`.

Domination mode, Energon caches, multiplayer, hero special abilities, audio, and final art are out of scope for this slice.
