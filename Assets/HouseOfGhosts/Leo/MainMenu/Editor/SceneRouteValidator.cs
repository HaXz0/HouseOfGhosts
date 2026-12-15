using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Tools > House of Ghosts > Menu > Validate Scene Routes. Read-only: it never edits the catalog, the build profile
    /// or any scene. For every destination the main menu can start it checks that the scene file exists (and that the
    /// name is not ambiguous), that it is an enabled scene in the build scene list the build will use (the active build
    /// profile's own list when it overrides the global one, otherwise the global list) and that nothing is listed twice.
    /// Every problem names the exact scene path and who has to fix it.
    /// </summary>
    static class SceneRouteValidator
    {
        public struct Finding
        {
            public bool IsError;
            public string Message;
        }

        [MenuItem("Tools/House of Ghosts/Menu/Validate Scene Routes", priority = 11)]
        static void ValidateFromMenu() => Log(Run());

        /// <summary>Batch entry point: logs the report (the batch log is the result).</summary>
        public static void RunBatch() => Log(Run());

        static void Log(List<Finding> findings)
        {
            var errors = 0;
            var report = new StringBuilder();
            foreach (var finding in findings)
            {
                if (finding.IsError)
                    errors++;
                report.AppendLine((finding.IsError ? "ERROR: " : "ok: ") + finding.Message);
            }
            var text = $"House of Ghosts scene routes: {errors} problem(s).\n{report}";
            if (errors > 0)
                Debug.LogWarning(text);
            else
                Debug.Log(text);
        }

        public static List<Finding> Run()
        {
            var findings = new List<Finding>();
            var catalog = Resources.Load<SceneCatalog>(SceneCatalog.ResourcePath);
            if (catalog == null)
            {
                findings.Add(Error($"Scene catalog missing at Resources/{SceneCatalog.ResourcePath}. Owner: Leo (Assets/HouseOfGhosts/Leo/MainMenu/Resources)."));
                return findings;
            }

            var buildList = BuildSceneList(out var listName);
            var duplicates = new HashSet<string>();
            var seenPaths = new HashSet<string>();
            foreach (var scene in buildList)
            {
                if (!seenPaths.Add(scene.path))
                    duplicates.Add(scene.path);
            }
            foreach (var path in duplicates)
                findings.Add(Error($"{path} is listed more than once in {listName}. Build owner: remove the duplicate."));

            var seenNames = new HashSet<string>();
            foreach (var entry in catalog.entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.sceneName))
                    continue;
                var label = $"'{entry.Title}' ({entry.purpose})";
                if (!seenNames.Add(entry.sceneName))
                    findings.Add(Error($"{label}: scene '{entry.sceneName}' appears more than once in the scene catalog. Owner: Leo."));

                var path = ResolvePath(entry, out var candidates);
                if (path == null)
                {
                    findings.Add(candidates.Count > 1
                        ? Error($"{label}: the name '{entry.sceneName}' matches {candidates.Count} scenes ({string.Join(", ", candidates)}). Owner: Leo: set the entry's scene path to the right one.")
                        : Error($"{label}: no scene file named '{entry.sceneName}.unity' exists in the project. Owner: Leo (catalog) or the scene's owner."));
                    continue;
                }
                if (!string.IsNullOrEmpty(entry.scenePath) && entry.scenePath != path)
                    findings.Add(Error($"{label}: the catalog says {entry.scenePath} but the scene is at {path}. Owner: Leo."));

                var inList = false;
                var enabled = false;
                foreach (var scene in buildList)
                {
                    if (scene.path != path)
                        continue;
                    inList = true;
                    enabled |= scene.enabled;
                }
                var sameName = 0;
                foreach (var scene in buildList)
                {
                    if (scene.enabled && Path.GetFileNameWithoutExtension(scene.path) == entry.sceneName)
                        sameName++;
                }

                if (!entry.available)
                    findings.Add(Ok($"{label}: switched off in the catalog (shown greyed out)."));
                else if (!inList)
                    findings.Add(Error($"{label}: the build owner must enable {path} in the {listName}. Until then the player build shows it as unavailable."));
                else if (!enabled)
                    findings.Add(Error($"{label}: {path} is in the {listName} but switched off. The build owner must enable it."));
                else if (sameName > 1)
                    findings.Add(Error($"{label}: {sameName} enabled build scenes are named '{entry.sceneName}'; loading by name is ambiguous. Build owner: keep one."));
                else
                    findings.Add(Ok($"{label}: {path} is enabled in the {listName}."));
            }

            if (!string.IsNullOrEmpty(catalog.mainMenuScene))
            {
                var found = false;
                foreach (var scene in buildList)
                    found |= scene.enabled && Path.GetFileNameWithoutExtension(scene.path) == catalog.mainMenuScene;
                findings.Add(found
                    ? Ok($"Main menu '{catalog.mainMenuScene}' is enabled in the {listName}.")
                    : Error($"Main menu '{catalog.mainMenuScene}' is not enabled in the {listName}. Build owner."));
            }
            return findings;
        }

        /// <summary>The scene list the next build uses: the active build profile's own list when it has one.</summary>
        static EditorBuildSettingsScene[] BuildSceneList(out string name)
        {
            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null && profile.overrideGlobalScenes)
            {
                name = $"scene list of build profile '{profile.name}' ({AssetDatabase.GetAssetPath(profile)})";
                return profile.scenes ?? new EditorBuildSettingsScene[0];
            }
            name = "Build Profiles scene list (shared scene list)";
            return EditorBuildSettings.scenes;
        }

        static string ResolvePath(SceneCatalog.Entry entry, out List<string> candidates)
        {
            candidates = new List<string>();
            if (!string.IsNullOrEmpty(entry.scenePath) && File.Exists(entry.scenePath))
                return entry.scenePath;
            foreach (var guid in AssetDatabase.FindAssets(entry.sceneName + " t:Scene"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == entry.sceneName)
                    candidates.Add(path);
            }
            return candidates.Count == 1 ? candidates[0] : null;
        }

        static Finding Error(string message) => new Finding { IsError = true, Message = message };
        static Finding Ok(string message) => new Finding { IsError = false, Message = message };
    }
}
