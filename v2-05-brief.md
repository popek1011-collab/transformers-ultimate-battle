# Brief: slice v2-05 — Varied melee move set (no stamina)

> **Paste to Claude:** `Build slice v2-05 from GitHub issue #22 (varied melee move set, no stamina). Branch off the latest slice branch (v2-04 > v2-03 > v2-02, whichever is newest and includes the #19 fix), save the brief as v2-05-brief.md, and open a PR with the what-to-try list.`

## Why
Ryan playtested melee (Jan 1, 2027): it feels **too arcadey**. Every press is the same attack, so it reads like button-mashing instead of a fight. He wants each swing to look and play differently (down, up, to the side) and to carry weight. **Elden Ring is the feel reference only:** committed swings with clear startup and recovery, and getting hit mid-swing hurts you. **Not in scope:** stamina, poise or posture bars, long multi-hit combo strings, or a full Souls system.

## What to build (in `RobotMeleeController` / `MeleeConfig`, per-character `Melee_Torque` / `Melee_Kestrel` assets)
Replace the single repeated melee (and v1-09's 3-hit auto-chain) with **3 distinct swings plus 1 optional**, each a data entry (`MeleeMove`) in `MeleeConfig`:

| Move | Input (KBM / Controller) | Arc & purpose | Starting values |
|---|---|---|---|
| **Side Swipe** | Tap Melee (`F` / `R3`) | Fast horizontal slash, wide arc. Quick punish. | startup 0.10 s, active 0.10 s, recovery 0.25 s, dmg 1.0×, small knockback |
| **Overhead Slam** | Hold Melee ≥ 0.3 s, then release | Slow downward chop, narrow and deep hitbox that reaches low car-height targets. Breaks armor/shields (e.g. Mossback, Dreadnought) and staggers them. | startup 0.35 s, active 0.12 s, recovery 0.45 s, dmg 1.8×, armorBreak true |
| **Uppercut** | Melee + Jump (`F`+`Space` / `R3`+`A`), or Melee while aiming up at an airborne target | Rising arc that hits hovering or airborne targets up to ~6 m above. Anti-air, and pops ground targets up. | startup 0.18 s, active 0.12 s, recovery 0.40 s, dmg 1.3×, launch up |
| *(optional)* **Lunge Stab** | Melee while sprinting / just after transforming out of vehicle | Forward thrust that carries vehicle momentum into one hit. | startup 0.12 s, active 0.15 s, recovery 0.35 s, dmg 1.4× |

Keep `V` as a second key for Melee. Each move should have its own arc visual and trail, hit sound pitch, and camera-shake amount, so they read as different at a glance.

## Commitment rules (the "weight")
1. **No canceling.** Once a swing starts, you can't cancel startup, active, or recovery into another swing, shooting, transforming, or dodging. This **replaces** v1-09's recovery cancels for melee. Keep a small **input buffer** (~0.15 s) so the next press queues at the end of recovery instead of getting dropped.
2. **Movement during swings.** Slow to ~30% move speed during startup and recovery. Keep the short lunge and target-magnetism from v1-09, but only during startup.
3. **Hit mid-swing = stagger.** If the attacker takes damage during startup or active frames, the swing is interrupted and they're **staggered** for ~0.4 s (flinch animation or tilt, no input). Damage during recovery doesn't stagger. Tunable: `staggerDuration`, `staggerDamageThreshold` (start at 0, so any hit counts).
4. **Hitstop** per move: side 0.04 s, uppercut 0.06 s, overhead 0.09 s. Keep the v1-09 hit reactions and knockback, scaled per move.
5. Bots (v2-02) use the same rules. Give bots a simple choice: side swipe by default, overhead vs Tank-role targets, uppercut vs airborne targets.

## Family-friendly
- Tap-only play must still work (a 6-year-old spamming one button gets Side Swipes that feel fine).
- `kidAssist` option: wider hitboxes, a 0.2 s stagger, and a longer input buffer.

## Rules
- Changes inside `Assets/_Project/` only. Keep the particle-system line in `Packages/manifest.json`. Don't commit local Unity settings files.
- Every timing, damage, and arc value is tunable in the Inspector via `MeleeConfig` / `MeleeMove` with tooltips.
- Don't overwrite Ryan's local tuning in `Torque_VehicleConfig`.
- No stamina, no poise bar, no combo strings beyond one queued follow-up.

## Acceptance
- [ ] Three clearly different swings on KBM and controller, each with its own arc, speed, and feel.
- [ ] Swings can't be canceled; a buffered press fires right after recovery.
- [ ] Getting hit during startup or active interrupts and staggers the attacker; getting hit during recovery doesn't.
- [ ] Overhead hits low car-height targets and breaks armor; uppercut hits hovering Kestrel/Razorwing-height targets.
- [ ] Bots use the move set and the stagger rules.
- [ ] Compiles clean; Sandbox and Domination both play.

## What to try (put in PR)
1. Sandbox as Torque: tap `F` (side swipe), hold and release `F` (overhead), `F`+`Space` (uppercut). Each should feel distinct.
2. Mash `F`: it shouldn't machine-gun. Each swing finishes before the next one starts.
3. Let a bot hit you mid-overhead: you should stagger.
4. Overhead a dummy in car mode (low target), and uppercut Kestrel hovering at low altitude (switch characters or use a bot).
5. Domination 5v5 on Easy: watch bots pick different swings.
6. Tune startup and recovery in Play mode until it feels weighty but not sluggish.

