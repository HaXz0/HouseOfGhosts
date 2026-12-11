using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Tools > House of Ghosts > Menu > Install Main Menu: adds (or repairs) the new menu in the open MainMenu scene.
    /// Safe to run again: it never creates a second menu, only fills empty binding fields, and only works in Leo's scenes.
    /// It disables (does not delete) the old Door Main Menu so you can switch back.
    /// Also: Bind Selected As ... helpers for wiring the final house model to the menu.
    /// </summary>
    static class MainMenuInstaller
    {
        const string k_RootName = "Haunted Main Menu";
        const string k_VignettePath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/TunnelingVignette/TunnelingVignette.prefab";

        [MenuItem("Tools/House of Ghosts/Menu/Install Main Menu (open MainMenu scene)", priority = 0)]
        static void Install()
        {
            if (!MenuOwnership.RequireActiveSceneWritable("install the main menu into"))
                return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != MenuOwnership.MainMenuScenePath)
            {
                Debug.LogWarning("Open the MainMenu scene (" + MenuOwnership.MainMenuScenePath + ") first.");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Install House of Ghosts Main Menu");
            var group = Undo.GetCurrentGroup();

            var menu = Object.FindFirstObjectByType<HauntedMainMenu>(FindObjectsInactive.Include);
            GameObject root;
            if (menu != null)
            {
                root = menu.gameObject;
            }
            else
            {
                root = new GameObject(k_RootName);
                Undo.RegisterCreatedObjectUndo(root, "Create menu");
                menu = Undo.AddComponent<HauntedMainMenu>(root);
            }

            var binding = root.GetComponent<MenuEnvironmentBinding>();
            if (binding == null)
                binding = Undo.AddComponent<MenuEnvironmentBinding>(root);
            Undo.RecordObject(binding, "Fill environment binding");

            var oldMenu = Object.FindFirstObjectByType<DoorMainMenu>(FindObjectsInactive.Include);
            if (binding.menuAnchor == null)
            {
                var anchor = CreateChild(root.transform, "Menu Anchor");
                if (oldMenu != null)
                {
                    anchor.SetPositionAndRotation(oldMenu.transform.position, oldMenu.transform.rotation);
                }
                else
                {
                    anchor.position = new Vector3(-0.05f, 2.86f, 13.43f);
                }
                binding.menuAnchor = anchor;
            }
            if (binding.porchLightAnchor == null && binding.porchLight == null)
            {
                var porch = CreateChild(root.transform, "Porch Light Anchor");
                porch.position = binding.menuAnchor.position + new Vector3(0f, 1.75f, -0.35f);
                binding.porchLightAnchor = porch;
            }
            if (binding.moonLight == null)
            {
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional)
                    {
                        binding.moonLight = light;
                        break;
                    }
                }
            }
            if (binding.playerSpawn == null)
            {
                var spawn = Object.FindFirstObjectByType<PlayerSpawnPoint>(FindObjectsInactive.Include);
                if (spawn != null)
                    binding.playerSpawn = spawn.transform;
            }
            if (binding.windEmitters.Count == 0 && binding.playerSpawn != null)
            {
                var left = CreateChild(root.transform, "Wind Emitter Left");
                left.position = binding.playerSpawn.position + new Vector3(-7f, 2f, 2f);
                var right = CreateChild(root.transform, "Wind Emitter Right");
                right.position = binding.playerSpawn.position + new Vector3(7f, 2.5f, 5f);
                binding.windEmitters.Add(left);
                binding.windEmitters.Add(right);
            }
            if (binding.houseSoundPoints.Count == 0 && binding.menuAnchor != null)
            {
                var inside = CreateChild(root.transform, "House Sound Point (inside)");
                inside.position = binding.menuAnchor.position + binding.menuAnchor.forward * 4f + Vector3.up * 0.5f;
                var upstairs = CreateChild(root.transform, "House Sound Point (upstairs)");
                upstairs.position = binding.menuAnchor.position + binding.menuAnchor.forward * 6f + new Vector3(2f, 3f, 0f);
                binding.houseSoundPoints.Add(inside);
                binding.houseSoundPoints.Add(upstairs);
            }
            if (binding.door == null && Selection.activeTransform != null && Selection.activeTransform.name.ToLowerInvariant().Contains("door"))
                binding.door = Selection.activeTransform;
            if (binding.door == null)
            {
                // The greybox MainMenu scene has a plain object called "Door" in front of the player.
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (t.name == "Door" && t.GetComponentInParent<Canvas>() == null && t.GetComponent<Renderer>() != null)
                    {
                        binding.door = t;
                        break;
                    }
                }
            }

            var menuObject = new SerializedObject(menu);
            menuObject.FindProperty("environment").objectReferenceValue = binding;
            if (menuObject.FindProperty("vignettePrefab").objectReferenceValue == null)
                menuObject.FindProperty("vignettePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_VignettePath);
            menuObject.ApplyModifiedProperties();

            if (oldMenu != null && oldMenu.gameObject.activeSelf)
            {
                Undo.RecordObject(oldMenu.gameObject, "Disable old menu");
                oldMenu.gameObject.SetActive(false);
                Debug.Log("The old Door Main Menu was disabled (not deleted). Re-enable it and disable 'Haunted Main Menu' to switch back.", oldMenu);
            }

            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            if (binding.door == null)
                Debug.Log("Select the front door and use Tools > House of Ghosts > Menu > Bind Selected As > Door to enable the door-opening transition.");
            Debug.Log("House of Ghosts main menu installed. Save the scene, then run Tools > House of Ghosts > Menu > Validate Menu Setup.", root);
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(child.gameObject, "Create " + name);
            child.SetParent(parent, false);
            return child;
        }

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
                Debug.LogWarning("No MenuEnvironmentBinding in the open scene. Run Install Main Menu first.");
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
