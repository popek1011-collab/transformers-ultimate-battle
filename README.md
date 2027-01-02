# MetalShift: Ultimate Battle

Prototype v1 combat sandbox for Unity 6 LTS (`6000.7.1f1`, Universal 3D / URP). Target: Windows PC 64-bit.

## Open the project

1. Install Unity Hub and Editor **6000.7.1f1**.
2. Add this folder as a project and open it.
3. Open `Assets/_Project/Scenes/SandboxArena.unity` and press Play.

`SandboxArena` is the startup scene in Build Settings and in the Windows Build Profile. The template `Assets/Scenes/SampleScene.unity` is kept in the project and left unmodified.

If the greybox scene or player prefabs ever need a refresh, use **MetalShift > Rebuild Sandbox Arena**.

## Domination

Capture and hold three Flux Core caches (A, B, C). Vanguard are the heroes, Syndicate are the bots. First to 200 points wins, or whoever is ahead after 8 minutes.

1. Run **MetalShift > Build Domination Arena** once. It creates `Assets/_Project/Scenes/DominationArena.unity` and adds it to the build list if it is missing.
2. Press Play. Pick a hero, a difficulty, and how many enemy bots (1-5) and ally bots (0-4) play. Stand in a Flux Core ring to capture it, in any form.
3. Switch arenas later with **MetalShift > Open Domination Arena** or **Open Sandbox Arena**.

Scoring, timer, capture and respawn values live on `Assets/_Project/Data/Domination/DominationConfig.asset`.
Bot lane jobs (who contests B, holds home, or flanks) live on `Assets/_Project/Data/Domination/Squad/SquadRoleConfig.asset`. Turn on `showRoleLabels` there to see each bot's job above its name.

To export it, use **MetalShift > Build Domination Windows Prototype (.exe)**. The player is written to `Builds/Windows/Domination/MetalShift.exe`.

## Prototype v1 Controls

Use both a gamepad and keyboard/mouse. The corner HUD should show the active character, form, weapon, and input device. It should swap between `Input: Gamepad` and `Input: Keyboard & Mouse` as soon as you use the other device.

Each hero has Robot Mode plus **one** alt-mode:
- **Torque** = Robot <-> Ground Muscle Interceptor Car
- **Kestrel** = Robot <-> Air Recon Jet

| Action | Keyboard / Mouse | Gamepad |
| --- | --- | --- |
| Move | WASD or Arrow keys | Left Stick |
| Aim / Look | Mouse | Right Stick |
| Jump / Jet Altitude | Space (jump / ascend), Left Ctrl or C (descend) | A / Cross (jump / ascend), B / Circle (descend) |
| Fire | Left Click | Right Trigger |
| Reload | R | X / Square |
| Transform (Robot <-> Car/Jet) | Left Shift or E | Y / Triangle |
| Swap Hero (Torque / Kestrel) | 1 / 2 | D-Pad Left / Right |
| Pause / Controls | Esc | Start / Menu |

During play, the bottom-right hint reads `ESC / START: Controls`.

### Controllers

Most gamepads work as soon as they are plugged in. A **Steam Controller** needs one setup step. Until then, Steam treats it as a keyboard and mouse: the left stick sends arrow keys, and other buttons send the wrong keys.

1. In Steam, choose **Games > Add a Non-Steam Game to My Library** and browse to the program you play in:
   - In the Editor: `Unity.exe`, usually in `C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\`.
   - A finished build: `Builds\Windows\Domination\MetalShift.exe`, or `Builds\Windows\TransformersUltimateBattle.exe` for the sandbox.
2. Open its controller settings in Steam and pick a **Gamepad** layout, such as **Gamepad With Joystick Trackpad**.
3. Start it **from Steam** every time. If `Unity.exe` does not open the project, add `-projectPath "D:\transformers-ultimate-battle"` (your own project folder) to its Launch Options in Steam.

To check, move the left stick during play: the corner HUD should read `Input: Gamepad`. If it reads `Input: Keyboard & Mouse`, Steam is still sending keys. The arrow keys also move the hero, so walking works even then, but the other buttons may not.

### Pause & Controls overlay

Press **Esc** or **Start / Menu** to pause. The overlay freezes the arena, unlocks the mouse, and shows a two-column cheat sheet.

- **Resume** returns to the fight and re-locks the cursor.
- **Reset Arena** reloads the arena you are in.
- **Quit Game** closes the standalone player, or stops Play Mode in the Editor.
- Choose with Arrow keys / WASD or D-Pad, confirm with Enter or A / Cross.

## Windows `.exe` export

Ryan and Ben can play the polished sandbox outside Unity:

1. Open the project in Unity **6000.7.1f1**.
2. Confirm **File > Build Profiles** (or Build Settings) has `Assets/_Project/Scenes/SandboxArena.unity` enabled as Scene 0.
3. Use **Transformers > Build Windows Prototype (.exe)**.
4. The player is written to `Builds/Windows/TransformersUltimateBattle.exe`.
5. Launch that `.exe`. The standalone window uses **MetalShift: Ultimate Battle** / **Popek Games** branding, Fullscreen Window, and a 1920x1080 fallback.

Headless batchmode export:

```
Unity.exe -batchmode -nographics -quit -projectPath <project> -executeMethod TransformersUltimateBattle.Editor.PrototypeBuildTool.BuildWindowsCLI
```

`Builds/` is gitignored so compiled binaries stay out of the repo.

## Playtest (Ryan)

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
- In Car Mode, confirm planted, weighty driving: the car stays stuck to the courtyard, steering feels crisp, braking stops cleanly, sideways drift stays minimal, and top speed is still about 17 m/s. Transform momentum should still carry through Robot <-> Car.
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
- Press **Esc** or **Start / Menu**. Confirm the Pause & Controls overlay appears, the fight freezes, the cursor unlocks, and Resume / Reset Arena / Quit Game all work. Confirm the bottom-right `ESC / START: Controls` hint stays out of the way of HP, ammo, and KO.

Torque Robot weapon tuning lives on `Assets/_Project/Data/Weapons/Weapon_Torque_Robot.asset`.
Torque Car weapon tuning lives on `Assets/_Project/Data/Weapons/Weapon_Torque_Vehicle.asset`.
Torque driving tuning lives on `Assets/_Project/Data/Characters/Torque_VehicleConfig.asset`.
Kestrel Marksman Rifle tuning lives on `Assets/_Project/Data/Weapons/Weapon_Kestrel_Robot.asset`.
Kestrel Jet Blaster tuning lives on `Assets/_Project/Data/Weapons/Weapon_Kestrel_Air.asset`.
Kestrel flight tuning lives on `Assets/_Project/Data/Characters/Kestrel_FlightConfig.asset`.
AI combat bot tuning lives on `Assets/_Project/Data/Combat/EnemyBotConfig.asset`.
Player health defaults live on the `PlayerHealth` component in `SandboxArena`.

Multiplayer, hero special abilities, audio, and final art are out of scope for Prototype v1.
