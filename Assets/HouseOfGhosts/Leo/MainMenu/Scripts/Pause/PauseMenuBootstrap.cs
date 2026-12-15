using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Adds the pause menu at runtime to gameplay scenes whose scene-catalog entry has "Pause Menu" ticked,
    /// so no gameplay scene file (including teammates' scenes) has to be edited. Scenes that already contain a
    /// <see cref="PauseMenuController"/> are left alone. Also a safety net: every scene load clears a stale pause.
    /// </summary>
    public static class PauseMenuBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            // The first scene was loaded before this ran (e.g. pressing Play in a gameplay scene).
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                GamePause.ForceResume();
                PlayerComfortRig.ReleaseAllLocomotionLocks();
            }

            var catalog = SceneCatalog.Load();
            var entry = catalog != null ? catalog.Find(scene.name) : null;
            if (entry == null || !entry.pauseMenu)
                return;
            if (Object.FindFirstObjectByType<PauseMenuController>(FindObjectsInactive.Include) != null)
                return;

            var pauseObject = new GameObject("Pause Menu (runtime)");
            if (pauseObject.scene != scene)
                SceneManager.MoveGameObjectToScene(pauseObject, scene);
            pauseObject.AddComponent<PauseMenuController>();
        }
    }
}
