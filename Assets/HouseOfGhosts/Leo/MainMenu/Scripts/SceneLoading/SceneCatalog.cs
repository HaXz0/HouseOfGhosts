using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// The scenes the menu can start, with player-facing text. Add a scene here (and to the Build Profiles scene list)
    /// and it appears on the investigation page; no UI code changes needed.
    /// The asset lives in Resources/HouseOfGhostsMenu/SceneCatalog.
    /// </summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Menu/Scene Catalog", fileName = "SceneCatalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        public const string ResourcePath = "HouseOfGhostsMenu/SceneCatalog";

        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Scene file name, exactly as in the Build Profiles scene list (e.g. PlayerTestScene).")]
            public string sceneName;
            [Tooltip("Name shown to the player.")]
            public string displayName;
            [TextArea(2, 4)] public string description;
            [Tooltip("Optional preview image. A neutral placeholder is shown when empty.")]
            public Sprite thumbnail;
            [Tooltip("Optional short difficulty text, e.g. 'Normal'. Leave empty when the scene has none.")]
            public string difficulty;
            [Tooltip("Unavailable entries are shown greyed out and cannot be started.")]
            public bool available = true;
            [Tooltip("Development/test scene. Shown with a DEV badge; hidden in release builds when the catalog says so.")]
            public bool developmentOnly;
            [Tooltip("Lower numbers come first.")]
            public int sortOrder;
            [Tooltip("Spawn the reusable pause menu in this scene at runtime (no change to the scene file).")]
            public bool pauseMenu = true;
            [Tooltip("Optional extra line, e.g. 'Owner: Khamid'.")]
            public string note;
        }

        [Tooltip("Hide development-only scenes in non-development player builds. Keep it off while the team still needs the test scenes.")]
        public bool hideDevelopmentScenesInRelease;
        [Tooltip("Scene that 'Return to main menu' loads.")]
        public string mainMenuScene = "MainMenu";
        public List<Entry> entries = new List<Entry>();

        static SceneCatalog s_Loaded;

        public static SceneCatalog Load()
        {
            if (s_Loaded == null)
                s_Loaded = Resources.Load<SceneCatalog>(ResourcePath);
            return s_Loaded;
        }

        public Entry Find(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return null;
            foreach (var entry in entries)
            {
                if (entry != null && string.Equals(entry.sceneName, sceneName, StringComparison.Ordinal))
                    return entry;
            }
            return null;
        }

        /// <summary>Entries the player should see right now, sorted.</summary>
        public List<Entry> VisibleEntries()
        {
            var hideDev = hideDevelopmentScenesInRelease && !Debug.isDebugBuild && !Application.isEditor;
            var result = new List<Entry>();
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.sceneName))
                    continue;
                if (hideDev && entry.developmentOnly)
                    continue;
                result.Add(entry);
            }
            result.Sort((a, b) => a.sortOrder != b.sortOrder ? a.sortOrder.CompareTo(b.sortOrder) : string.CompareOrdinal(a.sceneName, b.sceneName));
            return result;
        }

        /// <summary>Problems a designer should fix (used by the validator and logged once at runtime).</summary>
        public List<string> Validate(Func<string, bool> sceneExists)
        {
            var problems = new List<string>();
            var seen = new HashSet<string>();
            foreach (var entry in entries)
            {
                if (entry == null)
                {
                    problems.Add("Empty entry in the scene catalog.");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(entry.sceneName))
                {
                    problems.Add($"Entry '{entry.displayName}' has no scene name.");
                    continue;
                }
                if (!seen.Add(entry.sceneName))
                    problems.Add($"Scene '{entry.sceneName}' is listed more than once.");
                if (string.IsNullOrWhiteSpace(entry.displayName))
                    problems.Add($"Scene '{entry.sceneName}' has no display name.");
                if (sceneExists != null && !sceneExists(entry.sceneName))
                    problems.Add($"Scene '{entry.sceneName}' is not an enabled scene in the Build Profiles scene list.");
            }
            return problems;
        }
    }
}
