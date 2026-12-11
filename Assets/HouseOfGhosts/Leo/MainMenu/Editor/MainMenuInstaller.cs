using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Optional helpers: Tools > House of Ghosts > Menu > Bind Selected As ... for wiring the final house model to the menu.
    /// The MainMenu scene is already set up; nothing here has to be run.
    /// </summary>
    static class MainMenuInstaller
    {
        // ---------- Binding helpers for the final house ----------

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Door", priority = 30)]
        static void BindDoor() => Bind("door", false);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Door Pivot (hinge)", priority = 31)]
        static void BindDoorPivot() => Bind("doorPivot", false);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Door Handle", priority = 32)]
        static void BindHandle() => Bind("doorHandle", false);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Menu Anchor", priority = 33)]
        static void BindMenuAnchor() => Bind("menuAnchor", false);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Porch Light Anchor", priority = 34)]
        static void BindPorch() => Bind("porchLightAnchor", false);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Window (add)", priority = 35)]
        static void BindWindow() => Bind("windows", true);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/House Sound Point (add)", priority = 36)]
        static void BindHousePoint() => Bind("houseSoundPoints", true);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Wind Emitter (add)", priority = 37)]
        static void BindWind() => Bind("windEmitters", true);

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Practice Area", priority = 38)]
        static void BindPractice() => Bind("practiceArea", false);

        static void Bind(string field, bool addToList)
        {
            if (!MenuOwnership.RequireActiveSceneWritable("change the environment binding in"))
                return;
            var selected = Selection.activeTransform;
            if (selected == null)
            {
                Debug.LogWarning("Select a GameObject in the scene first.");
                return;
            }
            var binding = Object.FindFirstObjectByType<MenuEnvironmentBinding>(FindObjectsInactive.Include);
            if (binding == null)
            {
                Debug.LogWarning("No MenuEnvironmentBinding in the open scene. Add one to the menu root object first.");
                return;
            }

            // Only the binding (in Leo's scene) changes; the selected object itself is never modified.
            var serialized = new SerializedObject(binding);
            var property = serialized.FindProperty(field);
            if (addToList)
            {
                for (var i = 0; i < property.arraySize; i++)
                {
                    if (property.GetArrayElementAtIndex(i).objectReferenceValue == selected)
                        return;
                }
                property.arraySize++;
                property.GetArrayElementAtIndex(property.arraySize - 1).objectReferenceValue = selected;
            }
            else
            {
                property.objectReferenceValue = selected;
            }
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(binding.gameObject.scene);
            Debug.Log($"Bound '{selected.name}' as {field}.", binding);
        }

        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Door", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Door Pivot (hinge)", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Door Handle", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Menu Anchor", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Porch Light Anchor", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Window (add)", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/House Sound Point (add)", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Wind Emitter (add)", true)]
        [MenuItem("Tools/House of Ghosts/Menu/Bind Selected As/Practice Area", true)]
        static bool HasSceneSelection() => Selection.activeTransform != null && !EditorUtility.IsPersistent(Selection.activeTransform);
    }
}
