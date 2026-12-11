using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Hidden helper that writes pending <see cref="MenuSettings"/> changes after a short delay, and immediately
    /// when the app is paused (headset taken off) or quit. It only exists while there is something to save.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class MenuSettingsSaver : MonoBehaviour
    {
        static MenuSettingsSaver s_Instance;

        public static void EnsureExists()
        {
            if (s_Instance != null || !Application.isPlaying)
                return;

            var saverObject = new GameObject("[Menu Settings Saver]") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(saverObject);
            s_Instance = saverObject.AddComponent<MenuSettingsSaver>();
        }

        void Update()
        {
            MenuSettings.TickSave(Time.unscaledTime);
            // Nothing left to save: stop running Update until the next change.
            if (!MenuSettings.HasPendingSave)
                enabled = false;
        }

        void OnEnable()
        {
            s_Instance = this;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && MenuSettings.HasPendingSave)
                MenuSettings.SaveNow();
        }

        void OnApplicationQuit()
        {
            if (MenuSettings.HasPendingSave)
                MenuSettings.SaveNow();
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        /// <summary>Wakes the saver after it went idle.</summary>
        public static void Wake()
        {
            EnsureExists();
            if (s_Instance != null)
                s_Instance.enabled = true;
        }
    }
}
