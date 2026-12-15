# Main menu, pause menu and settings

## Routing (Scene Catalog)

`Resources/HouseOfGhostsMenu/SceneCatalog.asset` is the only place that decides what the menu can start. Every entry has a purpose:

| Purpose | Where it appears |
| --- | --- |
| Investigation | Behind "Enter the house". One ready investigation loads directly; several open a choice page. |
| Training | The "Training" button (primary while no investigation is ready). |
| Playtest | "Developer scenes", Editor and development builds only, clearly marked. Never on the release menu. |

A destination that is switched off or missing from the build stays visible but disabled, with the reason beside it. If nothing can be played, the menu says so and still offers Settings and Quit. The menu never substitutes another scene.

`Tools > House of Ghosts > Menu > Validate Scene Routes` is read-only. It checks every catalog entry against the scene list the build will use (the active build profile's own list when it overrides the shared one) and reports missing, switched-off, duplicate and ambiguous scenes with their exact paths.

Open team step: the build owner must enable `Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity` in the Build Profiles scene list. Until then the player build shows Training as unavailable (the Editor can still open it).

## Entrance

`Tools > House of Ghosts > Menu > Build Entrance` rebuilds only the `Entrance (generated)` root in `MainMenu.unity` (facade, porch, door, the brass-edged sign) and binds the menu to the sign. Hand edits outside that root survive a rebuild; edits inside it are lost. The sign is 1.55 m wide, 1.9 m from the spawn point (about 44 degrees of view). `MenuSignPlacement` lowers or raises it once the headset reports the player's eye height, so it works standing and seated.

## Pause menu

- Left menu button: press opens, a short press closes, holding while open brings the menu back in front of you.
- Placement looks for free space (no walls between you and the menu). Against a wall it comes closer and smaller, so it never ends up inside the wall.
- While open, only the pause menu takes pointer input (both hands, also while holding something). Grabbing, the flashlight A/X button, terminals and movement are blocked.
- Taking the headset off pauses automatically and never resumes on its own.
- A scene can describe what the player is doing by setting `PauseMenuController.Context` (the Training Facility shows the module and step and offers "Resume training").

## Settings

The same settings pages are used by the main menu and the pause menu. Wide menus show a category list on the left. Large Text makes text about 22 percent bigger and lets rows and pages grow (pages scroll); text never shrinks to fit. Reset keeps your height and your training record. PlayerPrefs keys are unchanged.

## Wrist card

Quick settings only. Movement stops while a pointer is on the card (not when you merely look at it). "ALL" opens the full settings in the pause menu in scenes that have one.
