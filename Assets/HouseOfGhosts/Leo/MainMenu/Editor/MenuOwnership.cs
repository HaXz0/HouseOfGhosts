using UnityEditor;
using UnityEngine;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// The folders the menu tools may write to. Every tool checks this before touching an asset or scene,
    /// so they can never modify a teammate's files.
    /// </summary>
    static class MenuOwnership
    {
        public static readonly string[] WritableFolders =
        {
            "Assets/HouseOfGhosts/Leo/",
            "Assets/HouseOfGhosts/Scenes/LeoScenes/",
        };

        public const string MainMenuScenePath = "Assets/HouseOfGhosts/Scenes/LeoScenes/MainMenu.unity";
        public const string MenuRoot = "Assets/HouseOfGhosts/Leo/MainMenu/";

        public static bool CanWrite(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;
            var path = assetPath.Replace('\\', '/');
            foreach (var folder in WritableFolders)
            {
                if (path.StartsWith(folder, System.StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>Logs an error and returns false when <paramref name="assetPath"/> is outside Leo's folders.</summary>
        public static bool Require(string assetPath, string action)
        {
            if (CanWrite(assetPath))
                return true;
            Debug.LogError($"House of Ghosts menu tools: refusing to {action} '{assetPath}'. It is outside Leo's folders ({string.Join(", ", WritableFolders)}). Ask the owner instead.");
            return false;
        }

        public static bool RequireActiveSceneWritable(string action)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("House of Ghosts menu tools: exit Play Mode first.");
                return false;
            }
            return Require(scene.path, action);
        }
    }
}
