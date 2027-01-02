# Design: tank turret controls for Mossback and Dreadnought (Jan 2, 2027)

**Status: proposal for Ryan's review.** Starting numbers are design judgment for playtest, not measured.

## Problem
In the Jan 2 playtest, tank-mode turning "did not feel right", and Ryan pointed out that "we have to consider the moving head" (the turret). He asked us to look at World of Tanks for good tank feel.

Why it feels wrong today (PR #33, commit c65f4b2f):
- The tank alt-mode drives like a car. The move stick is camera-relative, and the whole hull turns toward where the stick points. When nearly stopped it pivots in place at 70°/s and only drives off once the nose is within 20° of the stick (`pivotDriveAngle`). So pushing sideways makes the tank spin before it moves.
- The turret is welded to the hull in play. The model has a separate `Turret` part, but nothing rotates it. Aiming and driving are the same rotation, so turning to drive also swings the gun.
- On a controller, the ground camera turns itself back behind the direction of travel (`CameraAssistConfig.ground`, `recenterYaw: 1`). Because steering follows the camera, that also bends the tank's path and drags the aim.

## Direction (proposed to Ryan on the Jan 2 call)
Split the hull and the turret. The turret always follows the aim, so the tank never has to face its target.

## References
- **World of Tanks, Controls and Firing guide** (Wargaming, Steam news): https://store.steampowered.com/news/app/1407200/view/3076497926550504711
  - W/A/S/D drive the hull. The mouse aims the gun. Most guns sit on a turret that turns 360°, so you can aim anywhere without moving the hull.
  - Two markers: the reticle stays in the screen center and shows where the camera looks. The aiming circle with the Gun Marker shows where the gun actually points, and it follows the reticle with a delay because the gun can't move instantly. A shot goes where the Gun Marker is.
- **World of Tanks turret stats:** https://worldoftanks.fandom.com/wiki/Turret and https://worldoftanks.com/tankopedia/A67_T57_58/ . Traverse speed is listed in deg/s; the T57 Heavy shows about 30–36°/s. That's realistic and slow, so an arcade, kid-friendly game should be much faster.
- **Halo Scorpion controls discussion:** https://www.reddit.com/r/halo/comments/16omq6y/here_is_how_to_fix_the_scorpion_controls_for_good
  - Look-based movement: the turret and camera aim freely. When you drive, the hull first turns to line up with the direction you chose relative to the camera, then drives that way.
  - Free look (described there as "the tank controls that every other game uses, e.g. Battlefield"): W/S drive along the hull, A/D spin the hull in place, and the camera and turret are independent.
- **Battlefield 6 vehicles guide (EA):** https://help.ea.com/en/articles/battlefield/battlefield-6/vehicles-guide/ . On a controller the left stick directs the tank and the right stick aims the vehicle weapon.

Takeaway: mouse and keyboard get the hull-relative "free look" scheme (WoT / Battlefield). The controller gets the camera-relative "look-based" scheme (Halo), which is easier for a 6-year-old because pushing forward always goes where you're looking.

## Control scheme

### Mouse and keyboard (World of Tanks style)
| Input | Action |
|---|---|
| W / Up | Drive forward along the hull's nose |
| S / Down | Reverse along the hull (never spins the hull around) |
| A / D, Left / Right | Rotate the hull left/right, like tracks. Stopped, it pivots in place. |
| Mouse | Moves the camera. The turret turns toward the camera's aim at a limited speed, so it lags slightly. |
| Fire | Shoots where the **gun** points (the gun marker), not where the camera looks. |

### Controller (Halo Scorpion style)
| Input | Action |
|---|---|
| Right stick | Aims the camera. The turret follows the camera aim at a limited speed. |
| Left stick | Camera-relative. Forward drives toward where the camera looks. The hull turns itself toward the stick direction, pivoting first if the angle is large, then drives. |
| Left stick back | Reverses away from the camera look without turning the hull around. |
| Fire | Shoots where the gun points. |

### Controller + Kid Assist
Same as the controller, but more forgiving:
- Faster turret traverse, so the lag is barely noticeable.
- The hull starts driving while still turning (larger pivot angle), so sideways pushes don't stall it.
- Hull turns a bit faster.
- The gun "snaps" its shot to the camera aim when the turret is within 6° of it, so near-misses still land where the kid is looking.
- Existing Kid Assist camera look settings and aim assist stay as they are.

## Starting numbers
All values live in a new `TankTurretConfig` asset (see "Fit with existing code").

| Setting | Default | Kid Assist |
|---|---|---|
| Turret traverse, yaw (°/s) | 120 | 170 |
| Turret traverse, pitch (°/s) | 60 | 85 |
| Turret pitch limits | −10° (down) to +20° (up) | same |
| Gun snap to camera aim within | 3° | 6° |
| KBM hull rotate, stopped (pivot) | 70°/s (current `pivotTurnSpeed`) | 85°/s |
| KBM hull rotate, moving | 90°/s (current `turnSpeedDegrees`), fading to 60% at top speed | 100°/s |
| Controller hull turn toward stick | 90°/s moving, 70°/s pivot | 100°/s moving, 85°/s pivot |
| Controller pivot: hold drive until hull is within | 25° of stick direction | 45° |
| Controller pivot only below | 1.5 m/s (current `pivotMaxSpeed`) | 2.5 m/s |
| Hull acceleration, top speed, reverse | unchanged (11 m/s, 3.5 m/s reverse) | unchanged |

Why these: 120°/s turns the turret 90° in 0.75 s and 180° in 1.5 s, slow enough to feel heavy but quick enough for a shooter. 170°/s for kids cuts that to about 0.5 s and 1.06 s.

### Reticle (simple double reticle)
- **Aim reticle:** the existing center crosshair, where the camera looks.
- **Gun marker:** a small ring (about 60% of the crosshair size, team-tinted outline) drawn where the gun actually points, projected to the screen. It slides toward the aim reticle as the turret catches up.
- When the two overlap (within the snap angle), the gun marker brightens to show the shot will go exactly where you're looking.
- Shots always leave the muzzle along the gun's direction. No accuracy penalty for moving (keep it simple for kids).
- If the gun points behind the camera, hide the gun marker.

### Camera in tank mode
- **No automatic yaw recenter** in tank mode, on any device, with Kid Assist on or off. The camera is the turret's aim, so swinging it behind the hull would swing the gun.
- Keep the Kid Assist look-stick settings (dead zone, curve, sensitivity) and aim assist.
- Keep wall collision, see-through cover and camera continuity on transform.
- Turning the hull never moves the camera. The turret keeps its world direction while the hull turns under it (turret stabilization).

### Turret on transform
- Entering tank mode: turret starts aligned with the hull.
- Leaving tank mode: turret resets to the hull's forward.
- During the transform blend, the turret eases back to the hull's forward.

## Fit with existing code (PR #33, branch slice/v2-08-roster-select)
| Area | Today | Change |
|---|---|---|
| Ground driving | `GroundVehicleController.SteerAndDrive` builds a camera-relative `wish` from `Move`, turns the hull toward it (`Turn`), and pivots when `pivotTurnSpeed > 0`. | Tank mode only: branch into a tank path. KBM: `Move.y` is throttle along the hull, `Move.x` rotates the hull. Controller: keep camera-relative `wish`, but the hull turns toward it and the pivot uses the new angles. Cars untouched. |
| Tank tuning | `Tank_VehicleConfig` (`pivotTurnSpeed 70`, `pivotMaxSpeed 1.5`, `pivotDriveAngle 20`, ramming values). Picked by `CharacterFormController.CopyVehicleConfig` through `RosterVisualConfig.tankVehicle`. | Keep as is. Add `Assets/_Project/Data/Characters/TankTurretConfig.asset`, linked from a new `tankTurret` field on `RosterVisualConfig`. |
| Models | Both `Mossback_Alt.fbx` and `Dreadnought_Alt.fbx` contain a separate `Turret` node. `MainCannon` and `TopGun` are children of `Turret` (from `Art/Blender/Scripts/build_mossback.py` and `build_dreadnought.py`). The alt gun is `MainCannon` in `RosterVisualConfig`, and `RosterModel.AddMuzzle` parents the muzzle to it. | Rotate the `Turret` transform around its local up axis, plus pitch on `MainCannon`. The muzzle follows automatically. **No art change needed.** |
| Model placement | The player's alt model sits under `TransformVisualBlend.VehicleLeanRoot`, which tilts for suspension and terrain. | Compute turret angles in world space and convert to local, so lean doesn't throw off the aim. |
| Player aiming and firing | `RobotWeaponController.CastPellet` fires along `ThirdPersonCameraRig.AimRay` (camera center). Tracers start at the active muzzle. | In tank mode, aim along the gun's direction from the muzzle instead. Everything else (spread, shield blocking, hit markers) stays. |
| Crosshair | `CrosshairHUD` draws the center crosshair. | Add the gun marker for tank mode only. |
| Camera | `ThirdPersonCameraRig.TickAutoCamera` recenters alt-modes using `CameraAssistConfig.For(form)`. | Skip yaw recenter while the player is a Tank in ground alt-mode. |
| Shield | `TankShield` places the wall 2.5 m in front along the camera's forward. | Unchanged. It stays "where you're looking". |
| Ramming | `TankRam` uses hull velocity and contact. | Unchanged. |
| Bots | `SquadBot.Steer`/`Face`: ground alt bots drive and face along their path. `CanShoot` lets a ground alt bot fire only if the target is within `altFireAngle` (70°) of the hull's forward. `Shoot` fires from `body.Muzzle`. | Tank bots: hull keeps driving the lane. The turret turns toward the target at the default traverse speed. Fire only when the turret is within 8° of the target. Shots leave along the turret. |

## Bot behavior
- Hull: unchanged, follows the lane and the cache.
- Turret: turns toward the current target at 120°/s, stabilized while the hull turns.
- Fires when the turret is within 8° of the target and the target is in range and visible.
- No target: turret eases back to the hull's forward after 2 s.
- Shield and ramming behavior unchanged.

## Rockets (later slice)
The approved rocket design gives Mossback and Dreadnought rockets in tank mode. Rockets should launch along the turret, from the same muzzle, so this turret work carries over. Rocket lock-on (Kid Assist) should aim the turret, not the hull.

## Out of scope
- Turret damage, turret HP, or knocking a turret out.
- Accuracy loss while moving or turning (World of Tanks has it; skip for kids).
- Sniper/zoom mode, free-look while holding a button.
- Turret controls for any non-tank character.
- Changing tank speed, shield or ramming values.
- Rockets (separate slice after PR #33 merges).

## Playtest checklist (Ryan, and Ben if he's around)
- [ ] Mouse/keyboard, Mossback: A/D spin the hull in place while stopped; W drives along the nose; S reverses straight back.
- [ ] Mouse/keyboard: moving the mouse swings the camera, the turret follows with a slight lag, and the gun marker trails the crosshair.
- [ ] Shots land where the gun marker is, not where the crosshair is, while the turret is catching up.
- [ ] Driving one way while aiming another way works, and turning the hull doesn't drag the aim.
- [ ] Controller: right stick aims the turret; pushing the left stick forward drives toward where the camera looks.
- [ ] Controller: pushing sideways pivots, then drives, without feeling stuck.
- [ ] Controller: the camera never swings behind the hull by itself in tank mode.
- [ ] Kid Assist on: turret keeps up easily, sideways pushes start moving sooner, near-misses snap to the aim.
- [ ] Dreadnought feels the same as Mossback.
- [ ] Turret and barrel look right on both models (no clipping into the hull at full turn or full pitch).
- [ ] Shield still drops where you're looking; ramming still works.
- [ ] Tank bots drive their lane while their turret tracks enemies, and shoot sideways.
- [ ] Other characters' cars and the camera in car, robot and air modes feel unchanged.
- [ ] Transforming in and out of tank mode doesn't leave the turret twisted.
