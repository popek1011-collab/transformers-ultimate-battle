# MetalShift: weapon balance, Tank shield and Tank handling review (Jan 2, 2027)

Source: `popek1011-collab/transformers-ultimate-battle`, branch `slice/v2-08-roster-select` (PR #33, head `89a4b36`), read through the GitHub connector. Nothing in the repo was changed.

Labels used below:
- **[code]**: measured from the assets or scripts on that branch.
- **[calc]**: worked out from those values (formulas are given).
- **[judgment]**: a design recommendation for Ryan to accept or change.

---

## 1. Summary

1. **The guns are imbalanced, and the cause is structural. [code]** The eight new playable characters fire the **bot** Squad weapons. Those were tuned for groups of bots, so they have tiny magazines: Marksman 1 round, Tank 2, Brawler and Support 5, Speedster 10. The flat `playerDamageScale: 3` raises damage only. It doesn't touch magazine size, reload, range or spread. Torque and Kestrel keep their own tuned hero guns (`keepHeroTuning: 1`), which have 18 to 36 round magazines and 80 to 95 m range.
2. **Result in the player's hands [calc]:** Torque's robot gun does about **108 sustained DPS** and Kestrel's about **86**. The new characters land between **36 and 70**: Grindstone 45, Clank/Siphon 36, Flicker/Shredline 40, Mossback/Dreadnought 60, Razorwing 70. Time to knock out a 150 HP Speedster is **1.0 s for Torque** and **1.33 s for Kestrel**, against **3.8 to 5.7 s** for the Speedster, Brawler and Support newcomers.
3. **Razorwing's alt-mode breaks the "alt-modes are weaker" rule in practice. [calc]** Its robot gun reloads after every shot, so its sustained DPS is 70. The helicopter gun does 35, which is fine. But Razorwing has no second robot weapon, while Kestrel has the Burst Sidearm.
4. **The Tank shield doesn't exist in code. [code]** No script or data file has a shield, barrier or ability. `PlayerInputRouter` has `Ability1` (RB) and `Ability2` (LB) events, but nothing listens to them, and they have no keyboard binding. Mossback's "Chevron Shield" in `docs/ROSTER.md` is a look note only.
5. **The Tank drives like the car because it is the car. [code]** `CharacterFormController.CopyVehicleConfig` copies Torque's `Torque_VehicleConfig` at runtime and changes only `maxSpeed` (to the character's `altSpeed`, 13.5 for Tanks) and the collider size. Acceleration, braking, steering, grip, auto-drift, body roll and camera all stay at Torque's car values.

---

## 2. How weapons are wired today [code]

| Who | Robot gun | Alt gun | Source |
|---|---|---|---|
| Player Torque | `Weapon_Torque_Robot` (+ secondary `Weapon_Torque_Secondary`, Heavy Scatter Cannon) | `Weapon_Torque_Vehicle` | `keepHeroTuning: 1` in `Data/Roster/RosterVisualConfig.asset` |
| Player Kestrel | `Weapon_Kestrel_Robot` (+ secondary `Weapon_Kestrel_Secondary`, Burst Sidearm) | `Weapon_Kestrel_Air` | `keepHeroTuning: 1` |
| Player Mossback, Dreadnought | `Weapon_Squad_Tank_Robot` x3 | `Weapon_Squad_Tank_Alt` x3 | `RosterLoadout.ForPlayer` copies the Squad weapon and multiplies `damage` by `playerDamageScale` (3 on every entry) |
| Player Flicker, Shredline | `Weapon_Squad_Speedster_Robot` x3 | `Weapon_Squad_Speedster_Alt` x3 | same |
| Player Grindstone | `Weapon_Squad_Brawler_Robot` x3 | `Weapon_Squad_Brawler_Alt` x3 | same |
| Player Clank, Siphon | `Weapon_Squad_Support_Robot` x3 (+ beam in slot 2) | `Weapon_Squad_Support_Alt` x3 (+ beam) | same |
| Player Razorwing | `Weapon_Squad_Marksman_Robot` x3 | `Weapon_Squad_Marksman_Alt` x3 | same |
| Bots (all 10) | their role's `Weapon_Squad_*_Robot`, x1 | role's `Weapon_Squad_*_Alt`, x1 | `SquadCharacterConfig.robotWeapon/altWeapon`. Bot Torque and bot Kestrel also use the Squad Brawler and Marksman guns, not the hero guns. |

Other facts that affect the numbers:
- **Hitscan, no falloff. [code]** The player's shots are rays (`RobotWeaponController.CastPellet`). Damage is flat out to `range`, then zero. There is no projectile speed and no heat; guns use magazines.
- **Every gun is full auto while Fire is held. [code]** `RobotWeaponController` fires whenever `PrimaryFireHeld`.
- **One hit per target per shot. [code]** Pellet damage is summed per target, so the scatter cannon's 8 pellets can land 72 on one target.
- **Range for the new characters is measured from the muzzle. [code]** `ApplyLoadout` sets `rangeFromMuzzle`, which adds the camera-to-muzzle gap back. Torque and Kestrel primary shots measure range from the camera, so they reach a few meters farther than their listed range.
- **Bots fire projectiles. [code]** Speed is 45 m/s (`SquadMatchConfig.projectileSpeed`), and lifetime is `range * 1.15 / speed`. Bots empty the magazine, then wait `1/fireRate + reloadTime`, then telegraph again (Easy 0.7 s, Normal 0.4 s) before the next magazine.
- **Health. [code]** `RosterLoadout.Apply` calls `health.SetMaxHealth(character.maxHealth)`, so the player has the picked character's health: Tanks 320, Brawlers 220, Supports 170, Marksmen 160, Speedsters 150. The 210 in `PlayerHealth` is only the prefab default before a character is applied.
- **Difficulty. [code]** On Easy, enemy bots deal 0.35x damage to the player and 0.7x to the player's allied bots (`SquadMatchConfig.easy`). Easy never changes the damage the player deals.
- **Regen. [code]** The player regenerates 18 HP/s after 4 s without damage. Bots regenerate 8 HP/s after 6 s.

---

## 3. Every gun as configured [code]

"Burst DPS" = damage x pellets x burst count x fire rate. "Sustained DPS" = damage dealt over 10 s of holding Fire from a full magazine, reloads included [calc]. Reload starts as soon as the magazine is empty.

| Character (player) | Gun | Damage per hit | Fire rate | Burst DPS | Mag / reload | Range | Spread (base to max) | Sustained DPS |
|---|---|---|---|---|---|---|---|---|
| Torque | Robot cannon | 12 | 12/s | 144 | 36 / 1.35 s | 80 m | 0.35 to 3.2 | **108** |
| Torque | Secondary: Heavy Scatter Cannon | 9 x 8 pellets = 72 | 1.4/s | 101 | 6 / 1.7 s | 20 m | 3.6 to 5.5 | 86 |
| Torque | Car blasters | 5 | 9/s | 45 | 36 / 1.35 s | 55 m | 2.2 to 6.5 | 36 |
| Kestrel | Marksman Rifle | 24 | 4.5/s | 108 | 18 / 1.55 s | 95 m | 0.15 to 1.2 | **86** |
| Kestrel | Secondary: Burst Sidearm | 11 x 3-round burst | 2.8 bursts/s | 92 | 24 / 1.1 s | 45 m | 0.7 to 2.6 | 78 |
| Kestrel | VTOL guns | 5 | 10/s | 50 | 40 / 1.2 s | 60 m | 2.4 to 6.8 | 40 |
| Mossback / Dreadnought | Siege Cannon (20 x3) | **60** | 1.25/s | 75 | **2 / 1.4 s** | **40 m** | 0.4 to 1.5 | 60 |
| Mossback / Dreadnought | Siege Cannon alt (10 x3) | 30 | 1.25/s | 37.5 | 2 / 1.4 s | 40 m | 1.5 to 4 | 30 |
| Flicker / Shredline | Burst Pistol (2.4 x3) | 7.2 | 9/s | 65 | **10 / 0.9 s** | **30 m** | 1.2 to 3.5 | 40 |
| Flicker / Shredline | Burst Pistol alt (1.2 x3) | 3.6 | 9/s | 32 | 10 / 0.9 s | 30 m | 2.4 to 7 | 20 |
| Grindstone | Close Rifle (5 x3) | 15 | 5/s | 75 | **5 / 1.0 s** | **26 m** | 1 to 3 | 45 |
| Grindstone | Close Rifle alt (2.5 x3) | 7.5 | 5/s | 37.5 | 5 / 1.0 s | 26 m | 2 to 6 | 22.5 |
| Clank / Siphon | Light Carbine (4 x3) | 12 | 5/s | 60 | **5 / 1.0 s** | **32 m** | 1 to 3 | 36 |
| Clank / Siphon | Light Carbine alt (2 x3) | 6 | 5/s | 30 | 5 / 1.0 s | 32 m | 2 to 6 | 18 |
| Razorwing | Long Rifle (26 x3) | **78** | 1.25/s | 97.5 | **1 / 1.2 s** | 55 m | 0.1 to 0.5 | 70 |
| Razorwing | Long Rifle alt (13 x3) | 39 | 1.25/s | 49 | 1 / 1.2 s | 55 m | 1.5 to 4 | 35 |

Bots use the same Squad guns at x1, so bot damage per hit is one third of the player value above. For example, a bot Tank hits for 20 and a bot Marksman for 26.

Support beams [code]: Clank heals 10 HP/s (5 in alt-mode). Siphon drains 6 HP/s (3 in alt-mode) and heals 10 HP/s (5). Range is 20 m. These are not changed by the 3x.

Melee base damage [code], for context: Torque 55, Grindstone 55, Mossback 50, Dreadnought 50, Clank 40, Siphon 40, Flicker 36, Shredline 36, Kestrel 36, Razorwing 36.

### Effective time to knock out, player guns, from full health, all hits landing [calc]

The clock starts at the first shot. Health tiers: Speedster 150, Marksman 160, Support 170, Brawler 220, Tank 320. PvE: trooper 40, guardian 100, Warden 700.

| Player gun | vs 150 | vs 160 | vs 170 | vs 220 | vs 320 | Trooper 40 | Guardian 100 | Warden 700 |
|---|---|---|---|---|---|---|---|---|
| Torque robot | **1.00 s** | 1.08 | 1.17 | 1.50 | 2.17 | 0.25 | 0.67 | 6.1 |
| Torque scatter (all pellets) | 1.43 | 1.43 | 1.43 | 2.14 | 2.86 | 0 | 0.71 | 7.4 |
| Torque car | 3.22 | 3.44 | 3.67 | 6.02 | 8.24 | 0.78 | 2.11 | 19.2 |
| Kestrel robot | **1.33 s** | 1.33 | 1.56 | 2.00 | 2.89 | 0.22 | 0.89 | 7.8 |
| Kestrel sidearm | 1.49 | 1.55 | 1.79 | 2.20 | 4.20 | 0.36 | 1.07 | 9.2 |
| Kestrel VTOL | 2.90 | 3.10 | 3.30 | 5.40 | 7.40 | 0.70 | 1.90 | 17.2 |
| Mossback / Dreadnought robot | 2.20 | 2.20 | 2.20 | 3.00 | 5.20 | **0 (one shot)** | 0.80 | 11.8 |
| Mossback / Dreadnought alt | 4.40 | 5.20 | 5.20 | 7.40 | 11.0 | 0.80 | 3.00 | 25.0 |
| Flicker / Shredline robot | 3.80 | 4.02 | 4.13 | 5.70 | 8.04 | 0.56 | 2.23 | 17.9 |
| Flicker / Shredline alt | 7.71 | 8.04 | 8.38 | 11.5 | 16.1 | 2.01 | 4.58 | 36.5 |
| Grindstone robot | **5.70 s** | 3.60 | 3.80 | 4.40 | 7.40 | 0.40 | 2.00 | 16.4 |
| Grindstone alt | 6.20 | 7.40 | 7.60 | 9.80 | 14.8 | 1.80 | 4.20 | 33.0 |
| Clank / Siphon robot | 4.00 | 4.20 | 4.40 | 6.00 | 9.20 | 0.60 | 2.40 | 20.4 |
| Clank / Siphon alt | 8.00 | 9.20 | 9.60 | 12.8 | 18.6 | 2.00 | 5.60 | 41.6 |
| Razorwing robot | **1.20 s** | 2.40 | 2.40 | 2.40 | 4.80 | 0 | 1.20 | 9.6 |
| Razorwing alt | 3.60 | 4.80 | 4.80 | 6.00 | 9.60 | 1.20 | 2.40 | 20.4 |

Bot guns against a player, Normal difficulty, ignoring misses and the telegraph [calc]: a bot Tank needs 7.4 s to knock out a 150 HP player, a bot Marksman 6.0 s, a bot Brawler 9.8 s, a bot Speedster 11.6 s, and a bot Support 13.0 s. On Easy the damage is 0.35x, so those times roughly triple. Bot-versus-bot fights are slow by design, which is why the Squad guns look weak on a player.

---

## 4. What's out of line, and why

1. **Torque and Kestrel out-damage the other eight by 1.5x to 3x. [calc]** Sustained DPS is 108 and 86, against 36 to 70. Grindstone, Torque's mirror Brawler, does 45, which is 42% of Torque's. Razorwing, Kestrel's mirror, does 70, which is 81% of Kestrel's, but only because each 78-damage shot lands. It also has no secondary.
2. **Tiny magazines make the new guns stutter. [code]** Grindstone fires 5 shots (1 s) and then reloads for 1 s, so it spends about half its trigger time reloading. Razorwing and the Tanks reload after every shot or every two shots. Torque fires for about 2.9 s per magazine. For a 6-year-old holding the trigger, the new guns feel like they keep stopping.
3. **Short range. [code]** Grindstone reaches 26 m, Flicker and Shredline 30 m, Clank and Siphon 32 m, the Tanks 40 m, and Razorwing 55 m. Torque reaches 80 m and Kestrel 95 m. In the long lanes the new characters simply can't hit what Torque and Kestrel can.
4. **The 3x creates one-shot troopers and burst spikes. [calc]** A Tank shell (60) or a Razorwing shot (78) kills a 40 HP trooper in one hit, and Razorwing kills a 150 HP Speedster in two shots (1.2 s). Meanwhile the per-hit damage of the rapid guns stays small.
5. **The mirror teams aren't mirrored for the player. [code]** Bot Torque and bot Kestrel use the Squad Brawler and Marksman guns. Player Torque and player Kestrel use the hero guns. So a player who picks Grindstone or Razorwing is measurably weaker than one who picks Torque or Kestrel.
6. **Alt-modes are correctly weaker on paper (half damage), except that Razorwing's alt gun (35 sustained) is half of a robot gun that is itself reload-limited (70).** Once Razorwing's robot magazine is fixed, keep the alt gun at about half.

---

## 5. The 3x player multiplier: recommendation [judgment]

- **Retire the flat 3x.** Replace it with **per-character player gun values**, so each role lands in its target band (section 6). Keep the Squad weapon assets as they are, because the bots depend on them.
- **How [judgment]:** add optional player gun overrides to each `RosterEntry` in `RosterVisualConfig`: damage, fire rate, magazine, reload, range and spread. When an override is empty, fall back to the Squad weapon. `RosterLoadout.ForPlayer` already makes a runtime copy, so it can apply the overrides there. Set `playerDamageScale` to 1 once the overrides carry the real numbers.
- **Player vs bot rule:** players and bots may use different numbers for the same character. Bot-versus-bot pacing is tuned around the slow Squad guns and Easy difficulty, and changing it would ripple into match length. The player should feel strong and steady in every character, and kid-friendly protection stays where it is: Easy's 0.35x damage to the player.
- **Don't nerf Torque or Kestrel** to close the gap. Bring the other eight up toward them, and leave Torque and Kestrel as the top of their roles. If Ryan later wants Torque toned down, that's a separate decision.

---

## 6. Proposed target bands and numbers [judgment]

Target bands are for **sustained robot-gun DPS in the player's hands**, with all hits landing:

| Role | Target sustained DPS | Why |
|---|---|---|
| Brawler | 70 to 110 | Best gun up close. Torque (108) sets the top. |
| Marksman | 60 to 90 | Strong at long range with accurate shots. Kestrel (86) sets the top. |
| Tank | 40 to 60 | Lower gun damage, paid back by 320 HP and the shield. |
| Speedster | 45 to 60 | Wins by speed and flanking, not gun damage. |
| Support | 35 to 50 | Gun is a backup; the beam is the job. |

Kid-friendly TTK goal: about 2 to 4 s to knock out a 150 to 220 HP bot with a robot gun, and no one-shot kills on full-health characters. Alt-mode guns should do about 50 to 60% of the robot gun's sustained DPS.

Proposed **player** values for the eight new characters. Bots keep their current Squad guns.

| Character | Gun | Damage | Fire rate | Mag / reload | Range | Spread (base to max) | Sustained DPS | TTK vs 150 / 220 / 320 |
|---|---|---|---|---|---|---|---|---|
| Mossback / Dreadnought | Robot Siege Cannon | 38 | 1.0/s | 6 / 1.8 s | 55 m | 0.4 to 1.5 | 38 | 3.0 / 5.0 / 8.8 s |
| Mossback / Dreadnought | Tank cannon (alt) | 20 | 1.0/s | 6 / 1.8 s | 55 m | 1.5 to 4 | 20 | 7.8 / 10.8 / 16.6 s |
| Flicker / Shredline | Robot Burst Pistol | 6 | 10/s | 30 / 1.1 s | 45 m | 1.2 to 3.5 | 49 | 2.4 / 4.6 / 6.3 s |
| Flicker / Shredline | Alt gun | 3.5 | 10/s | 30 / 1.1 s | 40 m | 2.4 to 7 | 28 | 5.2 / 8.2 / 12.1 s |
| Grindstone | Robot Close Rifle | 11 | 9/s | 30 / 1.4 s | 55 m | 0.8 to 3 | 74 | 1.4 / 2.1 / 3.2 s |
| Grindstone | Alt Scrap Sprayer | 6 | 8/s | 30 / 1.4 s | 40 m | 2 to 6 | 36 | 3.0 / 5.8 / 7.9 s |
| Clank / Siphon | Robot Light Carbine | 8 | 7/s | 24 / 1.2 s | 45 m | 1 to 3 | 45 | 2.6 / 4.9 / 6.6 s |
| Clank / Siphon | Alt gun | 4.5 | 6/s | 24 / 1.2 s | 36 m | 2 to 6 | 22 | 6.5 / 10.1 / 13.9 s |
| Razorwing | Robot Long Rifle | 34 | 1.5/s | 6 / 1.6 s | 90 m | 0.1 to 0.5 | 44 | 2.7 / 4.9 / 6.9 s |
| Razorwing | Helicopter gun (alt) | 9 | 6/s | 24 / 1.3 s | 60 m | 1.5 to 4 | 43 | 2.7 / 5.1 / 7.0 s |

Notes:
- **Tanks** sit at 38, just under the band. That's deliberate: the v1 shield (section 7) is the Tank's real contribution. If Ryan doesn't want the shield yet, raise the Tank robot gun to 45 damage (about 45 sustained).
- **Razorwing** drops from 70 to 44 sustained, but stops reloading after every shot and reaches 90 m. Its alt gun stays near half of the old value. Revisit if it feels weak in playtest.
- **Grindstone** goes from 45 to 74, still below Torque's 108, and gets Torque-like range.
- Torque and Kestrel are unchanged.

---

## 7. Tank shield

### What exists today [code]
- **No shield or ability code** in `Scripts/`, `Data/` or the prefabs. A text search for shield, barrier and ability finds only level geometry named `BaseShield` and `CacheShield` (cover blocks in `DominationArenaLayout.cs`) and comments.
- **Input hooks exist but are unused.** `PlayerInputRouter` raises `Ability1Performed` (RB) and `Ability2Performed` (LB). Nothing subscribes. `Ability1` and `Ability2` have **no keyboard or mouse binding** in `Input/PlayerControls.inputactions`.
- **Bots:** `SquadBot` has no ability logic. Tank bots (Mossback, Dreadnought) only move, shoot and hold caches.
- **Design intent in `docs/ROSTER.md`:** Bulwark's *Aegis Wall* ("wide directional energy barrier that blocks incoming fire while teammates shoot through") and Dreadnought's *Mag-Field Dome* (personal absorb shell). Mossback is listed as the "Green Heavy Tank" with "Shield: Chevron Shield", which describes its look. The doc's own note says ability kits are design intent and not implemented.

### Proposed v1: deployable frontal barrier ("Aegis Wall") for Mossback and Dreadnought [judgment]

| Item | Proposal |
|---|---|
| Button | RB (Ability1). Add keyboard **Left Alt** or **1**, since Ability1 has no keyboard binding. Press to deploy, press again to pack it up early. |
| Where | Planted 2.5 m in front of the Tank, facing the camera's aim direction. It stays where it was planted, so the Tank can step out to shoot or reposition. Works in robot and tank mode. |
| Size | 6 m wide x 3.2 m tall x 0.3 m thick. That covers the Tank and one or two allies behind it. The cache capture radius is 9 m, so one wall covers one approach, not the whole cache. |
| Health | 450 HP. Enemy shots and bot projectiles that hit it damage the wall, not whoever is behind it. Melee does not damage it in v1. |
| Duration | Up to 8 s, or until broken. |
| Pass-through | Allied shots and allies pass through. Enemy shots, enemy bots and PvE shots are blocked. Allies can walk through it. |
| Cooldown | 14 s, starting when the wall ends. |
| Tank while deployed | No movement penalty. The Tank can't deploy a second wall while one is up. |
| Bots | A Tank bot deploys the wall when it is holding or contesting a cache, an enemy is within 25 m and visible, and the cooldown is ready. It faces the wall toward that enemy, about 3 m toward them from the cache center. It doesn't deploy while travelling. Bot walls use the same HP and timing. |
| Readability for kids | Team-colored translucent wall (Vanguard blue, Syndicate magenta) with a bright edge. It flickers faster as it loses HP and breaks with a burst of shards. A small shield icon by the health bar shows ready, active or cooldown. Play a deploy sound and a break sound once audio exists. |
| Data | New `Data/Combat/TankShieldConfig.asset` with every number above, used only when the character's role is Tank. |

Why a wall and not a personal bubble: a wall protects allies at a cache, which is the Domination job, and it matches the Aegis Wall in the roster doc. Dreadnought's personal dome can come later as a variant.

---

## 8. Tank alt-mode handling

### Today [code]

`CharacterFormController.CopyVehicleConfig` (lines 187 to 203) copies the base vehicle config for every ground character without `keepHeroTuning`, then sets `maxSpeed = character.altSpeed` and the collider sizes. Nothing else changes. So Mossback and Dreadnought in tank mode use Torque's car values:

| Setting (`Torque_VehicleConfig`) | Torque car | Mossback / Dreadnought tank today | Tank proposed [judgment] |
|---|---|---|---|
| maxSpeed | 17 | **13.5** (`altSpeed`) | 11 |
| reverseSpeed | 5.5 | 5.5 | 3.5 |
| accelTime | 0.4 s | 0.4 s | 1.2 s |
| accelCurve | 1.4 to 0.85 | same | 0.8 to 0.9 (no launch punch) |
| brakeTime | 0.2 s | 0.2 s | 0.6 s |
| coastTime | 0.45 s | 0.45 s | 1.0 s |
| turnSpeedDegrees | 268 | 268 | 90 while moving |
| highSpeedTurnScale | 0.75 | 0.75 | 0.6 |
| lateralGrip | 48 | 48 | 80 (tracks don't slide) |
| driftEnabled / driftMode | on / Automatic | on / Automatic | **off** |
| driftMinSpeed | 6 | 6 | n/a |
| bodyRollDegrees | 9 | 9 | -2 (slight lean in) |
| suspensionFrequency | 3.2 | 3.2 | 2.2 (heavier bob) |
| colliderHeight / radius | 1.48 / 0.92 | 1.8 / 0.9 | unchanged |
| Pivot turn in place | no | no | **yes, new**: tracks turn up to 70°/s when below 1.5 m/s |
| Ramming | none in game | none | **yes, new**: see below |

The steering code turns the hull toward the stick even at a standstill (`GroundVehicleController.Turn`), so a slow pivot partly exists. But at 268°/s it snaps around like a car, and auto-drift kicks in on hard turns above 6 m/s.

### Proposed heavy tank feel [judgment]

- **Where the values live:** a new `Data/Characters/Tank_VehicleConfig.asset`, used by Mossback and Dreadnought only. `CopyVehicleConfig` picks it when the character's role is Tank. **`Torque_VehicleConfig` is not touched**, and neither are Flicker, Clank, Grindstone, Shredline or Siphon.
- **Weight:** the values in the table above. Top speed 11 m/s, 1.2 s to reach speed, slow stops, no auto-drift, high grip.
- **Pivot turn:** below 1.5 m/s, left/right turns the hull in place at up to 70°/s, like tracks. This needs a small new option in `VehicleMovementConfig` (for example `pivotTurnSpeed`, default 0 = off), so other vehicles behave exactly as now.
- **Ramming:** in tank mode only, hitting an enemy bot or PvE unit at 5 m/s or more deals 30 damage and knocks it back at 9 m/s. Each target can be hit once per 1.0 s. Walls and allies are unaffected. This is new code, since the game has no ramming today.
- **Turret independent of the hull:** not needed for aiming in v1, because shots follow the camera's aim, not the hull. A visual turret that turns toward the aim is a polish item for later.
- **Bot tanks:** bots use `altSpeed` 13.5 and shared `altAcceleration` 24. Leave them for now; revisit after the player feel is approved.

---

## 9. Open questions for Ryan

1. Should the eight new characters get their own player gun numbers (recommended), or should the 3x stay and only magazines and range change?
2. Is it OK that bots keep the current slow Squad guns, so bot fights don't get shorter?
3. Should Razorwing get a robot secondary later, to mirror Kestrel's Burst Sidearm?
4. Tank shield: frontal wall that teammates shoot through (recommended), or Dreadnought-style personal dome? Which keyboard key for Ability1?
5. Tank handling: OK to add pivot turning and ramming as new options, and is 11 m/s top speed slow enough?
6. Should Torque and Kestrel stay the strongest guns, or should every role's mirrors end up equal?
