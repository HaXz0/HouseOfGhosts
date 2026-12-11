# Hooking the menu into the house

MainMenu.unity is already switched over in this PR: it has a **Haunted Main Menu** object (with the door, moon light, player spawn and anchors bound), and the old `Door Main Menu` canvas is disabled, not deleted. To switch back, enable `Door Main Menu` and disable `Haunted Main Menu`.

If you ever need to set it up again (for example in a new scene copy):

1. Open `Assets/HouseOfGhosts/Scenes/LeoScenes/MainMenu.unity`.
2. Run `Tools > House of Ghosts > Menu > Install Main Menu (open MainMenu scene)`.
   - Creates a **Haunted Main Menu** object with `HauntedMainMenu` and `MenuEnvironmentBinding`.
   - Adds child anchors: Menu Anchor (where the old door menu was, about (-0.05, 2.86, 13.43)), Porch Light Anchor, two wind emitters and a few house sound points.
   - Binds the existing door, the Directional Light (moon) and Player Spawn Point when found.
   - Assigns the tunneling vignette prefab and **disables** (does not delete) the old `Door Main Menu` canvas.
   - Safe to run again: it reuses what is already there.
3. Run `Validate Menu Setup` and fix anything it lists.
4. Save the scene.

The installer refuses to write to any scene outside Leo's folders.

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
