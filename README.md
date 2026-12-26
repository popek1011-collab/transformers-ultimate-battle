# Transformers Ultimate Battle

Prototype v1 combat sandbox for Unity 6 LTS (`6000.7.1f1`, Universal 3D / URP). Target: Windows PC 64-bit.

## Open the project

1. Install Unity Hub and Editor **6000.7.1f1**.
2. Add this folder as a project and open it.
3. Open `Assets/_Project/Scenes/SandboxArena.unity` and press Play.

`SandboxArena` is the startup scene in Build Settings and in the Windows Build Profile. The template `Assets/Scenes/SampleScene.unity` is kept in the project and left unmodified.

If the greybox scene or Torque prefab ever need a refresh, use **Transformers Ultimate Battle > Rebuild Sandbox Arena**.

## Playtest (Ryan)

Use both a gamepad and keyboard/mouse. The corner HUD should swap between `Input: Gamepad` and `Input: Keyboard & Mouse` as soon as you use the other device.

| Action | Gamepad | Keyboard / Mouse |
| --- | --- | --- |
| Move | Left Stick | WASD |
| Look | Right Stick | Mouse delta |
| Jump | A / Cross | Space |
| Primary Fire (stub) | Right Trigger | Left Click |
| Transform (stub) | Y / Triangle | Left Shift or E |
| Ability 1 (stub) | RB | Q |
| Ability 2 (stub) | LB | F |

Checklist:

- Walk the courtyard, low cover, high cover, both raised platforms, and the boundary walls.
- Confirm the over-the-shoulder camera follows smoothly and pulls in when a wall is behind Torque.
- Jump and land with a heavy, snappy arc: hold Jump to clear both raised platforms, tap Jump for a short hop, and confirm there is no leftover slide after releasing move.
- Hot-swap controller and keyboard/mouse and confirm the HUD label updates.
- Esc unlocks the mouse cursor; click the Game view to lock it again.

Combat, transformation, audio, and final art are out of scope for this slice.
