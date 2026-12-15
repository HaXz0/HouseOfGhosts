#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Editor utility that procedurally generates the crisp anti-aliased UI sprites,
/// Quest-3-optimized low-poly wristwatch bezel meshes, URP materials, and ready-to-drop
/// BodycamWristHUD.prefab & BodycamEventBanner.prefab assets under Assets/HouseOfGhosts/Khamid/.
/// </summary>
public static class BodycamHudAssetBuilder
{
    private const string k_RootFolder = "Assets/HouseOfGhosts/Khamid/UI/BodycamHUD";
    private const string k_SpritesFolder = k_RootFolder + "/Sprites";
    private const string k_MaterialsFolder = k_RootFolder + "/Materials";
    private const string k_MeshesFolder = k_RootFolder + "/Meshes";
    private const string k_PrefabsFolder = "Assets/HouseOfGhosts/Khamid/Prefabs";
    private const string k_MonospaceFontPath = "Assets/_Course Library/Fonts/SourceCodePro-Regular SDF.asset";

    public const string WristPrefabPath = k_PrefabsFolder + "/BodycamWristHUD.prefab";
    public const string BannerPrefabPath = k_PrefabsFolder + "/BodycamEventBanner.prefab";

    [MenuItem("Tools/House of Ghosts/Build Bodycam HUD Assets & Prefabs")]
    public static void BuildAllAssetsAndPrefabs()
    {
        EnsureDirectories();

        // 1. Procedural crisp SDF sprites
        Sprite sprSealOuter = CreateOrUpdateSprite(k_SpritesFolder + "/Spr_GhostSealOuter.png", 256, 256, DrawDiamondOuterSeal);
        Sprite sprSealCore = CreateOrUpdateSprite(k_SpritesFolder + "/Spr_GhostSealCore.png", 256, 256, DrawDiamondInnerCore);
        Sprite sprAtticLock = CreateOrUpdateSprite(k_SpritesFolder + "/Spr_AtticLock.png", 128, 128, DrawPadlockIcon);
        Sprite sprAtticOpen = CreateOrUpdateSprite(k_SpritesFolder + "/Spr_AtticOpen.png", 128, 128, DrawOpenChevronIcon);
        Sprite sprCornerBracket = CreateOrUpdateSprite(k_SpritesFolder + "/Spr_CornerBracket.png", 128, 128, DrawCornerBracket);
        Sprite sprSegmentPill = CreateOrUpdateSprite(k_SpritesFolder + "/Spr_SegmentPill.png", 64, 128, DrawSegmentPill);
        Sprite sprRecDot = CreateOrUpdateSprite(k_SpritesFolder + "/Spr_RecDot.png", 64, 64, DrawRecDot);

        // 2. Low-poly tactile wristwatch case & emissive rim LED meshes
        Mesh caseMesh = BuildAndSaveWatchCaseMesh(k_MeshesFolder + "/BodycamWristCase.asset");
        Mesh rimLedMesh = BuildAndSaveRimLedMesh(k_MeshesFolder + "/BodycamWristRimLed.asset");

        // 3. URP Materials
        Material matWristScreen = CreateOrUpdateScreenMaterial(
            k_MaterialsFolder + "/Mat_BodycamWristScreen.mat",
            aspectRatio: 680f / 460f,
            baseColor: new Color(0.052f, 0.068f, 0.082f, 0.96f),
            scanDensity: 118f,
            borderThickness: 0.009f);

        Material matBannerGlass = CreateOrUpdateScreenMaterial(
            k_MaterialsFolder + "/Mat_BodycamBannerGlass.mat",
            aspectRatio: 920f / 176f,
            baseColor: new Color(0.055f, 0.072f, 0.088f, 0.89f),
            scanDensity: 64f,
            borderThickness: 0.006f);

        Material matEcgWave = CreateOrUpdateEcgMaterial(k_MaterialsFolder + "/Mat_BodycamEcgWave.mat");
        Material matWatchCase = CreateOrUpdateWatchCaseMaterial(k_MaterialsFolder + "/Mat_BodycamWatchCase.mat");
        Material matRimLed = CreateOrUpdateRimLedMaterial(k_MaterialsFolder + "/Mat_BodycamWatchRimLed.mat");

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_MonospaceFontPath);
        if (font == null)
        {
            font = TMP_Settings.defaultFontAsset;
        }

        // 4. Assemble both prefabs cleanly
        BuildWristHudPrefab(
            caseMesh, rimLedMesh, matWatchCase, matRimLed, matWristScreen, matEcgWave, font,
            sprRecDot, sprSegmentPill, sprSealOuter, sprSealCore, sprAtticLock, sprAtticOpen);

        BuildEventBannerPrefab(
            matBannerGlass, font, sprCornerBracket, sprSealOuter, sprSealCore, sprAtticOpen);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BodycamHudAssetBuilder] Successfully built BodycamWristHUD.prefab, BodycamEventBanner.prefab, meshes, sprites, and URP materials!");
    }

    private static void EnsureDirectories()
    {
        EnsureFolder(k_RootFolder);
        EnsureFolder(k_SpritesFolder);
        EnsureFolder(k_MaterialsFolder);
        EnsureFolder(k_MeshesFolder);
        EnsureFolder(k_PrefabsFolder);
    }

    private static void EnsureFolder(string assetFolder)
    {
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetFolder);
        if (!Directory.Exists(fullPath))
        {
            Directory.CreateDirectory(fullPath);
        }
    }

    // =========================================================================
    // PROCEDURAL SDF SPRITE GENERATORS (CRISP AA IN VR)
    // =========================================================================
    private delegate Color PixelEvaluator(float u, float v);

    private static Sprite CreateOrUpdateSprite(string assetPath, int width, int height, PixelEvaluator eval)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                pixels[y * width + x] = eval(u, v);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);

        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        File.WriteAllBytes(fullPath, png);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Color DrawDiamondOuterSeal(float u, float v)
    {
        float x = Mathf.Abs(u - 0.5f);
        float y = Mathf.Abs(v - 0.5f);
        float d = x + y; // L1 diamond distance (0 at center, 0.5 at edge midpoint)

        // Crisp outer diamond ring
        float outerRing = 1f - SmoothStep(0.018f, 0.030f, Mathf.Abs(d - 0.42f));
        // Subtle inner secondary hairline ring
        float innerHairline = (1f - SmoothStep(0.008f, 0.016f, Mathf.Abs(d - 0.34f))) * 0.52f;
        // Tiny cardinal accent notches at the 4 tips
        float tipDist = Mathf.Min(Mathf.Abs(x), Mathf.Abs(y));
        float tipNotch = (1f - SmoothStep(0.010f, 0.018f, tipDist)) * (1f - SmoothStep(0.014f, 0.024f, Mathf.Abs(d - 0.455f))) * 0.85f;

        float a = Mathf.Clamp01(Mathf.Max(outerRing, Mathf.Max(innerHairline, tipNotch)));
        return new Color(1f, 1f, 1f, a);
    }

    private static Color DrawDiamondInnerCore(float u, float v)
    {
        float d = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
        float mask = 1f - SmoothStep(0.285f, 0.305f, d);
        float centerBright = Mathf.Lerp(1.0f, 0.82f, Mathf.Clamp01(d / 0.30f));
        return new Color(centerBright, centerBright, centerBright, mask);
    }

    private static Color DrawPadlockIcon(float u, float v)
    {
        float cx = u - 0.5f;
        // Padlock body (bottom rounded rectangle)
        float bx = Mathf.Abs(cx) - 0.25f;
        float by = Mathf.Abs(v - 0.33f) - 0.19f;
        float bodySdf = Mathf.Sqrt(Mathf.Max(bx, 0f) * Mathf.Max(bx, 0f) + Mathf.Max(by, 0f) * Mathf.Max(by, 0f)) + Mathf.Min(Mathf.Max(bx, by), 0f) - 0.045f;
        float bodyMask = 1f - SmoothStep(-0.012f, 0.012f, bodySdf);

        // Keyhole cutout inside padlock body
        float holeCircle = Mathf.Sqrt(cx * cx + (v - 0.36f) * (v - 0.36f)) - 0.055f;
        float holeStemX = Mathf.Abs(cx) - 0.025f;
        float holeStemY = Mathf.Abs(v - 0.27f) - 0.065f;
        float holeStem = Mathf.Max(holeStemX, holeStemY);
        float holeMask = 1f - SmoothStep(-0.010f, 0.010f, Mathf.Min(holeCircle, holeStem));
        bodyMask *= (1f - holeMask * 0.85f);

        // Top shackle U-arch
        float archDist = Mathf.Abs(Mathf.Sqrt(cx * cx + (v - 0.62f) * (v - 0.62f)) - 0.165f) - 0.042f;
        float archMask = (v >= 0.60f) ? (1f - SmoothStep(-0.012f, 0.012f, archDist)) : 0f;

        // Vertical shackle legs connecting arch to body
        float legX = Mathf.Abs(Mathf.Abs(cx) - 0.165f) - 0.042f;
        float legY = Mathf.Abs(v - 0.56f) - 0.08f;
        float legMask = 1f - SmoothStep(-0.012f, 0.012f, Mathf.Max(legX, legY));

        float a = Mathf.Clamp01(Mathf.Max(bodyMask, Mathf.Max(archMask, legMask)));
        return new Color(1f, 1f, 1f, a);
    }

    private static Color DrawOpenChevronIcon(float u, float v)
    {
        // Crisp upward warning / open-hatch triangle ▲ with hollow inner triangle accent
        float x = Mathf.Abs(u - 0.5f);
        float topY = 0.86f;
        float botY = 0.16f;
        float slopeEdge = (topY - v) * 0.58f;
        float inOuter = (1f - SmoothStep(-0.018f, 0.018f, x - slopeEdge))
            * SmoothStep(botY - 0.018f, botY + 0.018f, v)
            * (1f - SmoothStep(topY - 0.018f, topY + 0.018f, v));

        // Inner exclamation bar cutout for crisp tactical look
        float barX = Mathf.Abs(u - 0.5f) - 0.042f;
        float barY = Mathf.Abs(v - 0.48f) - 0.145f;
        float barCut = 1f - SmoothStep(-0.012f, 0.012f, Mathf.Max(barX, barY));
        float dotCut = 1f - SmoothStep(0.036f, 0.052f, Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.255f) * (v - 0.255f)));

        float a = Mathf.Clamp01(inOuter * (1f - Mathf.Max(barCut, dotCut) * 0.92f));
        return new Color(1f, 1f, 1f, a);
    }

    private static Color DrawCornerBracket(float u, float v)
    {
        // Top-left L bracket: horizontal bar along top (v near 0.92) + vertical bar along left (u near 0.08)
        float thickness = 0.095f;
        float hBar = (1f - SmoothStep(thickness - 0.015f, thickness + 0.015f, 1f - v))
            * (1f - SmoothStep(0.86f, 0.90f, u));
        float vBar = (1f - SmoothStep(thickness - 0.015f, thickness + 0.015f, u))
            * SmoothStep(0.10f, 0.14f, v);
        float a = Mathf.Clamp01(Mathf.Max(hBar, vBar));
        return new Color(1f, 1f, 1f, a);
    }

    private static Color DrawSegmentPill(float u, float v)
    {
        float rx = Mathf.Abs(u - 0.5f) - 0.38f;
        float ry = Mathf.Abs(v - 0.5f) - 0.42f;
        float sdf = Mathf.Sqrt(Mathf.Max(rx, 0f) * Mathf.Max(rx, 0f) + Mathf.Max(ry, 0f) * Mathf.Max(ry, 0f)) + Mathf.Min(Mathf.Max(rx, ry), 0f) - 0.06f;
        float a = 1f - SmoothStep(-0.025f, 0.025f, sdf);
        // Subtle top-to-bottom OLED glass sheen
        float sheen = Mathf.Lerp(0.88f, 1.0f, v);
        return new Color(sheen, sheen, sheen, a);
    }

    private static Color DrawRecDot(float u, float v)
    {
        float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
        float core = 1f - SmoothStep(0.28f, 0.34f, d);
        float halo = Mathf.Exp(-d * 5.2f) * 0.45f;
        return new Color(1f, 1f, 1f, Mathf.Clamp01(core + halo));
    }

    // =========================================================================
    // PROCEDURAL LOW-POLY WRISTWATCH CASE & RIM LED MESHES
    // =========================================================================
    private static Mesh BuildAndSaveWatchCaseMesh(string assetPath)
    {
        List<Vector3> verts = new List<Vector3>(256);
        List<int> tris = new List<int>(512);

        // Main chamfered octagonal outer body (0.078m x 0.055m, screen faces -Z!)
        float ow = 0.039f;  // outer half width
        float oh = 0.0275f; // outer half height
        float ch = 0.0055f; // corner chamfer
        float zFrontLip = -0.0056f;
        float zRecess = -0.0038f;
        float zBack = 0.0052f;

        Vector2[] outerRing = BuildChamferedRectRing(ow, oh, ch);
        Vector2[] innerScreenRing = BuildChamferedRectRing(0.0342f, 0.0232f, 0.0022f);
        Vector2[] outerBevelRing = BuildChamferedRectRing(ow - 0.0018f, oh - 0.0018f, ch * 0.85f);

        // Back cap facing +Z
        AddPolygonCap(verts, tris, outerRing, zBack, flipWinding: false);
        // Outer side walls (zBack -> zFrontLip + 0.0018)
        AddRingBridge(verts, tris, outerRing, zBack, outerRing, zFrontLip + 0.0016f);
        // Front outer chamfered bevel
        AddRingBridge(verts, tris, outerRing, zFrontLip + 0.0016f, outerBevelRing, zFrontLip);
        // Flat front bezel face down to inner screen lip
        AddRingBridge(verts, tris, outerBevelRing, zFrontLip, innerScreenRing, zFrontLip);
        // Inner bezel step down into screen recess
        AddRingBridge(verts, tris, innerScreenRing, zFrontLip, innerScreenRing, zRecess);
        // Screen recess floor facing -Z
        AddPolygonCap(verts, tris, innerScreenRing, zRecess, flipWinding: true);

        // Side crown dial on +X edge & lower side push button
        AddBox(verts, tris, new Vector3(ow + 0.0022f, 0.007f, 0.0005f), new Vector3(0.0044f, 0.010f, 0.0055f));
        AddBox(verts, tris, new Vector3(ow + 0.0016f, -0.009f, 0.0005f), new Vector3(0.0032f, 0.008f, 0.0045f));

        // Top & bottom strap lugs (+Y and -Y)
        AddBox(verts, tris, new Vector3(0f, oh + 0.0024f, 0.0025f), new Vector3(0.044f, 0.005f, 0.005f));
        AddBox(verts, tris, new Vector3(0f, -oh - 0.0024f, 0.0025f), new Vector3(0.044f, 0.005f, 0.005f));

        // 4 tiny recessed corner bolt bosses on the bezel face
        float sx = ow - 0.0048f;
        float sy = oh - 0.0046f;
        AddBox(verts, tris, new Vector3(-sx, sy, zFrontLip - 0.0004f), new Vector3(0.0026f, 0.0026f, 0.0008f));
        AddBox(verts, tris, new Vector3(sx, sy, zFrontLip - 0.0004f), new Vector3(0.0026f, 0.0026f, 0.0008f));
        AddBox(verts, tris, new Vector3(-sx, -sy, zFrontLip - 0.0004f), new Vector3(0.0026f, 0.0026f, 0.0008f));
        AddBox(verts, tris, new Vector3(sx, -sy, zFrontLip - 0.0004f), new Vector3(0.0026f, 0.0026f, 0.0008f));

        // Matte wrap-around wrist strap matched to Ferron's ArmsVR left forearm (~4.5 cm radius)
        AddWristStrapArc(verts, tris, halfWidthX: 0.018f, radiusY: 0.0465f, radiusZ: 0.0475f, centerZ: 0.0505f, thickness: 0.0040f, segments: 20);

        Mesh mesh = new Mesh { name = "BodycamWristCase" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return SaveOrReplaceMeshAsset(mesh, assetPath);
    }

    private static Mesh BuildAndSaveRimLedMesh(string assetPath)
    {
        List<Vector3> verts = new List<Vector3>(64);
        List<int> tris = new List<int>(96);

        Vector2[] outerRim = BuildChamferedRectRing(0.0348f, 0.0238f, 0.0024f);
        Vector2[] innerRim = BuildChamferedRectRing(0.0341f, 0.0231f, 0.0021f);
        float z = -0.00565f;
        AddRingBridge(verts, tris, outerRim, z, innerRim, z);

        Mesh mesh = new Mesh { name = "BodycamWristRimLed" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return SaveOrReplaceMeshAsset(mesh, assetPath);
    }

    private static Mesh SaveOrReplaceMeshAsset(Mesh mesh, string assetPath)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null)
        {
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetTriangles(mesh.triangles, 0);
            existing.SetNormals(mesh.normals);
            existing.bounds = mesh.bounds;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, assetPath);
        return mesh;
    }

    private static Vector2[] BuildChamferedRectRing(float hw, float hh, float c)
    {
        return new Vector2[]
        {
            new Vector2(-hw + c,  hh),
            new Vector2( hw - c,  hh),
            new Vector2( hw,      hh - c),
            new Vector2( hw,     -hh + c),
            new Vector2( hw - c, -hh),
            new Vector2(-hw + c, -hh),
            new Vector2(-hw,     -hh + c),
            new Vector2(-hw,      hh - c)
        };
    }

    private static void AddPolygonCap(List<Vector3> verts, List<int> tris, Vector2[] ring, float z, bool flipWinding)
    {
        int centerIdx = verts.Count;
        verts.Add(new Vector3(0f, 0f, z));
        int startIdx = verts.Count;
        for (int i = 0; i < ring.Length; i++)
            verts.Add(new Vector3(ring[i].x, ring[i].y, z));

        for (int i = 0; i < ring.Length; i++)
        {
            int next = (i + 1) % ring.Length;
            if (flipWinding)
            {
                tris.Add(centerIdx);
                tris.Add(startIdx + next);
                tris.Add(startIdx + i);
            }
            else
            {
                tris.Add(centerIdx);
                tris.Add(startIdx + i);
                tris.Add(startIdx + next);
            }
        }
    }

    private static void AddRingBridge(List<Vector3> verts, List<int> tris, Vector2[] ringA, float zA, Vector2[] ringB, float zB)
    {
        int n = ringA.Length;
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            int idx = verts.Count;
            verts.Add(new Vector3(ringA[i].x, ringA[i].y, zA));
            verts.Add(new Vector3(ringA[next].x, ringA[next].y, zA));
            verts.Add(new Vector3(ringB[next].x, ringB[next].y, zB));
            verts.Add(new Vector3(ringB[i].x, ringB[i].y, zB));

            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }
    }

    private static void AddBox(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3[] c = new Vector3[]
        {
            center + new Vector3(-h.x, -h.y, -h.z),
            center + new Vector3( h.x, -h.y, -h.z),
            center + new Vector3( h.x,  h.y, -h.z),
            center + new Vector3(-h.x,  h.y, -h.z),
            center + new Vector3(-h.x, -h.y,  h.z),
            center + new Vector3( h.x, -h.y,  h.z),
            center + new Vector3( h.x,  h.y,  h.z),
            center + new Vector3(-h.x,  h.y,  h.z)
        };
        int[][] faces = new int[][]
        {
            new int[] { 0, 3, 2, 1 }, // -Z
            new int[] { 5, 6, 7, 4 }, // +Z
            new int[] { 4, 7, 3, 0 }, // -X
            new int[] { 1, 2, 6, 5 }, // +X
            new int[] { 3, 7, 6, 2 }, // +Y
            new int[] { 4, 0, 1, 5 }  // -Y
        };
        for (int f = 0; f < faces.Length; f++)
        {
            int idx = verts.Count;
            verts.Add(c[faces[f][0]]);
            verts.Add(c[faces[f][1]]);
            verts.Add(c[faces[f][2]]);
            verts.Add(c[faces[f][3]]);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }
    }

    private static void AddWristStrapArc(List<Vector3> verts, List<int> tris, float halfWidthX, float radiusY, float radiusZ, float centerZ, float thickness, int segments)
    {
        // Wraps from top lug (~+68 deg) around the back (+Z, 180 deg) to bottom lug (~+292 deg)
        float startRad = 52f * Mathf.Deg2Rad;
        float endRad = 308f * Mathf.Deg2Rad;

        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.Lerp(startRad, endRad, (float)i / segments);
            float a1 = Mathf.Lerp(startRad, endRad, (float)(i + 1) / segments);

            Vector3 p0In = new Vector3(0f, Mathf.Sin(a0) * radiusY, centerZ - Mathf.Cos(a0) * radiusZ);
            Vector3 p1In = new Vector3(0f, Mathf.Sin(a1) * radiusY, centerZ - Mathf.Cos(a1) * radiusZ);
            Vector3 p0Out = new Vector3(0f, Mathf.Sin(a0) * (radiusY + thickness), centerZ - Mathf.Cos(a0) * (radiusZ + thickness));
            Vector3 p1Out = new Vector3(0f, Mathf.Sin(a1) * (radiusY + thickness), centerZ - Mathf.Cos(a1) * (radiusZ + thickness));

            // Outer strap face
            AddQuad(verts, tris,
                new Vector3(-halfWidthX, p0Out.y, p0Out.z),
                new Vector3( halfWidthX, p0Out.y, p0Out.z),
                new Vector3( halfWidthX, p1Out.y, p1Out.z),
                new Vector3(-halfWidthX, p1Out.y, p1Out.z));

            // Inner strap face
            AddQuad(verts, tris,
                new Vector3( halfWidthX, p0In.y, p0In.z),
                new Vector3(-halfWidthX, p0In.y, p0In.z),
                new Vector3(-halfWidthX, p1In.y, p1In.z),
                new Vector3( halfWidthX, p1In.y, p1In.z));

            // Left & right strap edges
            AddQuad(verts, tris,
                new Vector3(-halfWidthX, p0In.y, p0In.z),
                new Vector3(-halfWidthX, p0Out.y, p0Out.z),
                new Vector3(-halfWidthX, p1Out.y, p1Out.z),
                new Vector3(-halfWidthX, p1In.y, p1In.z));

            AddQuad(verts, tris,
                new Vector3( halfWidthX, p0Out.y, p0Out.z),
                new Vector3( halfWidthX, p0In.y, p0In.z),
                new Vector3( halfWidthX, p1In.y, p1In.z),
                new Vector3( halfWidthX, p1Out.y, p1Out.z));
        }
    }

    private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int idx = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
    }

    // =========================================================================
    // MATERIALS
    // =========================================================================
    private static Material CreateOrUpdateScreenMaterial(string path, float aspectRatio, Color baseColor, float scanDensity, float borderThickness)
    {
        Shader shader = Shader.Find("HouseOfGhosts/BodycamHudScreen");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null)
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_CalmBorderColor", new Color(0.773f, 0.651f, 0.459f, 0.78f));
        mat.SetColor("_AlertBorderColor", new Color(0.902f, 0.180f, 0.239f, 1.0f));
        mat.SetFloat("_AlertStrength", 0f);
        mat.SetFloat("_ScanlineDensity", scanDensity);
        mat.SetFloat("_ScanlineStrength", 0.085f);
        mat.SetFloat("_ScanlineSpeed", 0.55f);
        mat.SetFloat("_GridStrength", 0.032f);
        mat.SetFloat("_VignetteStrength", 0.34f);
        mat.SetFloat("_BorderThickness", borderThickness);
        mat.SetFloat("_AspectRatio", aspectRatio);
        mat.SetFloat("_GlitchStrength", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateEcgMaterial(string path)
    {
        Shader shader = Shader.Find("HouseOfGhosts/BodycamEcgWaveform");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null)
        {
            mat.shader = shader;
        }

        mat.SetColor("_WaveColor", new Color(0.773f, 0.651f, 0.459f, 1.0f));
        mat.SetColor("_GridColor", new Color(0.28f, 0.32f, 0.36f, 0.28f));
        mat.SetFloat("_Danger01", 0f);
        mat.SetFloat("_HeartRateHz", 1.15f);
        mat.SetFloat("_LineThickness", 0.025f);
        mat.SetFloat("_GlowWidth", 0.095f);
        mat.SetFloat("_GlowIntensity", 0.80f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateWatchCaseMaterial(string path)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null)
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", new Color(0.205f, 0.225f, 0.245f, 1f));
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.36f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.48f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateRimLedMaterial(string path)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null)
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", new Color(0.35f, 0.29f, 0.20f, 1f));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // =========================================================================
    // PREFAB 1: BodycamWristHUD.prefab
    // =========================================================================
    private static void BuildWristHudPrefab(
        Mesh caseMesh, Mesh rimLedMesh,
        Material matWatchCase, Material matRimLed, Material matWristScreen, Material matEcgWave,
        TMP_FontAsset font,
        Sprite sprRecDot, Sprite sprSegmentPill, Sprite sprSealOuter, Sprite sprSealCore,
        Sprite sprAtticLock, Sprite sprAtticOpen)
    {
        GameObject root = new GameObject("BodycamWristHUD");
        try
        {
            BodycamWristHUD controller = root.AddComponent<BodycamWristHUD>();

            // 1. 3D Bezel Holder (easy 1-slot swap if Ferron ever models a custom watch case!)
            GameObject bezelHolder = new GameObject("BezelModelHolder");
            bezelHolder.transform.SetParent(root.transform, false);

            GameObject caseObj = new GameObject("WristCase_Mesh");
            caseObj.transform.SetParent(bezelHolder.transform, false);
            caseObj.AddComponent<MeshFilter>().sharedMesh = caseMesh;
            MeshRenderer caseMr = caseObj.AddComponent<MeshRenderer>();
            caseMr.sharedMaterial = matWatchCase;
            caseMr.shadowCastingMode = ShadowCastingMode.Off;
            caseMr.receiveShadows = false;
            caseMr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            GameObject rimLedObj = new GameObject("WristRimLed_Mesh");
            rimLedObj.transform.SetParent(bezelHolder.transform, false);
            rimLedObj.AddComponent<MeshFilter>().sharedMesh = rimLedMesh;
            MeshRenderer rimLedMr = rimLedObj.AddComponent<MeshRenderer>();
            rimLedMr.sharedMaterial = matRimLed;
            rimLedMr.shadowCastingMode = ShadowCastingMode.Off;
            rimLedMr.receiveShadows = false;
            rimLedMr.lightProbeUsage = LightProbeUsage.Off;
            rimLedMr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // 2. World-Space OLED Canvas (680 x 460 @ 0.0001 = 6.8 cm x 4.6 cm flush in bezel recess!)
            GameObject canvasObj = new GameObject("WristOLED_Canvas");
            canvasObj.transform.SetParent(root.transform, false);
            canvasObj.transform.localPosition = new Vector3(0f, 0f, -0.0046f);
            canvasObj.transform.localRotation = Quaternion.identity;
            canvasObj.transform.localScale = Vector3.one * 0.0001f;

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 5;

            RectTransform canvasRt = canvasObj.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(680f, 460f);

            CanvasGroup cg = canvasObj.AddComponent<CanvasGroup>();
            cg.interactable = false;
            cg.blocksRaycasts = false;
            cg.alpha = 1f;

            // OLED Screen Backdrop with custom scanline + glow shader
            Image screenBackdrop = CreateUiImage("ScreenBackdrop", canvasRt, Vector2.zero, new Vector2(680f, 460f), Color.white, null);
            screenBackdrop.material = matWristScreen;

            Color ivory = new Color(0.910f, 0.875f, 0.804f, 1f);
            Color antiqueGold = new Color(0.773f, 0.651f, 0.459f, 1f);
            Color muted = new Color(0.600f, 0.584f, 0.545f, 1f);
            Color crimson = new Color(0.902f, 0.180f, 0.239f, 1f);
            Color dividerCol = new Color(0.773f, 0.651f, 0.459f, 0.26f);

            // Row 1: Header (REC dot + CAM-01 | RND 01/06 NORM)
            Image recDot = CreateUiImage("RecDot", canvasRt, new Vector2(-292f, 186f), new Vector2(18f, 18f), crimson, sprRecDot);
            TMP_Text headerLeft = CreateTmpText("HeaderLeftText", canvasRt, new Vector2(-114f, 186f), new Vector2(320f, 34f), "REC   CAM-01", font, 22f, FontStyles.Bold, ivory, TextAlignmentOptions.MidlineLeft);
            TMP_Text headerRight = CreateTmpText("HeaderRightText", canvasRt, new Vector2(154f, 186f), new Vector2(292f, 34f), "RND 01/06  NORM", font, 20f, FontStyles.Bold, muted, TextAlignmentOptions.MidlineRight);
            CreateUiImage("HeaderDivider", canvasRt, new Vector2(0f, 162f), new Vector2(608f, 2f), dividerCol, null);

            // Round 6 Alert Micro-Strip (hidden until Round 6!)
            GameObject r6Strip = new GameObject("Round6AlertStrip");
            RectTransform r6Rt = r6Strip.AddComponent<RectTransform>();
            r6Rt.SetParent(canvasRt, false);
            r6Rt.anchoredPosition = new Vector2(0f, 144f);
            r6Rt.sizeDelta = new Vector2(608f, 26f);
            Image r6Bg = r6Strip.AddComponent<Image>();
            r6Bg.color = new Color(0.42f, 0.045f, 0.065f, 0.92f);
            r6Bg.raycastTarget = false;
            TMP_Text r6Text = CreateTmpText("Round6AlertText", r6Rt, Vector2.zero, new Vector2(600f, 24f), "FLASHLIGHT OFFLINE // SPECIAL MAG REQUIRED", font, 16.5f, FontStyles.Bold, new Color(1f, 0.84f, 0.85f, 1f), TextAlignmentOptions.Center);
            r6Strip.SetActive(false);

            // Row 2: Danger Label + Percentage
            TMP_Text dangerLabel = CreateTmpText("DangerLabelText", canvasRt, new Vector2(-104f, 112f), new Vector2(400f, 34f), "DANGER STABILITY", font, 22f, FontStyles.Bold, ivory, TextAlignmentOptions.MidlineLeft);
            TMP_Text dangerPercent = CreateTmpText("DangerPercentText", canvasRt, new Vector2(204f, 112f), new Vector2(200f, 38f), "100%", font, 29f, FontStyles.Bold, ivory, TextAlignmentOptions.MidlineRight);

            // Row 3: 12-Segment Danger Bar inside recessed track
            Image barTrackOuter = CreateUiImage("DangerBarTrackFrame", canvasRt, new Vector2(0f, 74f), new Vector2(612f, 40f), new Color(0.773f, 0.651f, 0.459f, 0.35f), null);
            CreateUiImage("DangerBarTrackInner", barTrackOuter.rectTransform, Vector2.zero, new Vector2(608f, 36f), new Color(0.038f, 0.048f, 0.058f, 0.96f), null);

            Image[] segments = new Image[12];
            float segW = 45.5f;
            float segH = 28f;
            float segGap = 4.5f;
            float totalBarW = 12f * segW + 11f * segGap;
            float startX = -totalBarW * 0.5f + segW * 0.5f;
            for (int i = 0; i < 12; i++)
            {
                float x = startX + i * (segW + segGap);
                segments[i] = CreateUiImage($"DangerSeg_{i:00}", barTrackOuter.rectTransform, new Vector2(x, 0f), new Vector2(segW, segH), ivory, sprSegmentPill);
            }

            // Row 4: Live Procedural ECG / EMF Waveform
            GameObject ecgObj = new GameObject("EcgWaveform");
            RectTransform ecgRt = ecgObj.AddComponent<RectTransform>();
            ecgRt.SetParent(canvasRt, false);
            ecgRt.anchoredPosition = new Vector2(0f, 12f);
            ecgRt.sizeDelta = new Vector2(608f, 74f);
            RawImage ecgRaw = ecgObj.AddComponent<RawImage>();
            ecgRaw.material = matEcgWave;
            ecgRaw.color = Color.white;
            ecgRaw.raycastTarget = false;

            // Row 5: Spookteller Header
            TMP_Text ghostsLabel = CreateTmpText("GhostsLabelText", canvasRt, new Vector2(-104f, -44f), new Vector2(400f, 30f), "GHOSTS BANISHED", font, 21f, FontStyles.Bold, ivory, TextAlignmentOptions.MidlineLeft);
            TMP_Text ghostsCount = CreateTmpText("GhostsCountText", canvasRt, new Vector2(204f, -44f), new Vector2(200f, 34f), "00 / 06", font, 25f, FontStyles.Bold, ivory, TextAlignmentOptions.MidlineRight);

            // Row 6: 6 Diamond Ghost Seal Pips + Attic Milestone Divider
            float[] pipXs = new float[] { -254f, -182f, -110f, 110f, 182f, 254f };
            Image[] pipOutlines = new Image[6];
            Image[] pipCores = new Image[6];
            for (int i = 0; i < 6; i++)
            {
                Image outer = CreateUiImage($"GhostPip_{i + 1}", canvasRt, new Vector2(pipXs[i], -104f), new Vector2(62f, 62f), new Color(0.31f, 0.35f, 0.39f, 0.72f), sprSealOuter);
                Image core = CreateUiImage("Core", outer.rectTransform, Vector2.zero, new Vector2(54f, 54f), ivory, sprSealCore);
                core.enabled = false;
                pipOutlines[i] = outer;
                pipCores[i] = core;
            }

            // Center Attic Milestone Divider between Pip 3 & Pip 4
            CreateUiImage("AtticDividerLeft", canvasRt, new Vector2(-56f, -104f), new Vector2(2f, 48f), new Color(0.6f, 0.58f, 0.54f, 0.30f), null);
            CreateUiImage("AtticDividerRight", canvasRt, new Vector2(56f, -104f), new Vector2(2f, 48f), new Color(0.6f, 0.58f, 0.54f, 0.30f), null);
            TMP_Text atticStatus = CreateTmpText("AtticStatusText", canvasRt, new Vector2(0f, -92f), new Vector2(102f, 36f), "ATTIC", font, 16f, FontStyles.Bold, muted, TextAlignmentOptions.Center);
            atticStatus.lineSpacing = -12f;
            Image atticLock = CreateUiImage("AtticLockIcon", canvasRt, new Vector2(0f, -120f), new Vector2(22f, 22f), antiqueGold, sprAtticLock);
            Image atticOpen = CreateUiImage("AtticOpenIcon", canvasRt, new Vector2(0f, -126f), new Vector2(18f, 18f), antiqueGold, sprAtticOpen);
            atticOpen.gameObject.SetActive(false);

            // Row 7: Tactical Ammo Footer (toggleable)
            GameObject footerRow = new GameObject("AmmoFooterRow");
            RectTransform footerRt = footerRow.AddComponent<RectTransform>();
            footerRt.SetParent(canvasRt, false);
            footerRt.anchoredPosition = new Vector2(0f, -172f);
            footerRt.sizeDelta = new Vector2(608f, 42f);
            CreateUiImage("FooterDivider", footerRt, new Vector2(0f, 18f), new Vector2(608f, 2f), dividerCol, null);
            TMP_Text footerText = CreateTmpText("AmmoFooterText", footerRt, new Vector2(0f, -4f), new Vector2(608f, 28f), "PISTOL 2/2   •   BELT MAGS 0/2", font, 18.5f, FontStyles.Bold, muted, TextAlignmentOptions.Center);

            // Wire all serialized fields cleanly via SerializedObject
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("hudCanvas").objectReferenceValue = canvas;
            so.FindProperty("screenCanvasGroup").objectReferenceValue = cg;
            so.FindProperty("screenBackdropImage").objectReferenceValue = screenBackdrop;
            so.FindProperty("ecgWaveformImage").objectReferenceValue = ecgRaw;
            so.FindProperty("rimLedRenderer").objectReferenceValue = rimLedMr;
            so.FindProperty("recDotImage").objectReferenceValue = recDot;
            so.FindProperty("headerLeftText").objectReferenceValue = headerLeft;
            so.FindProperty("headerRightText").objectReferenceValue = headerRight;
            so.FindProperty("round6AlertStrip").objectReferenceValue = r6Strip;
            so.FindProperty("round6AlertText").objectReferenceValue = r6Text;
            so.FindProperty("dangerLabelText").objectReferenceValue = dangerLabel;
            so.FindProperty("dangerPercentText").objectReferenceValue = dangerPercent;
            AssignObjectArray(so.FindProperty("dangerSegments"), segments);
            so.FindProperty("ghostsLabelText").objectReferenceValue = ghostsLabel;
            so.FindProperty("ghostsCountText").objectReferenceValue = ghostsCount;
            AssignObjectArray(so.FindProperty("ghostPipOutlines"), pipOutlines);
            AssignObjectArray(so.FindProperty("ghostPipCores"), pipCores);
            so.FindProperty("atticStatusText").objectReferenceValue = atticStatus;
            so.FindProperty("atticLockIcon").objectReferenceValue = atticLock;
            so.FindProperty("atticOpenIcon").objectReferenceValue = atticOpen;
            so.FindProperty("ammoFooterRow").objectReferenceValue = footerRow;
            so.FindProperty("ammoFooterText").objectReferenceValue = footerText;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, WristPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // =========================================================================
    // PREFAB 2: BodycamEventBanner.prefab
    // =========================================================================
    private static void BuildEventBannerPrefab(
        Material matBannerGlass, TMP_FontAsset font,
        Sprite sprCornerBracket, Sprite sprSealOuter, Sprite sprSealCore, Sprite sprAtticOpen)
    {
        GameObject root = new GameObject("BodycamEventBanner");
        try
        {
            BodycamEventBannerUI controller = root.AddComponent<BodycamEventBannerUI>();

            // World-space Canvas: 920 x 176 @ 0.0008 = 0.736m x 0.141m at 1.35m eye distance
            GameObject canvasObj = new GameObject("EventBanner_Canvas");
            canvasObj.transform.SetParent(root.transform, false);
            canvasObj.transform.localPosition = Vector3.zero;
            canvasObj.transform.localRotation = Quaternion.identity;
            canvasObj.transform.localScale = Vector3.one * 0.0008f;

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;

            RectTransform canvasRt = canvasObj.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(920f, 176f);

            CanvasGroup cg = canvasObj.AddComponent<CanvasGroup>();
            cg.interactable = false;
            cg.blocksRaycasts = false;
            cg.alpha = 1f;

            Color ivory = new Color(0.910f, 0.875f, 0.804f, 1f);
            Color antiqueGold = new Color(0.773f, 0.651f, 0.459f, 1f);
            Color cyan = new Color(0.353f, 0.878f, 0.902f, 1f);

            Image backdrop = CreateUiImage("BannerBackdrop", canvasRt, Vector2.zero, new Vector2(900f, 156f), Color.white, null);
            backdrop.material = matBannerGlass;

            // 4 antique-gold bodycam corner framing brackets
            Image[] brackets = new Image[4];
            Vector2[] bPos = new Vector2[]
            {
                new Vector2(-446f,  74f),
                new Vector2( 446f,  74f),
                new Vector2( 446f, -74f),
                new Vector2(-446f, -74f)
            };
            float[] bRot = new float[] { 0f, -90f, -180f, -270f };
            for (int i = 0; i < 4; i++)
            {
                brackets[i] = CreateUiImage($"CornerBracket_{i}", canvasRt, bPos[i], new Vector2(36f, 36f), antiqueGold, sprCornerBracket);
                brackets[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, bRot[i]);
            }

            // Left diamond seal badge (03 / 06)
            Image sealOuter = CreateUiImage("BadgeSealOuter", canvasRt, new Vector2(-346f, 0f), new Vector2(124f, 124f), cyan, sprSealOuter);
            Image sealCore = CreateUiImage("BadgeSealCore", sealOuter.rectTransform, Vector2.zero, new Vector2(96f, 96f), new Color(cyan.r, cyan.g, cyan.b, 0.22f), sprSealCore);
            TMP_Text badgeCount = CreateTmpText("BadgeCountText", sealOuter.rectTransform, Vector2.zero, new Vector2(92f, 34f), "03 / 06", font, 16.5f, FontStyles.Bold, ivory, TextAlignmentOptions.Center);

            // Right text block
            TMP_Text title = CreateTmpText("TitleText", canvasRt, new Vector2(72f, 24f), new Vector2(676f, 52f), "CAPTURE CONFIRMED  [ 03 / 06 ]", font, 34f, FontStyles.Bold, ivory, TextAlignmentOptions.MidlineLeft);
            Image subIcon = CreateUiImage("SubtitleIcon", canvasRt, new Vector2(-252f, -28f), new Vector2(24f, 24f), antiqueGold, sprAtticOpen);
            TMP_Text subtitle = CreateTmpText("SubtitleText", canvasRt, new Vector2(88f, -28f), new Vector2(644f, 36f), "ATTIC HATCH UNLOCKED — PROCEED UPSTAIRS", font, 21f, FontStyles.Bold, antiqueGold, TextAlignmentOptions.MidlineLeft);

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("bannerCanvas").objectReferenceValue = canvas;
            so.FindProperty("bannerCanvasGroup").objectReferenceValue = cg;
            so.FindProperty("backdropImage").objectReferenceValue = backdrop;
            AssignObjectArray(so.FindProperty("cornerBrackets"), brackets);
            so.FindProperty("sealOuterImage").objectReferenceValue = sealOuter;
            so.FindProperty("sealCoreImage").objectReferenceValue = sealCore;
            so.FindProperty("badgeCountText").objectReferenceValue = badgeCount;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("subtitleText").objectReferenceValue = subtitle;
            so.FindProperty("subtitleIcon").objectReferenceValue = subIcon;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, BannerPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // =========================================================================
    // UI HELPERS
    // =========================================================================
    private static Image CreateUiImage(string name, RectTransform parent, Vector2 pos, Vector2 size, Color color, Sprite sprite)
    {
        GameObject go = new GameObject(name);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text CreateTmpText(
        string name, RectTransform parent, Vector2 pos, Vector2 size,
        string content, TMP_FontAsset font, float fontSize, FontStyles style,
        Color color, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        if (font != null) tmp.font = font;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void AssignObjectArray(SerializedProperty prop, Object[] values)
    {
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
#endif
