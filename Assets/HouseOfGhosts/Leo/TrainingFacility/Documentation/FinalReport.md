# Training Facility: final report

Date: 2026-12-11. Unity 6000.3.27f2. Written by Claude for Leo.

## What exists

A new scene, `Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity`, built and saved with baked lighting. It contains a reception, a central corridor and six rooms: movement and comfort, physical interaction (with your existing test stations), equipment, ghost laboratory, shooting range, and a hall with a five-room practice house.

- 7 guided training modules with step-by-step panels, hints, skip and reset, a training record, and an "Investigator Certified" screen.
- Guided mode and free practice, switchable at the reception console without a scene reload.
- Shooting range: 22 targets of 5 kinds, free practice plus 5 challenges, 3 difficulties, terminal, scoreboard, grades D to S, personal bests, 2 optional assists.
- Ghost laboratory with 7 scenarios on Khamid's ghost in test-dummy mode, with the real flashlight detector and the real Holy Pistol.
- A randomised practice investigation with time, grade and best time.
- Equipment stations with recall buttons, a magazine tray, room resets, an exit terminal back to the main menu, a developer terminal (editor and debug builds only).
- A builder (`Tools / House of Ghosts / Build Training Facility`) that regenerates everything, a validator, a scripted play check, a screenshot tool, 24 automated tests.
- 43 C# files (about 6,000 lines runtime, 4,000 lines editor and tests), 14 data assets, 4 CC0 texture sets, 9 documents.

## What was verified, and how

"Editor" means Unity in batch mode on an isolated copy of the project on this laptop. No headset was involved at any point. The numbers below are from the last run, on top of the four teammate commits you pulled at 14:46 (`93d8c7f`); the scene in your project is the one built in that run.

| Evidence class | What it covers |
|---|---|
| **Implemented** | Everything listed above |
| **Auto-tested** (24 EditMode tests: 23 passed, 1 skipped) | Scoring, streaks, zones, multipliers, accuracy (including "no accuracy before the first shot"), grades, personal bests, training record and certificate rule, zone maths, target acceptance rules (down, duplicate shot, spectral needs the beam), tutorial module flow (skip is not completion, waiting never completes a step, hints escalate), scene validator, data assets. The skipped test is the ownership check, which needs a git checkout; the same check run by hand on the real project is clean |
| **Behavior verified** (8 of 8 scripted checks in editor play mode) | Scene boots with exactly one manager, EventSystem, XR Origin and Holy Pistol, and with your pause menu present. Mode switch without reload. Guided mode starts the right module per room and a real position completes a step. A shot from the real `HolyPistolController` scores on the target it strikes and a shot into the floor counts as a miss (accuracy 50 %). All 5 challenges start, lock the settings and stop. Precision runs to a result with a personal best. A spectral target rejects an unlit shot and accepts a lit one. The pistol banishes the laboratory ghost. The real flashlight beam is detected on the ghost. Emergency reset recovers after a capture and in mid-scenario. The investigation starts with a random room, resets, and repeats with a seed. Repeated resets create no duplicates |
| **Visually verified** (28 desktop renders, edit and play mode) | Room geometry, doors, signs, lighting after the bake, terminal layouts, raised targets, laboratory ghost, practice house. See `Screenshots~/` |
| **Performance measured** | Nothing |
| **Device tested** | Nothing |
| **Human playtested** | Nothing |
| **Not verified** | Everything that needs hands or a headset: grabbing, hand swap, cupboard, drawer, lamp switch, drawing and holstering, slide rack, magazine pick-up and insert, pressing terminal buttons with the controller ray, teleport and smooth movement inside the rooms, the pause menu button, the comfort terminal, text legibility, audio levels, haptics, a complete investigation run, the certificate screen, challenge balance, frame rate on Quest 3 |

Limits of the scripted play check, so nobody reads more into it: the pistol was fired through its own public fire method from a scripted pose, not from a hand; ammunition was refilled by the pistol's own test method before each shot; the beam on the spectral range target was reported through the target's public method, while the beam on the laboratory ghost was the real flashlight light and detector.

## What you should do first

1. Open the project in Unity. It imports the new scripts, textures and lightmaps. If GitHub Desktop then shows changes to `Assets/XR/Settings/OpenXRPackageSettings.asset` or `LiberationSans SDF.asset`, Unity made them, not this work. Discard them.
2. Open `Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity`.
3. Run Tools / House of Ghosts / Validate Training Facility. Expect "OK" in the Console.
4. Put on the headset and press Play. Follow `Quest3Testing.md`; the first table takes five minutes.
5. Optional: Tools / House of Ghosts / Run Training Facility Play Check, and Window / General / Test Runner (EditMode).

To make it loadable from the main menu and part of a build, someone who may change shared project settings has to add the scene to File / Build Profiles / Scene List.

## Deviations from the brief

- **Magazine pouches**: Khamid's new belt with magazine pouches arrived during the work (`93d8c7f`). It is not in this scene, which uses the rig of your `PlayerTestScene`. Module 4 teaches reloading from the tray, which is still how it works with that rig.
- **Scene registration** in the build list was not done (shared ProjectSettings file).
- **Scene origin**: the scene started as a copy of your `PlayerTestScene` instead of an empty scene, so the rig, belt and your test stations are the real ones.
- **Ghost AI**: Khamid's hunting AI is tied to his round and spawn systems and is not in this scene. The training ghosts are his `GhostTarget` in test-dummy mode with a simple training motor.
- **Capture rule in the texts**: follows the scripts (about 15 s of beam, or one pistol shot at a visible ghost), not a shorter figure.
- **Audio**: no new sound files. Existing project effects are reused; a drop-in folder for own sounds is prepared.
- **Textures**: 4 CC0 sets. One downloaded metal texture turned out to be a warning sign and was left out.
- **Decoration** is minimal by the brief's own priority order: playable and testable first.
- **Play-mode tests** run as a separate scripted play check, not inside the Unity Test Runner. The Test Runner could not carry a test through the play-mode script reload reliably in this project.
- **Text size**: the current step is large; secondary terminal text is sized for reading at about 1 to 1.5 m.

## Ownership

Final audit: 230 new or changed files, all under `Assets/HouseOfGhosts/Leo/` and `Assets/HouseOfGhosts/Scenes/LeoScenes/`. 0 files outside. 1 existing file changed, your own `SceneCatalog.asset` (one entry added). Nothing deleted or renamed. No git operation was performed. Details in `OwnershipAudit.md`.

## Document index

| File | Content |
|---|---|
| `FinalReport.md` | This summary |
| `TrainingFacilityProgress.md` | Work package status, verification commands, open points |
| `TrainingFacilityArchitecture.md` | Layout, folders, systems, saved settings, the build list step |
| `TrainingModules.md` | The 7 modules, what completes each step, the controls taught |
| `ShootingRangeDocumentation.md` | Targets, modes, scoring, assists, tuning |
| `GhostLaboratoryIntegration.md` | What is reused from Khamid, scenarios, limits |
| `AssetLicenses.md` | Downloaded assets with source and licence evidence |
| `Quest3Testing.md` | Test plan for the headset, with empty result columns |
| `OwnershipAudit.md` | Allowlist, audit results, what git shows |
