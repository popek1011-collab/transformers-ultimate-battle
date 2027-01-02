# Design proposal: rockets on flyer and tank alt-modes (Jan 2, 2027)

**Status: approved by Ryan on January 2, 2027, pending any final review he wants. Starting numbers remain playtest values.**
All numbers below are design judgment (starting points for playtest), not measured.

## The idea
Swap the alt-mode machine gun for rockets on the two **air** characters and the two **tanks**. All other ground vehicles keep machine guns.

| Character | Team | Role | Alt-mode | Alt-mode weapon |
|---|---|---|---|---|
| Kestrel | Vanguard | Marksman | Hover VTOL | **Rockets** |
| Razorwing | Syndicate | Marksman | Hover helicopter | **Rockets** |
| Mossback | Vanguard | Tank | Tank | **Rockets** |
| Dreadnought | Syndicate | Tank | Tank | **Rockets** |
| Torque | Vanguard | Brawler | Car | Machine gun |
| Grindstone | Syndicate | Brawler | Wrecking rig | Machine gun |
| Flicker | Vanguard | Speedster | Scout car | Machine gun |
| Shredline | Syndicate | Speedster | Sport bike | Machine gun |
| Clank | Vanguard | Support | Ambulance | Machine gun |
| Siphon | Syndicate | Support | Tow truck | Machine gun |

Mirrored per team (both flyers and both tanks), so the teams stay even. Note: the call suggested Flicker, Shredline and only Dreadnought; Flicker and Shredline are ground speedsters, and Mossback is Dreadnought's mirror, so this doc uses the two flyers plus both tanks.

## Identity pitch
- **Flyers (Kestrel, Razorwing): air-to-ground strike.** Machine guns from the air feel like a weaker version of the ground cars. Rockets give the flyer a clear job: swoop in over a cache, fire a salvo, pull away. Readable for kids ("the plane drops rockets").
- **Tanks (Mossback, Dreadnought): area denial.** Instead of a rolling bullet sponge, the tank lobs heavy rockets that make standing on a cache dangerous. Pairs with the new shield wall: the shield protects, the rockets push enemies off.
- **Ground cars keep machine guns:** sustained close-range fire suits brawling, chasing and supporting. Keeps the two weapon feels distinct by role.

## Starting numbers (design judgment)
| | Flyer rockets | Tank rockets |
|---|---|---|
| Fire pattern | 2-rocket salvo | Single heavy rocket |
| Direct hit damage | 28 per rocket | 50 |
| Splash damage (edge → center) | 8 → 16 | 12 → 28 |
| Blast radius | **2.0 m** | **2.5 m** |
| Arming distance | **5 m** | **6 m** |
| Projectile speed | 55 m/s | 40 m/s |
| Rate | 1 salvo / 1.3 s | 1 / 1.6 s |
| Magazine / reload | 4 salvos / 2.5 s | 4 / 2.8 s |
| Knockback | small | medium |

Targets: alt-mode stays weaker than robot mode (existing rule). Sustained alt-mode DPS should land near the alt values in docs/balance-review-jan2.md; tune after the balance pass merges.

## Splash near teammates (main risk)
- Caches are where everyone crowds, so splash stacks: one rocket can hit 3–4 players, and Ben gets blown up repeatedly.
- **Tight blast radius** (2.0–2.5 m, about one robot wide) so splash rewards aim instead of spam.
- **Arming distance** (5–6 m): inside it, the rocket does direct-hit damage only, no splash. Stops point-blank splash on enemies you're brawling and your own teammates next to you.
- **No friendly damage and no self-damage** from splash (recommend keeping friendly fire off). Teammates still see and feel the blast, so keep their knockback at zero.
- Splash doesn't pass through walls, lane walls or the Tank shield.
- Big, slow-ish, glowing projectiles with a trail so kids can see and dodge them.
- Kid Assist / Easy: the existing reduced damage to the player also applies to splash.

## Decisions
- **No machine gun backup (approved by Ryan, Jan 2, 2027).** Kestrel, Razorwing, Mossback and Dreadnought get rockets only in vehicle/flying form, with no secondary machine gun, to keep controls simple. Robot mode keeps its current gun.
- **Targeting (approved by Ryan, Jan 2, 2027).** Mouse and keyboard: dumb-fire. Controller with the kid-friendly profile (Kid Assist on): lock-on to the nearest enemy in front of the reticle. A standard controller without Kid Assist uses dumb-fire plus the existing controller aim assist (Ryan deferred to the designer's judgment, Jan 2, 2027).
- **Splash targets (approved by Ryan, Jan 2, 2027).** Rocket splash hits both enemy players/bots and PvE units (troopers, guardians, the Warden), with normal damage. Still no splash damage to teammates or yourself.
- **Ammo (approved by Ryan, Jan 2, 2027).** No ammo pickups for now; rockets use magazine plus reload only. Pickups may be added later if balance needs it.

## Open questions for Ryan
None. All questions resolved Jan 2, 2027.

## Implementation details (design defaults, tune in playtest)
- **Lock-on (Kid Assist controller only):** locks the nearest enemy (player, bot or PvE) inside a 12° cone around the reticle within 45 m, after 0.4 s on target. A ring closes on the target, then turns solid. Rockets home gently (max 90°/s turn) and can still miss a target that dodges hard. The lock drops if the target leaves the cone for 0.5 s or breaks line of sight.
- **Bots:** bots fire rockets dumb-fire with a lead on the target's movement, prefer targets standing on caches, and won't fire inside the arming distance.
- **Supersedes the balance pass for these alt-modes:** the PR #33 balance prompt sets alt-mode machine-gun values for Mossback, Dreadnought and Razorwing, and Kestrel keeps her tuned gun. This slice replaces all four alt-mode guns with rockets. Robot-mode guns are unchanged.
- **Feedback:** a distinct launch whoosh, a glowing trail, a chunky team-colored explosion that fits the synth-rock sound and Hi-Fi Rush style, and a hit marker on splash hits. No camera shake for the shooter; keep it small for the target.
- **HUD:** a rocket magazine counter (4 pips) and a reload ring replace the machine-gun ammo readout in alt-mode.

## Playtest plan (Ryan, tonight or tomorrow, Jan 2-3, 2027)
Rockets aren't built yet, so this runs in two passes.

**Pass 1: weapon-feel playtest on PR #33** (after the camera and balance prompts land)
- Play each of the 10 characters' robot guns and alt-mode guns. Does any feel too strong or too weak? Are the mirror pairs even (Torque/Grindstone, Kestrel/Razorwing, and so on)?
- Tank shield wall (RB / Left Alt): easy to place, useful at a cache, readable for Ben?
- Tank handling: heavy, no drift, turning in place, ramming.
- Kid camera in robot, car and air mode, with Kid Assist on and off.

**Pass 2: rocket feel** (after the rocket slice is built)
- Kestrel and Razorwing in flying form, Mossback and Dreadnought in tank form.
- Each input: mouse and keyboard (dumb-fire), regular controller (dumb-fire with aim assist), controller with Kid Assist (lock-on).
- Check: splash at crowded caches, arming distance, lock-on speed and range, whether rockets out-damage robot mode (they shouldn't), rocket HUD readability, and whether bots use rockets sensibly.

## Next step
Approved. Write one Claude prompt for this as its own slice after PR #33 (with the balance pass) merges, since it touches the same weapon data.
