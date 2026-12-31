# MetalShift: Ultimate Battle — Pre-Production Doc

Finalized pre-production design specification for Ryan Popek's co-op transforming-mech action game, MetalShift: Ultimate Battle (Vanguard vs. Syndicate, Flux Cores). Prototype v1 (v1-01–v1-07) complete on main.

**Signed off — Prototype v1 complete, Dec 27 design update added.** Pre-production signed off by Ryan Popek on December 26, 2026. Prototype v1 (`v1-01`–`v1-07`) is merged on `main`; updated December 27, 2026 with War for Cybertron melee/secondary combat rules, streamlined hybrid PvE-PvP Domination design, and Hasbro IP guardrails.

> **Note (Dec 30, 2026):** Claude Code now does all coding. Game Design handles design, slice briefs, and concept art.

> **Roster:** see `docs/ROSTER.md`.

## Contents

1. [Working Title & Pitch](#1-working-title--one-line-pitch)
2. [Genre, Perspective & Visual Vibe](#2-genre-perspective--visual-vibe)
3. [Platform & Controls](#3-target-platform--controls)
4. [Core Gameplay Loop & Transformations](#4-core-gameplay-loop--transformations)
5. [Win / Lose & Progression](#5-win--lose-condition--progression)
6. [Setting, Roster & Tone](#6-setting-roster--tone)
7. [Sound & Music Vibe](#7-sound--music-vibe)
8. [Prototype v1 Scope & Deferrals](#8-prototype-v1-must-haves-vs-save-for-later)
9. [Reference Games](#9-reference-games)
10. [Resolved Design Decisions](#10-resolved-design-decisions)
11. [Pre-Production Readiness Checklist](#11-pre-production-readiness-checklist)

## 1. Working Title & One-Line Pitch

- **Official Title:** MetalShift: Ultimate Battle (locked Dec 28, 2026)
- **Status:** Signed Off — Dec 26, 2026
- **Owner:** Ryan Popek

A PC co-op multiplayer transforming-mech action game built around combat concepts from Transformers: War for Cybertron, where players team up in 5v5 hybrid PvE and PvP matches.

## 2. Genre, Perspective & Visual Vibe

- **Genre:** Co-op multiplayer hero-shooter action (hybrid PvE and PvP in the same match)
- **Camera Perspective:** Third-person (confirmed)
- **Visual Vibe:** Stylized cartoon aesthetic
- **Art Style Reference:** Hi-Fi Rush
- **Surface Wear (Dec 28, 2026):** Robots get moderate stylized battle wear: chipped paint edges showing gunmetal, scuffs, small dents, scorch marks near thrusters, and grime in the panel seams. They should read as veteran fighters, not rusty or wrecked. Vehicle and jet alt-modes stay mostly clean, with only a few light chips and scuffs.
- **3D Art Pipeline (Post-v1):** Staged Blender assembly-line workflow: 3-view orthographic concept sheet → piece-by-piece Blender Python modeling with named/pivoted parts (for clean Robot ↔ Car/Jet articulation) → Unity FBX export + URP cel-shader/outlines. Pilot on Torque first, then save as a reusable Skill to build the remaining 9 roster characters.

> **Note (Dec 30, 2026):** All robot art follows Kestrel's tall, lean, serious style, not chibi or goofy (decided Dec 29, 2026). See [concept art](concept-art/README.md).
>
> **Note (Dec 30, 2026):** Where this section mentions jets, air alt-modes are now hovering VTOL gunships (Dec 28, 2026; see Section 4).

## 3. Target Platform & Controls

- **Target Platform:** PC
- **Input Support:** Controller and keyboard + mouse (both supported)
- **Accessibility Goal:** Family-friendly controller scheme so Ryan's son can play comfortably

## 4. Core Gameplay Loop & Transformations

- **Match Format:** 5v5 symmetric teams, even from the drop, battling over Flux Core caches
- **PvE + PvP Structure:** Combined in the same match (hybrid style like Smite and Deadlock)
- **Scoring:** Hold-time domination — controlling more caches increases score tick rate
- **Forms & Alt-Modes:** Universal Robot mode plus one alt-mode per character: Vehicle (car) OR Air (hovering VTOL gunship)
- **Air Mode Handling (Dec 28, 2026):** Air alt-modes are hover craft, not jets: they fly up to the height cap but move forward, back, and side to side like a drone, matching the game's strafe controls. Kestrel's alt-mode is now a Hover Gunship.
- **Movement Speed:** Faster movement in vehicle mode, slower in robot mode
- **Transform Rules:** Free transformation at any time with no cooldown or energy cost
- **Core Combat Feel:** Fluid shooting, arm-morphed Primary + Secondary Robot guns, pop-out role melee (R3 / F / V), and super cool, fun transformations
- **Transform Combat Rules:** Instant transform-to-attack canceling (fire or melee interrupts transform smoothly), no transform invulnerability frames, and downward melee hitbox coverage against low-profile Car Mode targets
- **Form Combat Tradeoff:** Shooting works in vehicle/air mode with lower power; robot mode grants Primary + Secondary weapons, melee, and improved accuracy
- **Hybrid PvE Layer (v2):** No complex item shop — neutral Cache Guardians defending uncapped zones, light Trooper Waves pushing between caches, and a timed Mid-Match Boss granting a 45-second team damage/speed buff
- **Respawn Pacing:** Fast early respawns (3–5 s) to keep action flowing for all ages, scaling slightly near match end so final teamfights can swing the score

Two symmetric 5-player squads drop in on even footing, fighting PvE threats and rival players in the same match to capture and hold 3 resource caches. Zero-cooldown Car and Air alt-modes shrink travel time between skirmishes and objectives, while Robot mode delivers full Primary + Secondary gunplay and close-range pop-out melee.

> **Note (Dec 30, 2026):** [Driving, Hover and Melee Feel](research-feel-driving-flight-melee.md) is a v1 input for vehicle and hover feel, transformation continuity, camera behavior and melee feel.

## 5. Win / Lose Condition & Progression

- **Win Condition:** Reach the target score by holding Flux Core caches over time; more caches held accelerates score gain
- **Lose Condition:** Opposing team reaches the score target first
- **Progression:** Fixed roster with no unlocks between matches

## 6. Setting, Roster & Tone

- **Character Designs:** Original mech designs (avoids copyright issues with official Transformers IP)
- **Factions:** Vanguard (heroes) vs. Syndicate (villains)
- **Prototype Roster:** Fixed roster of 5 heroes and 5 villains (10 total)
- **Kit Balance:** Asymmetric character kits with a mirrored 5-role structure across both factions
- **Tone:** Upbeat, stylized Saturday-morning cartoon energy matching the Hi-Fi Rush visual direction

| Role Archetype | Specialty & Team Job |
| --- | --- |
| Frontline Tank | High health pool; absorbs pressure and anchors Flux Core cache objectives |
| Speedster / Flanker | Fast hit-and-run mobility (Bumblebee vibe); ambushes backlines and grabs open caches |
| Ranged Marksman | Steady gun-damage dealer; controls lanes and punishes exposed targets from range |
| Brawler / Bruiser | Tough close-range fighter; leads pushes and disrupts enemies up close |
| Support / Healer | Heals and buffs teammates to swing team fights and sustain objective holds |

### IP & Copyright Guardrails (Pre-Release Naming)

- Off-limits Hasbro marks to replace before any public release: Transformers, Autobot, Decepticon, Cybertron, Energon (actively used across Hasbro/Skybound's Energon Universe), faction shield logo shapes, and recognizable G1/movie silhouettes
- Safe to keep: the transforming-mech genre, free-form Robot ↔ Vehicle/Air gameplay, everyday verbs (transform/shift), and original names like Torque and Kestrel
- Locked Original Title (Dec 28, 2026): MetalShift: Ultimate Battle
- Locked Original Factions (Dec 28, 2026): Vanguard (heroes) vs. Syndicate (villains)
- Locked Original Resource (Dec 28, 2026): Flux Cores (Flux Core caches)

## 7. Sound & Music Vibe

- **Music Direction:** Synth-heavy electronic with a rock vibe
- **Prototype v1 Status:** Deferred to post-v1

## 8. Prototype v1 Must-Haves vs. Save for Later

Prototype v1 is tightly scoped to prove the core feel of free-form transforming and fighting before building match rules, audio, or meta systems.

### Must-Haves for Prototype v1

- Cool, free-form transformations (universal robot mode plus each character's chosen alt-mode: car OR helicopter/airplane) as the headline feature

  > **Note (Dec 30, 2026):** Air alt-modes are hovering VTOL gunships, not forward-only jets (Dec 28, 2026; see Section 4).

- Fluid, responsive shooting feel alongside the transformations as a core v1 playability bar
- Clear form combat tradeoff: vehicle mode can shoot with lower power while robot mode grants better weapons and improved accuracy
- Combat sandbox only to test movement, transforming, and fighting feel
- PC playable with both family-friendly controller controls and keyboard + mouse
- Next combat-sandbox slice (v1-08, queued): Robot Mode Secondary Weapon swap (e.g., Torque Scatter Cannon, Kestrel Burst Pistol) + close-range pop-out Melee (R3 / F / V) with transform-to-attack cancel

### Save for Later (Out of Scope for v1)

- Domination match mode and Flux Core cache scoring loop
- Progression system (none planned between matches)
- Sound effects and synth-rock soundtrack

## 9. Reference Games

| Game | What We Are Borrowing |
| --- | --- |
| Transformers: War for Cybertron | Core transforming-mech combat concepts |
| Call of Duty | Domination match structure and hold-time scoring formula |
| Smite | Hybrid PvE and PvP match mechanics in a single match |
| Deadlock (Valve) | Hybrid PvE and PvP match mechanics in a single match |
| Hi-Fi Rush | Stylized cartoon art direction and visual energy |

## 10. Resolved Design Decisions

All five pre-production questions were finalized by Ryan Popek on Dec 26, 2026.

| Decision | Detail | Date | Status |
| --- | --- | --- | --- |
| Team size locked at 5v5 | Symmetric 5v5 teams starting even from the drop. | Dec 26, 2026 | Resolved |
| Shared-match hybrid PvE + PvP | PvE and PvP happen in the same match, following Smite and Deadlock. | Dec 26, 2026 | Resolved |
| Free-form transformations (Robot + Vehicle OR Air) | Robot mode is universal, and each character has either a vehicle alt-mode (car) OR an air alt-mode (helicopter or airplane) — not all three on one character. Faster movement in vehicle mode, slower in robot mode; transform freely anytime with no cooldown or energy cost. | Dec 26, 2026 | Resolved |
| 10-character fixed roster (5 heroes, 5 villains) | Mirrored 5-role structure (Tank, Speedster/Flanker, Ranged Marksman, Brawler/Bruiser, Support/Healer) with asymmetric character kits. | Dec 26, 2026 | Resolved |
| Third-person camera & placeholder working title | Third-person camera confirmed; working title remains Transformers Ultimate Battle for now. | Dec 26, 2026 | Resolved |
| War for Cybertron melee & dual-weapon combat rules | Added Robot Mode Primary + Secondary arm-morphed weapons, role-specific pop-out melee (R3 / F / V) with downward hitbox coverage against Car Mode, instant transform-to-attack canceling, and zero transform i-frames (queued as Slice v1-08). | Dec 27, 2026 | Resolved |
| Streamlined hybrid PvE-PvP Domination loop (no item shop) | 3 capture caches paired with neutral Cache Guardians, light Trooper Waves, a timed Mid-Match Boss granting a 45-second team buff, and fast 3–5 s early respawns so matches stay fast and kid-friendly. | Dec 27, 2026 | Resolved |
| Air alt-modes become hovering gunships | Because players can strafe and backpedal, air alt-modes switch from forward-only jets to hovering VTOL gunships that move in any direction. Kestrel's Recon Jet becomes a Hover Gunship; her flight controls get reworked in a later slice. | Dec 28, 2026 | Resolved |
| Copyright-safe IP guardrails & official naming locked | Replaced all Hasbro placeholder terms with official original names: MetalShift: Ultimate Battle (title), Vanguard vs. Syndicate (factions), and Flux Cores (resource/caches). | Dec 28, 2026 | Resolved |

> **Note (Dec 30, 2026):** The Dec 28, 2026 air rule supersedes the earlier airplane option in the Dec 26 transformation decision: air alt-modes are hovering VTOL gunships.

## 11. Pre-Production Readiness Checklist

Recorded status as of Dec 26, 2026. Updated by Game Design as items close.

- [x] Every template section filled or marked open with a named owner — All 10 sections complete
- [x] Scope tight enough that Prototype v1 could ship in a few months — Combat sandbox + transformations only; domination, progression, and sound deferred
- [x] Every open question written down and resolved — All 5 open questions answered on Dec 26, 2026
- [x] Ryan reviews the full pre-production spec and gives sign-off — Signed off by Ryan Popek on Dec 26, 2026 — coding and build-team assembly wait for a separate explicit go-ahead

> **Note (Dec 30, 2026):** Prototype v1 has since been built, and Claude Code now does all coding.
