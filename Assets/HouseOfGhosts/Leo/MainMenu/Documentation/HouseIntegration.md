# Hooking the menu into the house

MainMenu.unity is set up already, nothing has to be run. The old door menu (its canvas, `DoorMainMenu.cs` and the old `MainMenuSceneBuilder.cs` tool) has been removed; it is still in git history if you ever want it back.

The scene has a **Haunted Main Menu** root object with `HauntedMainMenu` and `MenuEnvironmentBinding`, and child anchors: Menu Anchor (where the old menu was, about (-0.05, 2.86, 13.43)), Porch Light Anchor, two wind emitters and two house sound points. The door, the Directional Light (moon) and the Player Spawn Point are bound.

## Binding slots (`MenuEnvironmentBinding`)
All optional. Missing slots are skipped, and the validator lists them.

| Slot | Used for |
|---|---|
| `menuAnchor` | Where the menu floats. Its +Z must point into the house (towards the door). |
| `door`, `doorPivot`, `doorHandle` | Door swing on ENTER, handle rattle event. Without a pivot, a hinge is made from the door's renderer bounds. `hingeOnRight` / `doorOpenAngle` to tune. |
| `porchLight` / `porchLightAnchor` | Flickering porch light, light dips. |
| `moonLight` | Gets a cold tint while the menu runs (restored afterwards). |
| `windows`, `silhouettePoints` | Reserved for window glow and silhouette events once the house art is in. |
| `windEmitters`, `houseSoundPoints` | 3D positions for wind and knocks/creaks. |
| `practiceArea`, `onboardingAnchor`, `teleportAreas`, `transitionAnchor` | Reserved for a later practice area. |

When Pascal's modular house replaces the greybox, select the new door, hinge and lamp and use `Bind Selected As/...`. No code changes needed.
