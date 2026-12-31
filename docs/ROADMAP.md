# MetalShift: Ultimate Battle — Roadmap

Status as of December 30, 2026. As of this date, Claude Code does all coding from slice briefs at the repo root (`vX-YY-brief.md`). Design details are in [GDD.md](GDD.md). Characters and kits are in `docs/ROSTER.md`.

| Slice | Scope | Status |
| --- | --- | --- |
| `v1-01` | Sandbox scaffold, third-person camera, dual input | Done — merged on `main` |
| `v1-02` | Fluid robot shooting & target dummies | Done — merged on `main` |
| `v1-03` | Instant Robot ↔ Car transformation (Torque) | Done — merged on `main` |
| `v1-04` | Vehicle shooting & power tradeoff | Done — merged on `main` |
| `v1-05` | Air transformation & flight ceiling (Kestrel) | Done — merged on `main` |
| `v1-06` | AI combat loop with health, health regeneration, and respawns | Done — merged on `main` |
| `v1-07` | Retuned car physics, Pause/Controls overlay, and Windows `.exe` build tool | Done — merged on `main` |
| `v1-08` | Melee + Secondary Weapons — brief: [`/v1-08-brief.md`](../v1-08-brief.md) | In progress |
| `v2-01` | Domination arena with 3 Flux Core caches + HUD rebrand | Planned |
| `v2-02` | 5v5 Vanguard vs Syndicate AI squads | Planned |
| `v2-03` | Hybrid PvE: Cache Guardians, Trooper Waves, Mid-Match Boss with 45 s team buff; no item shop | Planned |
| `v2-04` | Match flow and polish | Planned |
| `v2-05` | Automated PlayMode QA suite | Planned |
| Post-v1 art | Character 3D models via the Blender pipeline | Planned |

## v1-08 — Melee + Secondary Weapons

Robot Mode secondary weapon swap (for example, Torque Scatter Cannon and Kestrel Burst Pistol) plus close-range pop-out melee (`R3` / `F` / `V`). Firing or melee interrupts a transformation smoothly. Transformations have no invulnerability frames, and melee needs downward hitbox coverage against low-profile Car Mode targets. See the [v1-08 brief](../v1-08-brief.md).

## v2 — Domination and hybrid matches

- **v2-01:** Domination arena with 3 Flux Core caches, plus the HUD rebrand to MetalShift: Ultimate Battle names (Vanguard, Syndicate, Flux Cores). Scoring is by hold time: controlling more caches increases the score tick rate. The first team to reach the target score wins.
- **v2-02:** Symmetric 5v5 AI squads, Vanguard heroes vs Syndicate villains, starting on even footing.
- **v2-03:** Neutral Cache Guardians defend uncaptured zones, light Trooper Waves push between caches, and a timed Mid-Match Boss grants a 45-second team damage and speed buff. No item shop. PvE and PvP happen in the same match.
- **v2-04:** Match flow and polish. The match design includes fast early respawns (3–5 s), scaling slightly near match end.
- **v2-05:** Automated PlayMode QA suite.

## Deferred flight controls

Kestrel's flight controls are to be reworked in a later slice so her air mode behaves as a hovering VTOL gunship: she can fly up to the height cap and move forward, back, and side to side like a drone. This rework is not part of v1-08 (Dec 30, 2026).

## Character 3D models

Staged Blender assembly-line workflow: 3-view orthographic concept sheet → piece-by-piece Blender Python modeling with named/pivoted parts → Unity FBX export + URP cel-shader/outlines. Pilot on Torque first, then save as a reusable Skill to build the remaining roster characters (10 total). No specific slice is assigned to this work. Check [concept-art/README.md](concept-art/README.md) for art fixes pending before modeling.

## Other deferred work

Sound effects and the synth-rock soundtrack are deferred to post-v1. No progression or unlocks between matches are planned; the roster is fixed.
