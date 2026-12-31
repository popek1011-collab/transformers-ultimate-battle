# MetalShift: Ultimate Battle — Driving, Hover and Melee Feel

v1 input for Ryan and Claude Code. Ryan said the current build "feels okay, but... would not be fun to play." This brief aims for fast, weighty movement and combat that a 6-year-old can still handle.

**Labels:** **[R]** = a fact from a linked source; **[C]** = current value read from the `slice/v1-08-melee-and-secondary` branch; **[S]** = suggested playtest starting point. Unless marked otherwise, every tuning value below is **[S]**. Sources describe behaviors, not our numbers. Put new values in the existing ScriptableObject configs (`VehicleMovementConfig`, `AirFlightConfig`, `MeleeConfig`) and expose camera values on `ThirdPersonCameraRig`. Use frame-rate-independent smoothing: `1 - Exp(-k * dt)`.

## Top takeaways

1. Keep simple kinematic arcade movement and fake realism with visuals. Rocket League's tuning goals were fast acceleration and braking, sharp steering, stable driving and fast recovery. [R1]
2. Cars should launch hard, grip by default and stop quickly. Offer drift only as an optional, easy maneuver.
3. Air mode should be a true hover gunship: aiming must not change altitude, and releasing the climb buttons holds height.
4. Aim independently of travel direction, with mild assist for controllers. Keep alt-mode weapons weaker than robot weapons.
5. Keep the high, somewhat top-down camera stable. Show weight by tilting and banking the model, not the camera.
6. Carry momentum through every free, instant transformation, then blend to the new form's speed.
7. Melee should flow: track the target, chain three alternating swings without returning to idle, and let the player cancel recovery into movement, shooting or a transformation.

## Reference games

| Game | What it nails | Lesson for MetalShift |
|---|---|---|
| Transformers: War for Cybertron / Fall of Cybertron | One-button transformation, including mid-air; standard third-person controls; dashing into mid-air melee. [R2, R3, R4] | Keep controls standard across forms; design arenas for robots, cars and flyers together. |
| Transformers: Devastation | Transformations are part of combos; vehicles are fast and turn hard. [R5] | Make car-to-melee and hover-to-melee attacks feel continuous. Transformers: Prime likewise put vehicle mode into fights. [R6] |
| Forza Horizon 5 | Optional driving assists, such as assisted steering and braking. [R7] | Make extra assists a single toggleable preset. |
| Rocket League | Predictable, fake physics; simple acceleration curves and lateral friction; physics separate from visuals. Later defaults stiffened the camera and reduced shake. [R1, R8, R9] | Keep `CharacterController`; separate handling from model lean; use restrained shake. |
| Mario Kart 8 Deluxe | Toggleable Smart Steering helps newer players avoid leaving the course. [R10] | Use wall sliding for everyone and an optional kid-assist preset. |
| Twisted Metal (2012) | Unrealistic but quick handling with a tight-turn button. [R11] | Fast, forgiving car combat turns. |
| Burnout | Aggressive driving; risky driving earns boost. [R12] | Express speed with dust, trails and small FOV changes. |
| Halo Warthog / Ghost | Scorpion and Warthog gunners can aim independently across a wide arc; Ghost boost reduces handling. [R13] | Keep guns aimed at the crosshair while steering. |
| Overwatch D.Va / Wrecking Ball | D.Va fires Micro Missiles while boosting; Wrecking Ball changes into a faster, momentum-based roll. [R14, R15] | Allow firing in every alt-mode; preserve momentum between forms. |
| Halo Banshee / Hornet / Wasp | The Hornet can hover in place. The Wasp rises vertically and strafes without facing its travel direction; the Banshee always moves forward. [R13, R16] | Copy the Hornet/Wasp hover model, not the Banshee. |
| Anthem | Flight followed the targeting reticle. BioWare iterated repeatedly and limited flight with overheating. [R17] | Use clear directions. Limit our flyers with the height cap and weaker guns, not fuel or cooldowns. |
| Just Cause 4 | Simulated wind and sensitive wingsuit steering. [R18, R19] | No turbulence; gentle stick response near center. |
| WipEout / F-Zero | WipEout's banking and air brakes make heavy craft feel fluid; F-Zero machines differ in weight, grip and boost. [R20, R21] | Banking as visual feedback; per-role presets on one shared controller. |
| Ratchet & Clank: Rift Apart | Optional ledge guard and auto glide assists. [R22] | Optional assisted preset for younger players. |
| Batman Arkham / Spider-Man | Arkham: instant response to a single strike button, flowing between strikes and counters. Spider-Man: fluid, improvised movement through combat. [R23, R24] | One-button melee combo; keep the whole body moving. |
| Hi-Fi Rush | Every attack looks synchronized, and imperfect timing is not punished. [R25] | Generous input buffering; stylized slash trails and impact flashes. |
| Halo melee / Overwatch | Halo lunges toward targets under the reticle. Overwatch quick melee is a short shooter attack: 0.128 s active, 2.5 m range. [R26, R27] | Short, aim-directed lunges that return quickly to shooting. |

## Ground vehicles — `GroundVehicleController` / `VehicleMovementConfig`

Keep the current camera-relative steering: left stick or WASD points where the car should go, which is easier for kids than separate throttle and steering. Pulling back brakes, then reverses.

| Parameter | Start | Implementation note |
|---|---|---|
| Top speed `maxSpeed` | 17 m/s [C]; tanks 13–14, speedsters 19–20; reverse 5.5 [C] | One preset per role on the same controller. Alt-modes stay faster than robot walking (7.5 m/s [C]). |
| Time to top speed `accelTime` | 0.35–0.5 s, default 0.4 | Use acceleration = maxSpeed / accelTime, multiplied by an AnimationCurve (1.4 at start → 0.85 near top speed). Current fixed acceleration is 46 m/s² [C]. |
| Brake / coast `brakeTime`, `coastTime` | 0.18–0.25 s / 0.4–0.5 s | Derive deceleration from `maxSpeed / time`. Hold position on slopes when idle. |
| Turn rate `turnSpeedDegrees`, `highSpeedTurnScale` | 260–280°/s low speed [C: 268] → 75% at top speed [C: 0.74] | Evaluate an AnimationCurve by speed. Keep full low-speed turning when starting from rest, as now. |
| Steering input `steerResponse` | Keyboard 0.08 s ramp; stick deadzone 0.12 [C] | Rescale stick outside the deadzone; apply a gentle exponent of 1.2–1.4. |
| Lateral grip `lateralGrip` | 40–55 m/s² [C: 48] | Remove sideways velocity with `MoveTowards`. |
| Drift `driftGrip`, `driftTurnMultiplier`, `driftRecoverTime` | 12–18 m/s²; 1.25× turn; 0.15 s recovery | Hold B/Circle or Left Ctrl/C while steering. Keep at least 85% of speed. On release, blend back to normal grip. Normal cornering needs no drift. |
| Ground contact `gravity`, `groundSnapDistance` | −56 m/s² [C]; snap 0.4–0.6 m | Keep downward stick force. Cast down after moving; snap over small bumps, but not off real ledges. Keep grounded visuals for 0.08 s (`groundCoyoteTime`) to prevent bumps from causing visual pops. |
| Air control `airControl` | 0.15–0.25 [C: 0.16] | Keep horizontal momentum in the air; limit yaw changes to about 60°/s. |
| Wall sliding `wallSlideRetain` | 78% [C]; change to 85% once per impact | Remove only velocity into the wall. Apply loss on initial contact, not every frame, to avoid frame-rate-dependent braking. |
| Suspension and weight `bodyRollDegrees`, `bodyPitchDegrees`, `suspensionDepth` | 8–10° roll [C: 10]; 4–6° pitch [C: 6]; 0.05–0.12 m | Four downward ray/sphere casts from wheel positions drive visual-only wheel height and terrain alignment. Damped spring; compress on landing. Don't tilt the collider. |
| Kid assists `ledgeGuard` | Off by default; optional assisted preset | A 1–2 m forward ground probe slows the car near drops. |

**Aim while driving:** In `RobotWeaponController`, `altAimArcDegrees` = ±120° for cars, 360° for pop-up turrets; rotate the visual cannon at 720°/s and fire from its muzzle toward the crosshair's world point. Outside the arc, clamp to the edge and flag the HUD. Controller aim slowdown (`ControllerAimAssist`): 20–30% within 3–5° of an enemy; no hard lock-on (Twisted Metal's automated lock-on drew criticism). [R28] Keep alt-mode damage and accuracy below robot mode.

**Camera:** Keep the current high framing: default pitch 22° plus 7° vehicle bias, camera 8.8 m behind [C]. `followSmoothTime` 0.05–0.07 s [C: 0.06]. Look ahead up to 0.8–1.2 m along velocity (`lookAheadMax`, scaled by speed), and fade it to zero while firing so the crosshair stays predictable. FOV: scale from 64° at rest to 70° at top speed (`vehicleFovMin/Max`; currently a fixed 70° [C]), smoothing 0.2 s. Camera roll stays 0°.

## Hover / VTOL — `AirVehicleController` / `AirFlightConfig`

This is the deferred Kestrel hover rework. **Current issue:** `cameraAimWeight` is 1 [C], so moving forward follows the camera's full 3D direction. Because our camera looks downward, pushing forward also pushes the craft toward the ground.

**Controls:** Left stick / WASD moves forward, back and sideways relative to camera yaw. Hold A/Cross or Space to ascend; hold B/Circle or Left Ctrl/C to descend (existing bindings). Optionally also bind LB/RB for descend/ascend, after checking they are unused, so the right thumb can stay on the aim stick. Rename the controls overlay label "Jet Altitude" to "Hover Height". Holding both up and down cancels vertical input.

| Parameter | Start | Implementation note |
|---|---|---|
| Aim-to-movement `cameraAimWeight` | 0 | Build movement from flattened camera forward and right. Only ascend/descend buttons change height. |
| Speeds `maxSpeed`, `strafeSpeed`, `reverseSpeed` | 20 / 14 / 10 m/s; current 20 / 14 / 8.5 [C] | Blend speed continuously by input direction instead of switching at a threshold. Preserve partial-stick speeds and normalize diagonal input. |
| Acceleration / stopping `airAccelTime`, `airStopTime` | 0.3–0.4 s / 0.2–0.3 s | `Vector3.MoveTowards` on the horizontal plane. Diagonal and directional changes use the same acceleration. |
| Vertical speed `verticalSpeed`, `verticalAccelTime` | 6–8 m/s (current 12.5 [C] crosses most of the height range in under a second); 0.15 s | Separate vertical control from horizontal control. |
| Altitude hold `altitudeSmoothTime` | 0.08 s; max correction 3 m/s | Save world Y when vertical input ends; hold it with `SmoothDamp`. |
| Ceiling `softCeiling`, `hardCeiling` | 11 m / 11.5 m [C] | Cap upward speed by remaining distance: `maxUp = Mathf.Lerp(verticalSpeed, 1.5, t)` from 9.5 m to 11 m; never exceed 11.5 m. Replace the current per-frame multiplier with delta-time-independent damping. Show a subtle HUD height marker. |
| Floor `minGroundClearance` | 1.2 m [C] | Look ahead 1 m with a sphere cast and rise smoothly over obstacles instead of teleporting up. Update saved altitude only when an obstacle forces a rise. |
| Facing `yawTurnSpeed` | 360°/s; current 220 [C] | Face camera yaw only; remove the 35% blend toward movement direction so strafing and backpedaling look correct. |
| Banking `bankRollDegrees`, `pitchTiltDegrees`, `leanResponse` | 12–18° roll (current 28 [C]); 8–12° pitch; 10–14 | Visual root only, driven by local velocity. Idle bob ±0.04 m at 1 Hz, visual only. |

**Camera:** Keep air pitch bias 4° and distance 9.6 m [C]; try 28–30° total downward pitch if ground targets are hard to read. Vertical follow 0.06–0.08 s; FOV 66° at hover to 72° at top speed (current fixed 74° [C]). Add a simple blob shadow under the craft so height is readable. No camera banking.

**Camera recentering (both forms):** Leave automatic rotation off for keyboard/mouse. For controller, offer an optional recenter after 1.5 s without look or fire input, at most 60°/s, only while driving forward. Turning the camera also changes camera-relative steering, so never recenter while aiming. Keep existing wall collision.

## Transform transitions — `CharacterFormController`

- `momentumKeep`: 100%. Pass the world-space velocity vector between controllers, as now. Don't zero speed or add a cooldown, cost or invincibility.
- `overspeedDecayTime`: 0.3–0.4 s when returning to robot mode [S]. Let excess speed decay along the travel direction; player input can steer it. Braking or reversing the input should stop the character sooner.
- Air entry: take off smoothly to `minGroundClearance` over 0.12–0.15 s instead of the current instant lift, if headroom allows. Air-to-robot: keep vertical velocity and fall with normal robot gravity.
- `transformClearanceCheck`: enabled. Before expanding into robot form, OverlapCapsule the robot collider; if blocked, search up to 1 m around the character for a free position.
- `framingSmoothTime`: keep 0.18 s [C]. Preserve camera yaw and pitch on every switch; no cuts. Blend continuously if the player switches again mid-blend.
- Visual blend 0.15–0.2 s in `TransformVisualBlend`; gameplay form changes on the same frame. Fire or melee still cancels immediately into robot mode [C].

## Melee feel — `RobotMeleeController` / `MeleeConfig`

Current melee already has a lunge, an input buffer, local hitstop and downward coverage [C]. It looks boxy because the body snaps to the camera, the lunge adds to existing velocity and stops dead on hit, the rectangular hit area switches on at once, and every swing retracts to idle.

| Parameter | Start (60 fps frames in brackets) | Implementation note |
|---|---|---|
| Timing `windupTime / activeTime / recoveryTime` | Kestrel: 0.05 / 0.10 / 0.17 s (3 / 6 / 10). Torque: 0.08 / 0.13 / 0.25 s (5 / 8 / 15). Finisher: add 0.03–0.05 s windup | Use a fast ease-out through the active arc. Save per-hit timing in a 3-element array; use seconds, not frame counts, at runtime. |
| Target selection `lungeAssistRange`, `lungeAssistAngle` | 6–7 m; controller ±50°, mouse ±30° | Score targets by angle and distance, preferring the crosshair target. If the player pushes a clearly different move direction (over 60° from camera), blend the search direction toward movement. Keep line-of-sight checks. |
| Lunge `lungeDistance`, `lungeDuration`, `lungeStopDistance` | Kestrel 2.8 m / 0.12 s / 1.7 m; Torque 2.4 m / 0.16 s / 1.9 m [C] | In `BasicLocomotion`, make the lunge replace forward velocity rather than add to it. Spread its path across windup plus early active frames, easing out. Track the target by at most 20° total; CapsuleCast against walls. On hit, ease the remaining lunge to zero over 0.05 s. |
| Facing `meleeTurnSpeed` | 1080–1440°/s | Rotate toward the target during windup and active frames, then blend back to camera facing over 0.1 s. Prevent `BasicLocomotion.LateUpdate` from overwriting this. |
| Hit shape `meleeSweepRadius` | 0.8–1.2 m capsule radius; keep current reach | Sweep a capsule along several samples of the swing arc between previous and current swing times. Keep the current downward coverage (1.4 m below feet [C]) for car-height targets and one hit per target per swing. |
| Input buffer `inputBufferTime` | 0.20–0.25 s [C: 0.22–0.25] | Store one press. Pause the buffer timer during hitstop so it doesn't expire. |
| Combo `comboCount`, `comboChainStart`, `comboResetTime` | 3 hits; chain at 30–40% of recovery; reset after 0.5 s | Alternate right/left/finisher arcs, starting each swing from the current pose. Retarget on each new swing. Suggested damage per hit: 70%, 70%, 100% of current `damage`; tune in playtests so a full combo isn't overwhelming. Chain on whiffs too, without hitstop. |
| Cancels `fireCancel`, `transformCancel` | After active frames + 0.03 s | Fire, reload or transform cancels recovery. `RobotWeaponController` currently blocks firing for the whole swing [C]. Blend the weapon back over 0.08 s. Don't allow canceling before the active window ends. |
| Moving while swinging `meleeMoveScale` | 60–80% during startup/active; 100% during recovery | Allow strafing and backpedaling; during the lunge, let sideways input add movement. Turn the upper-body visual root toward the target. |
| Hitstop `hitstopTime` | Kestrel 0.04 s; Torque 0.07 s [C]; finisher 0.09–0.10 s | Extend local hitstop to the struck target's animation/reaction. Never change global `Time.timeScale`. Freeze once per swing; suspend the attacker's lunge and the target's knockback for the same duration. |
| Hit reaction `hitFlinchDegrees`, `hitFlashTime`, `knockbackSpeed`, `knockbackTime` | 10–18°; 0.08 s; 3–4 m/s, finisher 6–7 m/s; 0.15–0.2 s | Flash the material and tilt the target visually. Apply knockback through `CharacterController.Move` in `EnemyBotController`, decaying linearly. Use at most 0.1–0.15 s of enemy hit reaction so groups can't be stunlocked forever. |
| Camera shake `meleeTrauma`, `traumaDecay`, `shakeMaxDegrees` | 0.25 light, 0.4 finisher; decay 2.5/s; max 1.5° | Use `shake = trauma²` with smooth Perlin noise, a common camera-shake approach [R29]. Render shake as a visual offset and keep weapon rays based on the unshaken camera direction. Lower the existing directional kick accordingly. Add a shake setting from 0 to 100%, default 70%. |

**Transform-to-melee:** Keep same-frame conversion and swing start. `transformMeleeLungeBonus`: add up to 0.5–1.0 m when entering at high speed, capped by the stop distance and wall check; don't add the full vehicle speed on top of the lunge. `airMeleeVerticalSpeed`: −8 m/s when diving toward a lower target; resume normal gravity afterward. No invincibility frames.

## Carry into v1

**Priority 1 — core control**
- [ ] Separate hover altitude from aiming; add altitude hold with delta-time-independent ceiling damping.
- [ ] Tune car acceleration, braking, grip and wall sliding; add visual suspension.
- [ ] Make transforming preserve momentum and camera direction, with smooth takeoff and overspeed decay.
- [ ] Fix melee lunge stacking, body turning and swept hit detection, keeping low-target coverage.
- [ ] Add the three-hit combo, buffered chaining and recovery cancels.

**Priority 2 — feedback**
- [ ] Add hit flashes, flinch, knockback, hitstop on both attacker and target, and adjustable camera shake.
- [ ] Add optional drift, reduce hover banking, and add speed-based FOV and a hover shadow.
- [ ] Add turf/dust and slash trails using simple visuals (audio remains deferred).
- [ ] Add optional kid-assist preset and optional controller camera recentering.

**Playtest:** With both controller and keyboard/mouse, drive figure-eights and release the stick, scrape a wall, climb a ramp, strafe in hover while aiming down, hit the ceiling, transform at full speed in every direction, and chain melee against a group including one low car-height target. Ryan and Ben should both be able to do the basic moves without instructions.

## Save for later

Boost meters, drift-boost rewards, dodge rolls or air tricks, terrain-specific surfaces, full rigidbody suspension, destructible scenery, extra combo branches, launchers and air combos, parries, finishers, and audio. For any future online version, keep hitstop local and recheck lunge behavior under latency.

## Sources

- R1. [Jared Cone, GDC 2018: It IS Rocket Science! The physics and networking of Rocket League](https://media.gdcvault.com/gdc2018/presentations/Cone_Jared_It_Is_Rocket.pdf)
- R2. [High Moon interview on War for Cybertron](https://news.tfw2005.com/2010/05/17/transformers-war-for-cybertron-high-moon-studios-interview-169727)
- R3. [VideoGamer review of War for Cybertron](https://www.videogamer.com/reviews/transformers-war-for-cybertron-review/); [IGN review of War for Cybertron](https://www.ign.com/articles/transformers-war-for-cybertron-review)
- R4. [Sydney Morning Herald: High Moon on Fall of Cybertron](https://www.smh.com.au/technology/transforming-cybertron-how-high-moon-corrected-their-mistakes-20120913-25t81.html)
- R5. [TheSixthAxis review of Transformers: Devastation](https://www.thesixthaxis.com/2015/10/12/transformers-devastation-review/)
- R6. [IGN review of Transformers: Prime](https://www.ign.com/articles/2012/11/07/transformers-prime-the-game-review)
- R7. [Polygon: Forza Horizon 5 beginner's guide](https://www.polygon.com/guides/22765718/forza-horizon-5-beginners-tips-tricks-getting-started-settings-difficulty-custom-race-paint-upgrade/)
- R8. [Corey Davis, GDC 2016: Rocket League](https://media.gdcvault.com/gdc2016/Presentations/Davis_Corey_RocketLeagueThe.pdf)
- R9. [Rocket League March 2020 update](https://www.rocketleague.com/news/march-update-releases-march-10)
- R10. [Nintendo: Mario Kart 8 Deluxe](https://www.nintendo.com/en-gb/Games/Nintendo-Switch-games/Mario-Kart-8-Deluxe-1173281.html)
- R11. [Gamerant review of Twisted Metal (2012)](https://gamerant.com/twisted-metal-2012-reviews/); [Snackbar Games review](https://www.snackbar-games.com/reviews/twisted-metal-the-glorious-return-of-car-combat/)
- R12. [Wikipedia: Burnout series](https://en.wikipedia.org/wiki/Burnout_(series))
- R13. [Halo Infinite vehicle technical preview, September/October 2021](https://www.haloinfinitenews.com/post/vehicles-technical-preview-september-october-2021)
- R14. [Overwatch Wiki: D.Va](https://overwatch.weirdgloop.org/w/D.Va)
- R15. [Overwatch Wiki: Wrecking Ball](https://overwatch.weirdgloop.org/w/Wrecking_Ball)
- R16. [Halopedia: Hornet](https://www.halopedia.org/Hornet)
- R17. [Variety: How BioWare nailed the thrill of flying in Anthem](https://variety.com/2018/gaming/features/how-bioware-nailed-the-thrill-of-flying-in-anthem-1202840304/)
- R18. [Game Developer: Aerodynamics of Just Cause 4](https://www.gamedeveloper.com/programming/aerodynamics-of-just-cause-4)
- R19. [Square Enix: Just Cause 4 wingsuit tips](https://square-enix-games.com/en_GB/news/just-cause-4-wingsuit-tips)
- R20. [GamesRadar: WipEout Omega Collection review](https://www.gamesradar.com/wipeout-omega-collection-review/)
- R21. [Wikipedia: F-Zero GX](https://en.wikipedia.org/wiki/F-Zero_GX)
- R22. [GameSpot: Ratchet & Clank: Rift Apart accessibility options](https://www.gamespot.com/articles/ratchet-clank-rift-apart-accessibility-options-detailed/1100-6491781/)
- R23. [Building the Padded Walls of Batman: Arkham Asylum, Chapter 3](https://episodiccontentmag.com/2016/03/11/batmanaa_chapter3/)
- R24. [Wccftech: Spider-Man devs on combat](https://wccftech.com/spider-man-combat/)
- R25. [Polygon: How Hi-Fi Rush made fighting on beat fun](https://www.polygon.com/gaming/23594230/hi-fi-rush-interview-rhythm-game-development/)
- R26. [Halopedia: Melee](https://www.halopedia.org/Melee)
- R27. [Overwatch Wiki: Quick Melee](https://overwatch.weirdgloop.org/w/Quick_Melee)
- R28. [IGN review of Twisted Metal (2012)](https://www.ign.com/articles/2012/02/15/twisted-metal-review)
- R29. [Squirrel Eiserloh: Juicing Your Cameras With Math](https://gdcvault.com/play/1023146/Math-for-Game-Programmers-Juicing)
- Further reading: [Unity Cinemachine Follow damping](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineFollow.html)
