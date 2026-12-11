# Main menu and pause menu: how it works

All code is in `Assets/HouseOfGhosts/Leo/MainMenu`, namespace `HouseOfGhosts.Menu`. The UI is built in code at runtime (no menu prefabs), on a world-space canvas that XRI rays can hit (`TrackedDeviceGraphicRaycaster`). Everything animates on unscaled time so it keeps working while the game is paused.

## Folders
- `Scripts/UI`: theme (`MenuTheme`), procedural icons and sprites (`MenuIcons`), `MenuButton`, sliders/switches/segmented controls (`MenuControls`), `MenuNavigator` (pages with crossfade and back stack), `MenuDialog` (confirm dialogs), `MenuBuilder` (layout helpers), `MenuFeedback` (sound + haptics).
- `Scripts/Settings`: `MenuSettings` (static settings service) and `MenuSettingsSaver` (debounced PlayerPrefs save).
- `Scripts/Audio`: `MenuAudioLibrary` (which clip plays for what) and `MenuAudio` (persistent player).
- `Scripts/SceneLoading`: `SceneCatalog`, `ScreenFader`, `SceneTransitionService`.
- `Scripts/Pause`: `GamePause`, `PauseMenuController`, `PauseMenuBootstrap`, `MenuRuntimeConfig`.
- `Scripts/Environment`: `MenuEnvironmentBinding`, `MenuDoorController`, `MenuAtmosphere`, `SupernaturalEventDirector`.
- `Scripts/Menus`: `HauntedMainMenu` (main menu), `SettingsPages`, `InfoPages` (How to Play, Credits), `MenuContext`, `MenuCredits`.
- `Editor`: installer, validator, self-test, audio importer, ownership guard.
- `Resources/HouseOfGhostsMenu`: the five data assets (theme, scene catalog, audio library, credits, runtime config).

## Scene view preview
Outside Play mode, `HauntedMainMenu` builds the main page as a preview so you can see the menu in the Scene view. The preview is never saved into the scene or a build and is removed before Play mode starts. In Play mode the full menu is built as normal.

## Main menu pages
- **Main**: ENTER THE HOUSE, then Settings, How to Play, Credits, Quit (with confirm).
- **Welcome** (first launch only): pick a comfort preset, calibrate height or skip.
- **Investigations**: one card per catalog entry. Development scenes show a DEV badge and are hidden in release builds when `hideDevelopmentScenesInRelease` is on. Unavailable entries show a lock.
- **Settings**: Comfort, Audio, Player (height calibration), Accessibility, plus Reset to defaults.

## Loading a scene
`SceneTransitionService.TryLoad` saves settings, plays the door opening (max ~1.1 s), fades to black, loads async, shows a "still loading" note after 15 s and gives up after 120 s. If loading fails, the menu fades back in and shows "THE DOOR WILL NOT OPEN" with retry/back.

## Pause menu
`PauseMenuBootstrap` adds a pause menu at runtime to any scene whose catalog entry has `pauseMenu` ticked (now: PlayerTestScene only). No scene file changes. Left-hand menu button or Esc opens it. Pausing sets `Time.timeScale = 0`, pauses the AudioListener (menu sounds ignore that), blocks hover/select on all interactors except UI, and tells `IGamePauseHandler`s. It also pauses automatically when the headset loses focus. Options: Resume, Settings, How to Play, Restart investigation, Return to main menu, Quit, Recenter. Restart/leave/quit ask for confirmation.

To hook other systems in: implement `IGamePauseHandler` and call `GamePause.Register(this)`, or listen to `GamePause.Paused` / `Resumed`.

## Settings and PlayerPrefs
Existing keys are kept as they were, so old saves still work: `PlayerTestScene.Movement`, `.Turn`, `.MoveSpeed`, `.SnapAngle`, `.TurnSpeed`, `.Vignette`, `.VignetteStrength` and `Settings.MasterVolume`. New keys use `HouseOfGhosts.Settings.*` and `HouseOfGhosts.Onboarding.Completed`. Reset only touches these keys (never `PlayerPrefs.DeleteAll`). Height calibration keeps using `ArmCalibration`'s own key.

Presets: **Comfortable** (teleport, snap turn, strong vignette, reduced menu motion), **Balanced** (smooth walk, snap turn, medium vignette), **Experienced** (smooth walk and turn, light vignette). Changing any single value shows CUSTOM.

The wrist menu in PlayerTestScene and the new menus stay in sync through `ComfortSettings.Changed`.

## Changes to existing Leo scripts
- `ComfortSettings`: `Changed` event, `NotifyChanged()`, `CopyFrom()`.
- `ArmsVRController`: `UseUnscaledTime` so arms keep following the hands while paused.
- `PlayerTestSceneComfortSettings`: listens for changes from other menus, closes itself and cancels calibration when the game pauses.

## Optional editor tools (`Tools > House of Ghosts > Menu`, none are required)
- **Bind Selected As/...**: assign the selected object as door, hinge, handle, window, sound point and so on.
- **Validate Menu Setup**: checks fonts, catalog vs. build settings, audio slots, duplicate XR Origins/EventSystems, bindings and file ownership.
- **Run Self-Test**: 11 edit-mode checks. Backs up and restores PlayerPrefs it touches.

## Editing content
- Text and colours: `Resources/HouseOfGhostsMenu/MenuTheme.asset`.
- Investigations: `SceneCatalog.asset` (scene name must also be in Build Settings).
- Sounds: `MenuAudioLibrary.asset`, drag clips into the slots.
- Credits: `MenuCredits.asset`.
