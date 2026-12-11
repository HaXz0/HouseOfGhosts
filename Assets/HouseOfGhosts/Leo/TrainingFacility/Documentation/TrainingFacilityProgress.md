# Training Facility: progress and continuation notes

Read this first when resuming. The full brief is Leo's message in the project thread "Training Facility" (2026-12-11). The short version of where things stand is in `FinalReport.md`.

## Rules that override everything
- Work on Leo's laptop in `/home/haxz0/HouseOfGhosts-Fresh`. Claude does **no** git operations; Leo commits in GitHub Desktop.
- Write only under `Assets/HouseOfGhosts/Leo/**` and `Assets/HouseOfGhosts/Scenes/LeoScenes/**`. See `OwnershipAudit.md`.
- Never claim something was run or seen when it was not. Evidence classes: Implemented, Auto-tested, Behavior verified, Visually verified, Performance measured, Device tested, Human playtested, Not verified.

## How verification works here
- Unity is never started in batch mode on the real project: the editor rewrites shared files by itself. Everything runs in an isolated copy: `~/.cache/hog-validate/proj`.
- Unity only gets its licence when started inside the Unity Hub flatpak:
  `flatpak run --command=/home/haxz0/Unity/Hub/Editor/6000.3.27f2/Editor/Unity com.unity.UnityHub -batchmode -projectPath <copy> -executeMethod <Type.Method> -logFile <log>`
- Helper scripts in `~/.cache/hog-validate`: `run.sh <method> <logname> [args]` (syncs the real project into the copy, overlays the staged code, runs Unity), `test.sh <logname>` (EditMode tests), `compile/cc.py` (offline Roslyn compile of all project code, about 20 s).
- Entry points: `TrainingFacilityBuilder.BuildCommand` (build and bake, with `-nographics -quit`), `TrainingFacilityValidator.ValidateCommand`, `TrainingFacilityPlayCheck.Run` and `TrainingFacilityScreenshots.CapturePlay` (both need graphics and no `-quit`; they leave the editor by themselves).
- The source of truth for code is now the project folder. The staging folder `~/.cache/hog-validate/stage` was identical at hand-over.
- `Editor/Validation/TrainingAgentBridge.cs` is an optional file-driven command bridge for an open editor. It does nothing unless `Library/TrainingFacility/bridge.enabled` exists. It was never needed and is switched off.

## WP 0 findings (inspected in code, 2026-12-11)
- Unity 6000.3.27f2, URP 17.3, XRI 3.5.1, OpenXR. No asmdefs in team code: everything is in `Assembly-CSharp`, so Training Facility code has no asmdef either.
- **Rig**: `PlayerTestScene` holds Leo's working rig (XR Origin, Ferron's belt with flashlight and pistol slots, hands, wrist menu, comfort settings). The Training Facility scene started as a copy of it so all links stay intact.
- **Inputs** (from `XRI Default Input Actions` and scripts): grab = grip; use/fire/flashlight on-off = trigger while holding; flashlight UV = primary button while holding; magazine eject = secondary button; slide rack = other hand on the slide; pause = left menu button; teleport = thumbstick forward and release; turn = right thumbstick.
- **Holy Pistol** (Khamid): hitscan, 2 rounds, 3 s cooldown, slide rack before every shot, manual reload. Public event `OnShotFiredVfx`, public `RefillAmmoToMax()` and `TryAddAmmo()`. Keep exactly one pistol in the scene.
- **Capture** (Khamid): 15 s of normal beam, or one pistol shot on a visible ghost. A cloaked real ghost lets the shot pass; a test dummy can always be shot. UV does not capture.
- **Quest quality level**: one additional real-time light per object at the start of the work, raised to four by commit `93d8c7f` during it. Room lighting is baked either way.
- **Build settings** list MainMenu, PlayerTestScene, KhamidPlayground. Adding `TrainingFacility` needs a change to a shared file (not done).
- Downloads: ambientcg.com works (CC0). kenney.nl answers 403 and was skipped.

## Work packages

Status words follow the evidence classes. "Editor" always means the isolated project copy on this laptop, never a headset.

| WP | Scope | Status |
|---|---|---|
| 0 | Inspection, allowlist, baseline | Done |
| A | Builder, geometry, facility shell | Implemented. Built in the editor. Visually verified on desktop renders |
| B | Reception, movement room, modes, comfort terminal | Implemented. Mode switch and guided auto-start: behavior verified in editor play mode. Comfort terminal: not verified |
| C | Tutorial framework, progression | Implemented. Auto-tested (module flow, record, certificate rule). Zone step verified in play mode. Hand-driven steps: not verified |
| D | Interaction and equipment rooms | Implemented. Visually verified. Steps that need hands (grab, swap, door, drawer, slide, magazine): not verified |
| E | Range foundations | Implemented. Auto-tested (scoring). Real pistol hit and miss: behavior verified in editor play mode |
| F | Range challenges, terminal, scoreboard | Implemented. All five challenges start and stop, Precision runs to a result: behavior verified. Balance: not verified |
| G | Ghost laboratory | Implemented. Pistol capture, real beam detection, emergency reset: behavior verified. Other scenarios: not verified |
| H | Investigation simulation | Implemented. Start, random spawn, reset: behavior verified. A full run from start to result: not verified |
| I | Assets | 4 CC0 texture sets installed, manifest written. No own audio (project sounds reused) |
| J | Environment polish | Basic: textures, baked light, signs, furniture boxes. No decoration pass |
| K | UI polish, haptics | Terminals in the main menu style. Haptic pulse on target hit implemented, not verified |
| L | Optimization | Designed for Quest (baked light, pooled effects). Performance measured: no |
| M | Tests, screenshots, audit, docs | Done: 24 EditMode tests, 8 play checks, 28 renders, ownership audit, 9 documents |

## Results of the last verification run (2026-12-11 14:53 to 14:57, Unity 6000.3.27f2, isolated copy)

Run on top of commit `93d8c7f`, the state of `main` after Leo's pull at 14:46. The same run on the earlier state (`0c0fa7d`) gave the same results.

- Offline compile of the whole project with the new code: 0 errors.
- Scene build with light bake: finished without errors, bake 16 to 19 s on the CPU lightmapper.
- Validator: OK. 777 generated objects, 487 renderers, 44 lights (37 baked, 7 real-time), 2 lightmaps, 22 targets, 6 challenge assets, 7 modules.
- EditMode tests: 24 total, 23 passed, 0 failed, 1 skipped (the ownership test, because the copy is not a git checkout; the same command run by hand on the real project is clean).
- Play check: 8 of 8 passed. Report: `Documentation/Screenshots~/PlayCheck_2026-12-11.txt`.
- Renders: `Documentation/Screenshots~/*.jpg` (the folder name ends in `~` so Unity ignores it).

## Known issues and open points

- **Teammates' commits arrived during the work.** Leo pulled four commits at 14:46 (`bfeed11`, `e81861a`, `0919fcb`, `93d8c7f`). They change Khamid's magazine pickup, reload controller, pistol prefab and ghost AI, add a belt prefab with magazine pouches (`Khamid/Prefabs/PlayerBelt.prefab`, `BeltMagazineSlot`) and raise the Quest light limit. None of them touches Leo's folders. The scene was rebuilt and every check was repeated on top of them; see the results below.
- **The new magazine pouches are not in this scene.** The Training Facility uses the rig from `PlayerTestScene` (Ferron's belt with flashlight and pistol). Without a magazine pouch the old rule still applies here: a magazine can only be picked up while the pistol is empty, which is what module 4 teaches. When your rig gets the new belt, module 4 needs a "take a magazine from your belt" step and the text in `Data/Module_4_Equipment.asset` should change.
- **No headset test.** Nothing here was seen or played in VR.
- The scene is not in the Build Profiles list (shared file). Until then it cannot be loaded from the main menu or put in a build; the main menu shows the "Training Facility" card greyed out with "not available in this build". Opening the scene directly and pressing Play works.
- The first play check runs failed on faults of the check itself (waiting in frames instead of seconds, aiming at a hologram's base, one wrong expectation). After fixing those, 8 of 8 pass. Automation found no scene bug, which mostly says that automation cannot do what hands do.
- Grade thresholds, reaction windows, ghost speeds and audio levels are first estimates.
- Secondary text on the wall terminals is small beyond about 1.5 m. The current step text was enlarged; the rest may need the same after a headset look.
- The range floor is very dark. Intentional mood, but check target visibility in the headset.
- `Art/Audio/` is empty: all sounds are the project's existing effects.
- The magazine tray uses Khamid's `HolyBulletPickup` prefab. Picking it up with real hands in this scene is not verified.
- Unlimited ammo is ON by default on the range (slide rack and cooldown stay real).
