# Brief: slice v2-04 — Domination lanes that work for flyers

**Branch:** `slice/v2-04-lane-walls`, off the latest `slice/v2-02-bot-teams` (after the issue #19 fix), or off `slice/v2-03-auto-drift` if that's merged or further along. Save this brief as `v2-04-brief.md` in the PR.

## Why
Ryan playtested Jan 1, 2027: with flying, the Domination map has no real lanes. The arena is 100 × 100 m (`DominationArenaLayout.HalfSize = 50`) with 32 m outer walls, but Kestrel's flight ceiling is ~11.5 m (`Kestrel_FlightConfig`: softCeiling 11, hardCeiling 11.5). The interior lane dividers are lower than the ceiling, so flyers float over everything and skip the lanes.

**Decision:** fix it with taller lane walls and overhead cover, not a bigger map. Keep the map size (100 m); only grow to at most 120 m if ground vehicles feel cramped at full speed.

## What to build (in `DominationArenaLayout` / `DominationArenaBuilder`)
1. **Tall lane dividers.** Main lane-separating walls become **15 m** tall (new constant `LaneWallHeight`, tunable), above the flight ceiling, so flyers must use lanes or go around. Add gaps/doorways so lanes still connect at sensible crossing points near each cache.
2. **Keep low cover for ground play.** Existing low/high cover blocks stay (cars still get jumps and flank routes). Drive-over platforms and ramps stay.
3. **Overhead cover.** Add 2–3 **bridges/overhangs** (about 9–10 m up, under the ceiling) over lanes near B and on the flanks, so hovering above a fight isn't always safe and there's cover from flyers.
4. **Cache airspace.** Each cache (A/B/C) keeps open airspace directly above it up to the ceiling so Kestrel/Razorwing can still capture from the air.
5. **Symmetry.** Keep the layout mirror-symmetric for both teams (the existing mirroring code).
6. **Bots.** Update the `SquadWaypointGraph` routes/nodes so ground and air bots path through the new lanes and gaps; air bots must not try to fly through tall walls. Re-check `RouteClearance`.
7. **Readability.** Tall walls use a distinct material/tint from low cover so lanes read clearly from the high camera; lane-wall tops shouldn't block the camera badly (test camera occlusion and fade or lower wall sections that block the view if needed).

## Rules
- Changes inside `Assets/_Project/` only (plus keeping `"com.unity.modules.particlesystem": "1.0.0"` in `Packages/manifest.json`). Don't commit local Unity settings files.
- All new heights and sizes as named, tunable constants or config values.
- Don't change flight ceiling values; the walls adapt to the ceiling, not the reverse.
- Rebuilding via `MetalShift > Build Domination Arena` must regenerate everything and still link every reference (see issue #19).

## Acceptance
- [ ] Kestrel at max altitude cannot fly over the main lane dividers.
- [ ] All 3 caches reachable by ground and air; captures from the air still work.
- [ ] Cars can still drive all lanes, use ramps and platforms at full speed without snagging.
- [ ] Bots on both teams path through lanes and gaps with no getting stuck (watch a full Easy match).
- [ ] Camera doesn't get blocked badly by tall walls.
- [ ] Layout is symmetric; Console is clean after Build Domination Arena and Play.

## What to try (put in PR)
1. Build Domination Arena, then Play as Kestrel: climb to max and try to cross lanes. You should be blocked except at gaps and over caches.
2. Fly under the bridges near B and use them as cover.
3. Torque: drive every lane at full speed, hit the ramps, and check the crossings.
4. Watch a full 5v5 Easy match for bots stuck on walls.
5. Check the camera near tall walls.

