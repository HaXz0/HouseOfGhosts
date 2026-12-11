# Ownership audit

Write allowlist: `Assets/HouseOfGhosts/Leo/**` and `Assets/HouseOfGhosts/Scenes/LeoScenes/**` (only HaXz0 has committed there).

Result of `git status` before commit: every change is under `Assets/HouseOfGhosts/Leo/`.
- Modified: `Leo/Scripts/ArmsVRController.cs`, `Leo/Scripts/ComfortSettings.cs`, `Leo/Scripts/PlayerTestSceneComfortSettings.cs`.
- Added: `Leo/MainMenu/**` and `Leo/MainMenu.meta`.
- Modified: `Scenes/LeoScenes/MainMenu.unity` (Leo's scene, at Leo's request): added the Haunted Main Menu object and removed the old Door Main Menu.
- Deleted (Leo's request): `Leo/Scripts/DoorMainMenu.cs`, `Leo/Scripts/MainMenuSceneBuilder.cs` and their metas.

Not touched: Khamid's, Pascal's and Ferron's folders, any other scene, ProjectSettings, Packages, input action assets, other `.meta` files.

Read only (to understand them): Khamid's scripts (pause safety), shared XRI sample prefabs and clips (referenced, not changed).

Runtime guards: the editor installer and validator use `MenuOwnership` and refuse to write outside the allowlist. The pause menu is added at runtime, so no other person's scene is saved with it. At runtime, pause only changes engine state (time scale, audio pause, interactor filters) and puts it back on resume.

Note on Git LFS: the cloud session could not reach the LFS server, so `Leo/MainMenu/Fonts/.gitattributes` stores the three small font files (34 to 67 KB) as normal git files. The repo-wide `.gitattributes` is unchanged. Delete that file and re-add the fonts if you want them in LFS.
