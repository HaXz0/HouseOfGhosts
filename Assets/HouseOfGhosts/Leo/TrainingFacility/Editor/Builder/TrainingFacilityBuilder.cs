using System.Collections.Generic;
using System.IO;
using HouseOfGhosts.Menu;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace HouseOfGhosts.Training.EditorTools
{
    /// <summary>
    /// Tools / House of Ghosts / Build Training Facility.
    /// Builds the whole Training Facility scene. Safe to run again: everything it generates lives under one root
    /// object ("[Generated] Training Facility") which is deleted and rebuilt; the player rig and Leo's test stations
    /// (copied once from PlayerTestScene) are kept and only moved into place. It writes only inside Leo's folders.
    /// </summary>
    public static partial class TrainingFacilityBuilder
    {
        public const string ScenePath = "Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity";
        public const string SourceScenePath = "Assets/HouseOfGhosts/Scenes/LeoScenes/PlayerTestScene.unity";
        public const string RootName = "[Generated] Training Facility";
        public const string SceneName = "TrainingFacility";

        public static readonly Vector3 SpawnPosition = new Vector3(0f, 0f, -1.6f);
        static readonly Vector3 k_StationOffset = new Vector3(8.2f, 0f, 9.5f);

        static readonly Color k_Gold = new Color(0.79f, 0.61f, 0.27f);
        static readonly Color k_Ivory = new Color(0.93f, 0.9f, 0.82f);
        static readonly Color k_Muted = new Color(0.66f, 0.66f, 0.7f);

        // Materials
        static Material mFloor, mWood, mRangeFloor, mWall, mDarkWall, mCeiling, mTrim, mGold, mHousing, mFixture, mSteel;
        static Material mTargetFace, mTargetDark, mTargetBull, mHologram, mBoard, mCrate, mFabric, mSparks;
        static Material[] mAccent;
        static readonly Color[] k_AccentColors =
        {
            new Color(0.79f, 0.61f, 0.27f), new Color(0.27f, 0.52f, 0.88f), new Color(0.33f, 0.7f, 0.45f), new Color(0.88f, 0.52f, 0.2f),
            new Color(0.82f, 0.27f, 0.22f), new Color(0.56f, 0.36f, 0.9f), new Color(0.2f, 0.7f, 0.7f),
        };

        // Scene references
        static Transform s_Root;
        static FlashlightController s_Flashlight;
        static XRGrabInteractable s_FlashlightGrab, s_PistolGrab;
        static BeltSlot s_FlashlightSlot, s_PistolSlot;
        static HolyPistolController s_Pistol;
        static TrainingHighlighter s_Highlighter;
        static HolyPistolShotRelay s_Relay;
        static RangeController s_Range;
        static GhostLabController s_Lab;
        static InvestigationSimulationController s_Simulation;
        static TrainingFacilityManager s_Manager;
        static TrainingEquipmentStation s_FlashlightStation, s_PistolStation, s_MagazineStation;
        static PhysicsTestReset s_PhysicsReset;
        static readonly List<TutorialModuleController> s_Modules = new List<TutorialModuleController>();
        static readonly List<GameObject> s_ResetRoots = new List<GameObject>();
        static readonly List<AudioSource> s_Ambience = new List<AudioSource>();

        [MenuItem("Tools/House of Ghosts/Build Training Facility", priority = 40)]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Build(true);
        }

        [MenuItem("Tools/House of Ghosts/Build Training Facility (no light bake)", priority = 41)]
        public static void BuildFromMenuNoBake()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Build(false);
        }

        [TrainingBridgeCommand("build")]
        public static void BuildCommand() => Build(true);

        [TrainingBridgeCommand("build-nobake")]
        public static void BuildNoBakeCommand() => Build(false);

        public static void Build(bool bakeLighting)
        {
            var scene = OpenOrCreateScene();
            Kit.BakedLights = true;
            s_Modules.Clear();
            s_ResetRoots.Clear();
            s_Ambience.Clear();

            RemoveLegacyObjects(scene);
            Kit.BeginMeshes();
            CreateMaterials();

            s_Root = new GameObject(RootName).transform;
            ResolvePlayerObjects(scene);
            PlaceManualContent(scene);

            var systems = Kit.Group("Systems", s_Root);
            BuildSystems(systems.transform);

            BuildReception();
            BuildCorridor();
            BuildMovementRoom();
            BuildInteractionRoom(scene);
            BuildEquipmentRoom();
            BuildLaboratory();
            BuildRange();
            BuildSimulation();

            FinishSystems(systems.transform);
            ConfigureSceneLighting();

            Kit.EndMeshes();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            RegisterInSceneCatalog();
            AssetDatabase.SaveAssets();

            if (bakeLighting)
                BakeLighting(scene);

            Debug.Log($"[TrainingFacility] Build finished. Scene: {ScenePath}. Modules: {s_Modules.Count}. Baked lighting: {bakeLighting}.");
        }

        static Scene OpenOrCreateScene()
        {
            if (!File.Exists(ScenePath))
            {
                // First build: start from Leo's own rig scene so the player, belt, hands, wrist menu and test stations
                // are exactly the ones he already tuned. PlayerTestScene itself is only read.
                if (!AssetDatabase.CopyAsset(SourceScenePath, ScenePath))
                    throw new System.InvalidOperationException($"Could not copy {SourceScenePath} to {ScenePath}.");
                AssetDatabase.Refresh();
            }
            var active = SceneManager.GetActiveScene();
            return active.path == ScenePath ? active : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        static void RemoveLegacyObjects(Scene scene)
        {
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                // The test scene's floors and sun are replaced by the facility's own floors and lamps.
                if (rootObject.name == RootName || rootObject.name.StartsWith("Prototype Floor") || rootObject.name == "Directional Light")
                    Object.DestroyImmediate(rootObject);
            }
        }

        static GameObject FindRoot(Scene scene, string name)
        {
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                if (rootObject.name == name)
                    return rootObject;
            }
            return null;
        }

        static void ResolvePlayerObjects(Scene scene)
        {
            s_Flashlight = null;
            s_Pistol = null;
            s_FlashlightSlot = s_PistolSlot = null;
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                if (s_Flashlight == null)
                    s_Flashlight = rootObject.GetComponentInChildren<FlashlightController>(true);
                if (s_Pistol == null)
                    s_Pistol = rootObject.GetComponentInChildren<HolyPistolController>(true);
            }
            s_FlashlightGrab = s_Flashlight != null ? s_Flashlight.GetComponent<XRGrabInteractable>() : null;
            s_PistolGrab = s_Pistol != null ? s_Pistol.GetComponent<XRGrabInteractable>() : null;

            foreach (var rootObject in scene.GetRootGameObjects())
            {
                foreach (var slot in rootObject.GetComponentsInChildren<BeltSlot>(true))
                {
                    if (slot.Item == null)
                        continue;
                    if (slot.Item == s_FlashlightGrab) s_FlashlightSlot = slot;
                    if (slot.Item == s_PistolGrab) s_PistolSlot = slot;
                }
            }

            // Khamid's capture detector is what makes the flashlight weaken ghosts. Leo's flashlight prefab does not
            // carry it, so it is added to this scene's flashlight instance only (same settings as KhamidPlayground).
            if (s_Flashlight != null && s_Flashlight.GetComponent<FlashlightCaptureDetector>() == null)
            {
                var detector = s_Flashlight.gameObject.AddComponent<FlashlightCaptureDetector>();
                Kit.Set(detector, "flashlightController", s_Flashlight);
                Kit.Set(detector, "volumetricConeMaterial", Kit.LoadByGuid<Material>("abd32be745337a34fa302fbffcad7da7"));
                Kit.Set(detector, "dustMotesPrefab", Kit.LoadByGuid<ParticleSystem>("7e80b26331cb8124f871ac9e320f20ea"));
                Kit.Set(detector, "dustMotesMaterial", Kit.LoadByGuid<Material>("7a31a2f1a7ccaaa4f875862885f812c9"));
                Kit.Set(detector, "enableKeyboardUToggle", false);
                Kit.Set(detector, "drawDebugGizmos", false);
            }
            if (s_Flashlight == null) Debug.LogWarning("[TrainingFacility] No FlashlightController found: flashlight lessons will be skipped at runtime.");
            if (s_Pistol == null) Debug.LogWarning("[TrainingFacility] No HolyPistolController found: pistol lessons and the range will report an error state.");
        }

        static void PlaceManualContent(Scene scene)
        {
            var spawn = FindRoot(scene, "Player Spawn Point");
            if (spawn != null)
            {
                // Everything that belongs to the player moves by the same amount, once. Later builds find it in place.
                var delta = SpawnPosition - spawn.transform.position;
                if (delta.sqrMagnitude > 0.0001f)
                {
                    foreach (var name in new[] { "Player Spawn Point", "XR Origin (XR Rig)", "Holy Pistol (Belt)", "Flashlight Interactable", "VR_Hand_Blue_Left", "VR_Hand_Blue_Right", "ArmsVR" })
                    {
                        var target = FindRoot(scene, name);
                        if (target != null)
                            target.transform.position += delta;
                    }
                }
            }

            var physics = FindRoot(scene, "Physics Test Stations");
            if (physics != null)
            {
                physics.transform.position = new Vector3(1f, 0f, -3.6f) + k_StationOffset;
                s_PhysicsReset = physics.GetComponentInChildren<PhysicsTestReset>(true);
            }
            var interaction = FindRoot(scene, "Interaction Test Stations");
            if (interaction != null)
                interaction.transform.position = k_StationOffset;
            ReplaceLegacyLabels(physics);
            ReplaceLegacyLabels(interaction);
            var grabbable = FindRoot(scene, "Grabbable Test Object");
            if (grabbable != null)
            {
                grabbable.transform.position = new Vector3(0f, 1.05f, 1.5f) + k_StationOffset;
                if (grabbable.GetComponent<TrainingObjectReset>() == null)
                    grabbable.AddComponent<TrainingObjectReset>();
            }
        }

        /// <summary>
        /// The test stations label themselves with legacy 3D text, whose built-in material draws through walls.
        /// In this scene only, each label gets a TextMeshPro twin of the same size and the legacy renderer is hidden.
        /// </summary>
        static void ReplaceLegacyLabels(GameObject stations)
        {
            if (stations == null)
                return;
            foreach (var legacy in stations.GetComponentsInChildren<TextMesh>(true))
            {
                var renderer = legacy.GetComponent<MeshRenderer>();
                if (renderer == null || legacy.transform.Find("Label (TMP)") != null)
                    continue;
                var local = renderer.localBounds;
                var scale = legacy.transform.lossyScale;
                var size = new Vector2(Mathf.Abs(local.size.x * scale.x), Mathf.Abs(local.size.y * scale.y));
                if (size.x < 0.001f || size.y < 0.001f)
                    continue;
                var textObject = new GameObject("Label (TMP)", typeof(RectTransform));
                textObject.transform.SetParent(legacy.transform, false);
                textObject.transform.position = legacy.transform.TransformPoint(local.center);
                textObject.transform.rotation = legacy.transform.rotation;
                // The rect is sized in metres whatever the label's own scale is.
                textObject.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(scale.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(scale.y)), 1f);
                var label = textObject.AddComponent<TextMeshPro>();
                label.font = Kit.BodyFont;
                label.text = legacy.text;
                label.color = legacy.color;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true;
                label.fontSizeMin = 0.05f;
                label.fontSizeMax = 4f;
                label.rectTransform.sizeDelta = size * 1.08f;
                label.raycastTarget = false;
                renderer.enabled = false;
            }
        }

        static void CreateMaterials()
        {
            mFloor = Kit.Mat("Floor_Concrete", new Color(0.36f, 0.36f, 0.38f), 0.2f, 0f, null, "Concrete", 2.5f, new Color(0.62f, 0.63f, 0.68f));
            mWood = Kit.Mat("Floor_Wood", new Color(0.42f, 0.3f, 0.2f), 0.3f, 0f, null, "Wood", 2f, new Color(0.95f, 0.9f, 0.85f));
            mRangeFloor = Kit.Mat("Floor_Range", new Color(0.22f, 0.23f, 0.25f), 0.15f, 0f, null, "Rubber", 2f);
            mWall = Kit.Mat("Wall_Plaster", new Color(0.66f, 0.63f, 0.58f), 0.05f, 0f, null, "Plaster", 2.5f, new Color(0.8f, 0.76f, 0.69f));
            mDarkWall = Kit.Mat("Wall_Painted", new Color(0.3f, 0.32f, 0.37f), 0.2f, 0f, null, "Plaster", 2.5f, new Color(0.5f, 0.54f, 0.64f));
            mCeiling = Kit.Mat("Ceiling", new Color(0.2f, 0.2f, 0.23f), 0.05f);
            mTrim = Kit.Mat("Trim", new Color(0.1f, 0.1f, 0.12f), 0.35f, 0.2f);
            mGold = Kit.Mat("Gold", k_Gold, 0.55f, 0.8f, k_Gold * 0.6f);
            mHousing = Kit.Mat("Screen_Housing", new Color(0.07f, 0.075f, 0.09f), 0.4f, 0.3f);
            mFixture = Kit.Mat("Lamp_Fixture", Color.white, 0.2f, 0f, new Color(1f, 0.93f, 0.8f) * 2.2f);
            mSteel = Kit.Mat("Steel", new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.85f);
            mTargetFace = Kit.Mat("Target_Face", new Color(0.9f, 0.87f, 0.8f), 0.2f, 0f, Color.black);
            mTargetDark = Kit.Mat("Target_Dark", new Color(0.09f, 0.09f, 0.1f), 0.3f, 0.3f);
            mTargetBull = Kit.Mat("Target_Bull", k_Gold, 0.4f, 0.4f, k_Gold * 0.5f);
            mHologram = Kit.Mat("Target_Hologram", new Color(0.35f, 0.85f, 0.8f), 0.6f, 0f, new Color(0.15f, 0.7f, 0.65f));
            mBoard = Kit.Mat("Sign_Board", new Color(0.06f, 0.065f, 0.085f), 0.25f, 0.1f);
            mCrate = Kit.Mat("Crate_Wood", new Color(0.4f, 0.31f, 0.2f), 0.15f, 0f, null, "Wood", 1.2f);
            mFabric = Kit.Mat("Fabric", new Color(0.3f, 0.14f, 0.14f), 0.05f);

            mAccent = new Material[k_AccentColors.Length];
            for (var index = 0; index < mAccent.Length; index++)
                mAccent[index] = Kit.Mat($"Accent_{index + 1}", k_AccentColors[index], 0.3f, 0f, k_AccentColors[index] * 1.1f);

            var sparksPath = Kit.MaterialFolder + "/Range_Sparks.mat";
            mSparks = AssetDatabase.LoadAssetAtPath<Material>(sparksPath);
            if (mSparks == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                mSparks = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "Range_Sparks" };
                mSparks.SetColor("_BaseColor", new Color(1f, 0.82f, 0.45f));
                AssetDatabase.CreateAsset(mSparks, sparksPath);
            }
        }

        // ---------- Shared builders ----------

        static void Lamps(Transform parent, RoomSpec room, int countX, int countZ, Color color, float intensity, float range)
        {
            var lamps = Kit.Group("Lamps", parent);
            for (var ix = 0; ix < countX; ix++)
            {
                for (var iz = 0; iz < countZ; iz++)
                {
                    var x = Mathf.Lerp(room.x0, room.x1, (ix + 0.5f) / countX);
                    var z = Mathf.Lerp(room.z0, room.z1, (iz + 0.5f) / countZ);
                    Kit.Lamp(lamps.transform, new Vector3(x, room.height - 0.08f, z), color, intensity, range, mFixture);
                }
            }
        }

        /// <summary>Gold floor circle the player has to reach. Returns the zone a ReachZone objective watches.</summary>
        static TrainingZone Marker(Transform parent, Vector3 position, string label, Material material, float radius = 0.55f, Vector3? readDirection = null)
        {
            var marker = Kit.Group("Marker " + label, parent, position);
            var disc = Kit.Cylinder("Disc", marker.transform, new Vector3(0f, 0.006f, 0f), radius, 0.012f, material);
            Kit.MakeStatic(disc, false);
            if (!string.IsNullOrEmpty(label))
                Kit.Text("Label", marker.transform, position + new Vector3(0f, 0.02f, 0f), Vector3.up, label, 0.22f, new Color(0.08f, 0.07f, 0.05f), true, radius * 2f, TextAlignmentOptions.Center, readDirection);
            return new TrainingZone { center = position + Vector3.up * 1.2f, size = new Vector3(radius * 2.2f, 3f, radius * 2.2f) };
        }

        static TutorialModuleController NewModule(Transform parent, string id, RoomSpec room)
        {
            var moduleObject = Kit.Group("Module - " + id, parent, room.Center);
            var module = moduleObject.AddComponent<TutorialModuleController>();
            module.definition = TrainingFacilityData.Module(id);
            module.roomZone = room.Zone;
            module.highlighter = s_Highlighter;
            module.soundOrigin = moduleObject.transform;
            return module;
        }

        static TrainingObjective Objective(TutorialModuleController module, string id, TrainingObjective.Kind kind, System.Action<TrainingObjective> configure = null)
        {
            var objectiveObject = Kit.Group("Objective - " + id, module.transform, module.transform.position);
            var objective = objectiveObject.AddComponent<TrainingObjective>();
            objective.objectiveId = id;
            objective.kind = kind;
            configure?.Invoke(objective);
            return objective;
        }

        static void FinishModule(TutorialModuleController module, int number, Vector3 panelCentre, Vector3 facing, GameObject resetRoot = null)
        {
            module.objectives = module.GetComponentsInChildren<TrainingObjective>(true);
            module.resetRoot = resetRoot;
            foreach (var definition in module.definition.objectives)
            {
                var found = false;
                foreach (var objective in module.objectives)
                    found |= objective.objectiveId == definition.id;
                if (!found)
                    Debug.LogWarning($"[TrainingFacility] Module '{module.definition.moduleId}' has no scene objective for step '{definition.id}'.");
            }

            // Large on purpose: the current step has to be readable from where the player does the exercise.
            const float width = 1.4f;
            panelCentre.y += 0.08f;
            var screen = Kit.Screen("Module Panel", module.transform, panelCentre, facing, width, width * 1560f / 1300f, mHousing);
            var panel = screen.gameObject.AddComponent<TrainingModulePanel>();
            Kit.Set(panel, "module", module);
            Kit.Set(panel, "moduleNumber", number);
            Kit.Set(panel, "worldWidth", width);
            // A stripe in the module colour above the panel makes it easy to find.
            var stripe = Kit.LocalBox("Stripe", screen, new Vector3(0f, width * 0.6f + 0.13f, 0.03f), new Vector3(width + 0.12f, 0.06f, 0.05f), mAccent[number - 1], false);
            Kit.MakeStatic(stripe, false);
            s_Modules.Add(module);
        }

        struct PanelAction
        {
            public string label;
            public MenuIcon icon;
            public bool confirm;
            public UnityAction[] calls;

            public PanelAction(string label, MenuIcon icon, bool confirm, params UnityAction[] calls)
            {
                this.label = label;
                this.icon = icon;
                this.confirm = confirm;
                this.calls = calls;
            }
        }

        static TrainingActionPanel ActionPanel(Transform parent, string name, Vector3 centre, Vector3 facing, string overline, string title, string body, string controls, float worldWidth, Vector2 designSize, params PanelAction[] actions)
        {
            var screen = Kit.Screen(name, parent, centre, facing, worldWidth, worldWidth * designSize.y / designSize.x, mHousing);
            var panel = screen.gameObject.AddComponent<TrainingActionPanel>();
            panel.overline = overline;
            panel.title = title;
            panel.body = body;
            panel.controls = controls;
            panel.worldWidth = worldWidth;
            panel.designSize = designSize;
            panel.actions = new TrainingActionPanel.Action[actions.Length];
            for (var index = 0; index < actions.Length; index++)
            {
                var action = new TrainingActionPanel.Action { label = actions[index].label, icon = actions[index].icon, confirm = actions[index].confirm };
                panel.actions[index] = action;
                foreach (var call in actions[index].calls)
                {
                    if (call != null && call.Target as Object != null)
                        UnityEventTools.AddVoidPersistentListener(action.onClick, call);
                }
            }
            EditorUtility.SetDirty(panel);
            return panel;
        }

        static AudioSource Loop(Transform parent, string name, Vector3 position, AudioClip clip, float volume, float maxDistance, bool playOnAwake)
        {
            var sourceObject = Kit.Group(name, parent, position);
            var source = sourceObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = playOnAwake && clip != null;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        /// <summary>A harmless training ghost: Khamid's GhostTarget in test-dummy mode on a simple body, plus the training motor.</summary>
        static GhostTarget Ghost(Transform parent, string name, Vector3 position, TrainingZone area, out TrainingGhostMotor motor)
        {
            var ghostObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            ghostObject.name = name;
            ghostObject.transform.SetParent(parent, false);
            ghostObject.transform.position = position;
            ghostObject.transform.localScale = new Vector3(0.55f, 0.85f, 0.55f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(ghostObject.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            head.transform.localScale = new Vector3(0.75f, 0.42f, 0.75f);

            var spectral = Kit.LoadByGuid<Material>("b953151385e9f956add1b9228e9e6da9");
            foreach (var renderer in ghostObject.GetComponentsInChildren<Renderer>())
            {
                if (spectral != null)
                    renderer.sharedMaterial = spectral;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var ghost = ghostObject.AddComponent<GhostTarget>();
            Kit.Set(ghost, "isTestDummy", true);
            Kit.Set(ghost, "spectralMaterial", spectral);
            Kit.Set(ghost, "spectralShader", Kit.LoadByGuid<Shader>("a942040274d8e845fcc0a8117d8d5cf8"));
            Kit.Set(ghost, "captureVfxPrefab", Kit.LoadByGuid<GameObject>("53fee92f3df2ebd4a8454f511b9db3c5"));
            Kit.Set(ghost, "peelingAshVfxPrefab", Kit.LoadByGuid<GameObject>("c907aebefe6e6c1429dd4a530ab1438d"));

            motor = ghostObject.AddComponent<TrainingGhostMotor>();
            motor.ghost = ghost;
            motor.area = area;
            return ghost;
        }

        // ---------- Systems ----------

        static void BuildSystems(Transform systems)
        {
            // Exactly one EventSystem, with the XR UI input module the rig's rays need.
            EventSystem eventSystem = null;
            foreach (var existing in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                eventSystem = existing;
            if (eventSystem == null)
            {
                var eventObject = Kit.Group("XR UI Event System", systems);
                eventObject.AddComponent<EventSystem>();
                eventObject.AddComponent<XRUIInputModule>();
            }

            var highlighterObject = Kit.Group("Objective Highlighter", systems);
            var ring = Kit.Cylinder("Ring", highlighterObject.transform, Vector3.zero, 0.4f, 0.012f, mGold);
            var pointer = Kit.LocalBox("Pointer", highlighterObject.transform, Vector3.zero, new Vector3(0.09f, 0.09f, 0.09f), mGold, false);
            pointer.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            s_Highlighter = highlighterObject.AddComponent<TrainingHighlighter>();
            Kit.Set(s_Highlighter, "ring", ring.transform);
            Kit.Set(s_Highlighter, "pointer", pointer.transform);

            s_Manager = Kit.Group("Training Facility Manager", systems).AddComponent<TrainingFacilityManager>();

            var relayObject = Kit.Group("Holy Pistol Shot Relay", systems);
            s_Relay = relayObject.AddComponent<HolyPistolShotRelay>();

            if (s_Flashlight != null)
            {
                var probe = Kit.Group("Flashlight Probe", systems).AddComponent<TrainingFlashlightProbe>();
                Kit.Set(probe, "flashlight", s_Flashlight);
            }
        }

        static void FinishSystems(Transform systems)
        {
            var audioObject = Kit.Group("Training Audio", systems);
            var audio = audioObject.AddComponent<TrainingAudio>();
            Kit.Set(audio, "library", TrainingFacilityData.AudioLibrary());
            Kit.SetArray(audio, "ambienceLoops", s_Ambience);

            s_Manager.modules = s_Modules.ToArray();
            s_Manager.range = s_Range;
            s_Manager.lab = s_Lab;
            s_Manager.investigation = s_Simulation;
            var stations = new List<TrainingEquipmentStation>();
            foreach (var station in new[] { s_FlashlightStation, s_PistolStation, s_MagazineStation })
            {
                if (station != null)
                    stations.Add(station);
            }
            s_Manager.stations = stations.ToArray();
            s_Manager.resetRoots = s_ResetRoots.ToArray();
            s_Manager.legacyResets = s_PhysicsReset != null ? new[] { s_PhysicsReset } : new PhysicsTestReset[0];

            EditorUtility.SetDirty(s_Manager);

            var probes = Kit.Group("Light Probes", systems).AddComponent<LightProbeGroup>();
            probes.probePositions = Kit.ProbePositions.ToArray();
        }

        static void ConfigureSceneLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.16f, 0.19f);
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.sun = null;
        }

        public static void BakeLighting(Scene scene)
        {
            var settingsPath = Kit.GeneratedRoot + "/TrainingFacilityLighting.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
            if (settings == null)
            {
                settings = new LightingSettings
                {
                    name = "TrainingFacilityLighting",
                    bakedGI = true,
                    realtimeGI = false,
                    lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                    lightmapResolution = 6f,
                    lightmapMaxSize = 1024,
                    lightmapPadding = 2,
                    directSampleCount = 16,
                    indirectSampleCount = 96,
                    environmentSampleCount = 64,
                    maxBounces = 2,
                    ao = false,
                    directionalityMode = LightmapsMode.NonDirectional,
                    lightmapCompression = LightmapCompression.NormalQuality,
                    mixedBakeMode = MixedLightingMode.Subtractive,
                    filteringMode = LightingSettings.FilterMode.Auto,
                };
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            Lightmapping.lightingSettings = settings;
            EditorSceneManager.SaveScene(scene);
            var started = System.DateTime.Now;
            var ok = Lightmapping.Bake();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TrainingFacility] Light bake {(ok ? "finished" : "FAILED")} in {(System.DateTime.Now - started).TotalSeconds:0} s.");
        }

        /// <summary>
        /// Adds the facility to Leo's scene catalog (his own asset) so the pause menu works here and the main menu can
        /// list it. The scene still has to be added to the Build Profiles scene list by an authorised developer:
        /// that file is shared project configuration and this tool never touches it.
        /// </summary>
        static void RegisterInSceneCatalog()
        {
            var catalog = SceneCatalog.Load();
            if (catalog == null)
                return;
            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("entries");
            if (entries == null)
                return;
            for (var index = 0; index < entries.arraySize; index++)
            {
                if (entries.GetArrayElementAtIndex(index).FindPropertyRelative("sceneName").stringValue == SceneName)
                    return;
            }
            entries.arraySize++;
            var entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            entry.FindPropertyRelative("sceneName").stringValue = SceneName;
            entry.FindPropertyRelative("displayName").stringValue = "Training Facility";
            entry.FindPropertyRelative("description").stringValue = "Optional training: movement, your equipment, the shooting range, a ghost laboratory and a practice investigation.";
            entry.FindPropertyRelative("thumbnail").objectReferenceValue = null;
            entry.FindPropertyRelative("difficulty").stringValue = "Tutorial";
            entry.FindPropertyRelative("available").boolValue = true;
            entry.FindPropertyRelative("developmentOnly").boolValue = false;
            entry.FindPropertyRelative("sortOrder").intValue = 5;
            entry.FindPropertyRelative("pauseMenu").boolValue = true;
            entry.FindPropertyRelative("note").stringValue = "Training Facility (Leo). Needs to be in the Build Profiles scene list before it can be loaded from the menu.";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }
    }
}
