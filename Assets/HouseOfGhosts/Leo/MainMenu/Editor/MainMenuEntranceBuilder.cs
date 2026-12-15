using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Tools > House of Ghosts > Menu > Build Entrance (MainMenu scene only).
    /// Builds the interim entrance out of simple shapes: a dark wooden house front with a porch, warm and dark windows,
    /// a real hinged front door with a brass handle, a dim hall behind it, and the menu sign on two posts about two
    /// metres in front of the player. Then it points the menu's environment binding at these parts and moves the player
    /// spawn to the foot of the path.
    /// Running it again replaces only the "Entrance (generated)" object, so hand edits elsewhere in the scene survive.
    /// Put hand-made changes outside that object. When the final house model arrives, delete the generated object and
    /// bind the model with Tools > House of Ghosts > Menu > Bind Selected As (see Documentation/HouseIntegration.md).
    /// Saves only Assets/HouseOfGhosts/Scenes/LeoScenes/MainMenu.unity and materials under Leo/MainMenu/Art.
    /// </summary>
    public static class MainMenuEntranceBuilder
    {
        public const string ScenePath = "Assets/HouseOfGhosts/Scenes/LeoScenes/MainMenu.unity";
        const string k_ArtFolder = "Assets/HouseOfGhosts/Leo/MainMenu/Art";
        const string k_MaterialFolder = k_ArtFolder + "/Materials";
        const string k_RootName = "Entrance (generated)";

        // Layout (metres, world space). The path floor is at y = 0.5, the porch step top at y = 1.4, the house front at z = 13.47.
        const float k_Ground = 0.5f;
        const float k_Porch = 1.4f;
        const float k_Front = 13.47f;
        const float k_CentreX = -0.05f;
        const float k_SpawnZ = 9.9f;
        const float k_SignZ = 11.8f;
        public const float SignWidth = 1.55f;
        public const float SignHeight = SignWidth * 880f / 1300f;

        struct Materials
        {
            public Material wood, door, brass, siding, roof, trim, windowWarm, windowDark, interior, stone;
        }

        [MenuItem("Tools/House of Ghosts/Menu/Build Entrance", priority = 10)]
        public static void BuildFromMenu()
        {
            if (!Build(out var message))
                EditorUtility.DisplayDialog("Build Entrance", message, "OK");
            else
                Debug.Log(message);
        }

        /// <summary>Batch entry point for the validation copy: opens the scene, builds, saves only that scene.</summary>
        public static void RunBatch()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var ok = Build(out var message);
            Debug.Log("MainMenuEntranceBuilder: " + message);
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build(out string message)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                message = "Open " + ScenePath + " first. The entrance builder only changes that scene.";
                return false;
            }
            if (!MenuOwnership.Require(ScenePath, "build the entrance in") || !MenuOwnership.Require(k_MaterialFolder + "/x.mat", "create entrance materials in"))
            {
                message = "Ownership check failed; nothing was changed.";
                return false;
            }
            var menu = Object.FindFirstObjectByType<HauntedMainMenu>(FindObjectsInactive.Include);
            var binding = menu != null ? menu.GetComponent<MenuEnvironmentBinding>() : null;
            if (menu == null || binding == null)
            {
                message = "The scene has no Haunted Main Menu with an environment binding.";
                return false;
            }

            var materials = CreateMaterials();

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == k_RootName)
                    Object.DestroyImmediate(root);
            }
            var entrance = new GameObject(k_RootName).transform;

            var house = Group("House Front", entrance, Vector3.zero);
            BuildFacade(house, materials, binding, out var door, out var hinge, out var handle);
            var sign = BuildSign(entrance, materials, out var anchor);

            // Old greybox door block: hidden, not deleted (it would block the new door swing).
            var greyDoor = FindInScene(scene, "GreyboxedEnviroment/Door");
            if (greyDoor != null && greyDoor.activeSelf)
            {
                Undo.RecordObject(greyDoor, "Hide greybox door");
                greyDoor.SetActive(false);
            }

            // Player spawn: at the foot of the path, 1.9 m from the sign, facing the house.
            var spawn = Object.FindFirstObjectByType<PlayerSpawnPoint>(FindObjectsInactive.Include);
            if (spawn != null)
            {
                Undo.RecordObject(spawn.transform, "Move spawn");
                spawn.transform.SetPositionAndRotation(new Vector3(k_CentreX, k_Ground, k_SpawnZ), Quaternion.identity);
            }

            // Porch light under the porch roof (it used to sit where the roof now is).
            if (binding.porchLightAnchor != null)
            {
                Undo.RecordObject(binding.porchLightAnchor, "Move porch light");
                binding.porchLightAnchor.position = new Vector3(k_CentreX, 4.15f, k_Front - 0.45f);
            }

            var serializedBinding = new SerializedObject(binding);
            serializedBinding.FindProperty("menuAnchor").objectReferenceValue = anchor;
            serializedBinding.FindProperty("menuWorldWidth").floatValue = SignWidth;
            serializedBinding.FindProperty("door").objectReferenceValue = door;
            serializedBinding.FindProperty("doorPivot").objectReferenceValue = hinge;
            serializedBinding.FindProperty("doorHandle").objectReferenceValue = handle;
            serializedBinding.FindProperty("doorOpenAngle").floatValue = -80f;
            serializedBinding.FindProperty("hingeOnRight").boolValue = false;
            if (spawn != null)
                serializedBinding.FindProperty("playerSpawn").objectReferenceValue = spawn.transform;
            var windows = serializedBinding.FindProperty("windows");
            windows.ClearArray();
            foreach (Transform child in house)
            {
                if (!child.name.StartsWith("Window"))
                    continue;
                windows.InsertArrayElementAtIndex(windows.arraySize);
                windows.GetArrayElementAtIndex(windows.arraySize - 1).objectReferenceValue = child;
            }
            var moon = serializedBinding.FindProperty("moonLight");
            if (moon.objectReferenceValue == null)
            {
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional && light.gameObject.scene == scene)
                    {
                        moon.objectReferenceValue = light;
                        break;
                    }
                }
            }
            serializedBinding.ApplyModifiedProperties();

            var serializedMenu = new SerializedObject(menu);
            serializedMenu.FindProperty("designSize").vector2Value = new Vector2(1300f, 880f);
            serializedMenu.FindProperty("framedPanel").boolValue = false;
            serializedMenu.ApplyModifiedProperties();

            // Cold, slightly hazy night so the warm porch and windows carry the picture. Scene-only settings.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.055f, 0.065f, 0.08f);
            RenderSettings.fogDensity = 0.045f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.16f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                message = "The scene could not be saved.";
                return false;
            }
            AssetDatabase.SaveAssets();
            message = $"Entrance built in {ScenePath}: sign {SignWidth:0.0} m wide at {k_SignZ - k_SpawnZ:0.0} m from the spawn point " +
                      $"({2f * Mathf.Atan(SignWidth * 0.5f / (k_SignZ - k_SpawnZ)) * Mathf.Rad2Deg:0} degrees wide).";
            return true;
        }

        // ---------- House front ----------

        static void BuildFacade(Transform house, Materials m, MenuEnvironmentBinding binding, out Transform door, out Transform hinge, out Transform handle)
        {
            const float wallDepth = 0.25f;
            var wallZ = k_Front + wallDepth * 0.5f;
            const float left = -5f, right = 4.9f, eave = 7.6f;
            const float doorLeft = -0.6f, doorRight = 0.5f, doorTop = 3.7f;

            // Siding around the door opening (one collider per piece keeps the player out of the house).
            Box("Wall Left", house, m.siding, Span(left, doorLeft, k_Ground, eave, wallZ, wallDepth), true);
            Box("Wall Right", house, m.siding, Span(doorRight, right, k_Ground, eave, wallZ, wallDepth), true);
            Box("Wall Above Door", house, m.siding, Span(doorLeft, doorRight, doorTop, eave, wallZ, wallDepth), true);
            Box("Wall Below Threshold", house, m.stone, Span(doorLeft, doorRight, k_Ground, k_Porch, wallZ, wallDepth), true);
            Box("Foundation", house, m.stone, Span(left - 0.05f, right + 0.05f, k_Ground, k_Ground + 0.45f, k_Front - 0.03f, 0.08f), false);

            // Horizontal boards: thin dark strips give the siding its lines without a texture.
            for (var y = k_Ground + 0.9f; y < eave - 0.2f; y += 0.42f)
            {
                if (y > k_Porch && y < doorTop)
                {
                    Box("Board Line", house, m.trim, Span(left, doorLeft - 0.12f, y, y + 0.025f, k_Front - 0.012f, 0.02f), false);
                    Box("Board Line", house, m.trim, Span(doorRight + 0.12f, right, y, y + 0.025f, k_Front - 0.012f, 0.02f), false);
                }
                else
                {
                    Box("Board Line", house, m.trim, Span(left, right, y, y + 0.025f, k_Front - 0.012f, 0.02f), false);
                }
            }

            // Corner boards and eave trim.
            Box("Corner Left", house, m.trim, Span(left, left + 0.18f, k_Ground, eave, k_Front - 0.04f, 0.08f), false);
            Box("Corner Right", house, m.trim, Span(right - 0.18f, right, k_Ground, eave, k_Front - 0.04f, 0.08f), false);
            Box("Eave Trim", house, m.trim, Span(left - 0.1f, right + 0.1f, eave - 0.22f, eave, k_Front - 0.06f, 0.12f), false);

            // Roof: one dark slope rising away from the front, and a chimney.
            var roof = Box("Roof", house, m.roof, Vector3.zero, false).transform;
            roof.localScale = new Vector3(right - left + 0.6f, 0.14f, 4.4f);
            roof.position = new Vector3((left + right) * 0.5f, eave + 1.45f, k_Front + 1.65f);
            roof.rotation = Quaternion.Euler(-40f, 0f, 0f);
            Box("Chimney", house, m.stone, Span(2.6f, 3.3f, eave + 1.0f, eave + 3.6f, k_Front + 2.2f, 0.7f), false);

            // Door frame and the hall behind the door.
            Box("Door Frame Left", house, m.trim, Span(doorLeft - 0.12f, doorLeft, k_Porch, doorTop + 0.12f, k_Front - 0.03f, 0.1f), false);
            Box("Door Frame Right", house, m.trim, Span(doorRight, doorRight + 0.12f, k_Porch, doorTop + 0.12f, k_Front - 0.03f, 0.1f), false);
            Box("Door Frame Top", house, m.trim, Span(doorLeft - 0.12f, doorRight + 0.12f, doorTop, doorTop + 0.14f, k_Front - 0.03f, 0.1f), false);
            var hall = Group("Hall", house, Vector3.zero);
            Box("Hall Floor", hall, m.interior, Span(-1.3f, 1.2f, k_Porch - 0.05f, k_Porch, k_Front + 1.7f, 3.2f), false);
            Box("Hall Back Wall", hall, m.interior, Span(-1.3f, 1.2f, k_Porch, 4.3f, k_Front + 3.3f, 0.1f), false);
            Box("Hall Left Wall", hall, m.interior, Span(-1.35f, -1.25f, k_Porch, 4.3f, k_Front + 1.7f, 3.2f), false);
            Box("Hall Right Wall", hall, m.interior, Span(1.15f, 1.25f, k_Porch, 4.3f, k_Front + 1.7f, 3.2f), false);
            Box("Hall Ceiling", hall, m.interior, Span(-1.3f, 1.2f, 4.25f, 4.3f, k_Front + 1.7f, 3.2f), false);
            var hallLight = new GameObject("Hall Light").AddComponent<Light>();
            hallLight.transform.SetParent(hall, false);
            hallLight.transform.position = new Vector3(k_CentreX, 3.6f, k_Front + 2.4f);
            hallLight.type = LightType.Point;
            hallLight.color = new Color(1f, 0.68f, 0.38f);
            hallLight.range = 3.5f;
            hallLight.intensity = 1.3f;
            hallLight.shadows = LightShadows.None;

            // The front door: a hinge on the left edge, the leaf, two raised panels and an antique brass knob.
            hinge = Group("Front Door Hinge", house, new Vector3(doorLeft + 0.01f, k_Porch, k_Front + 0.06f));
            var leafWidth = doorRight - doorLeft - 0.02f;
            var leafHeight = doorTop - k_Porch - 0.02f;
            door = Box("Front Door", hinge, m.door, Vector3.zero, true).transform;
            door.localPosition = new Vector3(leafWidth * 0.5f, leafHeight * 0.5f, 0f);
            door.localScale = new Vector3(leafWidth, leafHeight, 0.07f);
            var upper = Box("Door Panel Upper", hinge, m.wood, Vector3.zero, false).transform;
            upper.localPosition = new Vector3(leafWidth * 0.5f, leafHeight * 0.72f, -0.045f);
            upper.localScale = new Vector3(leafWidth * 0.7f, leafHeight * 0.34f, 0.025f);
            var lower = Box("Door Panel Lower", hinge, m.wood, Vector3.zero, false).transform;
            lower.localPosition = new Vector3(leafWidth * 0.5f, leafHeight * 0.26f, -0.045f);
            lower.localScale = new Vector3(leafWidth * 0.7f, leafHeight * 0.34f, 0.025f);
            var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knob.name = "Door Handle";
            Object.DestroyImmediate(knob.GetComponent<Collider>());
            knob.GetComponent<MeshRenderer>().sharedMaterial = m.brass;
            knob.transform.SetParent(hinge, false);
            knob.transform.localPosition = new Vector3(leafWidth - 0.11f, 1.02f, -0.075f);
            knob.transform.localScale = Vector3.one * 0.075f;
            handle = knob.transform;
            var plate = Box("Door Handle Plate", hinge, m.brass, Vector3.zero, false).transform;
            plate.localPosition = new Vector3(leafWidth - 0.11f, 1.0f, -0.045f);
            plate.localScale = new Vector3(0.06f, 0.2f, 0.012f);

            // Windows: two warm (someone is home), the rest dark.
            Window(house, m, "Window Ground Left", -2.6f, 2.0f, 1.1f, 1.5f, false);
            Window(house, m, "Window Ground Right", 2.5f, 2.0f, 1.1f, 1.5f, true);
            Window(house, m, "Window Upper Left", -2.6f, 5.0f, 0.95f, 1.3f, true);
            Window(house, m, "Window Upper Middle", k_CentreX, 5.0f, 0.95f, 1.3f, false);
            Window(house, m, "Window Upper Right", 2.5f, 5.0f, 0.95f, 1.3f, false);

            // Porch roof on two posts, lantern under it.
            Box("Porch Roof", house, m.roof, Span(-1.95f, 1.85f, 4.32f, 4.46f, k_Front - 0.5f, 1.0f), false);
            Box("Porch Beam", house, m.trim, Span(-1.95f, 1.85f, 4.16f, 4.32f, k_Front - 0.95f, 0.12f), false);
            foreach (var x in new[] { -1.8f, 1.7f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "Porch Post";
                post.transform.SetParent(house, false);
                post.transform.position = new Vector3(x, (k_Ground + 4.16f) * 0.5f, k_Front - 0.95f);
                post.transform.localScale = new Vector3(0.14f, (4.16f - k_Ground) * 0.5f, 0.14f);
                post.GetComponent<MeshRenderer>().sharedMaterial = m.trim;
                Object.DestroyImmediate(post.GetComponent<Collider>());
                var box = post.AddComponent<BoxCollider>();
                box.size = new Vector3(1f, 2f, 1f);
            }
            var lantern = Box("Porch Lantern", house, m.brass, Vector3.zero, false).transform;
            lantern.position = new Vector3(k_CentreX, 4.0f, k_Front - 0.45f);
            lantern.localScale = new Vector3(0.16f, 0.24f, 0.16f);
            var glass = Box("Porch Lantern Glass", house, m.windowWarm, Vector3.zero, false).transform;
            glass.position = new Vector3(k_CentreX, 3.97f, k_Front - 0.45f);
            glass.localScale = new Vector3(0.18f, 0.16f, 0.18f);
        }

        static void Window(Transform parent, Materials m, string name, float x, float bottom, float width, float height, bool lit)
        {
            var window = Group(name, parent, new Vector3(x, bottom + height * 0.5f, k_Front));
            var pane = Box("Pane", window, lit ? m.windowWarm : m.windowDark, Vector3.zero, false).transform;
            pane.localPosition = new Vector3(0f, 0f, -0.005f);
            pane.localScale = new Vector3(width, height, 0.02f);
            var frame = 0.08f;
            Local(Box("Frame Top", window, m.trim, Vector3.zero, false).transform, new Vector3(0f, height * 0.5f + frame * 0.5f, -0.03f), new Vector3(width + frame * 2f, frame, 0.06f));
            Local(Box("Frame Bottom", window, m.trim, Vector3.zero, false).transform, new Vector3(0f, -height * 0.5f - frame * 0.5f, -0.04f), new Vector3(width + frame * 3f, frame * 1.2f, 0.1f));
            Local(Box("Frame Left", window, m.trim, Vector3.zero, false).transform, new Vector3(-width * 0.5f - frame * 0.5f, 0f, -0.03f), new Vector3(frame, height, 0.06f));
            Local(Box("Frame Right", window, m.trim, Vector3.zero, false).transform, new Vector3(width * 0.5f + frame * 0.5f, 0f, -0.03f), new Vector3(frame, height, 0.06f));
            Local(Box("Mullion", window, m.trim, Vector3.zero, false).transform, new Vector3(0f, 0f, -0.02f), new Vector3(0.04f, height, 0.03f));
            Local(Box("Transom", window, m.trim, Vector3.zero, false).transform, new Vector3(0f, height * 0.12f, -0.02f), new Vector3(width, 0.04f, 0.03f));
        }

        // ---------- Sign ----------

        static Transform BuildSign(Transform parent, Materials m, out Transform anchor)
        {
            var sign = Group("Entrance Sign", parent, new Vector3(k_CentreX, k_Ground, k_SignZ));
            const float boardWidth = SignWidth + 0.1f;
            const float boardHeight = SignHeight + 0.08f;
            var board = Group("Sign Board", sign, new Vector3(k_CentreX, k_Ground + 1.15f, k_SignZ));
            board.rotation = Quaternion.Euler(10f, 0f, 0f);
            var backing = Box("Board", board, m.wood, Vector3.zero, true).transform;
            Local(backing, new Vector3(0f, 0f, 0.025f), new Vector3(boardWidth, boardHeight, 0.05f));
            // Narrow brass edge, slightly proud of the face.
            const float edge = 0.022f;
            Local(Box("Brass Edge Top", board, m.brass, Vector3.zero, false).transform, new Vector3(0f, boardHeight * 0.5f - edge * 0.5f, -0.004f), new Vector3(boardWidth, edge, 0.012f));
            Local(Box("Brass Edge Bottom", board, m.brass, Vector3.zero, false).transform, new Vector3(0f, -boardHeight * 0.5f + edge * 0.5f, -0.004f), new Vector3(boardWidth, edge, 0.012f));
            Local(Box("Brass Edge Left", board, m.brass, Vector3.zero, false).transform, new Vector3(-boardWidth * 0.5f + edge * 0.5f, 0f, -0.004f), new Vector3(edge, boardHeight, 0.012f));
            Local(Box("Brass Edge Right", board, m.brass, Vector3.zero, false).transform, new Vector3(boardWidth * 0.5f - edge * 0.5f, 0f, -0.004f), new Vector3(edge, boardHeight, 0.012f));

            anchor = Group("Menu Anchor (sign)", board, Vector3.zero);
            anchor.localPosition = new Vector3(0f, 0f, -0.02f);
            anchor.localRotation = Quaternion.identity;

            var posts = new List<Transform>();
            foreach (var x in new[] { -0.7f, 0.7f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "Sign Post";
                post.transform.SetParent(sign, false);
                post.transform.position = new Vector3(k_CentreX + x, k_Ground + 0.35f, k_SignZ + 0.06f);
                post.transform.localScale = new Vector3(0.07f, 0.35f, 0.07f);
                post.GetComponent<MeshRenderer>().sharedMaterial = m.trim;
                Object.DestroyImmediate(post.GetComponent<Collider>());
                posts.Add(post.transform);
            }

            var placement = sign.gameObject.AddComponent<MenuSignPlacement>();
            placement.board = board;
            placement.posts = posts.ToArray();
            placement.groundY = k_Ground;
            placement.boardHeight = boardHeight;
            return sign;
        }

        // ---------- Materials ----------

        static Materials CreateMaterials()
        {
            EnsureFolder(k_ArtFolder);
            EnsureFolder(k_MaterialFolder);
            return new Materials
            {
                wood = Lit("Entrance Stained Wood", Hex(0x1A1410), 0f, 0.28f),
                door = Lit("Entrance Door Wood", Hex(0x24170F), 0f, 0.35f),
                brass = Lit("Entrance Antique Brass", Hex(0x8A6A3A), 0.85f, 0.5f),
                siding = Lit("Entrance Siding", Hex(0x2B2F33), 0f, 0.15f),
                roof = Lit("Entrance Roof Slate", Hex(0x15171A), 0f, 0.3f),
                trim = Lit("Entrance Dark Trim", Hex(0x141210), 0f, 0.2f),
                windowWarm = Emissive("Entrance Window Warm", Hex(0x3A2412), new Color(1f, 0.6f, 0.28f) * 1.6f),
                windowDark = Lit("Entrance Window Dark", Hex(0x0B0E12), 0.2f, 0.85f),
                interior = Lit("Entrance Hall", Hex(0x2A1C14), 0f, 0.2f),
                stone = Lit("Entrance Stone", Hex(0x34363A), 0f, 0.1f),
            };
        }

        static Material Lit(string name, Color color, float metallic, float smoothness)
        {
            var material = LoadOrCreate(name);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Emissive(string name, Color color, Color emission)
        {
            var material = LoadOrCreate(name);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.6f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material LoadOrCreate(string name)
        {
            var path = k_MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        // ---------- Helpers ----------

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        static Transform Group(string name, Transform parent, Vector3 position)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.position = position;
            return group;
        }

        /// <summary>Centre/size of an axis-aligned box from its x/y extent, z centre and depth (packed in a Vector3 pair).</summary>
        static Bounds Span(float x0, float x1, float y0, float y1, float zCentre, float depth)
        {
            return new Bounds(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, zCentre), new Vector3(x1 - x0, y1 - y0, depth));
        }

        static GameObject Box(string name, Transform parent, Material material, Bounds bounds, bool collider)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = bounds.center;
            box.transform.localScale = bounds.size == Vector3.zero ? Vector3.one : bounds.size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            box.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (!collider)
                Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        static GameObject Box(string name, Transform parent, Material material, Vector3 unused, bool collider)
        {
            return Box(name, parent, material, new Bounds(Vector3.zero, Vector3.zero), collider);
        }

        static void Local(Transform transform, Vector3 localPosition, Vector3 localScale)
        {
            transform.localPosition = localPosition;
            transform.localRotation = Quaternion.identity;
            transform.localScale = localScale;
        }

        static GameObject FindInScene(Scene scene, string path)
        {
            var parts = path.Split('/');
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != parts[0])
                    continue;
                var current = root.transform;
                for (var i = 1; i < parts.Length && current != null; i++)
                    current = current.Find(parts[i]);
                if (current != null)
                    return current.gameObject;
            }
            return null;
        }
    }
}
