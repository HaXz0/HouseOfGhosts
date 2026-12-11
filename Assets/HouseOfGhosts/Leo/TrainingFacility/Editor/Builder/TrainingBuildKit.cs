using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace HouseOfGhosts.Training.EditorTools
{
    public enum Side
    {
        North, // +Z
        South, // -Z
        East,  // +X
        West,  // -X
    }

    /// <summary>A doorway in a wall. <see cref="center"/> is the world X (north/south walls) or world Z (east/west walls).</summary>
    public struct Opening
    {
        public float center;
        public float width;
        public float height;

        public Opening(float center, float width = 1.6f, float height = 2.3f)
        {
            this.center = center;
            this.width = width;
            this.height = height;
        }
    }

    public sealed class RoomSpec
    {
        public string name;
        public float x0, x1, z0, z1;
        public float height = 3.2f;
        public Material floor, wall, ceiling, trim;
        public readonly Dictionary<Side, List<Opening>> openings = new Dictionary<Side, List<Opening>>();
        /// <summary>Sides whose wall belongs to the neighbouring room (the corridor).</summary>
        public readonly HashSet<Side> borrowed = new HashSet<Side>();
        /// <summary>Optional: which floor tiles (by centre) may be teleported onto. Null = all.</summary>
        public System.Func<Vector3, bool> teleportFilter;

        public RoomSpec Open(Side side, float center, float width = 1.6f, float height = 2.3f)
        {
            if (!openings.TryGetValue(side, out var list))
                openings[side] = list = new List<Opening>();
            list.Add(new Opening(center, width, height));
            return this;
        }

        public RoomSpec Borrow(Side side)
        {
            borrowed.Add(side);
            return this;
        }

        public Vector3 Center => new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
        public TrainingZone Zone => new TrainingZone { center = new Vector3((x0 + x1) * 0.5f, height * 0.5f, (z0 + z1) * 0.5f), size = new Vector3(x1 - x0, height, z1 - z0) };
    }

    /// <summary>
    /// Building blocks of the facility generator: boxes with metre-scaled UVs, rooms with doorways, lights, signs and
    /// generated assets. Everything it creates lives under Leo's TrainingFacility folder or inside the generated root.
    /// </summary>
    public static class Kit
    {
        public const string AssetRoot = "Assets/HouseOfGhosts/Leo/TrainingFacility";
        public const string GeneratedRoot = AssetRoot + "/Generated";
        public const string MaterialFolder = GeneratedRoot + "/Materials";
        public const string TextureFolder = AssetRoot + "/Art/Textures";
        public const string MeshAssetPath = GeneratedRoot + "/FacilityMeshes.asset";
        public const float WallThickness = 0.2f;
        const float k_MaxTile = 6.5f;

        static readonly Dictionary<string, Mesh> s_Meshes = new Dictionary<string, Mesh>();
        static Mesh s_MeshContainer;
        public static bool BakedLights = true;
        public static readonly List<Vector3> ProbePositions = new List<Vector3>();

        // ---------- Assets ----------

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Starts a fresh mesh container; the old generated meshes are discarded with the old generated root.</summary>
        public static void BeginMeshes()
        {
            s_Meshes.Clear();
            ProbePositions.Clear();
            EnsureFolder(GeneratedRoot);
            AssetDatabase.DeleteAsset(MeshAssetPath);
            s_MeshContainer = new Mesh { name = "FacilityMeshes" };
            s_MeshContainer.vertices = new[] { Vector3.zero, Vector3.right * 0.001f, Vector3.up * 0.001f };
            s_MeshContainer.triangles = new[] { 0, 1, 2 };
            AssetDatabase.CreateAsset(s_MeshContainer, MeshAssetPath);
        }

        public static void EndMeshes()
        {
            EditorUtility.SetDirty(s_MeshContainer);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Creates (or returns) a URP Lit material. Existing materials are left alone so hand tuning survives a rebuild.
        /// If CC0 textures named <c>{texture}_Color</c> / <c>{texture}_Normal</c> exist in Art/Textures they are used.
        /// </summary>
        public static Material Mat(string name, Color color, float smoothness = 0.15f, float metallic = 0f, Color? emission = null, string texture = null, float metresPerTile = 2f, Color? textureTint = null)
        {
            EnsureFolder(MaterialFolder);
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if (!string.IsNullOrEmpty(texture))
            {
                var map = FindTexture(texture + "_Color");
                if (map != null)
                {
                    material.SetTexture("_BaseMap", map);
                    // The texture brings its own colour; the tint only sets the mood.
                    material.SetColor("_BaseColor", textureTint ?? Color.white);
                    var tiling = Vector2.one / Mathf.Max(0.1f, metresPerTile);
                    material.SetTextureScale("_BaseMap", tiling);
                    var normal = FindTexture(texture + "_Normal", true);
                    if (normal != null)
                    {
                        material.SetTexture("_BumpMap", normal);
                        material.SetTextureScale("_BumpMap", tiling);
                        material.EnableKeyword("_NORMALMAP");
                    }
                }
            }
            material.enableInstancing = true;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Texture2D FindTexture(string name, bool normal = false)
        {
            foreach (var extension in new[] { ".jpg", ".png" })
            {
                var path = $"{TextureFolder}/{name}{extension}";
                if (!File.Exists(path))
                    continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    var changed = false;
                    if (normal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
                    if (importer.maxTextureSize > 1024) { importer.maxTextureSize = 1024; changed = true; }
                    if (changed)
                        importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        // ---------- Objects ----------

        public static GameObject Group(string name, Transform parent, Vector3 position = default)
        {
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            group.transform.position = position;
            return group;
        }

        public static void MakeStatic(GameObject target, bool lightmapped = true)
        {
            var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            if (lightmapped)
                flags |= StaticEditorFlags.ContributeGI;
            GameObjectUtility.SetStaticEditorFlags(target, flags);
        }

        /// <summary>Axis-aligned box with UVs in metres. <paramref name="center"/> is in world space.</summary>
        public static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material material, bool collider = true, bool isStatic = true)
        {
            var box = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            box.transform.SetParent(parent, false);
            box.transform.position = center;
            box.GetComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (collider)
                box.AddComponent<BoxCollider>().size = size;
            if (isStatic)
            {
                MakeStatic(box);
                // Small props do not need many lightmap texels.
                var area = Mathf.Max(size.x * size.y, size.x * size.z, size.y * size.z);
                renderer.scaleInLightmap = area < 0.5f ? 0.5f : 1f;
            }
            return box;
        }

        /// <summary>Box given in a parent's local space (for movable props).</summary>
        public static GameObject LocalBox(string name, Transform parent, Vector3 localCenter, Vector3 size, Material material, bool collider = true)
        {
            var box = Box(name, parent, Vector3.zero, size, material, collider, false);
            box.transform.localPosition = localCenter;
            box.transform.localRotation = Quaternion.identity;
            return box;
        }

        public static GameObject Cylinder(string name, Transform parent, Vector3 localPosition, float radius, float height, Material material, bool collider = false)
        {
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localPosition = localPosition;
            cylinder.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            return cylinder;
        }

        static Mesh BoxMesh(Vector3 size)
        {
            var key = $"Box_{size.x:0.###}x{size.y:0.###}x{size.z:0.###}";
            if (s_Meshes.TryGetValue(key, out var cached))
                return cached;

            var h = size * 0.5f;
            var vertices = new List<Vector3>(24);
            var normals = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var triangles = new List<int>(36);
            void Face(Vector3 normal, Vector3 right, Vector3 up, float width, float height, float depth)
            {
                var start = vertices.Count;
                var c = normal * depth;
                vertices.Add(c - right * width - up * height);
                vertices.Add(c + right * width - up * height);
                vertices.Add(c + right * width + up * height);
                vertices.Add(c - right * width + up * height);
                for (var i = 0; i < 4; i++)
                    normals.Add(normal);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(width * 2f, 0f));
                uvs.Add(new Vector2(width * 2f, height * 2f));
                uvs.Add(new Vector2(0f, height * 2f));
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            Face(Vector3.forward, Vector3.left, Vector3.up, h.x, h.y, h.z);
            Face(Vector3.back, Vector3.right, Vector3.up, h.x, h.y, h.z);
            Face(Vector3.right, Vector3.forward, Vector3.up, h.z, h.y, h.x);
            Face(Vector3.left, Vector3.back, Vector3.up, h.z, h.y, h.x);
            Face(Vector3.up, Vector3.right, Vector3.forward, h.x, h.z, h.y);
            Face(Vector3.down, Vector3.right, Vector3.back, h.x, h.z, h.y);

            var mesh = new Mesh { name = key };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            AssetDatabase.AddObjectToAsset(mesh, s_MeshContainer);
            s_Meshes[key] = mesh;
            return mesh;
        }

        /// <summary>A slab (floor, ceiling, long wall) cut into tiles so no single mesh is huge.</summary>
        public static void Slab(string name, Transform parent, Vector3 min, Vector3 max, Material material, bool teleport = false, System.Func<Vector3, bool> teleportFilter = null)
        {
            if (max.x - min.x < 0.005f || max.y - min.y < 0.001f || max.z - min.z < 0.005f)
                return;
            var countX = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / k_MaxTile));
            var countZ = Mathf.Max(1, Mathf.CeilToInt((max.z - min.z) / k_MaxTile));
            var stepX = (max.x - min.x) / countX;
            var stepZ = (max.z - min.z) / countZ;
            for (var ix = 0; ix < countX; ix++)
            {
                for (var iz = 0; iz < countZ; iz++)
                {
                    var a = new Vector3(min.x + stepX * ix, min.y, min.z + stepZ * iz);
                    var b = new Vector3(min.x + stepX * (ix + 1), max.y, min.z + stepZ * (iz + 1));
                    // Thin floor markings get no collider, so they never block a teleport ray.
                    var tile = Box(countX * countZ > 1 ? $"{name} {ix}-{iz}" : name, parent, (a + b) * 0.5f, b - a, material, max.y - min.y > 0.02f);
                    if (teleport && (teleportFilter == null || teleportFilter((a + b) * 0.5f)))
                        MakeTeleportArea(tile);
                }
            }
        }

        public static void MakeTeleportArea(GameObject floor)
        {
            var area = floor.AddComponent<TeleportationArea>();
            area.interactionLayers = InteractionLayerMask.GetMask("Teleport");
            area.selectMode = InteractableSelectMode.Multiple;
        }

        // ---------- Rooms ----------

        public static GameObject Room(RoomSpec spec, Transform parent)
        {
            var room = Group(spec.name, parent);
            var t = WallThickness;
            float Grow(Side side) => spec.borrowed.Contains(side) ? 0f : t;

            var shell = Group("Shell", room.transform);
            var min = new Vector3(spec.x0 - Grow(Side.West), -0.2f, spec.z0 - Grow(Side.South));
            var max = new Vector3(spec.x1 + Grow(Side.East), 0f, spec.z1 + Grow(Side.North));
            Slab("Floor", shell.transform, min, max, spec.floor, true, spec.teleportFilter);
            Slab("Ceiling", shell.transform, new Vector3(min.x, spec.height, min.z), new Vector3(max.x, spec.height + 0.1f, max.z), spec.ceiling);

            foreach (Side side in System.Enum.GetValues(typeof(Side)))
            {
                if (spec.borrowed.Contains(side))
                    continue;
                spec.openings.TryGetValue(side, out var openings);
                BuildWall(spec, side, openings, shell.transform, Grow);
            }

            // Light probes: a coarse grid at two heights so hands, tools and targets pick up the baked light.
            for (var x = spec.x0 + 0.6f; x <= spec.x1 - 0.5f; x += Mathf.Max(2.2f, (spec.x1 - spec.x0 - 1.2f) / 4f))
            {
                for (var z = spec.z0 + 0.6f; z <= spec.z1 - 0.5f; z += Mathf.Max(2.2f, (spec.z1 - spec.z0 - 1.2f) / 5f))
                {
                    ProbePositions.Add(new Vector3(x, 0.4f, z));
                    ProbePositions.Add(new Vector3(x, Mathf.Min(2.4f, spec.height - 0.4f), z));
                }
            }
            return room;
        }

        static void BuildWall(RoomSpec spec, Side side, List<Opening> openings, Transform parent, System.Func<Side, float> grow)
        {
            var t = WallThickness;
            var alongX = side == Side.North || side == Side.South;
            // Wall line: the range along the wall axis, and the fixed coordinate of the wall centre.
            float from, to, fixedCentre;
            if (alongX)
            {
                from = spec.x0 - grow(Side.West);
                to = spec.x1 + grow(Side.East);
                fixedCentre = side == Side.North ? spec.z1 + t * 0.5f : spec.z0 - t * 0.5f;
            }
            else
            {
                from = spec.z0;
                to = spec.z1;
                fixedCentre = side == Side.East ? spec.x1 + t * 0.5f : spec.x0 - t * 0.5f;
            }

            var sorted = openings != null ? new List<Opening>(openings) : new List<Opening>();
            sorted.Sort((a, b) => a.center.CompareTo(b.center));

            void Segment(string name, float a, float b, float y0, float y1, Material material, float thickness)
            {
                if (b - a < 0.01f || y1 - y0 < 0.01f)
                    return;
                var min = alongX ? new Vector3(a, y0, fixedCentre - thickness * 0.5f) : new Vector3(fixedCentre - thickness * 0.5f, y0, a);
                var max = alongX ? new Vector3(b, y1, fixedCentre + thickness * 0.5f) : new Vector3(fixedCentre + thickness * 0.5f, y1, b);
                // Long walls are cut along their length only.
                var length = b - a;
                var pieces = Mathf.Max(1, Mathf.CeilToInt(length / 6.5f));
                for (var i = 0; i < pieces; i++)
                {
                    var p0 = a + length * i / pieces;
                    var p1 = a + length * (i + 1) / pieces;
                    var pMin = alongX ? new Vector3(p0, min.y, min.z) : new Vector3(min.x, min.y, p0);
                    var pMax = alongX ? new Vector3(p1, max.y, max.z) : new Vector3(max.x, max.y, p1);
                    Box(name, parent, (pMin + pMax) * 0.5f, pMax - pMin, material);
                }
            }

            var cursor = from;
            foreach (var opening in sorted)
            {
                var a = opening.center - opening.width * 0.5f;
                var b = opening.center + opening.width * 0.5f;
                Segment($"Wall {side}", cursor, a, 0f, spec.height, spec.wall, t);
                Segment($"Lintel {side}", a, b, opening.height, spec.height, spec.wall, t);
                if (spec.trim != null)
                {
                    // Door frame: slightly thicker than the wall so it reads from both sides.
                    Segment($"Frame {side}", a - 0.07f, a, 0f, opening.height + 0.07f, spec.trim, t + 0.05f);
                    Segment($"Frame {side}", b, b + 0.07f, 0f, opening.height + 0.07f, spec.trim, t + 0.05f);
                    Segment($"Frame {side}", a, b, opening.height, opening.height + 0.07f, spec.trim, t + 0.05f);
                }
                cursor = b;
            }
            Segment($"Wall {side}", cursor, to, 0f, spec.height, spec.wall, t);
        }

        // ---------- Lights ----------

        /// <summary>Ceiling lamp: an emissive fixture and a point light. Static room lights are baked.</summary>
        public static Light Lamp(Transform parent, Vector3 position, Color color, float intensity, float range, Material fixture, bool realtime = false, float fixtureSize = 0.7f)
        {
            var lamp = Group("Lamp", parent, position);
            if (fixture != null)
                Box("Fixture", lamp.transform, position + Vector3.up * 0.05f, new Vector3(fixtureSize, 0.06f, fixtureSize), fixture, false);
            var lightObject = Group("Light", lamp.transform, position - Vector3.up * 0.25f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = realtime || !BakedLights ? LightmapBakeType.Realtime : LightmapBakeType.Baked;
            light.bounceIntensity = 1f;
            return light;
        }

        // ---------- Text ----------

        static TMP_FontAsset s_Display, s_Body;

        public static TMP_FontAsset DisplayFont => s_Display != null ? s_Display : s_Display = LoadFont("Assets/_Course Library/Fonts/Lora-Regular SDF.asset");
        public static TMP_FontAsset BodyFont => s_Body != null ? s_Body : s_Body = LoadFont("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");

        static TMP_FontAsset LoadFont(string path)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        /// <summary>
        /// World text. <paramref name="facing"/> is the direction the text faces (towards the reader).
        /// <paramref name="size"/> is the cap height in metres, roughly.
        /// </summary>
        public static TextMeshPro Text(string name, Transform parent, Vector3 position, Vector3 facing, string text, float size, Color color, bool display = true, float width = 4f, TextAlignmentOptions alignment = TextAlignmentOptions.Center, Vector3? up = null)
        {
            var textObject = new GameObject(name, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            // Floor text: "up" is the direction the reader is looking in, so the text reads the right way round.
            var textUp = up ?? (Mathf.Abs(facing.normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            textObject.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-facing.normalized, textUp));
            var label = textObject.AddComponent<TextMeshPro>();
            label.font = display ? DisplayFont : BodyFont;
            label.text = text;
            label.fontSize = size * 14f;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.rectTransform.sizeDelta = new Vector2(width, size * 4f);
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Wall plaque: dark board, gold title, optional body text.</summary>
        public static GameObject Plaque(string name, Transform parent, Vector3 position, Vector3 facing, string title, string body, float width, float height, Material board, Color titleColor, Color bodyColor)
        {
            var plaque = Group(name, parent, position);
            var right = Vector3.Cross(Vector3.up, facing).normalized;
            var size = Mathf.Abs(right.x) > 0.5f ? new Vector3(width, height, 0.04f) : new Vector3(0.04f, height, width);
            Box("Board", plaque.transform, position - facing * 0.02f, size, board, false);
            var hasBody = !string.IsNullOrEmpty(body);
            var band = hasBody ? Mathf.Min(0.2f, height * 0.26f) : height;
            var titleText = Text("Title", plaque.transform, position + facing * 0.012f + Vector3.up * (height * 0.5f - band * 0.5f - (hasBody ? 0.04f : 0f)), facing, title, 0.1f, titleColor, true, width - 0.16f);
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 0.2f;
            titleText.fontSizeMax = band * 7.5f;
            titleText.rectTransform.sizeDelta = new Vector2(width - 0.16f, band * 0.8f);
            if (hasBody)
            {
                var bodyHeight = height - band - 0.14f;
                var text = Text("Body", plaque.transform, position + facing * 0.012f + Vector3.up * (height * 0.5f - band - 0.07f - bodyHeight * 0.5f), facing, body, 0.05f, bodyColor, false, width - 0.2f);
                text.rectTransform.sizeDelta = new Vector2(width - 0.2f, bodyHeight);
                text.alignment = TextAlignmentOptions.TopLeft;
                text.enableAutoSizing = true;
                text.fontSizeMin = 0.3f;
                text.fontSizeMax = 0.78f;
            }
            return plaque;
        }

        /// <summary>
        /// Anchor for a runtime-built UI panel plus a physical screen housing behind it.
        /// <paramref name="facing"/> is the direction the screen faces.
        /// </summary>
        public static Transform Screen(string name, Transform parent, Vector3 centre, Vector3 facing, float width, float height, Material housing)
        {
            var screen = Group(name, parent, centre);
            screen.transform.rotation = Quaternion.LookRotation(-facing.normalized, Vector3.up);
            if (housing != null)
            {
                var back = LocalBox("Housing", screen.transform, new Vector3(0f, 0f, 0.04f), new Vector3(width + 0.12f, height + 0.12f, 0.06f), housing);
                MakeStatic(back, false);
            }
            return screen.transform;
        }

        // ---------- Serialized helpers ----------

        public static void Set(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            var found = serialized.FindProperty(property);
            if (found == null)
            {
                Debug.LogWarning($"[TrainingFacility] Property '{property}' not found on {target.GetType().Name}.");
                return;
            }
            found.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string property, float value)
        {
            var serialized = new SerializedObject(target);
            var found = serialized.FindProperty(property);
            if (found == null)
                return;
            if (found.propertyType == SerializedPropertyType.Integer) found.intValue = Mathf.RoundToInt(value);
            else found.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string property, bool value)
        {
            var serialized = new SerializedObject(target);
            var found = serialized.FindProperty(property);
            if (found == null)
                return;
            found.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray<T>(Object target, string property, IList<T> values) where T : Object
        {
            var serialized = new SerializedObject(target);
            var found = serialized.FindProperty(property);
            if (found == null)
            {
                Debug.LogWarning($"[TrainingFacility] Array '{property}' not found on {target.GetType().Name}.");
                return;
            }
            found.arraySize = values.Count;
            for (var index = 0; index < values.Count; index++)
                found.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static T LoadByGuid<T>(string guid) where T : Object
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root == null)
                return null;
            if (root.name == name)
                return root;
            for (var index = 0; index < root.childCount; index++)
            {
                var found = FindDeep(root.GetChild(index), name);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
