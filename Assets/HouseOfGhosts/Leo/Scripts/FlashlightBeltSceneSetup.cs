#if UNITY_EDITOR
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Sets up the player belt in PlayerTestScene automatically when the scene is open
// (same approach as ArmsVRSceneSetup). Can also be run from Tools > House of Ghosts > Set Up Player Belt.
//
// Each step only runs if it is still missing, so opening the scene again changes nothing:
// 1. Player Belt with a flashlight slot (the original invisible belt).
// 2. Ferron's VrBelt model under the Player Belt. The flashlight slot moves onto its FlashlightPosition.
// 3. A copy of Khamid's Holy Pistol (Leo/Prefabs/Holy Pistol (Belt), a variant of his prefab) in a slot
//    on the model's GunPosition, so it snaps back to the holster like the flashlight does.
//
// Only Leo's scene is changed. Ferron's and Khamid's prefabs are used as they are (instances and variants).
[InitializeOnLoad]
static class FlashlightBeltSceneSetup
{
    const string ScenePath = "Assets/HouseOfGhosts/Scenes/LeoScenes/PlayerTestScene.unity";
    const string BeltModelPath = "Assets/HouseOfGhosts/Ferron/Models/Prefabs/VrBelt.prefab";
    const string BeltPistolPath = "Assets/HouseOfGhosts/Leo/Prefabs/Holy Pistol (Belt).prefab";

    // Empty objects inside Ferron's VrBelt model.
    const string FlashlightAnchorName = "FlashlightPosition";
    const string GunAnchorName = "GunPosition";

    static readonly Vector3 k_LeftHipPosition = new Vector3(-0.18f, 0f, 0.04f);

    // Belt-space rotations of the attach points. Only the anchor positions come from the model, so the items
    // keep hanging the same way whatever axes the empties were exported with. Tweak the Attach objects to adjust.
    static readonly Vector3 k_HangingRotation = new Vector3(90f, 0f, 0f);

    // Pistol body in the holster: muzzle pointing down, slide facing forward, grip sticking out backwards.
    static readonly Vector3 k_HolsteredPistolRotation = new Vector3(90f, 0f, 0f);

    static FlashlightBeltSceneSetup()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += () => SetUp(false);
    }

    static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == ScenePath)
            EditorApplication.delayCall += () => SetUp(false);
    }

    [MenuItem("Tools/House of Ghosts/Set Up Player Belt")]
    static void SetUpFromMenu()
    {
        SetUp(true);
    }

    static void SetUp(bool fromMenu)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (fromMenu)
                Debug.LogWarning("Exit Play Mode before setting up the player belt.");
            return;
        }

        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            if (fromMenu)
                Debug.LogWarning("Open PlayerTestScene before setting up the player belt.");
            return;
        }

        var origin = FindSingle<XROrigin>(scene, "XR Origin");
        var flashlight = FindSingle<FlashlightController>(scene, "flashlight");
        if (origin == null || flashlight == null)
            return;

        if (origin.Camera == null)
        {
            Debug.LogError("The XR Origin has no camera assigned; no changes were made.", origin);
            return;
        }

        var flashlightGrab = flashlight.GetComponent<XRGrabInteractable>();
        if (flashlightGrab == null)
        {
            Debug.LogError("The flashlight has no XR Grab Interactable; no changes were made.", flashlight);
            return;
        }

        var sceneWasDirty = scene.isDirty;

        Undo.SetCurrentGroupName("Set Up Player Belt");
        var undoGroup = Undo.GetCurrentGroup();

        var changed = false;
        var flashlightSlot = FindSlotFor(origin, flashlightGrab);
        if (flashlightSlot == null)
        {
            flashlightSlot = CreateFlashlightSlot(origin, flashlight, flashlightGrab);
            changed = true;
        }

        var belt = flashlightSlot.GetComponentInParent<PlayerBelt>(true);
        if (belt == null)
        {
            Debug.LogError("The flashlight slot is not under a Player Belt; the belt model and pistol were not added.", flashlightSlot);
        }
        else
        {
            changed |= AddBeltModel(belt, flashlightSlot, out var gunAnchor);
            if (gunAnchor != null)
                changed |= AddBeltPistol(scene, origin, belt, gunAnchor);
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (!changed)
        {
            if (fromMenu)
            {
                Debug.Log("The player belt is already set up.", flashlightSlot);
                Selection.activeGameObject = flashlightSlot.gameObject;
            }
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (fromMenu)
            Selection.activeGameObject = flashlightSlot.gameObject;

        if (!sceneWasDirty && EditorSceneManager.SaveScene(scene))
            Debug.Log("Player belt updated and PlayerTestScene was saved.", flashlightSlot);
        else
            Debug.Log("Player belt updated. Save PlayerTestScene to keep it.", flashlightSlot);
    }

    static BeltSlot CreateFlashlightSlot(XROrigin origin, FlashlightController flashlight, XRGrabInteractable grab)
    {
        var belt = origin.GetComponentInChildren<PlayerBelt>(true);
        if (belt == null)
        {
            var beltObject = new GameObject("Player Belt");
            Undo.RegisterCreatedObjectUndo(beltObject, "Create Player Belt");
            Undo.SetTransformParent(beltObject.transform, origin.transform, "Parent Player Belt");
            beltObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            belt = Undo.AddComponent<PlayerBelt>(beltObject);
            var beltSettings = new SerializedObject(belt);
            beltSettings.FindProperty("head").objectReferenceValue = origin.Camera.transform;
            beltSettings.ApplyModifiedProperties();
        }

        var slot = CreateSlot(origin, belt.transform, "Left Hip Slot", grab);
        slot.transform.SetLocalPositionAndRotation(k_LeftHipPosition, Quaternion.identity);
        GetAttach(slot).localRotation = Quaternion.Euler(k_HangingRotation);

        UnityEventTools.AddBoolPersistentListener(slot.holstered, flashlight.SetBeamEnabled, false);
        EditorUtility.SetDirty(slot);
        return slot;
    }

    // Puts Ferron's VrBelt model on the Player Belt and moves the flashlight slot onto its FlashlightPosition.
    static bool AddBeltModel(PlayerBelt belt, BeltSlot flashlightSlot, out Transform gunAnchor)
    {
        gunAnchor = null;
        var changed = false;

        var flashlightAnchor = FindDeep(belt.transform, FlashlightAnchorName);
        if (flashlightAnchor == null)
        {
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeltModelPath);
            if (modelPrefab == null)
            {
                Debug.LogError($"Could not find Ferron's belt model at {BeltModelPath}; the belt model and pistol were not added.");
                return false;
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, belt.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(model, "Add Belt Model");
            Undo.SetTransformParent(model.transform, belt.transform, "Parent Belt Model");
            // Centre the model on the hips (the prefab root carries an offset from Ferron's scene).
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale = Vector3.one;
            changed = true;

            flashlightAnchor = FindDeep(model.transform, FlashlightAnchorName);
            if (flashlightAnchor == null)
            {
                Debug.LogError($"The VrBelt model has no '{FlashlightAnchorName}' object; the flashlight stays on the old hip slot.", model);
                return true;
            }
        }

        gunAnchor = FindDeep(belt.transform, GunAnchorName);
        if (gunAnchor == null)
            Debug.LogError($"The VrBelt model has no '{GunAnchorName}' object; the pistol was not added.", flashlightAnchor);

        if (flashlightSlot.transform.parent != flashlightAnchor)
        {
            var attach = GetAttach(flashlightSlot);
            var attachRotation = attach != null ? attach.rotation : Quaternion.identity;

            Undo.SetTransformParent(flashlightSlot.transform, flashlightAnchor, "Move Flashlight Slot");
            Undo.RecordObject(flashlightSlot.transform, "Move Flashlight Slot");
            flashlightSlot.transform.SetPositionAndRotation(flashlightAnchor.position, belt.transform.rotation);

            // Keep the flashlight hanging exactly as it did on the old hip slot.
            if (attach != null)
            {
                Undo.RecordObject(attach, "Move Flashlight Slot");
                attach.rotation = attachRotation;
            }
            changed = true;
        }

        return changed;
    }

    // Adds the belt copy of Khamid's Holy Pistol to the scene and holsters it on the model's GunPosition.
    static bool AddBeltPistol(Scene scene, XROrigin origin, PlayerBelt belt, Transform gunAnchor)
    {
        var pistols = FindAll<HolyPistolController>(scene);
        if (pistols.Length > 1)
        {
            Debug.LogError("Found more than one Holy Pistol in PlayerTestScene; the pistol slot was not added.", pistols[1]);
            return false;
        }

        var changed = false;
        HolyPistolController pistol;
        if (pistols.Length == 1)
        {
            pistol = pistols[0];
        }
        else
        {
            var pistolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeltPistolPath);
            if (pistolPrefab == null)
            {
                Debug.LogError($"Could not find the belt pistol at {BeltPistolPath}; the pistol was not added.");
                return false;
            }

            var pistolObject = (GameObject)PrefabUtility.InstantiatePrefab(pistolPrefab, scene);
            Undo.RegisterCreatedObjectUndo(pistolObject, "Add Belt Pistol");
            pistolObject.transform.SetPositionAndRotation(gunAnchor.position, belt.transform.rotation * Quaternion.Euler(k_HolsteredPistolRotation));
            pistol = pistolObject.GetComponent<HolyPistolController>();
            changed = true;
        }

        var grab = pistol.GetComponent<XRGrabInteractable>();
        if (grab == null)
        {
            Debug.LogError("The Holy Pistol has no XR Grab Interactable; the pistol slot was not added.", pistol);
            return changed;
        }

        if (FindSlotFor(origin, grab) != null)
            return changed;

        var slot = CreateSlot(origin, gunAnchor, "Right Hip Gun Slot", grab);
        slot.transform.SetPositionAndRotation(gunAnchor.position, belt.transform.rotation);

        // The socket lines up the pistol's grip attach point with this point, so include the grip's tilt
        // to end up with the pistol body in the holstered rotation.
        var gripRotation = Quaternion.identity;
        if (grab.attachTransform != null)
            gripRotation = Quaternion.Inverse(grab.transform.rotation) * grab.attachTransform.rotation;
        GetAttach(slot).rotation = belt.transform.rotation * Quaternion.Euler(k_HolsteredPistolRotation) * gripRotation;

        EditorUtility.SetDirty(slot);
        return true;
    }

    static BeltSlot CreateSlot(XROrigin origin, Transform parent, string name, XRGrabInteractable item)
    {
        var slotObject = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(slotObject, "Create " + name);
        slotObject.transform.SetParent(parent, false);

        var attachObject = new GameObject("Attach");
        Undo.RegisterCreatedObjectUndo(attachObject, "Create Belt Attach");
        attachObject.transform.SetParent(slotObject.transform, false);

        var socket = Undo.AddComponent<XRSocketInteractor>(slotObject);
        socket.attachTransform = attachObject.transform;
        socket.showInteractableHoverMeshes = false;
        socket.hoverSocketSnapping = false;

        var slot = Undo.AddComponent<BeltSlot>(slotObject);
        var slotSettings = new SerializedObject(slot);
        slotSettings.FindProperty("item").objectReferenceValue = item;
        slotSettings.FindProperty("attachPoint").objectReferenceValue = attachObject.transform;
        slotSettings.FindProperty("playerBody").objectReferenceValue = origin.GetComponentInChildren<CharacterController>(true);
        slotSettings.ApplyModifiedProperties();

        EditorUtility.SetDirty(socket);
        return slot;
    }

    static Transform GetAttach(BeltSlot slot)
    {
        var settings = new SerializedObject(slot);
        return settings.FindProperty("attachPoint").objectReferenceValue as Transform;
    }

    static BeltSlot FindSlotFor(XROrigin origin, XRGrabInteractable item)
    {
        foreach (var slot in origin.GetComponentsInChildren<BeltSlot>(true))
        {
            if (slot.Item == item)
                return slot;
        }

        return null;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
                return child;
        }

        return null;
    }

    static T[] FindAll<T>(Scene scene) where T : Component
    {
        var found = new System.Collections.Generic.List<T>();
        foreach (var root in scene.GetRootGameObjects())
            found.AddRange(root.GetComponentsInChildren<T>(true));
        return found.ToArray();
    }

    static T FindSingle<T>(Scene scene, string label) where T : Component
    {
        var found = FindAll<T>(scene);
        if (found.Length > 1)
        {
            Debug.LogError($"Found more than one {label} in PlayerTestScene; no changes were made.", found[1]);
            return null;
        }

        if (found.Length == 0)
        {
            Debug.LogError($"Could not find the {label} in PlayerTestScene; no changes were made.");
            return null;
        }

        return found[0];
    }
}
#endif
