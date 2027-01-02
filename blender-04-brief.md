# Brief: blender-04 — Shredline, Grindstone and Siphon models (Blender, scripted)

**Branch:** `art/blender-04-syndicate-models`, cut from `art/blender-03-roster-models` (PR #16, which sits on #12). Open a PR against `art/blender-03-roster-models`. Do not merge anything.

## Goal
Build first-pass, game-ready, low-poly models of three Syndicate characters, robot mode and alt-mode, the same way as blender-02 and blender-03. Art files only: no gameplay code or scenes.

## Source art (on `main`, checked out into this branch)
- `docs/concept-art/shredline.jpg`, `grindstone.jpg`, `siphon.jpg`
- `docs/concept-art/syndicate-notes.md` (separate parts, and which view to trust when a sheet disagrees with itself)
- `docs/ROSTER.md` for naming rules. Updated in this slice: Shredline (formerly Razorwind) is a sport bike and Siphon is a tow truck.

## Characters

| | Robot height | Alt-mode (all ground) |
|---|---|---|
| Shredline — Speedster | 4.3 m | Sport motorcycle |
| Grindstone — Brawler | 4.8 m | Heavy wrecking rig, six wheels |
| Siphon — Support | 4.4 m | Armored tow truck, six wheels |

## Style
- Robots are tall, lean and serious like Kestrel, never chibi. Grindstone is the broad one, but still upright.
- Robots get light wear and tear. Vehicles stay clean.
- No off-limits names or symbols, no faction badges, no medical cross.

## Decisions from review
- Shredline's 3.2 m bike is fine for now. Vehicle scale gets tuned in playtest.
- Siphon's tow boom is folded back behind his left shoulder, below head height, so it doesn't block the camera.
- Grindstone's Scrap Sprayer on the rig's right side is approved.

## Deliverables
1. `Art/Blender/Scripts/build_shredline.py`, `build_grindstone.py`, `build_siphon.py`: each rebuilds its character from an empty scene. Reuse `mech_toolkit.py`, `mech_parts.py` and the `build_*.py` patterns.
2. `Art/Blender/<Name>/<name>.blend`
3. `Assets/_Project/Art/Models/<Name>/<Name>_Robot.fbx` and `<Name>_Alt.fbx`
4. Front and back preview renders of both modes in `docs/concept-art/models/`

## Budgets and export rules (same as #16)
- Robot up to 8,000 triangles, alt-mode up to 6,000. Mostly quads, flat-color materials, no textures.
- Real size in metres, standing on height 0 at the origin, facing +Z in Unity.
- Every moving part is its own object, pivoted at its joint, with zero rotation and scale 1.
- Robots: Pelvis, Torso, Head, and left/right Arm, Forearm, Hand, Leg, Shin and Foot, plus weapons and gadgets.
- No rig or animation. Robots are posed for the pictures only.

## Done when
- All three scripts run from an empty scene with no errors, and all six models are within budget.
- The FBX files read back at the right size, on the ground and facing forward.
- The PR has specs, open questions and the Unity check steps. Ryan checks the Unity import.
