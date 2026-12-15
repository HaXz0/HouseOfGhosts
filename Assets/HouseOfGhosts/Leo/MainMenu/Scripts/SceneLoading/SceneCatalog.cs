using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>What a destination in the catalog is for. Decides where (and whether) the main menu offers it.</summary>
    public enum ScenePurpose
    {
        /// <summary>Old entries without a purpose: development scenes count as playtests, the rest as investigations.</summary>
        Unspecified = 0,
        /// <summary>A real investigation of the house. Only these are behind "Enter the house".</summary>
        Investigation = 1,
        /// <summary>The training facility. Started directly from "Training".</summary>
        Training = 2,
        /// <summary>A team test scene. Only offered in the Editor and development builds, clearly marked.</summary>
        Playtest = 3,
    }

    /// <summary>Whether a destination can be started right now, and if not, why.</summary>
    public enum DestinationStatus
    {
        Ready,
        /// <summary>Switched off in the catalog (Available unticked).</summary>
        Disabled,
        /// <summary>The scene is not an enabled scene of the build, so the player build cannot load it.</summary>
        NotInBuild,
        /// <summary>Not in the build, but the Editor can still open it from its scene path (Editor only).</summary>
        EditorOnly,
    }

    /// <summary>
    /// The scenes the menu can start, with player-facing text. This asset is the single source of truth for routing:
    /// the menu never guesses from scene names or build indices. Add a scene here with its purpose (and add it to the
    /// Build Profiles scene list) and the menu offers it in the right place.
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
            [Tooltip("Full asset path of the scene, e.g. Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity. Used by the validator and, in the Editor only, to open scenes that are not in the build yet.")]
            public string scenePath;
            [Tooltip("What this destination is for. Investigation: behind 'Enter the house'. Training: the Training button. Playtest: development only.")]
            public ScenePurpose purpose;
            [Tooltip("Name shown to the player.")]
            public string displayName;
            [TextArea(2, 4)] public string description;
            [Tooltip("Optional preview image. Without one the choice page uses a text-only layout.")]
            public Sprite thumbnail;
            [Tooltip("Optional short difficulty text, e.g. 'Normal'. Leave empty when the scene has none.")]
            public string difficulty;
            [Tooltip("Unavailable entries are shown greyed out with a reason and cannot be started.")]
            public bool available = true;
            [Tooltip("Development/test scene. Never offered in release builds.")]
            public bool developmentOnly;
            [Tooltip("Lower numbers come first.")]
            public int sortOrder;
            [Tooltip("Spawn the reusable pause menu in this scene at runtime (no change to the scene file).")]
            public bool pauseMenu = true;
            [Tooltip("Developer note, e.g. 'Owner: Khamid'. Only shown in development builds and the Editor.")]
            public string note;

            public string Title => string.IsNullOrWhiteSpace(displayName) ? sceneName : displayName;
        }

        [Tooltip("Kept for old assets. Development scenes are now never offered in release builds.")]
        public bool hideDevelopmentScenesInRelease = true;
        [Tooltip("Scene that 'Return to main menu' loads.")]
        public string mainMenuScene = "MainMenu";
        public List<Entry> entries = new List<Entry>();

        static SceneCatalog s_Loaded;

        /// <summary>Editor and development builds: show playtest routes and developer notes.</summary>
        public static bool DeveloperBuild => Application.isEditor || Debug.isDebugBuild;

        /// <summary>Test hook: replaces the scene check (null = the real one).</summary>
        public static Func<Entry, DestinationStatus> StatusOverride;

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

        public static ScenePurpose PurposeOf(Entry entry)
        {
            if (entry == null)
                return ScenePurpose.Unspecified;
            if (entry.purpose != ScenePurpose.Unspecified)
                return entry.purpose;
            return entry.developmentOnly ? ScenePurpose.Playtest : ScenePurpose.Investigation;
        }

        /// <summary>A playtest destination is anything development-only, whatever its purpose says.</summary>
        static bool IsPlaytest(Entry entry) => entry.developmentOnly || PurposeOf(entry) == ScenePurpose.Playtest;

        public static DestinationStatus StatusOf(Entry entry)
        {
            if (StatusOverride != null)
                return StatusOverride(entry);
            if (entry == null || !entry.available)
                return DestinationStatus.Disabled;
            if (SceneTransitionService.SceneCanLoad(entry.sceneName))
                return DestinationStatus.Ready;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(entry.scenePath) && System.IO.File.Exists(entry.scenePath))
                return DestinationStatus.EditorOnly;
#endif
            return DestinationStatus.NotInBuild;
        }

        public static bool CanStart(Entry entry)
        {
            var status = StatusOf(entry);
            return status == DestinationStatus.Ready || status == DestinationStatus.EditorOnly;
        }

        /// <summary>Short player-facing reason a destination cannot start (null when it can).</summary>
        public static string Reason(Entry entry)
        {
            switch (StatusOf(entry))
            {
                case DestinationStatus.Disabled: return "Not available yet";
                case DestinationStatus.NotInBuild: return "Not included in this version";
                default: return null;
            }
        }

        List<Entry> Sorted(Predicate<Entry> include)
        {
            var result = new List<Entry>();
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.sceneName) || !include(entry))
                    continue;
                result.Add(entry);
            }
            result.Sort((a, b) => a.sortOrder != b.sortOrder ? a.sortOrder.CompareTo(b.sortOrder) : string.CompareOrdinal(a.sceneName, b.sceneName));
            return result;
        }

        /// <summary>Genuine investigations configured in the catalog (never test scenes), sorted.</summary>
        public List<Entry> Investigations() => Sorted(e => !IsPlaytest(e) && PurposeOf(e) == ScenePurpose.Investigation);

        /// <summary>The training destination, or null.</summary>
        public Entry TrainingEntry()
        {
            var list = Sorted(e => !IsPlaytest(e) && PurposeOf(e) == ScenePurpose.Training);
            return list.Count > 0 ? list[0] : null;
        }

        /// <summary>Team test scenes. Empty in release builds.</summary>
        public List<Entry> Playtests() => DeveloperBuild ? Sorted(IsPlaytest) : new List<Entry>();

        /// <summary>Every entry the current build may show anywhere (kept for older callers).</summary>
        public List<Entry> VisibleEntries() => Sorted(e => DeveloperBuild || !IsPlaytest(e));

        /// <summary>Problems a designer should fix (used by the validator).</summary>
        public List<string> Validate(Func<string, bool> sceneExists)
        {
            var problems = new List<string>();
            var seen = new HashSet<string>();
            var trainingCount = 0;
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
                if (entry.purpose == ScenePurpose.Unspecified)
                    problems.Add($"Scene '{entry.sceneName}' has no purpose (Investigation, Training or Playtest).");
                if (!IsPlaytest(entry) && PurposeOf(entry) == ScenePurpose.Training)
                    trainingCount++;
                if (entry.developmentOnly && entry.purpose != ScenePurpose.Playtest && entry.purpose != ScenePurpose.Unspecified)
                    problems.Add($"Scene '{entry.sceneName}' is development-only but its purpose is {entry.purpose}; it is treated as a playtest.");
                if (sceneExists != null && entry.available && !sceneExists(entry.sceneName))
                    problems.Add($"Scene '{entry.sceneName}' is not an enabled scene in the Build Profiles scene list.");
            }
            if (trainingCount > 1)
                problems.Add($"{trainingCount} entries have the Training purpose; the menu only starts the first one.");
            return problems;
        }
    }
}
