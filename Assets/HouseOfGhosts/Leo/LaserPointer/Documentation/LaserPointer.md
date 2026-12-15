# House of Ghosts laser pointer

The pointer you aim at menus with. It replaces the thin line that ships with the XR Interaction Toolkit (XRI).

## What was wrong with the old one

Read from the XRI sample prefab and from the rig code, and compared with a render of the old pointer on the main menu:

- It was a plain line 4 to 5 mm wide, with no cursor at the end, so there was nothing that marked the spot you were pointing at.
- Its colour was a pale ivory white, the same family as the menu text and the gold frames it was drawn across.
- It faded to fully transparent towards the hand.
- It only appeared exactly on a button. Menu backgrounds do not receive the pointer, so it switched off in the gaps between buttons and next to them, and came back on the next button.

It was not hidden behind the menus: the XRI prefab gives it a sorting group (order 30005) that draws it over them. In the flat comparison render the old line can be seen; the difference in a headset has not been looked at.

## What the new one does

- A beam with a bright core, a glow and a dark rim, so it reads on dark panels and on bright walls.
- A cursor that lies flat on the menu: a dot with a ring. The ring closes in on things you can press, collapses onto the dot while the trigger is held, and sends one ring outwards when you press.
- Beam width and cursor size follow the distance to your eyes, so they look the same on a menu at arm's length and on one four metres away.
- Drawn above every menu (sorting order 31000, the old ray had 30005) and below the screen fader (32000).
- Appears as soon as you aim at a menu, also between and just outside its buttons (dimmed there), and fades in and out instead of popping.
- Runs on unscaled time, so it keeps working in the pause menu.
- It only draws. It reads where XRI's interactor points and what the UI system hit, and never changes either. The cursor is exactly where a trigger press lands.

## Where it lives

| Path | What |
| --- | --- |
| `Scripts/LaserPointer.cs` | Component on the XR Origin. Finds the near-far interactors, removes XRI's ray, updates both hands. |
| `Scripts/LaserPointerHand.cs` | Beam and cursor of one hand. |
| `Scripts/LaserPointerCanvases.cs` | Knows which world-space menus can be used right now. |
| `Scripts/LaserPointerStyle.cs` | Settings asset type. |
| `Shaders/` | Beam and cursor shaders (URP, unlit, single-pass stereo). |
| `Resources/HouseOfGhostsLaserPointer/LaserPointerStyle.asset` | **The settings you tune.** Also what puts the shaders into a build. |
| `Editor/LaserPointerCheck.cs` | Tools / House of Ghosts / Laser Pointer / Check In This Scene. |
| `Editor/LaserPointerAssets.cs` | Tools / House of Ghosts / Laser Pointer / Select Style Asset. |

Two existing scripts changed:

- `Leo/Scripts/PhysicsPlayerRig.cs` adds the pointer to the XR Origin when the rig is built.
- `Leo/Scripts/InteractorRayVisibility.cs` keeps the rules (UI only, 5 m range, near grab reach) and no longer switches XRI's line on and off.

Nothing in a scene refers to the pointer. `ArmsVRController` adds `PhysicsPlayerRig`, which adds the pointer, so every scene that uses the ArmsVR rig has it, including scenes that use `Khamid/Prefabs/PlayerArmsVR.prefab`. No scene or prefab file was changed for this.

## The old ray

XRI's ray (`LineVisual`, a `CurveVisualController` with a `LineRenderer` and a `SortingGroup`) sits inside `Assets/Samples/XR Interaction Toolkit/.../Left_NearFarInteractor.prefab` and its right-hand variant. That is a shared package sample, so the prefab was not edited. `LaserPointer` deletes the object from the rig when the scene starts. In the Hierarchy you still see `LineVisual` in edit mode; in play mode it is gone. Nothing else in XRI or in the team's scripts refers to it.

The teleport arc is a different visual (`XRInteractorLineVisual` on the teleport interactor) and was left as it is.

## Tuning

Open the style asset (Tools / House of Ghosts / Laser Pointer / Select Style Asset). Changes apply while the game runs in the Editor.

- **Colours**: `core`, `glow`, `rim`. The default is a cold spirit light, chosen because it stands out against the gold and ivory of the menus. For a pointer in the menu colours use core (1, 0.965, 0.88) and glow (0.92, 0.71, 0.40).
- **Beam**: `beamWidthPerMetre` is the main thickness control. `beamStartOffset` and `beamStartFade` set where the beam leaves the hand.
- **Cursor**: `cursorRadiusPerMetre` is the main size control.
- **Behaviour**: fade times, `aimMargin` (how far outside a menu the pointer already shows), `aimOpacity`.

If the asset is deleted the pointer falls back to built-in defaults in the Editor, but the shaders are then missing from a build and the pointer becomes a plain line there.

## Check tool

Tools / House of Ghosts / Laser Pointer / Check In This Scene enters play mode without a headset, moves the right controller by script and aims it at every button of every menu that is open. It reports buttons the pointer cannot reach and names the collider that is in the way, which is the "clipping collider" problem. Report: `Library/LaserPointer/Check.txt`. Pictures: `Library/LaserPointer/Shots`.

## What was verified, and how

All of this ran on 2026-12-11 on an isolated copy of the project (Unity 6000.3.27f2, Linux, batch mode, editor play mode, no headset). Nothing below was seen in VR.

| What | How | Result |
| --- | --- | --- |
| The code compiles | Offline compile of all project scripts, then import in Unity | 0 errors |
| The shaders compile for the Quest | Vertex and fragment variants compiled for Android Vulkan and GLES3, with and without single-pass stereo (16 variants) | pass |
| The pointer is on both hands and the old ray is gone | Play mode in MainMenu, TrainingFacility and PlayerTestScene; no `CurveVisualController`, `LineRenderer` or `LineVisual` object left under the interactors | pass in all three |
| The pointer reaches the buttons | Right controller aimed by script at every open button, three hand positions each | MainMenu 6 of 6; TrainingFacility 80 of 80 on 16 menus (10 more not tried, limit 80); PlayerTestScene has no menu open at start |
| It dims next to a menu and hides away from it | Aim beside the buttons, then away | pass |
| A trigger press through the pointer clicks once | XRI's own UI press input set by script, on a test button | exactly 1 click in all three scenes |
| The look | 21 renders from the eye position and close up; one render of the old pointer from the same positions for comparison (made with a temporary script that is not in the project) | looked at by Claude, not by a person |

Not covered by the check: the wrist menu and the pause menu (menus attached to the player are skipped), the left hand (same code, only the right hand was driven), and frame time on the device.


**Not verified:** anything in a headset. How the beam lines up with the hand, how thick and bright it feels, whether the cursor size is right, and stereo rendering on the Quest itself have not been seen by anyone yet. The shaders compile for the Quest's stereo variants, which is not the same as seeing them.
