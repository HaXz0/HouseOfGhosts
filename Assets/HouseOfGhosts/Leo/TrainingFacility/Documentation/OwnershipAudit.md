# Training Facility: ownership audit

## Write allowlist
Only these paths were created or changed for this work:
- `Assets/HouseOfGhosts/Leo/**` (new work lives in `Assets/HouseOfGhosts/Leo/TrainingFacility/`)
- `Assets/HouseOfGhosts/Scenes/LeoScenes/**` (new scene `TrainingFacility.unity` and its lighting data)

Read only: everything else, including `Khamid/`, `Pascal/`, `Ferron/`, other people's scene folders, `ProjectSettings/`, `Packages/`, input action assets and XRI samples.

## How other people's files were kept untouched

- Unity was never started on this project folder by Claude. Every build, bake, test and screenshot ran in an isolated copy of the project outside the repository (`~/.cache/hog-validate/proj`). Only finished output under the two allowlist paths was copied back.
- In that copy the Unity editor rewrote two shared files by itself when it opened the project: `Assets/XR/Settings/OpenXRPackageSettings.asset` and `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset`. Neither was copied back. **Expect Unity to do the same on your machine when you open the project. Those two changes are not part of this work; discard them in GitHub Desktop unless you want them.**
- The builder adds Khamid's `FlashlightCaptureDetector` component to the flashlight object inside `TrainingFacility.unity` (Leo's scene). Khamid's script and Leo's flashlight prefab asset are unchanged.
- The scene is not registered in `ProjectSettings/EditorBuildSettings.asset`. That is a shared file; the step is described in `TrainingFacilityArchitecture.md`.
- One side effect outside the repository, found and undone: the isolated copy has the same project name, so Unity stored play-mode settings of the automated screenshot runs in the same local settings file as your editor (`~/.var/app/com.unity.UnityHub/config/unity3d/DefaultCompany/HouseOfGhosts-Fresh/prefs`). That added 10 `HoG.Training.*` entries (range settings, "orientation in progress"). Those 10 lines were removed again; the 18 other entries, including your `PlayerTestScene.*` comfort settings, were not touched. The screenshot tool and the play check now run in their own settings scope and clean up after themselves.
- No git command that changes anything was run (no add, commit, branch, push, stash, checkout, reset).

## Initial state (2026-12-11, Leo's laptop, `/home/haxz0/HouseOfGhosts-Fresh`)
- Branch `main`, level with `origin/main`, latest commit `0c0fa7d Fixed player belt`.
- `git status --porcelain`: empty (clean working tree).
- At 14:46 Leo pulled four teammate commits (HEAD is now `93d8c7f player belt added magazines`). That pull changed 98 files of Khamid and Pascal and two shared settings files. It was a normal fast-forward by Leo; none of it comes from this work, and it touched nothing under Leo's folders.

## Audit command
```
git status --porcelain --untracked-files=all | grep -vE '^.. "?Assets/HouseOfGhosts/(Leo|Scenes/LeoScenes)/'
```
An empty result means no file outside the allowlist changed. The same check is an automated test (`Ownership_NothingOutsideLeosFoldersIsChanged`, Test Runner, EditMode).

## Audits

| When | Result |
|---|---|
| WP 0 (inspection) | Clean. Only new files under `Leo/TrainingFacility/` |
| After the runtime code (WP B to H) | Clean. Code was still in the staging folder outside the repository |
| After the first scene build and screenshots | Clean. Output existed only in the isolated copy |
| After textures, light bake, tests and play check | Clean. Same |
| **Final, after copying the result into the project** | **Clean. 230 changed or new files, all under the two allowlist paths; 0 outside** |

## What `git status` shows now

- Modified (1): `Assets/HouseOfGhosts/Leo/MainMenu/Resources/HouseOfGhostsMenu/SceneCatalog.asset`. One entry "Training Facility" added. Unity also re-wrapped three long text lines of the existing entries when it saved the file; their content is unchanged.
- New: `Assets/HouseOfGhosts/Leo/TrainingFacility/` and its `.meta`, `Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity`, the folder `TrainingFacility/` next to it (lighting data, 2 lightmaps) and their `.meta` files.
- Deleted or renamed: nothing.

Outside the repository, a working folder remains at `~/.cache/hog-validate` (project copy with its Library and helper scripts, about 13 GB). It is only needed for further automated runs and can be deleted at any time.
