using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>Asset references the runtime-spawned pause menu needs (Resources/HouseOfGhostsMenu/MenuRuntimeConfig).</summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Menu/Runtime Config", fileName = "MenuRuntimeConfig")]
    public sealed class MenuRuntimeConfig : ScriptableObject
    {
        public const string ResourcePath = "HouseOfGhostsMenu/MenuRuntimeConfig";

        [Tooltip("XRI Starter Assets tunneling vignette, used in scenes that do not already have one.")]
        public GameObject vignettePrefab;

        static MenuRuntimeConfig s_Loaded;

        public static MenuRuntimeConfig Load()
        {
            if (s_Loaded == null)
                s_Loaded = Resources.Load<MenuRuntimeConfig>(ResourcePath);
            return s_Loaded;
        }
    }
}
