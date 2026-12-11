# Training Facility: architecture

Scene: `Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity`
Code, data and generated assets: `Assets/HouseOfGhosts/Leo/TrainingFacility/`
Namespace: `HouseOfGhosts.Training` (runtime), `HouseOfGhosts.Training.EditorTools` (editor), `HouseOfGhosts.Training.Tests` (tests).

## Folder layout

| Folder | Content |
|---|---|
| `Runtime/Core` | `TrainingFacilityManager` (mode, resets, way out), `TrainingPrefs`, `TrainingPlayer`, `TrainingZone`, `ITrainingResettable` |
| `Runtime/Tutorial` | `TrainingModuleDefinition` (data), `TutorialModuleController`, `TrainingObjective` (watchers), `TrainingModulePanel`, `TrainingHighlighter` |
| `Runtime/Progression` | `TrainingProgressService` (the training record) |
| `Runtime/Targets` | `TrainingTarget`, `TargetMover`, hit data |
| `Runtime/ShootingRange` | `HolyPistolShotRelay`, `RangeController`, `RangeSession`, `RangeChallengeDefinition`, terminal, scoreboard, effects, flashlight probe |
| `Runtime/Equipment` | `TrainingEquipmentStation`, `TrainingObjectReset` |
| `Runtime/GhostLaboratory` | `GhostLabController`, `TrainingGhostMotor`, terminal |
| `Runtime/InvestigationSimulation` | `InvestigationSimulationController`, briefing board |
| `Runtime/UI`, `Runtime/Audio` | Wall terminals built with Leo's `MenuBuilder`, sound library |
| `Editor/Builder` | The scene builder and its data |
| `Editor/Validation` | Validator, screenshot tool, optional file bridge |
| `Editor/Tests` | Automated tests |
| `Data` | 7 module assets, 6 range challenge assets, sound library (created once, then yours to edit) |
| `Generated` | Meshes, materials, lighting settings (rebuilt by the builder) |
| `Art/Textures` | CC0 textures, see `AssetLicenses.md` |

## Layout (metres, +Z is "into the building")

```
                 z=36  ----------------------------
  Investigation        |  corridor  |   Shooting range
  simulation           |            |   25 x 12, h 4.2
  12 x 12  (7)         |            |   (5)
                 z=23  |            |
  Equipment room (4)   |            |   Ghost laboratory (6)
  6 x 8                |            |   8 x 8
                 z=13  |            |
  Movement room (2)    |            |   Interaction room (3)
  8 x 8                |            |   14 x 8.6 (holds Leo's test stations)
                 z=3   ----------------------------
                       | Reception (1) 6 x 6 |
```
The corridor is 3 m wide. Doorways are open (no doors to fight with), 1.6 m wide.

## Generated and manual content

- The scene was created once as a copy of `PlayerTestScene.unity`. The XR rig, belt, hands, wrist menu and Leo's physics and interaction test stations are that original content. The builder only moves them.
- Everything the builder makes lives under one root object: `[Generated] Training Facility`. A rebuild deletes that root and makes it again. Nothing outside it is deleted, except the prototype floor and the directional light of the copied test scene.
- Objects you add by hand outside that root survive a rebuild. Objects you add inside it do not.
- Data assets in `Data/` are created only when missing, so text and balance edits survive a rebuild. Materials in `Generated/Materials` are also created only when missing.
- The builder adds one component to an existing object: `FlashlightCaptureDetector` (Khamid's script, unmodified) on the flashlight instance in this scene, because the ghost capture needs it. The flashlight prefab asset is not touched.

## Menu commands

| Command | What it does |
|---|---|
| Tools / House of Ghosts / Build Training Facility | Rebuilds the generated root, saves the scene, bakes lighting (about 20 s) |
| Tools / House of Ghosts / Build Training Facility (no light bake) | Same without the bake, for quick layout changes |
| Tools / House of Ghosts / Validate Training Facility | Read-only check, result in the Console |
| Tools / House of Ghosts / Run Training Facility Play Check | Enters play mode, drives the scene with scripted checks (about a minute), leaves play mode. Result in the Console and in `Library/TrainingFacility/PlayCheck.txt`. Uses its own settings scope, so your training record is not touched |
| Window / General / Test Runner, EditMode tab | The automated tests in `Editor/Tests` |

## How the systems talk

- **Shots.** `HolyPistolShotRelay` listens to the Holy Pistol's public `OnShotFiredVfx` event. Each real shot gets an id. When the pistol reports a surface impact, the relay repeats the ray and hands the shot to the `TrainingTarget` at that distance. The pistol scripts are not changed and nothing is patched at runtime.
- **Targets.** A target accepts a shot only when it is up, visible and (spectral targets) lit, and never the same shot id twice. It raises `Hit`.
- **Range.** `RangeController` is the only owner of state, timer and score. `RangeSession` is plain C# and holds the numbers. Terminal and scoreboard only display and call public methods.
- **Tutorial.** A module asset lists steps. For each step one `TrainingObjective` in the scene watches a real outcome (a zone reached, an object held, the beam switched, the slide racked, a target hit, a ghost captured). `TutorialModuleController` arms one watcher at a time. A step can be skipped, but then the module is recorded as skipped, not completed.
- **Record.** `TrainingProgressService` stores one state per module. Completed is never downgraded.
- **Ghosts.** The laboratory and the practice house use Khamid's `GhostTarget` in its own test-dummy mode. Capture comes from the real flashlight detector and the real pistol. `TrainingGhostMotor` only moves the dummy and hides it at intervals.

## Saved settings

Every key starts with `HoG.Training.` (`TrainingPrefs`). Nothing else is written. Comfort settings changed at the comfort terminal are the game's own `ComfortSettings`, on purpose.

| Key | Meaning |
|---|---|
| `HoG.Training.Module.<id>` | 0 not started, 1 in progress, 2 completed, 3 skipped |
| `HoG.Training.Mode` | Guided or free practice |
| `HoG.Training.Range.Best.<challenge>.<difficulty>.<assist>` | Personal best |
| `HoG.Training.Range.*` | Last range settings |
| `HoG.Training.Investigation.BestTime` | Best investigation time |

## Lighting and performance design

When this was designed, the Quest quality level of the project allowed one extra real-time light per object (a teammate raised it to four on 2026-12-11). Room lighting is baked either way, because it is the cheapest option on a headset (2 lightmaps, 258 light probes). Real-time lights are limited to the 2 adjustable laboratory lamps, 5 practice house lamps and the flashlight. Lights cast no real-time shadows. Hit sparks and score pop-ups are pooled. Nothing was measured on a Quest yet, see `Quest3Testing.md`.

## One step an authorised developer has to do

The scene is not in the Build Profiles scene list. That list is in `ProjectSettings/EditorBuildSettings.asset`, a shared file that this work was not allowed to change. Until someone adds `Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity` there (File / Build Profiles / Scene List / Add Open Scenes), the scene works in the editor but is not part of a Quest build, and the main menu cannot load it in a build.
The scene is already listed in Leo's `SceneCatalog.asset` as "Training Facility" with the pause menu enabled.
