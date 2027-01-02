# MetalShift: Ultimate Battle — Kid-Friendly Camera (Robot, Car and Air)

Research and implementation notes for Ryan and Claude Code. Goal, in Ryan's words: make the camera "much better for kids", with faster auto-centering, a wider stick dead zone and general forgiveness, in **every mode** (robot, car and air/VTOL hover) and for **all 10 roster characters**.

**Labels:** **[R]** = a fact from a linked source; **[C]** = current value read from branch `slice/v2-08-roster-select`; **[J]** = design judgment or playtest starting point with no source behind it. Sources describe how other games behave. They do not set our numbers, so every proposed value is **[J]** unless marked otherwise.

## Short summary

1. **Car and air chase cameras** in other games swing back behind the vehicle after a short pause with no look input (about 0.5 s is a common suggestion), cancel the moment the player looks again, and can be turned off or tuned by the player. [R1–R5]
2. **Robot mode is different.** Our robot faces the camera's yaw so it can strafe and backpedal while shooting forward [C]. A "lazy" camera that swings behind the direction of movement, which suits platformers like LEGO Worlds [R6], would turn the robot and drag the aim with it. For robot mode the forgiving pieces are a wider look dead zone, a gentler response curve, slightly lower sensitivity, pitch easing back to the default top-down angle, stronger aim assist, and a manual "center camera" button. Automatic yaw recentering in robot mode should be off, or at most very slow and only while moving forward without firing. [J]
3. **Steering is camera-relative in every mode** [C]. Turning the camera also turns where "forward" on the stick points. So auto-centering must only run while the stick is pushed mostly forward, must never run while aiming or firing, and must follow the direction the vehicle is **moving**, not where its nose points, so automatic drifts don't whip the view. [R9] [C]
4. **Today's recenter is off and slow.** It is off by default, waits 1.5 s, turns at 60°/s, only works while holding forward above 20% speed, stops while firing, and never runs in robot mode. [C]
5. **One global setting should drive everything.** All 10 characters reuse runtime copies of Torque's vehicle config or Kestrel's flight config [C], so a single global camera-assist asset reaches every character without touching driving or flight tuning.

## What the code does today [C]

| Area | Current behavior |
|---|---|
| `ThirdPersonCameraRig.TickRecenter` | Runs only when `TryGetDriveCamera` succeeds, which is only in ground or air alt-mode, so **robot mode never recenters**. It recenters only if `drive.recenter` is true, the gamepad is active, the player is not firing, `Look` magnitude is under 0.05, the idle timer has passed `recenterDelay`, `Move.y > 0.3` and `speed01 > 0.2`. It turns yaw toward `Atan2(velocity.x, velocity.z)` with `MoveTowardsAngle` at `recenterSpeed` (constant speed, no ease-in). Any look input resets the timer. |
| `CameraRecenterSettings` (`TransformFeelSettings.cs`) | `enabled = false`, `delay = 1.5`, `degreesPerSecond = 60`. |
| `CharacterFormController.TryGetDriveCamera` (~lines 517–551) | Ground: `state.recenter = vehicleConfig.kidAssist`, then OR `cameraRecenter.enabled`. Air: only `cameraRecenter.enabled`. **Air has no kidAssist link.** |
| `VehicleMovementConfig.kidAssist` | Off by default. It also turns on the ledge guard and trims top speed (`kidAssistSpeedScale` 0.85), so it is a **driving** assist, not just a camera switch. |
| Assets | `Torque_VehicleConfig`: `kidAssist: 0`, recenter off, 1.5 s, 60°/s. `Kestrel_FlightConfig`: recenter off, 1.5 s, 60°/s. These are the only two movement configs in `Data/Characters`. |
| All 10 characters | `CharacterFormController.ApplyRoster` makes a runtime copy of the hero's vehicle or flight config for most roster characters and changes only size and alt speed. Characters with `keepHeroTuning` (Torque, Kestrel) use the originals. Either way the camera fields come from `Torque_VehicleConfig` or `Kestrel_FlightConfig`. |
| Look input | `PlayerControls.inputactions`: Look on `<Gamepad>/rightStick` has `stickDeadzone(min=0.15,max=0.925)`, which is radial. Move on the left stick has the same, and arrow keys are already bound to Move. `PlayerInputRouter.Look` returns the processed value. There is no look response curve; `gamepadSensitivity = 140`°/s. |
| Move dead zones | `BasicLocomotion.moveDeadzone` 0.12, vehicle and air `moveDeadzone` 0.12 with `stickExponent` 1.3, applied on top of the 0.15 input dead zone. |
| Aim assist | `ControllerAimAssist`: gamepad only, works in all forms. Slowdown radius 1.15 m, look scale 0.58 (lighter in alt-modes), magnetism 28°/s (×0.55 in alt-modes), max distance 70 m. Magnetism pulls **every frame a target is under the crosshair, even with the look stick idle**, so it can fight recentering. |
| Facing | Robot: faces camera yaw (`faceCameraForward`). Air: turns to camera forward (`yawTurnSpeed`). Car: camera-relative steering. |
| Collision | Sphere-cast pullback, skips the hero and other team units, fades `CameraSeeThrough` roofs. |
| Buttons | Y/Triangle = Transform, R3 = Melee, X = Reload. No spare face button for "center camera". |

## Findings by topic

### 1. Auto-centering on vehicles
- Chase cameras commonly wait after the last look input, then ease back behind the vehicle. Cinemachine exposes this as **Wait** ("seconds after the last user input before beginning the recentering") and **Time** ("time it takes for the recentering to complete"), and can recenter behind the parent or tracking target [R3]. A Unity forum racer prototype calls a wait "the perfect solution" for jittery vehicles because instant following forces fast look-arounds [R1]. An Unreal tutorial covers re-centering a vehicle camera after free-look [R2].
- **Player control:** Sea of Thieves lets players turn auto camera centering on or off and adjust both the delay before it starts and its speed [R5]. Xbox XAG 117 asks games to let players adjust camera sensitivity and **disable automatic camera movement** such as auto-centering [R5]. GTA 6 exposes driving camera "Follow Delay" and "Follow Speed" [R4].
- **Drifts:** behind-car chase cameras should rotate behind the **velocity vector**, not the chassis nose, and keep camera yaw under about **90–135°/s** in normal cornering, "so a 360° spin leaves the world steady" [R9]. This matters for us because drifts start automatically on hard turns [C].

### 2. On-foot (robot) camera for kids and casual players
- **LEGO Worlds** describes its chase camera as one that "literally chases the player's avatar", so "you can see your avatar and where you're going 90% of the time… without the player having to make any adjustments". It also pans rather than tracking alongside when the player moves across the screen, which reduces camera movement and helps with motion sickness [R6]. That works because the character faces where it walks.
- **Manual recenter buttons are common:** Splatoon resets the camera behind the player with **Y** [R10]. Astro Bot's Camera Assist lets players recenter with the otherwise unused **O** button, or hold it to move the camera with the left stick [R11].
- **Our constraint:** the robot faces camera yaw [C], so "behind the robot" is always where the camera already is. Recentering has to aim at something else, such as the movement direction, and doing that rotates the robot and the aim. In a shooter/melee game where aiming matters (references: Smite, Deadlock, Call of Duty), that is risky for kids who are lining up a shot. [J]
- **Pitch is the safe axis in robot mode.** Easing pitch back to `defaultPitch` (22°, top-down) when the look stick is idle restores the intended view without turning the robot. [J]

### 3. Dead zones and response curves
- Unity's Input System default stick dead zone minimum is **0.125**, and dead zones re-normalize the remaining range [R12]. The `StickDeadzone` processor works on the vector's magnitude, so it is **radial** [R13]. Our Look binding already uses a radial 0.15 [C].
- **Radial vs axial:** radial dead zones keep small diagonal inputs, which suits aiming. Axial ("square") dead zones only hide drift on the axis that drifts [R14].
- **Bigger dead zones hide drift but respond later.** Sea of Thieves explains that a larger look dead zone means pushing further before the view moves, and that a small one can let stick drift move the camera by itself [R15]. A large dead zone also delays aim assist, which only starts once input passes the dead zone [R16]. Fortnite competitive presets use 5–8% dead zones [R17]. Rocket League pros use about 0.05–0.08 (from earlier research). **No source gives a kid-specific dead zone**, so the wider kid value below is [J].
- **Response curve:** Sea of Thieves says a curve of 1 is linear, and a curve of 2 makes aiming slower near the center and faster near the edge, which helps small adjustments [R15]. Fortnite offers Linear and Exponential look curves and a "Look Dampening Time" [R17].

### 4. Aim assist on controllers
- Common parts: **slowdown** (lower look sensitivity near a target), **rotational aim assist** (tracks a moving enemy, only while the stick is moving) and **magnetism** (a gentle pull toward the target's center) [R16]. Halo's magnetism lowers turning speed near an enemy and slightly follows a moving one. Its auto-aim (bullet magnetism) bends shots toward a nearby enemy [R18].
- Ratchet & Clank: Rift Apart offers aim assist levels: Default ("adjusts the camera speed and reticle to help keep the target in the center"), Strong, Auto Aim ("turns the camera towards the nearest enemy when firing") and Lock On [R19].
- The Game Accessibility Guidelines list "assist modes such as auto-aim and assisted steering" [R20].
- We already have slowdown plus magnetism, gamepad only [C]. For kids, strengthen those rather than adding lock-on or auto-aim in v1. [J]

### 5. Camera collision and occlusion
- LEGO Worlds: the camera must "never clip through objects", and it scans only the space between camera and player. It warns that avoidance must not judder in narrow spaces [R6]. Haigh-Hutchinson's camera principles: let players control the camera but don't require it, limit camera rotation speed, and keep motion smooth [R7]. Our rig already pulls in on walls and fades roofs [C]. Keep that.

### 6. Sensitivity and accessibility
- XAG 107: let players adjust analog stick sensitivity, by at least 50% of the default [R21]. XAG 117: allow turning off automatic camera movement, and reduce or disable shake [R5].

## Recommended spec

All values are **[J]** playtest starting points unless marked. "Default" means the normal controller experience. "Kid Assist" means the global kid preset is on. **Mouse/keyboard never gets automatic camera movement in any column.**

| Setting | Robot Default | Robot Kid Assist | Car Default | Car Kid Assist | Air Default | Air Kid Assist |
|---|---|---|---|---|---|---|
| Auto yaw recenter (controller) | Off | Off (later: optional, very slow) | On | On | On | On |
| Recenter delay after look stick goes idle | – | – | 0.6 s | 0.3 s | 0.6 s | 0.3 s |
| Recenter speed (max) | – | – | 120°/s | 150°/s | 100°/s | 130°/s |
| Easing | – | – | Ease in over ~0.25 s, ease out near target | Same | Same | Same |
| Recenter target | – | – | Smoothed velocity direction while moving forward | Same | Smoothed velocity direction while moving forward | Same |
| Forward gate | – | – | `Move.y > 0.3` (keep) | `Move.y > 0.2` | `Move.y > 0.3` | `Move.y > 0.2` |
| Minimum speed | – | – | `speed01 > 0.15` | `speed01 > 0.1` | `speed01 > 0.15` | `speed01 > 0.1` |
| Reversing | – | – | Never swing to face backward | Same | Same | Same |
| While firing | – | – | Pause timer, no turning | Same | Same | Same |
| While aim assist has a target | – | – | Pause | Pause | Pause | Pause |
| Pitch returns to default | Off | On, after 1.0 s idle, ~30°/s | Off | Off (keep vehicle pitch bias) | Off | Off |
| Look dead zone (radial, effective) | 0.15 [C] | 0.25 | 0.15 [C] | 0.25 | 0.15 [C] | 0.25 |
| Look response curve exponent | 1.0 (linear) [C] | 1.6 | 1.0 | 1.6 | 1.0 | 1.6 |
| Look sensitivity | 140°/s [C] | 115°/s | 140°/s | 115°/s | 140°/s | 115°/s |
| Aim assist | Current slowdown 0.58, magnetism 28°/s [C] | Slowdown 0.45, magnetism 40°/s, radius ×1.25 | Current, lighter in alt-mode [C] | Slowdown 0.5, magnetism ×1.3 | Same as car | Same as car |
| Manual center camera | Later (needs a free button or combo) | Later | Later | Later | Later | Later |
| Camera shake | Current | Optional reduce later | Current | Later | Current | Later |

Why these choices:
- **Car and air recenter on by default for controllers** because Ryan asked for a more forgiving camera for everyone, not only with a hidden switch. It stays off for mouse, and a global toggle can turn it off (XAG 117 [R5]).
- **Air is a little slower** than car because the hover craft faces the camera and can strafe, so sudden swings feel worse. [J]
- **Kid dead zone 0.25** sits above the current 0.15 and Unity's 0.125 default [R12][C]. It is a judgment call, and it trades off against aim assist starting later [R16].

## Implementation notes (mapped to current files)

**1. One global setting: `CameraAssistConfig` (new ScriptableObject)**
- Create `Assets/_Project/Resources/MetalShift/CameraAssistConfig.asset` next to `MatchFlowConfig.asset`, loaded with `Resources.Load`. It holds a master `autoRecenter` toggle, a `kidAssist` toggle, and per-form blocks (Robot, Ground, Air) with default and kid values for delay, speed, gates, pitch return, look dead zone, curve, sensitivity and aim assist scale.
- Why global: roster characters use runtime copies of Torque's or Kestrel's config [C], and robot mode has no movement config with camera fields. One asset covers all 10 characters and all 3 forms. Leave `VehicleMovementConfig.kidAssist`, driving values and flight values untouched.
- Keep the existing per-config `cameraRecenter` fields working as an extra "force on" for backward compatibility, or ignore them. Say which in the PR.

**2. `ThirdPersonCameraRig.cs`**
- Move recentering out of the alt-mode-only path. Call a shared `TickRecenter` for robot mode too, but with robot yaw recenter off per the spec.
- Replace the idle test `input.Look.sqrMagnitude < 0.0025f` with "look stick inside the effective dead zone", so a wider kid dead zone also counts as idle.
- Gate on `input.IsGamepadActive && !input.LookIsPointerDelta` so mouse players never get auto camera.
- Follow a **smoothed** velocity direction (for example `Vector3.SmoothDamp` on the planar velocity, ~0.15 s) and skip when the velocity points backward relative to the body (`Vector3.Dot(velocity, body.forward) < 0`).
- Ease the turn: ramp the allowed speed from 0 to max over ~0.25 s and slow down as the angle gets small, instead of constant `MoveTowardsAngle`. Clamp to the per-form max speed (≤135°/s) [R9].
- Pause, don't reset, the idle timer while firing or while `aimAssist.HasTarget`.
- Add robot pitch return toward `defaultPitch` when Kid Assist is on and the look stick is idle.
- Keep the transform behavior: yaw and pitch are preserved across forms today. Don't add cuts.

**3. `PlayerInputRouter.cs` (look shaping)**
- Apply the extra look dead zone, curve and sensitivity scale to **gamepad look only**, after reading `lookAction`. Because the binding already applies a radial 0.15 and re-normalizes [R12], a second dead zone on the processed value is not the same number. Either compute the effective threshold from the raw stick (`Gamepad.current.rightStick.ReadUnprocessedValue()`) or convert: processed threshold = (0.25 − 0.15) / (0.925 − 0.15) ≈ 0.13. Document which one is used.
- Do not change the Move dead zones or the driving stick shaping.

**4. `ControllerAimAssist.cs`**
- Multiply slowdown, magnetism and radius by Kid Assist scales from the global asset. Keep it gamepad only.

**5. `CharacterFormController.TryGetDriveCamera`**
- Stop deciding `recenter` from `vehicleConfig.kidAssist`. Report form, smoothed velocity and speed, and let the rig read the global asset. Add a flag for moving backward if needed.

**6. Later: settings menu**
- Put Kid Assist, auto-center on/off, delay, speed and look sensitivity in a pause or select menu, like Sea of Thieves [R5]. Save with `PlayerPrefs`.

## Risks
- **Steering feedback loop:** steering is camera-relative, so recentering while the stick is held sideways keeps turning the vehicle. Keep the forward gate. [C]
- **Aim fight:** magnetism moves yaw even when idle [C], so pause recentering while a target is under the crosshair.
- **Robot aim drag:** yaw recentering in robot mode turns the robot. Keep it off in v1.
- **Drift whip:** following the nose during automatic drifts swings the camera. Follow smoothed velocity [R9].
- **Reverse flip:** following velocity while reversing turns the camera around. Skip when moving backward.
- **Dead zone stacking:** the input asset, code and movement dead zones stack. Test the real stick feel.
- **Steam Controller:** it must run as a gamepad (launched from Steam with a Gamepad layout). In desktop mode it sends keys, and `IsGamepadActive` stays false, so no auto camera.
- **Motion sickness:** faster camera turns can bother some players. Keep the off switch [R5].

## Test steps (Ryan, controller, then mouse)
1. Pick each of the 10 characters in turn. In car or air mode, look sideways with the right stick, let go, and drive forward. The camera should swing back behind the direction of travel after about 0.6 s (0.3 s with Kid Assist).
2. Drift hard. The camera should stay steady, not whip around with the nose.
3. Reverse. The camera should not swing to face backward.
4. Hold fire while looking sideways. The camera should not recenter until you stop firing.
5. Strafe sideways in robot mode. The camera and aim should not turn by themselves. With Kid Assist, tilt the camera up, let go, and the pitch should ease back to the top-down angle.
6. Rest your thumb lightly on the right stick. With Kid Assist the view should not creep.
7. Aim near a bot with Kid Assist. It should feel easier to stay on target.
8. Repeat 1–5 with mouse and keyboard. The camera should never move by itself.
9. Transform back and forth. No camera cuts or jumps.

## Later ideas
- Settings menu with the toggles above, saved per player.
- Manual "center camera" (for example a D-pad or stick-click combo, since Y and R3 are taken).
- Optional slow robot yaw recenter while moving forward and not firing.
- Lock-on or auto-aim as a separate Kid Assist option (Rift Apart style [R19]).
- Reduced camera shake option [R5].

## Sources
- R1. Unity Discussions, Cinemachine recenter wait time: https://discussions.unity.com/t/recenter-to-target-heading-wait-time-seems-to-only-work-once/868840
- R2. Unreal forum, re-center vehicle camera after free-looking: https://forums.unrealengine.com/t/tutorial-re-center-vehicle-camera-after-free-looking/2368877
- R3. Unity Cinemachine Orbital Follow, Recentering Wait/Time: https://docs.unity3d.com/Packages/com.unity.cinemachine@6.6/manual/CinemachineOrbitalFollow.html
- R4. GTA 6 camera follow speed and delay: https://www.gta6maxxing.com/content/gta-6-camera-follow-speed-and-delay
- R5. Xbox XAG 117 (Sea of Thieves auto-centering toggle, delay and speed): https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/117
- R6. LEGO Worlds camera dev diary: https://steamcommunity.com/app/332310/discussions/0/535150948600674729
- R7. Haigh-Hutchinson, Fundamentals of Real-Time Camera Design (GDC): https://media.gdcvault.com/gdc05/slides/GD_Haigh-Hutchinson_FundamentalsReal-TimeCameraDesign.pdf
- R9. Top-down racing camera research, velocity-based chase and 90–135°/s clamp: https://github.com/bramp/game-design-research/blob/main/topics/top-down-racing/chapters/23_camera_systems_screen_edge_and_track_readability.md
- R10. Splatoon 3 controls, Y resets camera: https://strategywiki.org/wiki/Splatoon_3/Controls and https://damians-eng.github.io/Splatoon-Motion-Controls-Explained/
- R11. Astro Bot accessibility review, Camera Assist: https://access-ability.uk/2024/09/05/astro-bot-accessibility-review/
- R12. Unity Input System defaultDeadzoneMin 0.125: https://docs.unity.com/en-us/com.unity.inputsystem/7.1.0/script-reference/unityengine/inputsystem/inputsettings/defaultdeadzonemin
- R13. Unity Input System Processors, StickDeadzone: https://docs.unity3d.com/Packages/com.unity.inputsystem@1.12/manual/Processors.html
- R14. Radial vs axial dead zone: https://gpadtester.net/radial-vs-axial-deadzone/
- R15. Sea of Thieves controller dead zone and response curve: https://rare.zendesk.com/hc/en-gb/articles/360033857474-Advanced-Controller-Configuration
- R16. GPADLAB, aim assist types and dead zone gate: https://gpadlab.com/learn/glossary/aim-assist
- R17. Fortnite controller settings, dead zones and curves: https://mgn.gg/fortnite/controller-settings-deadzones-and-aim-assist
- R18. Halo aim assist: https://www.halopedia.org/Aim_assist
- R19. Ratchet & Clank: Rift Apart accessibility options: https://www.playstationlifestyle.net/2021/05/20/ratchet-clank-rift-apart-accessibility-options
- R20. Game Accessibility Guidelines: https://gameaccessibilityguidelines.com/full-list/
- R21. Xbox XAG 107, input sensitivity: https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/107
