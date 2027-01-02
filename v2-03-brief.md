# Brief: slice v2-03 — Automatic drift on hard turns

**Branch:** `slice/v2-03-auto-drift`, off `slice/v2-02-bot-teams`. Open a PR when done. Save this brief as `v2-03-brief.md` in the repo root in the PR.

## Why
Ryan playtested Torque's car (Jan 1, 2027): hard turns make the car stop dead instead of sliding. Drift currently only triggers while holding **Descend** (`C` / `Left Ctrl` / Gamepad `B`) — players don't discover it. Ryan wants drift to kick in **automatically** on hard turns, like Forza Horizon / arcade racers. No button.

## Current code (for reference)
`Assets/_Project/Scripts/Transform/GroundVehicleController.cs` → `SteerAndDrive()`:
- `drifting = config.driftEnabled && grounded && input.DescendHeld && throttle > 0f && speed >= config.driftMinSpeed && (driftAmount > 0f || |headingError| > 4f)`
- Pulling back (`moveInput.y < -0.35f`) at speed counts as **braking**, and `brakeTime` 0.2 s makes hard back-diagonal turns stop dead.
- Config: `VehicleMovementConfig.cs`, asset `Assets/_Project/Data/Characters/Torque_VehicleConfig.asset` (`lateralGrip` 48, `driftGrip` 15, `driftTurnMultiplier` 1.25, `driftRecoverTime` 0.15, `driftSpeedKeep` 0.85, `driftMinSpeed` 6).

## What to build
1. **Auto-drift trigger.** Drift engages automatically when all are true: grounded, on the gas (throttle > 0), speed ≥ `driftMinSpeed`, and `|headingError|` ≥ a new tunable **`autoDriftAngle`** (start **35°**). Keep drifting while `|headingError|` stays above **`autoDriftExitAngle`** (start **15°**, hysteresis so it doesn't flicker), then recover over `driftRecoverTime`.
2. **Drift mode option.** New enum **`driftMode`**: `Automatic` (default), `Button`, `Both`. Default is `Automatic`-only, so Descend no longer triggers drift in the car.
3. **Hard turns never stop dead.** While steering hard (|headingError| ≥ `autoDriftAngle`) with any forward throttle, a back-diagonal input should NOT count as braking; only pulling (nearly) straight back brakes. Add a tunable **`brakeInputAngle`** (start **150°**: braking only when the wish direction is within ~30° of straight behind the car).
4. **Feel.** Keep existing drift visuals (dust boost, lean). Optional small counter-steer assist: when the stick straightens during a drift, recover smoothly instead of snapping.
5. **Bots.** Bot drivers (v2-02) use the same controller. Make sure auto-drift doesn't make them spin out or stall; if needed, add `allowAutoDrift` to the bot path and default it off for bots.
6. **Package fix (carry forward).** Ensure `Packages/manifest.json` includes `"com.unity.modules.particlesystem": "1.0.0"` (CS1069 compile error otherwise). This is the only allowed change outside `Assets/_Project/`.

## Rules
- Keep code changes inside `Assets/_Project/` (plus the manifest line above). Don't commit local Unity settings files.
- Expose every new value in `VehicleMovementConfig` with tooltips so Ryan can tune it in the Inspector.
- **Don't overwrite Ryan's tuning.** Ryan is hand-tuning `Torque_VehicleConfig` locally (Brake Time → 0.45, possibly Lateral Grip → 30, Drift Grip → 8). Only ADD the new fields to the asset with their defaults; do not change existing values in `Torque_VehicleConfig.asset`. List suggested values in the PR instead.
- Follow `CLAUDE.md` (IP guardrails, family-friendly feel).

## Acceptance
- [ ] Compiles cleanly (no CS errors), SandboxArena and DominationArena both play.
- [ ] Hard turn on the gas above 6 m/s slides into a drift with no button.
- [ ] Gentle turns stay planted (no drift under `autoDriftAngle`).
- [ ] Back-diagonal hard turns slide instead of stopping dead; straight back still brakes and reverses.
- [ ] `driftMode` = Button restores the old hold-to-drift behavior.
- [ ] Bot cars still drive between caches without spinning out.

## What to try (put in PR)
1. Sandbox, Torque car mode, full speed: swing hard left/right — car should slide and keep speed.
2. Light steering at speed — no drift.
3. Hard back-diagonal (S+A / stick back-left) — slide, not a dead stop.
4. Straight back — brakes, then reverses.
5. Tune `autoDriftAngle` 25–45° in Play mode to find the sweet spot.
6. Domination 5v5 on Easy — watch bot cars for spin-outs.
