#if UNITY_EDITOR
using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Safe Khamid-owned Editor utility to build a complete, reusable PlayerArmsVR Prefab Variant
/// inside Assets/HouseOfGhosts/Khamid/Prefabs/ and wire it cleanly into any scene's XR Origin
/// without modifying any of Leo's or Ferron's files.
/// </summary>
public static class PlayerArmsVRSetupTool
{
    public const string KhamidArmsPrefabPath = "Assets/HouseOfGhosts/Khamid/Prefabs/PlayerArmsVR.prefab";

    private const string FerronArmsPrefabPath = "Assets/HouseOfGhosts/Ferron/Models/Prefabs/ArmsVR.prefab";
    private const string FerronArmsModelPath = "Assets/HouseOfGhosts/Ferron/Models/Models/ArmsVR.fbx";
    private const string LeoAvatarPath = "Assets/HouseOfGhosts/Leo/Prefabs/ArmsVR_Generic_Avatar.asset";
    private const string KhamidFallbackAvatarPath = "Assets/HouseOfGhosts/Khamid/Prefabs/PlayerArmsVR_Generic_Avatar.asset";
    private const string ActionsPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/XRI Default Input Actions.inputactions";
    private const string LeftClipPath = "Assets/HouseOfGhosts/Ferron/Models/Animations/Armature_Squeeze.L.anim";
    private const string RightClipPath = "Assets/HouseOfGhosts/Ferron/Models/Animations/Armature_Squeeze.R.anim";

    [MenuItem("Tools/House of Ghosts/Khamid/1. Build PlayerArmsVR Prefab")]
    public static void BuildPlayerArmsPrefabMenu()
    {
        GameObject prefab = BuildOrUpdatePlayerArmsPrefab();
        if (prefab != null)
        {
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }
    }

    [MenuItem("Tools/House of Ghosts/Khamid/2. Add PlayerArmsVR To Current Scene")]
    public static void AddPlayerArmsToCurrentSceneMenu()
    {
        AddPlayerArmsToScene(SceneManager.GetActiveScene(), saveIfClean: false);
    }

    public static GameObject BuildOrUpdatePlayerArmsPrefab()
    {
        GameObject ferronPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FerronArmsPrefabPath);
        InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
        AnimationClip leftClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(LeftClipPath);
        AnimationClip rightClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RightClipPath);

        if (ferronPrefab == null || actions == null || leftClip == null || rightClip == null)
        {
            Debug.LogError("[PlayerArmsVRSetupTool] Missing Ferron ArmsVR.prefab, XRI Default Input Actions, or squeeze clips.");
            return null;
        }

        GameObject tempRoot = PrefabUtility.InstantiatePrefab(ferronPrefab) as GameObject;
        if (tempRoot == null)
        {
            Debug.LogError("[PlayerArmsVRSetupTool] Failed to instantiate Ferron's ArmsVR.prefab.");
            return null;
        }

        try
        {
            tempRoot.name = "PlayerArmsVR";
            tempRoot.transform.position = Vector3.zero;
            tempRoot.transform.rotation = Quaternion.identity;
            tempRoot.transform.localScale = Vector3.one;

            Transform leftShoulder = tempRoot.transform.Find("Armature/UpperArm.L");
            Transform leftElbow = tempRoot.transform.Find("Armature/UpperArm.L/LowerArm.L");
            Transform leftHand = tempRoot.transform.Find("Armature/UpperArm.L/LowerArm.L/Hand.L");
            Transform rightShoulder = tempRoot.transform.Find("Armature/UpperArm.R");
            Transform rightElbow = tempRoot.transform.Find("Armature/UpperArm.R/LowerArm.R");
            Transform rightHand = tempRoot.transform.Find("Armature/UpperArm.R/LowerArm.R/Hand.R");

            if (leftShoulder == null || leftElbow == null || leftHand == null ||
                rightShoulder == null || rightElbow == null || rightHand == null)
            {
                throw new InvalidOperationException("Ferron's ArmsVR.prefab is missing expected Armature shoulder/elbow/hand bones.");
            }

            Animator animator = tempRoot.GetComponent<Animator>();
            if (animator == null)
                animator = tempRoot.AddComponent<Animator>();

            Avatar avatar = ResolveReadOnlyOrKhamidAvatar(tempRoot);
            if (avatar == null)
                throw new InvalidOperationException("Could not resolve a valid Generic Avatar for PlayerArmsVR.");

            animator.avatar = avatar;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            RigBuilder rigBuilder = tempRoot.GetComponent<RigBuilder>();
            if (rigBuilder == null)
                rigBuilder = tempRoot.AddComponent<RigBuilder>();
            rigBuilder.enabled = false;

            GameObject rigObj = new GameObject("Arm IK Rig");
            rigObj.transform.SetParent(tempRoot.transform, false);
            Rig rig = rigObj.AddComponent<Rig>();

            Transform leftTarget = CreateTarget("Left Wrist Target", tempRoot.transform, leftHand);
            Transform rightTarget = CreateTarget("Right Wrist Target", tempRoot.transform, rightHand);
            Transform leftHint = CreateTarget("Left Elbow Hint", tempRoot.transform, leftElbow);
            Transform rightHint = CreateTarget("Right Elbow Hint", tempRoot.transform, rightElbow);

            TwoBoneIKConstraint leftConstraint = CreateConstraint("Left Arm IK", rigObj.transform, leftShoulder, leftElbow, leftHand, leftTarget, leftHint);
            TwoBoneIKConstraint rightConstraint = CreateConstraint("Right Arm IK", rigObj.transform, rightShoulder, rightElbow, rightHand, rightTarget, rightHint);
            if (!leftConstraint.IsValid() || !rightConstraint.IsValid())
                throw new InvalidOperationException("Generated TwoBoneIKConstraint is invalid.");

            rigBuilder.layers.Clear();
            rigBuilder.layers.Add(new RigLayer(rig));

            ArmsVRController controller = tempRoot.GetComponent<ArmsVRController>();
            if (controller == null)
                controller = tempRoot.AddComponent<ArmsVRController>();

            SerializedObject so = new SerializedObject(controller);
            SetRef(so, "leftShoulder", leftShoulder);
            SetRef(so, "rightShoulder", rightShoulder);
            SetRef(so, "leftHand", leftHand);
            SetRef(so, "rightHand", rightHand);
            SetRef(so, "leftTarget", leftTarget);
            SetRef(so, "rightTarget", rightTarget);
            SetRef(so, "leftHint", leftHint);
            SetRef(so, "rightHint", rightHint);
            SetRef(so, "leftConstraint", leftConstraint);
            SetRef(so, "rightConstraint", rightConstraint);
            SetRef(so, "actions", actions);
            SetRef(so, "leftGripClip", leftClip);
            SetRef(so, "rightGripClip", rightClip);
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (SkinnedMeshRenderer smr in tempRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, KhamidArmsPrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PlayerArmsVRSetupTool] Saved complete PlayerArmsVR Prefab Variant to '{KhamidArmsPrefabPath}' (Leo & Ferron assets untouched).", savedPrefab);
            return savedPrefab;
        }
        catch (Exception ex)
        {
            Debug.LogError("[PlayerArmsVRSetupTool] Failed to build PlayerArmsVR prefab: " + ex.Message);
            return null;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tempRoot);
        }
    }

    public static bool AddPlayerArmsToScene(Scene scene, bool saveIfClean)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[PlayerArmsVRSetupTool] Target scene is not valid/loaded.");
            return false;
        }

        if (scene.path.IndexOf("LeoScenes", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            Debug.LogWarning("[PlayerArmsVRSetupTool] Refusing to modify Leo's scene ('" + scene.path + "').");
            return false;
        }

        GameObject armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KhamidArmsPrefabPath);
        if (armsPrefab == null)
        {
            armsPrefab = BuildOrUpdatePlayerArmsPrefab();
            if (armsPrefab == null)
                return false;
        }

        XROrigin origin = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            XROrigin found = root.GetComponentInChildren<XROrigin>(true);
            if (found != null)
            {
                origin = found;
                break;
            }
        }

        if (origin == null || origin.Camera == null)
        {
            Debug.LogError("[PlayerArmsVRSetupTool] Could not find an XR Origin with a Main Camera in '" + scene.name + "'.");
            return false;
        }

        Transform leftController = FindNamedChild(origin.transform, "Left Controller");
        Transform rightController = FindNamedChild(origin.transform, "Right Controller");
        if (leftController == null || rightController == null)
        {
            Debug.LogError("[PlayerArmsVRSetupTool] Could not find 'Left Controller' and 'Right Controller' under XR Origin.");
            return false;
        }

        bool wasDirty = scene.isDirty;
        ArmsVRController existing = origin.GetComponentInChildren<ArmsVRController>(true);
        GameObject armsInstance;

        if (existing != null)
        {
            armsInstance = existing.gameObject;
            Debug.Log("[PlayerArmsVRSetupTool] Found existing ArmsVRController under XR Origin — refreshing scene references.", armsInstance);
        }
        else
        {
            armsInstance = PrefabUtility.InstantiatePrefab(armsPrefab, scene) as GameObject;
            if (armsInstance == null)
            {
                Debug.LogError("[PlayerArmsVRSetupTool] Could not instantiate PlayerArmsVR.prefab.");
                return false;
            }

            Undo.RegisterCreatedObjectUndo(armsInstance, "Add PlayerArmsVR");
            Undo.SetTransformParent(armsInstance.transform, origin.transform, "Parent PlayerArmsVR to XR Origin");
            armsInstance.transform.localPosition = Vector3.zero;
            armsInstance.transform.localRotation = Quaternion.identity;
            armsInstance.transform.localScale = Vector3.one;
            existing = armsInstance.GetComponent<ArmsVRController>();
        }

        SerializedObject so = new SerializedObject(existing);
        SetRef(so, "head", origin.Camera.transform);
        SetRef(so, "leftController", leftController);
        SetRef(so, "rightController", rightController);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(existing);

        // Disable overlapping Starter Asset floating controller visual meshes (without disabling Left/Right Controller tracking!)
        DisableVisualChildIfPresent(leftController, "Left Controller Visual");
        DisableVisualChildIfPresent(rightController, "Right Controller Visual");
        DisableVisualChildIfPresent(leftController, "XR Controller Left");
        DisableVisualChildIfPresent(rightController, "XR Controller Right");

        EditorSceneManager.MarkSceneDirty(scene);
        if (saveIfClean && !wasDirty)
        {
            EditorSceneManager.SaveScene(scene);
        }

        Selection.activeGameObject = armsInstance;
        Debug.Log($"[PlayerArmsVRSetupTool] PlayerArmsVR is wired and ready inside '{scene.name}'!", armsInstance);
        return true;
    }

    private static void DisableVisualChildIfPresent(Transform controllerRoot, string visualChildName)
    {
        if (controllerRoot == null)
            return;

        Transform child = FindNamedChild(controllerRoot, visualChildName);
        if (child != null && child.gameObject.activeSelf)
        {
            Undo.RecordObject(child.gameObject, "Hide Starter Controller Visual");
            child.gameObject.SetActive(false);
        }
    }

    private static Avatar ResolveReadOnlyOrKhamidAvatar(GameObject armsRoot)
    {
        Avatar leoAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(LeoAvatarPath);
        if (leoAvatar != null && leoAvatar.isValid)
            return leoAvatar;

        Avatar modelAvatar = AssetDatabase.LoadAllAssetsAtPath(FerronArmsModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(a => a != null && a.isValid);
        if (modelAvatar != null)
            return modelAvatar;

        Avatar existingKhamidAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(KhamidFallbackAvatarPath);
        if (existingKhamidAvatar != null && existingKhamidAvatar.isValid)
            return existingKhamidAvatar;

        Avatar generated = AvatarBuilder.BuildGenericAvatar(armsRoot, string.Empty);
        if (generated == null || !generated.isValid)
        {
            if (generated != null)
                UnityEngine.Object.DestroyImmediate(generated);
            return null;
        }

        generated.name = "PlayerArmsVR Generic Avatar";
        AssetDatabase.CreateAsset(generated, KhamidFallbackAvatarPath);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<Avatar>(KhamidFallbackAvatarPath);
    }

    private static Transform FindNamedChild(Transform parent, string targetName)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName)
                return t;
        }
        return null;
    }

    private static Transform CreateTarget(string name, Transform parent, Transform poseSource)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(poseSource.position, poseSource.rotation);
        return t;
    }

    private static TwoBoneIKConstraint CreateConstraint(
        string name,
        Transform parent,
        Transform root,
        Transform mid,
        Transform tip,
        Transform target,
        Transform hint)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        TwoBoneIKConstraint constraint = obj.AddComponent<TwoBoneIKConstraint>();
        constraint.data.root = root;
        constraint.data.mid = mid;
        constraint.data.tip = tip;
        constraint.data.target = target;
        constraint.data.hint = hint;
        constraint.data.targetPositionWeight = 1f;
        constraint.data.targetRotationWeight = 1f;
        constraint.data.hintWeight = 1f;
        return constraint;
    }

    private static void SetRef(SerializedObject so, string propName, UnityEngine.Object value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null)
            throw new InvalidOperationException("Missing ArmsVRController serialized property: " + propName);
        prop.objectReferenceValue = value;
    }
}
#endif
