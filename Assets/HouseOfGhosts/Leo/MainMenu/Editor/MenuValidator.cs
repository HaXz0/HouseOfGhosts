using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using Unity.XR.CoreUtils;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Tools > House of Ghosts > Menu > Validate Menu Setup. Read-only: it reports problems, it never changes anything.
    /// Checks the menu assets, the scene catalog against the build scene list, the audio library, fonts,
    /// duplicate XR infrastructure in the open scene, the environment binding and asset ownership.
    /// </summary>
    static class MenuValidator
    {
        [MenuItem("Tools/House of Ghosts/Menu/Validate Menu Setup", priority = 10)]
        public static void ValidateMenu()
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            Run(errors, warnings);

            var report = new StringBuilder();
            report.AppendLine($"House of Ghosts menu validation: {errors.Count} error(s), {warnings.Count} warning(s).");
            foreach (var error in errors)
                report.AppendLine("ERROR: " + error);
            foreach (var warning in warnings)
                report.AppendLine("warning: " + warning);

            if (errors.Count > 0)
                Debug.LogError(report.ToString());
            else if (warnings.Count > 0)
                Debug.LogWarning(report.ToString());
            else
                Debug.Log(report.ToString());
        }

        /// <summary>Fills the lists; usable from tests.</summary>
        public static void Run(List<string> errors, List<string> warnings)
        {
            CheckTheme(errors, warnings);
            CheckCatalog(errors, warnings);
            CheckAudio(errors, warnings);
            CheckCredits(warnings);
            CheckRuntimeConfig(warnings);
            CheckOpenScene(errors, warnings);
            CheckOwnership(errors);
        }

        static void CheckTheme(List<string> errors, List<string> warnings)
        {
            var theme = Resources.Load<MenuTheme>(MenuTheme.ResourcePath);
            if (theme == null)
            {
                errors.Add("MenuTheme asset missing at Resources/" + MenuTheme.ResourcePath + " (menu falls back to default TMP font).");
                return;
            }
            if (theme.displayFont == null && theme.displayFontSource == null)
                warnings.Add("MenuTheme has no display font; titles use the body font.");
            if (theme.bodyFont == null && theme.bodyFontSource == null)
                warnings.Add("MenuTheme has no body font; the default TextMeshPro font (limited characters) is used.");
            foreach (var font in new[] { theme.displayFontSource, theme.bodyFontSource, theme.bodyBoldFontSource })
            {
                if (font == null)
                    continue;
                var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(font)) as TrueTypeFontImporter;
                if (importer != null && !importer.includeFontData)
                    errors.Add($"Font '{font.name}' must have 'Include Font Data' enabled for runtime TextMeshPro font creation.");
            }
        }

        static void CheckCatalog(List<string> errors, List<string> warnings)
        {
            var catalog = Resources.Load<SceneCatalog>(SceneCatalog.ResourcePath);
            if (catalog == null)
            {
                errors.Add("SceneCatalog asset missing at Resources/" + SceneCatalog.ResourcePath + ".");
                return;
            }
            var buildScenes = new HashSet<string>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                    buildScenes.Add(Path.GetFileNameWithoutExtension(scene.path));
            }
            foreach (var problem in catalog.Validate(name => buildScenes.Contains(name)))
                errors.Add("Scene catalog: " + problem);
            if (!buildScenes.Contains(catalog.mainMenuScene))
                errors.Add($"Scene catalog: main menu scene '{catalog.mainMenuScene}' is not an enabled build scene.");
            if (catalog.VisibleEntries().Count == 0)
                warnings.Add("Scene catalog has no visible entries; the investigation page will be empty.");
        }

        static void CheckAudio(List<string> errors, List<string> warnings)
        {
            var library = Resources.Load<MenuAudioLibrary>(MenuAudioLibrary.ResourcePath);
            if (library == null)
            {
                errors.Add("MenuAudioLibrary asset missing at Resources/" + MenuAudioLibrary.ResourcePath + " (menus will be silent).");
                return;
            }
            var seen = new HashSet<MenuSound>();
            if (library.sounds != null)
            {
                foreach (var slot in library.sounds)
                {
                    if (slot == null)
                        continue;
                    if (!seen.Add(slot.sound))
                        warnings.Add($"Audio library: '{slot.sound}' is listed twice; only the first entry is used.");
                    if (!slot.HasClips)
                        warnings.Add($"Audio library: '{slot.sound}' has no clip yet (the sound is skipped).");
                }
            }
            foreach (MenuSound sound in System.Enum.GetValues(typeof(MenuSound)))
            {
                if (!seen.Contains(sound))
                    warnings.Add($"Audio library: no slot for '{sound}'.");
            }
            if (library.music.clip == null) warnings.Add("Audio library: no music loop.");
            if (library.ambienceBed.clip == null) warnings.Add("Audio library: no ambience bed loop.");
            if (library.windLoop.clip == null) warnings.Add("Audio library: no wind loop.");
            if (library.lampHum.clip == null) warnings.Add("Audio library: no lamp hum loop.");
        }

        static void CheckCredits(List<string> warnings)
        {
            var credits = Resources.Load<MenuCredits>(MenuCredits.ResourcePath);
            if (credits == null || credits.team.Count == 0)
                warnings.Add("Credits are empty (Resources/" + MenuCredits.ResourcePath + ").");
        }

        static void CheckRuntimeConfig(List<string> warnings)
        {
            var config = Resources.Load<MenuRuntimeConfig>(MenuRuntimeConfig.ResourcePath);
            if (config == null || config.vignettePrefab == null)
                warnings.Add("MenuRuntimeConfig has no vignette prefab; scenes without the wrist menu get no comfort vignette from the pause menu.");
        }

        static void CheckOpenScene(List<string> errors, List<string> warnings)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var origins = Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var eventSystems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var managers = Object.FindObjectsByType<XRInteractionManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (origins.Length > 1) errors.Add($"Open scene '{scene.name}' has {origins.Length} active XR Origins.");
            if (eventSystems.Length > 1) errors.Add($"Open scene '{scene.name}' has {eventSystems.Length} active EventSystems.");
            if (managers.Length > 1) warnings.Add($"Open scene '{scene.name}' has {managers.Length} XR Interaction Managers.");

            var menus = Object.FindObjectsByType<HauntedMainMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (scene.path == MenuOwnership.MainMenuScenePath)
            {
                if (menus.Length == 0)
                    errors.Add("MainMenu scene has no HauntedMainMenu. Use Tools > House of Ghosts > Menu > Install Main Menu.");
                if (menus.Length > 1)
                    errors.Add("MainMenu scene has more than one HauntedMainMenu.");
                if (origins.Length == 0)
                    errors.Add("MainMenu scene has no active XR Origin.");
                if (eventSystems.Length == 0)
                    errors.Add("MainMenu scene has no EventSystem (XR UI input module).");
                foreach (var oldMenu in Object.FindObjectsByType<DoorMainMenu>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    warnings.Add($"The old Door Main Menu '{oldMenu.name}' is still active next to the new menu.");
            }

            foreach (var menu in menus)
            {
                var binding = menu.GetComponent<MenuEnvironmentBinding>();
                if (binding == null)
                {
                    warnings.Add($"'{menu.name}' has no MenuEnvironmentBinding; the menu is placed in front of the player and atmosphere is off.");
                    continue;
                }
                foreach (var missing in binding.DescribeMissing())
                    warnings.Add("Environment binding: " + missing);
                if (binding.menuAnchor != null && binding.door != null)
                {
                    var toDoor = binding.door.position - binding.menuAnchor.position;
                    if (Vector3.Dot(toDoor, binding.menuAnchor.forward) < -0.05f)
                        warnings.Add("Environment binding: the menu anchor's +Z points away from the door; the menu may face the wrong way.");
                }
            }

            var pauseMenus = Object.FindObjectsByType<PauseMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (pauseMenus.Length > 1)
                errors.Add($"Open scene has {pauseMenus.Length} pause menus.");
        }

        static void CheckOwnership(List<string> errors)
        {
            foreach (var path in new[]
            {
                AssetPathOf<MenuTheme>(MenuTheme.ResourcePath),
                AssetPathOf<SceneCatalog>(SceneCatalog.ResourcePath),
                AssetPathOf<MenuAudioLibrary>(MenuAudioLibrary.ResourcePath),
                AssetPathOf<MenuCredits>(MenuCredits.ResourcePath),
                AssetPathOf<MenuRuntimeConfig>(MenuRuntimeConfig.ResourcePath),
            })
            {
                if (!string.IsNullOrEmpty(path) && !MenuOwnership.CanWrite(path))
                    errors.Add($"Menu asset '{path}' is outside Leo's folders; a teammate's Resources folder may be shadowing it.");
            }
        }

        static string AssetPathOf<T>(string resourcePath) where T : Object
        {
            var asset = Resources.Load<T>(resourcePath);
            return asset != null ? AssetDatabase.GetAssetPath(asset) : null;
        }
    }
}
