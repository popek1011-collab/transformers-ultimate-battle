# Brief: blender-01 — Fox Scout first-pass 3D models (Blender, scripted)
Branch: art/blender-01-fox-scout. Open a PR to main when done. Do NOT touch gameplay code or scenes.

## Goal
Build first-pass, game-ready, low-poly 3D models of Ben's Fox Scout (Vanguard Speedster/Flanker, name TBD) in both forms using Blender's Python API (bpy), so Ryan can review them in Blender and drop them into Unity later. This is a quality test before modeling the rest of the roster.

## Source art (read first)
- docs/concept-art/fox-scout.jpg (approved sheet: robot front/side/back + sports car views)
- docs/ROSTER.md, "Fox Scout" entry
- Style rule: robot mode matches Kestrel's style (tall, lean, serious proportions, not chibi or goofy). Stylized cartoon look like Hi-Fi Rush: clean shapes, bold flat colors, light bevels. A little wear on the robot is OK; the car stays clean.

## Design facts
- Colors: orange (primary), white, charcoal, cyan accents/visor glow.
- Robot: fox-ear helmet fins, cyan visor, lean speedster build. Small blaster pistol (right hand), energy dagger with cyan blade (left hand or hip).
- Car: low sleek sports car with a pop-up roof cannon that tucks flush into the roof and raises up (separate object, pivot at its hinge).
- One alt-mode only (ground). No wings anywhere.

## Deliverables
1. Art/Blender/Scripts/build_fox_scout.py: one re-runnable script that builds everything from an empty scene (blender --background --python ...). Proportions and colors as named constants at the top.
2. Art/Blender/FoxScout/fox_scout.blend
3. Assets/_Project/Art/Models/FoxScout/FoxScout_Robot.fbx (~2.6 m tall, feet at origin, facing +Z for Unity) and FoxScout_Car.fbx (wheels at origin, facing +Z). Separate child objects for moving parts: wheels and roof cannon (car); head, arms, pistol, dagger (robot).
4. Flat-color materials: Orange, White, Charcoal, Cyan_Emissive. No textures.
5. Preview renders at docs/concept-art/models/fox-scout-robot.png and fox-scout-car.png (3/4 view, plain background). Put them in the PR description.

## Budgets
Robot ≤ 8k tris, car ≤ 6k tris. Clean, mostly quad topology, applied scale, sensible origins. No rig, animation or transform animation yet.

## Rules
- Follow CLAUDE.md (no Transformers/Autobot/Decepticon/Cybertron/Energon names or Hasbro logos; original silhouettes).
- If Blender isn't in your environment, install it headless (4.x LTS) and note the version in the PR.
- Only change files in Art/Blender/, Assets/_Project/Art/Models/FoxScout/, docs/concept-art/models/, plus the brief file.
- If the sheet is ambiguous, pick the cleanest read and list it under "Open questions" in the PR.

## Acceptance
- Script rebuilds both models from an empty scene with no errors.
- Robot reads as a tall, lean, serious fox speedster with ear fins, cyan visor, pistol and dagger.
- Car reads as a sleek orange sports car with a tucked, hinged roof cannon.
- FBX files import into Unity at the right scale and facing (Ryan checks).
- Preview renders are in the PR.
