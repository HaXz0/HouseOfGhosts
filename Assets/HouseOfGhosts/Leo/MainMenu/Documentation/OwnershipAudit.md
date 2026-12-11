# Ownership audit

Write allowlist: `Assets/HouseOfGhosts/Leo/**` and `Assets/HouseOfGhosts/Scenes/LeoScenes/**` (only HaXz0 has committed there).

Result of `git status` before commit: every change is under `Assets/HouseOfGhosts/Leo/`.
- Modified: `Leo/Scripts/ArmsVRController.cs`, `Leo/Scripts/ComfortSettings.cs`, `Leo/Scripts/PlayerTestSceneComfortSettings.cs`.
- Added: `Leo/MainMenu/**` and `Leo/MainMenu.meta`.

Not touched: Khamid's, Pascal's and Ferron's folders, any scene (including MainMenu.unity), ProjectSettings, Packages, input action assets, other `.meta` files.

Read only (to understand them): Khamid's scripts (pause safety), shared XRI sample prefabs and clips (referenced, not changed).

Runtime guards: the editor installer and validator use `MenuOwnership` and refuse to write outside the allowlist. The pause menu is added at runtime, so no other person's scene is saved with it. At runtime, pause only changes engine state (time scale, audio pause, interactor filters) and puts it back on resume.
