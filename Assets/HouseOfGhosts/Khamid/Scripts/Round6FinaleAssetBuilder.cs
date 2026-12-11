#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Editor utility that generates all 16 standalone modular Round 6 VFX prefabs inside
/// Assets/HouseOfGhosts/Khamid/VFX/Round6Finale/, creates SpecialFinalBulletPickup.prefab
/// (with crimson-red pickup VFX matching the Holy Pistol pickup style), and wires everything
/// cleanly onto HolyPistol.prefab and KhamidPlayground.unity.
/// </summary>
public static class Round6FinaleAssetBuilder
{
    private const string k_VfxRoot = "Assets/HouseOfGhosts/Khamid/VFX/Round6Finale";
    private const string k_MatFolder = k_VfxRoot + "/Materials";
    private const string k_P1Folder = k_VfxRoot + "/Phase1_CrossImpact";
    private const string k_P2Folder = k_VfxRoot + "/Phase2_CounterRings";
    private const string k_P3Folder = k_VfxRoot + "/Phase3_CrimsonCage";
    private const string k_P4Folder = k_VfxRoot + "/Phase4_Disintegration";
    private const string k_P5Folder = k_VfxRoot + "/Phase5_BlackHoleFinale";
    private const string k_SpecialFolder = k_VfxRoot + "/SpecialPickup";
    private const string k_WallImpactFolder = k_VfxRoot + "/WallImpact";
    private const string k_CloakImpactFolder = k_VfxRoot + "/CloakImpact";
    private const string k_ShowcaseFolder = k_VfxRoot + "/TestShowcase";
    private const string k_ShowcaseScenePath = k_ShowcaseFolder + "/Round6FinaleVFX_TestShowcase.unity";

    private const string k_SpecialPickupPrefabPath = "Assets/HouseOfGhosts/Khamid/Prefabs/SpecialFinalBulletPickup.prefab";
    private const string k_NormalPickupPrefabPath = "Assets/HouseOfGhosts/Khamid/Prefabs/HolyBulletPickup.prefab";
    private const string k_HolyPistolPrefabPath = "Assets/HouseOfGhosts/Khamid/Prefabs/HolyPistol.prefab";

    [MenuItem("HouseOfGhosts/Round 6/Build Modular VFX Prefabs & Wire Scene")]
    public static string BuildAllRound6AssetsAndWireScene()
    {
        EnsureDirectories();

        Shader r6Shader = Shader.Find("HouseOfGhosts/Round6FinaleVFX");
        Shader bhVoidShader = Shader.Find("HouseOfGhosts/Round6BlackHoleVoid");
        Shader holyShader = Shader.Find("HouseOfGhosts/HolyPistolVFX");
        Shader wallCraterShader = Shader.Find("HouseOfGhosts/Round6WallCrater");
        Shader debrisShader = Shader.Find("HouseOfGhosts/Round6DebrisChunk");

        if (r6Shader == null || bhVoidShader == null || holyShader == null || wallCraterShader == null || debrisShader == null)
        {
            throw new System.Exception($"Missing required shaders! r6={r6Shader != null}, bhVoid={bhVoidShader != null}, holy={holyShader != null}, crater={wallCraterShader != null}, debris={debrisShader != null}");
        }

        // 1. Create / Update Reusable Meshes (Quad & 14-Bar Crimson Energy Cage)
        Mesh unitQuad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        if (unitQuad == null)
        {
            GameObject tmpQ = GameObject.CreatePrimitive(PrimitiveType.Quad);
            unitQuad = tmpQ.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmpQ);
        }

        Mesh unitSphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
        if (unitSphere == null)
        {
            GameObject tmpS = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            unitSphere = tmpS.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmpS);
        }

        Mesh cageBarsMesh = CreateOrUpdateCageBarsMesh(k_MatFolder + "/Mesh_R6_CrimsonCageBars.asset", barCount: 14, radius: 0.90f, height: 1.88f, barWidth: 0.13f);

        // 2. Create / Update All Materials
        Material matSuperCross = CreateOrUpdateR6Mat("Mat_R6_SuperHolyCross", r6Shader, 0f,
            core: new Color(1.0f, 1.0f, 0.96f, 1f),
            glow: new Color(1.0f, 0.84f, 0.24f, 1f),
            accent: new Color(1.0f, 0.94f, 0.65f, 1f),
            boost: 4.2f, scroll: 2.0f, detail: 1.2f);

        Material matGoldenWave = CreateOrUpdateR6Mat("Mat_R6_GoldenExplosionWave", r6Shader, 1f,
            core: new Color(1.0f, 0.99f, 0.90f, 1f),
            glow: new Color(1.0f, 0.78f, 0.18f, 1f),
            accent: new Color(1.0f, 0.48f, 0.08f, 1f),
            boost: 3.4f, scroll: 3.4f, detail: 1.15f);

        Material matCrimsonVortex = CreateOrUpdateR6Mat("Mat_R6_CrimsonVortexRing", r6Shader, 2f,
            core: new Color(1.0f, 0.72f, 0.65f, 1f),
            glow: new Color(1.0f, 0.08f, 0.06f, 1f),
            accent: new Color(0.75f, 0.02f, 0.06f, 1f),
            boost: 3.6f, scroll: -7.5f, detail: 1.0f);

        Material matCrimsonSpikes = CreateOrUpdateR6Mat("Mat_R6_CrimsonRingSpikes", r6Shader, 2f,
            core: new Color(1.0f, 0.68f, 0.58f, 1f),
            glow: new Color(1.0f, 0.07f, 0.05f, 1f),
            accent: new Color(0.85f, 0.04f, 0.08f, 1f),
            boost: 3.8f, scroll: 7.2f, detail: 1.45f);

        Material matCrimsonDust = CreateOrUpdateR6Mat("Mat_R6_CrimsonVortexDust", r6Shader, 5f,
            core: new Color(1.0f, 0.55f, 0.45f, 1f),
            glow: new Color(0.95f, 0.07f, 0.06f, 0.95f),
            accent: new Color(0.60f, 0.01f, 0.04f, 0.90f),
            boost: 2.6f, scroll: 2.6f, detail: 1.0f);

        Material matAngryFace = CreateOrUpdateR6Mat("Mat_R6_AngrySpectralFace", r6Shader, 3f,
            core: new Color(1.0f, 0.85f, 0.72f, 1f),
            glow: new Color(1.0f, 0.08f, 0.06f, 1f),
            accent: new Color(0.85f, 0.02f, 0.10f, 1f),
            boost: 3.4f, scroll: 2.4f, detail: 1.0f);

        Material matCageBar = CreateOrUpdateR6Mat("Mat_R6_CageEnergyBar", r6Shader, 4f,
            core: new Color(1.0f, 0.78f, 0.70f, 1f),
            glow: new Color(1.0f, 0.07f, 0.05f, 0.95f),
            accent: new Color(0.88f, 0.02f, 0.08f, 0.95f),
            boost: 3.5f, scroll: 5.5f, detail: 1.2f);

        Material matStruggleSpark = CreateOrUpdateR6Mat("Mat_R6_CageStruggleSpark", r6Shader, 5f,
            core: new Color(1.0f, 0.96f, 0.80f, 1f),
            glow: new Color(1.0f, 0.24f, 0.10f, 1f),
            accent: new Color(1.0f, 0.65f, 0.18f, 1f),
            boost: 3.6f, scroll: 3.5f, detail: 1.0f);

        Material matDisintWhite = CreateOrUpdateR6Mat("Mat_R6_DisintegrationWhite", r6Shader, 5f,
            core: new Color(1.0f, 1.0f, 1.0f, 1f),
            glow: new Color(0.95f, 0.97f, 1.0f, 0.98f),
            accent: new Color(0.85f, 0.92f, 1.0f, 0.85f),
            boost: 3.2f, scroll: 2.2f, detail: 1.0f);

        Material matDisintRed = CreateOrUpdateR6Mat("Mat_R6_DisintegrationRed", r6Shader, 5f,
            core: new Color(1.0f, 0.62f, 0.55f, 1f),
            glow: new Color(1.0f, 0.07f, 0.05f, 0.98f),
            accent: new Color(0.78f, 0.01f, 0.06f, 0.92f),
            boost: 3.1f, scroll: 2.5f, detail: 1.0f);

        Material matHolyFinalBlast = CreateOrUpdateR6Mat("Mat_R6_HolyFinalExplosion", r6Shader, 1f,
            core: new Color(1.0f, 1.0f, 0.96f, 1f),
            glow: new Color(1.0f, 0.88f, 0.36f, 1f),
            accent: new Color(1.0f, 0.96f, 0.78f, 1f),
            boost: 4.8f, scroll: 4.8f, detail: 1.4f);

        Material matBlackHoleHorizon = CreateOrUpdateR6Mat("Mat_R6_BlackHoleHorizon", r6Shader, 6f,
            core: new Color(1.0f, 0.98f, 0.90f, 1f),
            glow: new Color(1.0f, 0.80f, 0.32f, 1f),
            accent: new Color(1.0f, 0.14f, 0.08f, 1f),
            boost: 4.0f, scroll: 4.5f, detail: 1.0f);

        Material matBlackHoleVoid = CreateOrUpdateBlackHoleVoidMat("Mat_R6_BlackHoleVoidCore", bhVoidShader);

        // Crimson-Red Special Pickup Materials (exact red counterpart to the yellow Holy Pistol pickup!)
        Material matPickupSeal = CreateOrUpdateHolyRedMat("Mat_R6_SpecialPickupSeal", holyShader, 1f, 0f,
            core: new Color(1.0f, 0.78f, 0.72f, 1f),
            glow: new Color(1.0f, 0.09f, 0.07f, 0.95f),
            accent: new Color(0.85f, 0.02f, 0.14f, 1f),
            boost: 2.6f, scroll: 1.4f);

        Material matPickupMote = CreateOrUpdateHolyRedMat("Mat_R6_SpecialPickupMote", holyShader, 5f, 0f,
            core: new Color(1.0f, 0.86f, 0.80f, 1f),
            glow: new Color(1.0f, 0.12f, 0.08f, 0.98f),
            accent: new Color(0.95f, 0.04f, 0.16f, 1f),
            boost: 2.8f, scroll: 1.8f);

        Material matPickupPillar = CreateOrUpdateHolyRedMat("Mat_R6_SpecialPickupPillar", holyShader, 4f, 1f,
            core: new Color(1.0f, 0.72f, 0.65f, 0.85f),
            glow: new Color(1.0f, 0.08f, 0.06f, 0.72f),
            accent: new Color(0.75f, 0.02f, 0.14f, 0.70f),
            boost: 2.1f, scroll: 1.2f);

        Material matPickupCross = CreateOrUpdateHolyRedMat("Mat_R6_SpecialPickupCross", holyShader, 0f, 0f,
            core: new Color(1.0f, 0.84f, 0.78f, 1f),
            glow: new Color(1.0f, 0.10f, 0.07f, 1f),
            accent: new Color(0.95f, 0.04f, 0.18f, 1f),
            boost: 3.0f, scroll: 1.5f);

        Material matPickupRing = CreateOrUpdateHolyRedMat("Mat_R6_SpecialPickupRing", holyShader, 3f, 0f,
            core: new Color(1.0f, 0.80f, 0.74f, 1f),
            glow: new Color(1.0f, 0.10f, 0.08f, 1f),
            accent: new Color(0.90f, 0.03f, 0.16f, 1f),
            boost: 2.9f, scroll: 2.0f);

        // New Wall Miss Crater + Charred Debris + Cloak Veil-Tear Materials
        Material matWallCrater = CreateOrUpdateWallCraterMat("Mat_R6_WallMoltenCrater", wallCraterShader);
        Material matDebrisChunk = CreateOrUpdateDebrisChunkMat("Mat_R6_CharredDebrisChunk", debrisShader);
        Material matCloakVeilTear = CreateOrUpdateR6Mat("Mat_R6_CrimsonVeilTear", r6Shader, 7f,
            core: new Color(1.0f, 0.96f, 0.82f, 1f),
            glow: new Color(1.0f, 0.12f, 0.08f, 1f),
            accent: new Color(0.56f, 0.14f, 1.0f, 1f),
            boost: 3.6f, scroll: 3.2f, detail: 1.0f);
        Material matVioletCloakShard = CreateOrUpdateR6Mat("Mat_R6_VioletCloakShard", r6Shader, 5f,
            core: new Color(0.88f, 0.74f, 1.0f, 1f),
            glow: new Color(0.52f, 0.12f, 1.0f, 0.95f),
            accent: new Color(1.0f, 0.12f, 0.14f, 0.90f),
            boost: 2.8f, scroll: 2.8f, detail: 1.0f);

        // 3. Build All 16 Modular VFX Prefabs
        // --- Phase 1 (5 Prefabs) ---
        GameObject p1Cross = BuildP1SuperHolyCrossPrefab(k_P1Folder + "/VFX_R6_P1_SuperHolyCross.prefab", unitQuad, matSuperCross, matDisintWhite);
        GameObject p1Explosion = BuildP1GoldenExplosionPrefab(k_P1Folder + "/VFX_R6_P1_GoldenExplosionWave.prefab", matGoldenWave, matStruggleSpark);
        GameObject p1VortexRing = BuildRingMeshPrefab(k_P1Folder + "/VFX_R6_P1_CrimsonVortexRing.prefab", unitQuad, matCrimsonVortex, outerScale: 1.75f, innerScale: 1.32f, innerTiltDeg: 9f);
        GameObject p1RisingDust = BuildP1CrimsonRisingDustPrefab(k_P1Folder + "/VFX_R6_P1_CrimsonRisingDust.prefab", matCrimsonDust);
        GameObject p1AngryFace = BuildP1AngryFacePrefab(k_P1Folder + "/VFX_R6_P1_AngrySpectralFace.prefab", unitQuad, matAngryFace, matCrimsonDust);

        // --- Phase 2 (2 Prefabs) ---
        GameObject p2BottomRing = BuildP2BottomSpikeRingPrefab(k_P2Folder + "/VFX_R6_P2_BottomCrimsonSpikeRing.prefab", unitQuad, matCrimsonSpikes, matCrimsonDust);
        GameObject p2TopRing = BuildRingMeshPrefab(k_P2Folder + "/VFX_R6_P2_TopCrimsonHaloRing.prefab", unitQuad, matCrimsonVortex, outerScale: 2.04f, innerScale: 1.66f, innerTiltDeg: 0f);

        // --- Phase 3 (2 Prefabs) ---
        GameObject p3CageBars = BuildP3CageBarsPrefab(k_P3Folder + "/VFX_R6_P3_CrimsonEnergyCageBars.prefab", cageBarsMesh, matCageBar);
        GameObject p3StruggleSparks = BuildP3StruggleSparksPrefab(k_P3Folder + "/VFX_R6_P3_CageStruggleSparks.prefab", matStruggleSpark);

        // --- Phase 4 (2 Prefabs) ---
        GameObject p4DisintWhite = BuildP4DisintegrationPrefab(k_P4Folder + "/VFX_R6_P4_Disintegration_White.prefab", matDisintWhite, new Color(1.0f, 0.99f, 0.96f, 1f));
        GameObject p4DisintRed = BuildP4DisintegrationPrefab(k_P4Folder + "/VFX_R6_P4_Disintegration_Red.prefab", matDisintRed, new Color(1.0f, 0.14f, 0.10f, 1f));

        // --- Phase 5 (2 Prefabs) ---
        GameObject p5HolyBurst = BuildP5HolyExplosionPrefab(k_P5Folder + "/VFX_R6_P5_HolyExplosionBurst.prefab", matHolyFinalBlast, matDisintWhite);
        GameObject p5BlackHole = BuildP5BlackHolePrefab(k_P5Folder + "/VFX_R6_P5_BlackHoleSingularity.prefab", unitSphere, unitQuad, matBlackHoleVoid, matBlackHoleHorizon);

        // --- Special Crimson Pickup & Barrel Aura (3 Prefabs) ---
        GameObject specialIdleGlow = BuildSpecialPickupIdleGlowPrefab(k_SpecialFolder + "/VFX_R6_SpecialMag_IdleGlow.prefab", matPickupSeal, matPickupMote, matPickupPillar);
        GameObject specialPickupBurst = BuildSpecialPickupBurstPrefab(k_SpecialFolder + "/VFX_R6_SpecialMag_PickupBurst.prefab", matPickupCross, matPickupRing, matPickupMote);
        GameObject specialBarrelAura = BuildSpecialBarrelAuraPrefab(k_SpecialFolder + "/VFX_R6_SpecialBarrelAura.prefab", matPickupSeal, matPickupMote);

        // --- Special Final Bullet Wall Miss & Cloaked Ghost Impacts (3 Prefabs) ---
        GameObject wallCraterScorch = BuildWallMoltenCraterPrefab(k_WallImpactFolder + "/VFX_R6_WallImpact_MoltenCraterScorch.prefab", unitQuad, matWallCrater);
        GameObject wallDebrisBurst = BuildWallFieryDebrisPrefab(k_WallImpactFolder + "/VFX_R6_WallImpact_FieryDebrisBurst.prefab", matGoldenWave, matDebrisChunk, matStruggleSpark);
        GameObject cloakVeilTear = BuildCloakVeilTearPrefab(k_CloakImpactFolder + "/VFX_R6_CloakImpact_CrimsonVeilTear.prefab", matCloakVeilTear, matVioletCloakShard, matStruggleSpark);

        // 4. Create SpecialFinalBulletPickup.prefab (Crimson-Red Magazine Pickup!)
        HolyBulletPickup specialPickupAsset = CreateOrUpdateSpecialPickupPrefab(specialIdleGlow, specialPickupBurst);

        // 5. Wire Special Barrel Aura + Wall Crater + Cloak Veil-Tear onto HolyPistol.prefab
        WireSpecialVfxToHolyPistol(specialBarrelAura, wallCraterScorch, wallDebrisBurst, cloakVeilTear);

        // 6. Wire Round6FinaleSequence & Round6FinaleManager onto KhamidPlayground.unity
        string sceneStatus = WireIntoActivePlaygroundScene(
            p1Cross, p1Explosion, p1VortexRing, p1RisingDust, p1AngryFace,
            p2BottomRing, p2TopRing,
            p3CageBars, p3StruggleSparks,
            p4DisintWhite, p4DisintRed,
            p5HolyBurst, p5BlackHole,
            specialPickupAsset);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string summary = "Built 19 modular Round 6 VFX prefabs + SpecialFinalBulletPickup.prefab + HolyPistol Round 6 impacts/aura. " + sceneStatus;
        Debug.Log("[Round6FinaleAssetBuilder] " + summary);
        return summary;
    }

    private static void EnsureDirectories()
    {
        string[] dirs = {
            k_VfxRoot, k_VfxRoot + "/Shaders", k_MatFolder,
            k_P1Folder, k_P2Folder, k_P3Folder, k_P4Folder, k_P5Folder, k_SpecialFolder,
            k_WallImpactFolder, k_CloakImpactFolder, k_ShowcaseFolder
        };
        for (int i = 0; i < dirs.Length; i++)
        {
            if (!Directory.Exists(dirs[i]))
            {
                Directory.CreateDirectory(dirs[i]);
            }
        }
    }

    private static Material CreateOrUpdateR6Mat(string name, Shader shader, float mode, Color core, Color glow, Color accent, float boost, float scroll, float detail)
    {
        string path = k_MatFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.enableInstancing = true;
        }

        mat.SetFloat("_ShapeMode", mode);
        mat.SetColor("_CoreColor", core);
        mat.SetColor("_GlowColor", glow);
        mat.SetColor("_AccentColor", accent);
        mat.SetFloat("_GlowBoost", boost);
        mat.SetFloat("_ScrollSpeed", scroll);
        mat.SetFloat("_DetailScale", detail);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateBlackHoleVoidMat(string name, Shader shader)
    {
        string path = k_MatFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.enableInstancing = true;
        }

        mat.SetColor("_HorizonColor", new Color(1.0f, 0.94f, 0.70f, 1f));
        mat.SetColor("_CrimsonRimColor", new Color(1.0f, 0.10f, 0.07f, 1f));
        mat.SetFloat("_RimPower", 3.1f);
        mat.SetFloat("_RimIntensity", 4.2f);
        mat.SetFloat("_VoidAlpha", 1.0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateHolyRedMat(string name, Shader shader, float shapeMode, float ribbonAxis, Color core, Color glow, Color accent, float boost, float scroll)
    {
        string path = k_MatFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.enableInstancing = true;
        }

        mat.SetFloat("_ShapeMode", shapeMode);
        mat.SetFloat("_RibbonAxis", ribbonAxis);
        mat.SetColor("_CoreColor", core);
        mat.SetColor("_GlowColor", glow);
        mat.SetColor("_AccentColor", accent);
        mat.SetFloat("_GlowBoost", boost);
        mat.SetFloat("_ScrollSpeed", scroll);
        mat.SetFloat("_DetailScale", 1.0f);
        mat.SetFloat("_PrismaticStrength", 0.18f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh CreateOrUpdateCageBarsMesh(string assetPath, int barCount, float radius, float height, float barWidth)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        bool isNew = mesh == null;
        if (isNew)
        {
            mesh = new Mesh { name = "Mesh_R6_CrimsonCageBars" };
        }
        else
        {
            mesh.Clear();
        }

        // Each bar = 2 perpendicular vertical quads (crossed X) so every bar looks thick and crisp from any VR angle (1 draw call!)
        int quadsTotal = barCount * 2;
        Vector3[] verts = new Vector3[quadsTotal * 4];
        Vector2[] uvs = new Vector2[quadsTotal * 4];
        Color[] cols = new Color[quadsTotal * 4];
        int[] tris = new int[quadsTotal * 6];

        float halfW = barWidth * 0.5f;
        int v = 0;
        int t = 0;

        for (int b = 0; b < barCount; b++)
        {
            float ang = (b / (float)barCount) * Mathf.PI * 2.0f;
            Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            Vector3 basePos = radial * radius;

            // Quad 1: Tangential face; Quad 2: Radial face
            for (int q = 0; q < 2; q++)
            {
                Vector3 right = q == 0 ? tangent : radial;
                int v0 = v;
                verts[v] = basePos - right * halfW + Vector3.up * 0.05f; uvs[v] = new Vector2(0f, 0f); cols[v] = Color.white; v++;
                verts[v] = basePos + right * halfW + Vector3.up * 0.05f; uvs[v] = new Vector2(1f, 0f); cols[v] = Color.white; v++;
                verts[v] = basePos + right * halfW + Vector3.up * height; uvs[v] = new Vector2(1f, 1f); cols[v] = Color.white; v++;
                verts[v] = basePos - right * halfW + Vector3.up * height; uvs[v] = new Vector2(0f, 1f); cols[v] = Color.white; v++;

                tris[t++] = v0; tris[t++] = v0 + 1; tris[t++] = v0 + 2;
                tris[t++] = v0; tris[t++] = v0 + 2; tris[t++] = v0 + 3;
            }
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew)
            AssetDatabase.CreateAsset(mesh, assetPath);
        else
            EditorUtility.SetDirty(mesh);

        return mesh;
    }

    private static GameObject SavePrefabAndDestroyTemp(GameObject root, string path)
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return saved;
    }

    private static void AddQuadRenderer(Transform parent, string name, Mesh quad, Material mat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.Euler(localEuler);
        obj.transform.localScale = localScale;

        MeshFilter mf = obj.AddComponent<MeshFilter>();
        mf.sharedMesh = quad;

        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static ParticleSystem CreateChildPS(Transform parent, string name, Material mat, ParticleSystemRenderMode renderMode = ParticleSystemRenderMode.Billboard)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystemRenderer pr = obj.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = renderMode;
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.lightProbeUsage = LightProbeUsage.Off;
        pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return ps;
    }

    private static void EnableExternalForces(ParticleSystem ps, float multiplier = 1.25f)
    {
        var ext = ps.externalForces;
        ext.enabled = true;
        ext.multiplier = multiplier;
        ext.influenceFilter = ParticleSystemGameObjectFilter.LayerMask;
        ext.influenceMask = ~0;
    }

    private static Gradient MakeFadeGradient(Color col, float fadeInEnd = 0.12f, float fadeOutStart = 0.72f)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
            new[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, fadeInEnd),
                new GradientAlphaKey(1f, fadeOutStart),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }

    // =========================================================================
    // PHASE 1 MODULAR PREFABS (5)
    // =========================================================================
    private static GameObject BuildP1SuperHolyCrossPrefab(string path, Mesh quad, Material matCross, Material matSpark)
    {
        GameObject root = new GameObject("VFX_R6_P1_SuperHolyCross");
        // Crossed dual quads so the blinding golden cross reads cleanly in 3D VR from any angle
        AddQuadRenderer(root.transform, "HolyCross_Front", quad, matCross, Vector3.zero, Vector3.zero, new Vector3(2.15f, 2.35f, 1f));
        AddQuadRenderer(root.transform, "HolyCross_Side", quad, matCross, Vector3.zero, new Vector3(0f, 90f, 0f), new Vector3(1.55f, 2.35f, 1f));

        ParticleSystem sparks = CreateChildPS(root.transform, "Cross_RadianceSparks", matSpark);
        var main = sparks.main;
        main.duration = 2.0f;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 36;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.85f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startColor = new Color(1.0f, 0.92f, 0.55f, 1f);
        var em = sparks.emission;
        em.rateOverTime = 24f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
        var sh = sparks.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.45f;
        var col = sparks.colorOverLifetime;
        col.enabled = true;
        col.color = MakeFadeGradient(new Color(1.0f, 0.90f, 0.48f, 1f), 0.10f, 0.55f);
        EnableExternalForces(sparks, 1.1f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildP1GoldenExplosionPrefab(string path, Material matWave, Material matSpark)
    {
        GameObject root = new GameObject("VFX_R6_P1_GoldenExplosionWave");

        // 1. Expanding horizontal golden shockwave wave
        ParticleSystem wave = CreateChildPS(root.transform, "Explosion_ShockwaveDisc", matWave);
        var wMain = wave.main;
        wMain.duration = 1.6f;
        wMain.loop = false;
        wMain.maxParticles = 4;
        wMain.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.35f);
        wMain.startSpeed = 0f;
        wMain.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
        wMain.startColor = new Color(1.0f, 0.88f, 0.36f, 1f);
        var wEm = wave.emission;
        wEm.rateOverTime = 0f;
        wEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 2), new ParticleSystem.Burst(0.18f, 1) });
        var wSize = wave.sizeOverLifetime;
        wSize.enabled = true;
        wSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.35f, 0.85f), new Keyframe(1f, 1.35f)));
        var wCol = wave.colorOverLifetime;
        wCol.enabled = true;
        wCol.color = MakeFadeGradient(new Color(1.0f, 0.86f, 0.34f, 1f), 0.08f, 0.45f);

        // 2. Massive golden explosion plumes sweeping outward & UPWARD on left/right sides (Sketch #3!)
        ParticleSystem plumes = CreateChildPS(root.transform, "Explosion_GoldenSidePlumes", matSpark);
        var pMain = plumes.main;
        pMain.duration = 1.8f;
        pMain.loop = false;
        pMain.simulationSpace = ParticleSystemSimulationSpace.World;
        pMain.maxParticles = 75;
        pMain.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
        pMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
        pMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        pMain.startColor = new Color(1.0f, 0.82f, 0.24f, 1f);
        pMain.gravityModifier = -0.35f; // Sweeps UPWARD like golden flames around the cross!
        var pEm = plumes.emission;
        pEm.rateOverTime = 0f;
        pEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 48), new ParticleSystem.Burst(0.16f, 24) });
        var pSh = plumes.shape;
        pSh.shapeType = ParticleSystemShapeType.Cone;
        pSh.angle = 58f;
        pSh.radius = 0.55f;
        plumes.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var pCol = plumes.colorOverLifetime;
        pCol.enabled = true;
        pCol.color = MakeFadeGradient(new Color(1.0f, 0.84f, 0.28f, 1f), 0.08f, 0.50f);
        var pNoise = plumes.noise;
        pNoise.enabled = true;
        pNoise.strength = 0.65f;
        pNoise.frequency = 0.9f;
        EnableExternalForces(plumes, 1.2f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildRingMeshPrefab(string path, Mesh quad, Material matRing, float outerScale, float innerScale, float innerTiltDeg)
    {
        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
        AddQuadRenderer(root.transform, "Ring_Primary", quad, matRing, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(outerScale, outerScale, 1f));
        AddQuadRenderer(root.transform, "Ring_InnerGlow", quad, matRing, Vector3.zero, new Vector3(90f + innerTiltDeg, 0f, innerTiltDeg * 0.6f), new Vector3(innerScale, innerScale, 1f));
        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildP1CrimsonRisingDustPrefab(string path, Material matDust)
    {
        GameObject root = new GameObject("VFX_R6_P1_CrimsonRisingDust");

        ParticleSystem dust = CreateChildPS(root.transform, "CrimsonVortex_RisingDust", matDust);
        var main = dust.main;
        main.duration = 2.4f;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 110;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.05f, 1.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.28f);
        main.startColor = new Color(1.0f, 0.14f, 0.10f, 0.95f);

        var em = dust.emission;
        em.rateOverTime = 72f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 28) });

        var sh = dust.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.72f;
        sh.radiusThickness = 0.35f;
        dust.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        // Whipped fiercely around in a high-speed vortex AND launched HIGH ABOVE the top of the cross (Sketch #3!)
        var vel = dust.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(5.8f); // Local Z is World UP since rotated -90 X
        vel.z = new ParticleSystem.MinMaxCurve(1.75f, 2.85f);
        vel.radial = new ParticleSystem.MinMaxCurve(-0.22f);

        var noise = dust.noise;
        noise.enabled = true;
        noise.strength = 0.48f;
        noise.frequency = 1.15f;

        var col = dust.colorOverLifetime;
        col.enabled = true;
        col.color = MakeFadeGradient(new Color(1.0f, 0.14f, 0.10f, 0.95f), 0.12f, 0.65f);
        EnableExternalForces(dust, 1.35f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildP1AngryFacePrefab(string path, Mesh quad, Material matFace, Material matDust)
    {
        GameObject root = new GameObject("VFX_R6_P1_AngrySpectralFace");
        AddQuadRenderer(root.transform, "AngryFace_Quad", quad, matFace, Vector3.zero, Vector3.zero, new Vector3(0.92f, 0.92f, 1f));

        ParticleSystem aura = CreateChildPS(root.transform, "AngryFace_CrimsonWisps", matDust);
        var main = aura.main;
        main.duration = 2.0f;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 20;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
        var em = aura.emission;
        em.rateOverTime = 16f;
        var sh = aura.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.36f;
        var col = aura.colorOverLifetime;
        col.enabled = true;
        col.color = MakeFadeGradient(new Color(1.0f, 0.12f, 0.10f, 0.85f), 0.15f, 0.60f);
        EnableExternalForces(aura, 1.25f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    // =========================================================================
    // PHASE 2 & 3 MODULAR PREFABS (4)
    // =========================================================================
    private static GameObject BuildP2BottomSpikeRingPrefab(string path, Mesh quad, Material matSpikes, Material matDust)
    {
        GameObject root = new GameObject("VFX_R6_P2_BottomCrimsonSpikeRing");
        AddQuadRenderer(root.transform, "BottomRing_Spikes", quad, matSpikes, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(2.12f, 2.12f, 1f));
        AddQuadRenderer(root.transform, "BottomRing_InnerCore", quad, matSpikes, new Vector3(0f, 0.02f, 0f), new Vector3(90f, 35f, 0f), new Vector3(1.75f, 1.75f, 1f));

        ParticleSystem sparks = CreateChildPS(root.transform, "BottomRing_SpinEmbers", matDust);
        var main = sparks.main;
        main.duration = 4.0f;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 38;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        var em = sparks.emission;
        em.rateOverTime = 28f;
        var sh = sparks.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.88f;
        sh.radiusThickness = 0.12f;
        sparks.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var col = sparks.colorOverLifetime;
        col.enabled = true;
        col.color = MakeFadeGradient(new Color(1.0f, 0.16f, 0.10f, 0.95f), 0.10f, 0.60f);
        EnableExternalForces(sparks, 1.4f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildP3CageBarsPrefab(string path, Mesh cageBarsMesh, Material matBar)
    {
        GameObject root = new GameObject("VFX_R6_P3_CrimsonEnergyCageBars");
        MeshFilter mf = root.AddComponent<MeshFilter>();
        mf.sharedMesh = cageBarsMesh;
        MeshRenderer mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matBar;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildP3StruggleSparksPrefab(string path, Material matSpark)
    {
        GameObject root = new GameObject("VFX_R6_P3_CageStruggleSparks");
        ParticleSystem ps = CreateChildPS(root.transform, "Barrier_ImpactSparks", matSpark);
        var main = ps.main;
        main.duration = 0.65f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 28;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.14f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeFadeGradient(new Color(1.0f, 0.45f, 0.18f, 1f), 0.05f, 0.45f);
        EnableExternalForces(ps, 1.4f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    // =========================================================================
    // PHASE 4 & 5 MODULAR PREFABS (4)
    // =========================================================================
    private static GameObject BuildP4DisintegrationPrefab(string path, Material matMote, Color tint)
    {
        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
        ParticleSystem ps = CreateChildPS(root.transform, "Disintegration_Motes", matMote);
        var main = ps.main;
        main.duration = 3.0f;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 125;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.28f, 1.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.115f);
        main.startColor = tint;
        main.gravityModifier = -0.05f;

        var em = ps.emission;
        em.rateOverTime = 62f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.15f, 24), new ParticleSystem.Burst(1.1f, 30) });

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(0.42f, 1.35f, 0.42f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 0.85f;
        noise.scrollSpeed = 0.6f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeFadeGradient(tint, 0.08f, 0.78f);

        // CRITICAL: External Forces enabled so Phase 5's Black Hole ForceField violently sucks every white & red particle inward!
        EnableExternalForces(ps, 1.55f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildP5HolyExplosionPrefab(string path, Material matBlast, Material matSpark)
    {
        GameObject root = new GameObject("VFX_R6_P5_HolyExplosionBurst");

        // 1. Blinding expanding holy blast wave ("POEF!")
        ParticleSystem blast = CreateChildPS(root.transform, "HolyExplosion_Wave", matBlast);
        var bMain = blast.main;
        bMain.duration = 0.85f;
        bMain.loop = false;
        bMain.maxParticles = 3;
        bMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.65f);
        bMain.startSpeed = 0f;
        bMain.startSize = new ParticleSystem.MinMaxCurve(3.4f, 4.2f);
        bMain.startColor = new Color(1.0f, 0.96f, 0.76f, 1f);
        var bEm = blast.emission;
        bEm.rateOverTime = 0f;
        bEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
        var bSize = blast.sizeOverLifetime;
        bSize.enabled = true;
        bSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.32f, 1.0f), new Keyframe(1f, 1.4f)));
        var bCol = blast.colorOverLifetime;
        bCol.enabled = true;
        bCol.color = MakeFadeGradient(new Color(1.0f, 0.96f, 0.76f, 1f), 0.06f, 0.35f);

        // 2. Radiant golden-white explosion sparks that burst OUT then get ripped BACK IN by the Black Hole!
        ParticleSystem sparks = CreateChildPS(root.transform, "HolyExplosion_Sparks", matSpark);
        var sMain = sparks.main;
        sMain.duration = 1.4f;
        sMain.loop = false;
        sMain.simulationSpace = ParticleSystemSimulationSpace.World;
        sMain.maxParticles = 60;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.45f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 6.2f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.145f);
        sMain.startColor = new Color(1.0f, 0.94f, 0.62f, 1f);
        var sEm = sparks.emission;
        sEm.rateOverTime = 0f;
        sEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 56) });
        var sSh = sparks.shape;
        sSh.shapeType = ParticleSystemShapeType.Sphere;
        sSh.radius = 0.12f;
        var sLimit = sparks.limitVelocityOverLifetime;
        sLimit.enabled = true;
        sLimit.dampen = 0.25f;
        sLimit.limit = 2.2f;
        var sCol = sparks.colorOverLifetime;
        sCol.enabled = true;
        sCol.color = MakeFadeGradient(new Color(1.0f, 0.95f, 0.68f, 1f), 0.04f, 0.75f);
        EnableExternalForces(sparks, 1.75f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildP5BlackHolePrefab(string path, Mesh sphere, Mesh quad, Material matVoid, Material matHorizon)
    {
        GameObject root = new GameObject("VFX_R6_P5_BlackHoleSingularity");

        // 1. Pitch-black gravitational singularity core sphere + blazing event horizon rim
        GameObject voidObj = new GameObject("BlackHole_VoidSphere");
        voidObj.transform.SetParent(root.transform, false);
        voidObj.transform.localScale = Vector3.one * 0.64f;
        MeshFilter smf = voidObj.AddComponent<MeshFilter>();
        smf.sharedMesh = sphere;
        MeshRenderer smr = voidObj.AddComponent<MeshRenderer>();
        smr.sharedMaterial = matVoid;
        smr.shadowCastingMode = ShadowCastingMode.Off;
        smr.receiveShadows = false;
        smr.lightProbeUsage = LightProbeUsage.Off;
        smr.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // 2. Swirling multi-angle gravitational accretion rings pulling light inward
        AddQuadRenderer(root.transform, "BlackHole_AccretionA", quad, matHorizon, Vector3.zero, new Vector3(12f, 0f, 0f), new Vector3(1.85f, 1.85f, 1f));
        AddQuadRenderer(root.transform, "BlackHole_AccretionB", quad, matHorizon, Vector3.zero, new Vector3(78f, 25f, 0f), new Vector3(1.95f, 1.95f, 1f));

        // 3. Native Unity C++ ParticleSystemForceField sucking ALL nearby white, red, and golden particles into the void!
        GameObject ffObj = new GameObject("BlackHole_VacuumForceField");
        ffObj.transform.SetParent(root.transform, false);
        ParticleSystemForceField ff = ffObj.AddComponent<ParticleSystemForceField>();
        ff.shape = ParticleSystemForceFieldShape.Sphere;
        ff.startRange = 0.0f;
        ff.endRange = 9.5f;
        ff.gravity = -36.0f;
        ff.gravityFocus = 0.0f;
        ff.rotationSpeed = 4.8f;
        ff.drag = 0.85f;
        ff.multiplyDragByParticleVelocity = false;

        return SavePrefabAndDestroyTemp(root, path);
    }

    // =========================================================================
    // SPECIAL CRIMSON PICKUP & BARREL AURA PREFABS (3 — RED COUNTERPART TO HOLY PICKUP!)
    // =========================================================================
    private static GameObject BuildSpecialPickupIdleGlowPrefab(string path, Material matSeal, Material matMote, Material matPillar)
    {
        GameObject root = new GameObject("VFX_R6_SpecialMag_IdleGlow");

        // 1. Floor Crimson Sacred Halo (exact counterpart to Pickup_FloorSacredHalo)
        ParticleSystem halo = CreateChildPS(root.transform, "Pickup_FloorCrimsonHalo", matSeal, ParticleSystemRenderMode.HorizontalBillboard);
        halo.transform.localPosition = new Vector3(0f, -0.04f, 0f);
        var hMain = halo.main;
        hMain.duration = 2.4f;
        hMain.loop = true;
        hMain.prewarm = true;
        hMain.maxParticles = 3;
        hMain.startLifetime = 2.2f;
        hMain.startSpeed = 0f;
        hMain.startSize = 0.52f;
        hMain.startColor = new Color(1.0f, 0.16f, 0.12f, 0.95f);
        var hEm = halo.emission;
        hEm.rateOverTime = 1.2f;
        var hCol = halo.colorOverLifetime;
        hCol.enabled = true;
        hCol.color = MakeFadeGradient(new Color(1.0f, 0.14f, 0.10f, 0.95f), 0.22f, 0.72f);

        // 2. Rising Crimson Sparkles (exact counterpart to Pickup_RisingSparkles)
        ParticleSystem sparks = CreateChildPS(root.transform, "Pickup_RisingCrimsonSparkles", matMote);
        var sMain = sparks.main;
        sMain.duration = 2.0f;
        sMain.loop = true;
        sMain.prewarm = true;
        sMain.maxParticles = 22;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
        sMain.startColor = new Color(1.0f, 0.20f, 0.14f, 1f);
        var sEm = sparks.emission;
        sEm.rateOverTime = 13f;
        var sSh = sparks.shape;
        sSh.shapeType = ParticleSystemShapeType.Circle;
        sSh.radius = 0.20f;
        sparks.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var sCol = sparks.colorOverLifetime;
        sCol.enabled = true;
        sCol.color = MakeFadeGradient(new Color(1.0f, 0.18f, 0.12f, 1f), 0.15f, 0.70f);

        // 3. Soft Crimson Light Beam Wisp (exact counterpart to LightBeam_Wisp — helps spot it in the dark without a flashlight!)
        ParticleSystem beam = CreateChildPS(root.transform, "LightBeam_CrimsonWisp", matPillar, ParticleSystemRenderMode.VerticalBillboard);
        beam.transform.localPosition = new Vector3(0f, 0.26f, 0f);
        var bMain = beam.main;
        bMain.duration = 2.4f;
        bMain.loop = true;
        bMain.prewarm = true;
        bMain.maxParticles = 4;
        bMain.startLifetime = 2.0f;
        bMain.startSpeed = 0f;
        bMain.startSize3D = true;
        bMain.startSizeX = 0.28f;
        bMain.startSizeY = 0.85f;
        bMain.startSizeZ = 0.28f;
        bMain.startColor = new Color(1.0f, 0.14f, 0.10f, 0.75f);
        var bEm = beam.emission;
        bEm.rateOverTime = 1.6f;
        var bCol = beam.colorOverLifetime;
        bCol.enabled = true;
        bCol.color = MakeFadeGradient(new Color(1.0f, 0.14f, 0.10f, 0.75f), 0.25f, 0.75f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildSpecialPickupBurstPrefab(string path, Material matCross, Material matRing, Material matMote)
    {
        GameObject root = new GameObject("VFX_R6_SpecialMag_PickupBurst");

        ParticleSystem cross = CreateChildPS(root.transform, "Pickup_CrimsonCrossGlint", matCross);
        var cMain = cross.main;
        cMain.duration = 0.8f;
        cMain.loop = false;
        cMain.maxParticles = 2;
        cMain.startLifetime = 0.55f;
        cMain.startSpeed = 0f;
        cMain.startSize = 0.36f;
        var cEm = cross.emission;
        cEm.rateOverTime = 0f;
        cEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var cCol = cross.colorOverLifetime;
        cCol.enabled = true;
        cCol.color = MakeFadeGradient(new Color(1.0f, 0.18f, 0.12f, 1f), 0.10f, 0.45f);

        ParticleSystem ring = CreateChildPS(root.transform, "Pickup_CrimsonChimeRing", matRing);
        var rMain = ring.main;
        rMain.duration = 0.8f;
        rMain.loop = false;
        rMain.maxParticles = 2;
        rMain.startLifetime = 0.50f;
        rMain.startSpeed = 0f;
        rMain.startSize = 0.44f;
        var rEm = ring.emission;
        rEm.rateOverTime = 0f;
        rEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var rSize = ring.sizeOverLifetime;
        rSize.enabled = true;
        rSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 1.35f)));
        var rCol = ring.colorOverLifetime;
        rCol.enabled = true;
        rCol.color = MakeFadeGradient(new Color(1.0f, 0.15f, 0.12f, 1f), 0.10f, 0.45f);

        ParticleSystem sparks = CreateChildPS(root.transform, "Pickup_CrimsonSparks", matMote);
        var sMain = sparks.main;
        sMain.duration = 0.9f;
        sMain.loop = false;
        sMain.maxParticles = 22;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.75f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
        var sEm = sparks.emission;
        sEm.rateOverTime = 0f;
        sEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
        var sSh = sparks.shape;
        sSh.shapeType = ParticleSystemShapeType.Sphere;
        sSh.radius = 0.06f;
        var sCol = sparks.colorOverLifetime;
        sCol.enabled = true;
        sCol.color = MakeFadeGradient(new Color(1.0f, 0.20f, 0.14f, 1f), 0.08f, 0.55f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildSpecialBarrelAuraPrefab(string path, Material matSeal, Material matMote)
    {
        GameObject root = new GameObject("VFX_R6_SpecialBarrelAura");

        ParticleSystem halo = CreateChildPS(root.transform, "SpecialReady_CrimsonHalo", matSeal);
        var hMain = halo.main;
        hMain.duration = 1.6f;
        hMain.loop = true;
        hMain.maxParticles = 3;
        hMain.startLifetime = 1.4f;
        hMain.startSpeed = 0f;
        hMain.startSize = 0.11f;
        var hEm = halo.emission;
        hEm.rateOverTime = 2.0f;
        var hCol = halo.colorOverLifetime;
        hCol.enabled = true;
        hCol.color = MakeFadeGradient(new Color(1.0f, 0.16f, 0.12f, 0.85f), 0.20f, 0.70f);

        ParticleSystem motes = CreateChildPS(root.transform, "SpecialReady_CrimsonMotes", matMote);
        var mMain = motes.main;
        mMain.duration = 1.6f;
        mMain.loop = true;
        mMain.maxParticles = 14;
        mMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.0f);
        mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
        mMain.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.032f);
        var mEm = motes.emission;
        mEm.rateOverTime = 10f;
        var mSh = motes.shape;
        mSh.shapeType = ParticleSystemShapeType.Sphere;
        mSh.radius = 0.045f;
        var mCol = motes.colorOverLifetime;
        mCol.enabled = true;
        mCol.color = MakeFadeGradient(new Color(1.0f, 0.18f, 0.12f, 0.95f), 0.15f, 0.65f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    // =========================================================================
    // SPECIAL FINAL MAGAZINE PICKUP + HOLY PISTOL + SCENE WIRING
    // =========================================================================
    private static HolyBulletPickup CreateOrUpdateSpecialPickupPrefab(GameObject crimsonIdleGlow, GameObject crimsonPickupBurst)
    {
        if (File.Exists(k_SpecialPickupPrefabPath))
        {
            AssetDatabase.DeleteAsset(k_SpecialPickupPrefabPath);
        }

        if (!AssetDatabase.CopyAsset(k_NormalPickupPrefabPath, k_SpecialPickupPrefabPath))
        {
            throw new System.Exception("Failed to clone HolyBulletPickup.prefab to " + k_SpecialPickupPrefabPath);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(k_SpecialPickupPrefabPath);
        try
        {
            root.name = "SpecialFinalBulletPickup";
            HolyBulletPickup pickup = root.GetComponent<HolyBulletPickup>();
            if (pickup == null)
                throw new System.Exception("HolyBulletPickup component missing on cloned SpecialFinalBulletPickup.prefab");

            SerializedObject so = new SerializedObject(pickup);
            so.FindProperty("isSpecialFinalBullet").boolValue = true;
            so.FindProperty("ammoAmount").intValue = 1;
            so.FindProperty("requireEmptyPistolToGrab").boolValue = false;
            so.FindProperty("idleGlowVfxPrefab").objectReferenceValue = crimsonIdleGlow;
            so.FindProperty("pickupBurstVfxPrefab").objectReferenceValue = crimsonPickupBurst;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, k_SpecialPickupPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return AssetDatabase.LoadAssetAtPath<HolyBulletPickup>(k_SpecialPickupPrefabPath);
    }

    private static void WireSpecialVfxToHolyPistol(GameObject specialBarrelAura, GameObject wallCrater, GameObject wallDebris, GameObject cloakTear)
    {
        GameObject pistolRoot = PrefabUtility.LoadPrefabContents(k_HolyPistolPrefabPath);
        try
        {
            HolyPistolVFXHandler vfx = pistolRoot.GetComponent<HolyPistolVFXHandler>();
            if (vfx != null)
            {
                SerializedObject so = new SerializedObject(vfx);
                AssignObjProp(so, "specialFinalBarrelAuraPrefab", specialBarrelAura);
                AssignObjProp(so, "specialWallCraterScorchPrefab", wallCrater);
                AssignObjProp(so, "specialWallDebrisBurstPrefab", wallDebris);
                AssignObjProp(so, "specialCloakVeilTearPrefab", cloakTear);
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(pistolRoot, k_HolyPistolPrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(pistolRoot);
        }
    }

    private static void AssignObjProp(SerializedObject so, string propName, Object val)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null) prop.objectReferenceValue = val;
    }

    private static Material CreateOrUpdateWallCraterMat(string name, Shader shader)
    {
        string path = k_MatFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.enableInstancing = true;
        }

        mat.SetColor("_SootColor", new Color(0.035f, 0.012f, 0.010f, 0.96f));
        mat.SetColor("_CrimsonColor", new Color(1.0f, 0.08f, 0.02f, 1.0f));
        mat.SetColor("_OrangeColor", new Color(1.0f, 0.44f, 0.04f, 1.0f));
        mat.SetColor("_HotCoreColor", new Color(1.0f, 0.96f, 0.62f, 1.0f));
        mat.SetFloat("_HeatBoost", 3.2f);
        mat.SetFloat("_CrackCount", 11.0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateDebrisChunkMat(string name, Shader shader)
    {
        string path = k_MatFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.enableInstancing = true;
        }

        mat.SetColor("_RockColor", new Color(0.06f, 0.028f, 0.024f, 1.0f));
        mat.SetColor("_MoltenEdgeColor", new Color(1.0f, 0.24f, 0.04f, 1.0f));
        mat.SetFloat("_EdgeGlowStrength", 2.0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject BuildWallMoltenCraterPrefab(string path, Mesh unitQuad, Material matCrater)
    {
        GameObject root = new GameObject("VFX_R6_WallImpact_MoltenCraterScorch");

        // Flat surface-pinned Quad mesh particle so the scorched crater & branching molten cracks NEVER tilt off the wall in VR!
        ParticleSystem ps = CreateChildPS(root.transform, "WallCrater_MoltenFissures", matCrater, ParticleSystemRenderMode.Mesh);
        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.mesh = unitQuad;
        pr.alignment = ParticleSystemRenderSpace.Local;

        var main = ps.main;
        main.duration = 4.6f;
        main.loop = false;
        main.maxParticles = 2;
        main.startLifetime = 4.5f;
        main.startSpeed = 0f;
        main.startSize = 1.65f;
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = Color.white;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0.00f, 0.42f),
            new Keyframe(0.05f, 1.00f),
            new Keyframe(1.00f, 1.04f)));

        // High alpha at impact = blinding white-gold lightning cracks; gradually cools into dark smoldering crimson & fades!
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] {
                new GradientAlphaKey(1.00f, 0.00f),
                new GradientAlphaKey(0.95f, 0.18f),
                new GradientAlphaKey(0.68f, 0.55f),
                new GradientAlphaKey(0.32f, 0.82f),
                new GradientAlphaKey(0.00f, 1.00f)
            });
        col.color = new ParticleSystem.MinMaxGradient(g);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildWallFieryDebrisPrefab(string path, Material matBlast, Material matDebris, Material matSparks)
    {
        GameObject root = new GameObject("VFX_R6_WallImpact_FieryDebrisBurst");

        // 1. Immediate incandescent crimson-gold blast core flash
        ParticleSystem flash = CreateChildPS(root.transform, "WallImpact_MoltenFireFlash", matBlast);
        var fMain = flash.main;
        fMain.duration = 0.65f;
        fMain.loop = false;
        fMain.maxParticles = 3;
        fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.45f);
        fMain.startSpeed = 0f;
        fMain.startSize = new ParticleSystem.MinMaxCurve(0.95f, 1.35f);
        fMain.startColor = new Color(1.0f, 0.72f, 0.22f, 1f);
        var fEm = flash.emission;
        fEm.rateOverTime = 0f;
        fEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
        var fSize = flash.sizeOverLifetime;
        fSize.enabled = true;
        fSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 1.35f)));
        var fCol = flash.colorOverLifetime;
        fCol.enabled = true;
        fCol.color = MakeFadeGradient(new Color(1.0f, 0.62f, 0.16f, 1f), 0.06f, 0.35f);

        // 2. Flying jagged dark charred rock chunks with glowing molten rims (matching your reference image!)
        ParticleSystem debris = CreateChildPS(root.transform, "WallImpact_CharredRockDebris", matDebris);
        var dMain = debris.main;
        dMain.duration = 1.8f;
        dMain.loop = false;
        dMain.simulationSpace = ParticleSystemSimulationSpace.World;
        dMain.maxParticles = 32;
        dMain.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
        dMain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 5.2f);
        dMain.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.135f);
        dMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        dMain.gravityModifier = 0.95f;
        var dEm = debris.emission;
        dEm.rateOverTime = 0f;
        dEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        var dSh = debris.shape;
        dSh.shapeType = ParticleSystemShapeType.Cone;
        dSh.angle = 62f;
        dSh.radius = 0.14f;
        var dRot = debris.rotationOverLifetime;
        dRot.enabled = true;
        dRot.z = new ParticleSystem.MinMaxCurve(-6.5f, 6.5f);
        var dCol = debris.colorOverLifetime;
        dCol.enabled = true;
        dCol.color = MakeFadeGradient(Color.white, 0.03f, 0.72f);

        // 3. Blazing fiery embers & molten sparks spraying off the blasted wall
        ParticleSystem sparks = CreateChildPS(root.transform, "WallImpact_MoltenSparks", matSparks);
        var sMain = sparks.main;
        sMain.duration = 1.6f;
        sMain.loop = false;
        sMain.simulationSpace = ParticleSystemSimulationSpace.World;
        sMain.maxParticles = 48;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 6.0f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.10f);
        sMain.gravityModifier = 0.35f;
        var sEm = sparks.emission;
        sEm.rateOverTime = 0f;
        sEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 44) });
        var sSh = sparks.shape;
        sSh.shapeType = ParticleSystemShapeType.Cone;
        sSh.angle = 68f;
        sSh.radius = 0.12f;
        var sCol = sparks.colorOverLifetime;
        sCol.enabled = true;
        sCol.color = MakeFadeGradient(new Color(1.0f, 0.56f, 0.14f, 1f), 0.04f, 0.52f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    private static GameObject BuildCloakVeilTearPrefab(string path, Material matVeilTear, Material matVioletShard, Material matCrimsonSpark)
    {
        GameObject root = new GameObject("VFX_R6_CloakImpact_CrimsonVeilTear");

        // 1. Blazing jagged crimson-and-white-gold reality tear + shattering dark-violet cloak ring
        ParticleSystem rift = CreateChildPS(root.transform, "VeilTear_CrimsonRift", matVeilTear);
        var rMain = rift.main;
        rMain.duration = 1.4f;
        rMain.loop = false;
        rMain.maxParticles = 3;
        rMain.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.15f);
        rMain.startSpeed = 0f;
        rMain.startSize = new ParticleSystem.MinMaxCurve(1.45f, 1.85f);
        rMain.startColor = Color.white;
        var rEm = rift.emission;
        rEm.rateOverTime = 0f;
        rEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
        var rSize = rift.sizeOverLifetime;
        rSize.enabled = true;
        rSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0.00f, 0.20f),
            new Keyframe(0.18f, 1.05f),
            new Keyframe(0.70f, 1.12f),
            new Keyframe(1.00f, 0.05f)));
        var rCol = rift.colorOverLifetime;
        rCol.enabled = true;
        rCol.color = MakeFadeGradient(Color.white, 0.08f, 0.62f);

        // 2. Shattering spectral violet cloak fragments bursting outward
        ParticleSystem shards = CreateChildPS(root.transform, "VeilTear_VioletCloakShards", matVioletShard);
        var vMain = shards.main;
        vMain.duration = 1.5f;
        vMain.loop = false;
        vMain.simulationSpace = ParticleSystemSimulationSpace.World;
        vMain.maxParticles = 32;
        vMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        vMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
        vMain.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.18f);
        var vEm = shards.emission;
        vEm.rateOverTime = 0f;
        vEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        var vSh = shards.shape;
        vSh.shapeType = ParticleSystemShapeType.Sphere;
        vSh.radius = 0.22f;
        var vNoise = shards.noise;
        vNoise.enabled = true;
        vNoise.strength = 0.55f;
        vNoise.frequency = 1.2f;
        var vCol = shards.colorOverLifetime;
        vCol.enabled = true;
        vCol.color = MakeFadeGradient(new Color(0.68f, 0.28f, 1.0f, 1f), 0.08f, 0.55f);

        // 3. Fiery crimson-gold sparks exploding out of the torn reality veil
        ParticleSystem sparks = CreateChildPS(root.transform, "VeilTear_CrimsonSparks", matCrimsonSpark);
        var sMain = sparks.main;
        sMain.duration = 1.4f;
        sMain.loop = false;
        sMain.simulationSpace = ParticleSystemSimulationSpace.World;
        sMain.maxParticles = 36;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.5f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
        var sEm = sparks.emission;
        sEm.rateOverTime = 0f;
        sEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });
        var sSh = sparks.shape;
        sSh.shapeType = ParticleSystemShapeType.Sphere;
        sSh.radius = 0.16f;
        var sCol = sparks.colorOverLifetime;
        sCol.enabled = true;
        sCol.color = MakeFadeGradient(new Color(1.0f, 0.28f, 0.14f, 1f), 0.06f, 0.55f);

        return SavePrefabAndDestroyTemp(root, path);
    }

    [MenuItem("HouseOfGhosts/Round 6/Build Round 6 VFX Test Showcase Scene")]
    public static string BuildRound6TestShowcaseScene()
    {
        EnsureDirectories();
        string originalScenePath = EditorSceneManager.GetActiveScene().path;
        if (!string.IsNullOrEmpty(originalScenePath))
        {
            EditorSceneManager.SaveOpenScenes();
        }

        Scene showcaseScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Dark moody horror studio lighting matching HolyPistolVFX_TestShowcase
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.055f, 0.048f, 0.068f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.025f, 0.020f, 0.032f, 1f);
        RenderSettings.fogDensity = 0.032f;

        // 1. Studio Camera
        GameObject camObj = new GameObject("Showcase Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.022f, 0.018f, 0.030f, 1f);
        cam.fieldOfView = 52f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 60f;
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();

        // 2. Subtle Studio Key + Rim Lights
        GameObject keyLightObj = new GameObject("Studio_MoonKeyLight");
        keyLightObj.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        Light keyLight = keyLightObj.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.color = new Color(0.72f, 0.78f, 0.96f, 1f);
        keyLight.intensity = 0.42f;

        GameObject stageLightObj = new GameObject("Studio_StageAccentLight");
        stageLightObj.transform.position = new Vector3(0f, 3.2f, 3.2f);
        Light stageLight = stageLightObj.AddComponent<Light>();
        stageLight.type = LightType.Point;
        stageLight.color = new Color(1.0f, 0.45f, 0.35f, 1f);
        stageLight.range = 9f;
        stageLight.intensity = 1.6f;

        // 3. Studio Floor, Stand & Wall Target (reusing existing Showcase materials!)
        Material matFloor = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/TestShowcase/Mat_ShowcaseFloor.mat");
        Material matWall = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/TestShowcase/Mat_ShowcaseWall.mat");
        Material matStand = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/TestShowcase/Mat_ShowcaseStand.mat");

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Studio_Floor";
        floor.transform.position = new Vector3(0f, -0.05f, 2.5f);
        floor.transform.localScale = new Vector3(16f, 0.1f, 16f);
        if (matFloor != null) floor.GetComponent<MeshRenderer>().sharedMaterial = matFloor;

        GameObject pistolStand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pistolStand.name = "Pistol_Stand";
        pistolStand.transform.position = new Vector3(0f, 0.50f, 0f);
        pistolStand.transform.localScale = new Vector3(0.32f, 0.50f, 0.32f);
        if (matStand != null) pistolStand.GetComponent<MeshRenderer>().sharedMaterial = matStand;

        // Pistol Visual on Stand (Glock19 visual!)
        GameObject pistolPivot = new GameObject("Showcase_HolyPistol");
        pistolPivot.transform.position = new Vector3(0f, 1.10f, 0f);
        GameObject glockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HouseOfGhosts/Ferron/Models/Prefabs/Glock19.prefab");
        if (glockPrefab != null)
        {
            GameObject glockVis = (GameObject)PrefabUtility.InstantiatePrefab(glockPrefab);
            glockVis.transform.SetParent(pistolPivot.transform, false);
            glockVis.transform.localPosition = Vector3.zero;
            glockVis.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }
        GameObject muzzleObj = new GameObject("MuzzlePoint");
        muzzleObj.transform.SetParent(pistolPivot.transform, false);
        muzzleObj.transform.localPosition = new Vector3(0f, 0.045f, 0.13f);

        // Crimson Special Magazine Stand beside the Pistol
        GameObject magStand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        magStand.name = "CrimsonMag_Stand";
        magStand.transform.position = new Vector3(0.75f, 0.36f, 0.35f);
        magStand.transform.localScale = new Vector3(0.30f, 0.36f, 0.30f);
        if (matStand != null) magStand.GetComponent<MeshRenderer>().sharedMaterial = matStand;

        GameObject magAnchor = new GameObject("SpecialMag_PreviewAnchor");
        magAnchor.transform.position = new Vector3(0.75f, 0.80f, 0.35f);
        GameObject magModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HouseOfGhosts/Khamid/Prefabs/Magazine (1).prefab");
        if (magModel != null)
        {
            GameObject magVis = (GameObject)PrefabUtility.InstantiatePrefab(magModel);
            magVis.transform.SetParent(magAnchor.transform, false);
            magVis.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            magVis.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            magVis.transform.localScale = Vector3.one * 1.15f;
        }

        // 4. Showcase Ghost Stage Anchor + Test Dummy Ghost (using real GhostTarget + Mat_GhostSpectral!)
        GameObject ghostAnchor = new GameObject("Ghost_StageAnchor");
        ghostAnchor.transform.position = new Vector3(0f, 0f, 3.85f);

        GameObject ghostDummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        ghostDummy.name = "Showcase_GhostDummy";
        ghostDummy.transform.position = new Vector3(0f, 0.95f, 3.85f);
        ghostDummy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        ghostDummy.transform.localScale = new Vector3(0.62f, 0.92f, 0.62f);
        GhostTarget dummyTarget = ghostDummy.AddComponent<GhostTarget>();
        SerializedObject dtSo = new SerializedObject(dummyTarget);
        dtSo.FindProperty("isTestDummy").boolValue = true;
        dtSo.FindProperty("spectralMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/Materials/Mat_GhostSpectral.mat");
        dtSo.ApplyModifiedPropertiesWithoutUndo();

        // 5. Showcase Wall Target (for testing the Molten Crater Wall Miss!)
        GameObject wallRoot = new GameObject("Showcase_WallTarget");
        wallRoot.transform.position = new Vector3(0f, 1.55f, 4.35f);
        GameObject wallMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallMesh.name = "Wall_Backdrop";
        wallMesh.transform.SetParent(wallRoot.transform, false);
        wallMesh.transform.localScale = new Vector3(4.6f, 3.1f, 0.22f);
        if (matWall != null) wallMesh.GetComponent<MeshRenderer>().sharedMaterial = matWall;

        GameObject wallHitAnchor = new GameObject("Wall_ImpactPoint");
        wallHitAnchor.transform.SetParent(wallRoot.transform, false);
        wallHitAnchor.transform.localPosition = new Vector3(0f, -0.20f, -0.115f);
        wallHitAnchor.transform.localRotation = Quaternion.identity; // forward = +Z (into wall), so -forward = -Z (out toward player!)
        wallRoot.SetActive(false);

        // 6. Round 6 Finale Sequence + Showcase Controller + Survival Horror Crimson UI Toolkit HUD
        GameObject studioCtrlObj = new GameObject("Round6_VFXShowcaseController");
        Round6FinaleSequence seq = studioCtrlObj.AddComponent<Round6FinaleSequence>();
        SerializedObject seqSo = new SerializedObject(seq);
        seqSo.FindProperty("p1SuperHolyCrossPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P1Folder + "/VFX_R6_P1_SuperHolyCross.prefab");
        seqSo.FindProperty("p1GoldenExplosionWavePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P1Folder + "/VFX_R6_P1_GoldenExplosionWave.prefab");
        seqSo.FindProperty("p1CrimsonVortexRingPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P1Folder + "/VFX_R6_P1_CrimsonVortexRing.prefab");
        seqSo.FindProperty("p1CrimsonRisingDustPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P1Folder + "/VFX_R6_P1_CrimsonRisingDust.prefab");
        seqSo.FindProperty("p1AngrySpectralFacePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P1Folder + "/VFX_R6_P1_AngrySpectralFace.prefab");
        seqSo.FindProperty("p2BottomCrimsonSpikeRingPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P2Folder + "/VFX_R6_P2_BottomCrimsonSpikeRing.prefab");
        seqSo.FindProperty("p2TopCrimsonHaloRingPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P2Folder + "/VFX_R6_P2_TopCrimsonHaloRing.prefab");
        seqSo.FindProperty("p3CrimsonCageBarsPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P3Folder + "/VFX_R6_P3_CrimsonEnergyCageBars.prefab");
        seqSo.FindProperty("p3CageStruggleSparksPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P3Folder + "/VFX_R6_P3_CageStruggleSparks.prefab");
        seqSo.FindProperty("p4DisintegrationWhitePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P4Folder + "/VFX_R6_P4_Disintegration_White.prefab");
        seqSo.FindProperty("p4DisintegrationRedPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P4Folder + "/VFX_R6_P4_Disintegration_Red.prefab");
        seqSo.FindProperty("p5HolyExplosionBurstPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P5Folder + "/VFX_R6_P5_HolyExplosionBurst.prefab");
        seqSo.FindProperty("p5BlackHoleSingularityPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_P5Folder + "/VFX_R6_P5_BlackHoleSingularity.prefab");
        seqSo.ApplyModifiedPropertiesWithoutUndo();

        UIDocument hudDoc = studioCtrlObj.AddComponent<UIDocument>();
        hudDoc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/HouseOfGhosts/Khamid/UI/TestShowcase/ShowcasePanelSettings.asset");
        hudDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/HouseOfGhosts/Khamid/UI/TestShowcase/Round6ShowcaseHUD.uxml");

        Round6FinaleShowcaseController sc = studioCtrlObj.AddComponent<Round6FinaleShowcaseController>();
        SerializedObject scSo = new SerializedObject(sc);
        scSo.FindProperty("hudDocument").objectReferenceValue = hudDoc;
        scSo.FindProperty("showcaseCamera").objectReferenceValue = cam;
        scSo.FindProperty("pistolPivot").objectReferenceValue = pistolPivot.transform;
        scSo.FindProperty("pistolMuzzlePoint").objectReferenceValue = muzzleObj.transform;
        scSo.FindProperty("ghostStageAnchor").objectReferenceValue = ghostAnchor.transform;
        scSo.FindProperty("showcaseGhostTarget").objectReferenceValue = dummyTarget;
        scSo.FindProperty("showcaseWallRoot").objectReferenceValue = wallRoot;
        scSo.FindProperty("wallImpactPoint").objectReferenceValue = wallHitAnchor.transform;
        scSo.FindProperty("specialMagPreviewAnchor").objectReferenceValue = magAnchor.transform;
        scSo.FindProperty("finaleSequence").objectReferenceValue = seq;
        scSo.FindProperty("vfxMuzzleSolarCross").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/MuzzleFlash/VFX_HolyPistol_MuzzleFlash_SolarCross.prefab");
        scSo.FindProperty("vfxBulletTrailRibbon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/BulletTrail/VFXHolyPistolBulletTrailRibbon.prefab");
        scSo.FindProperty("vfxWallMoltenCraterScorch").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_WallImpactFolder + "/VFX_R6_WallImpact_MoltenCraterScorch.prefab");
        scSo.FindProperty("vfxWallFieryDebrisBurst").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_WallImpactFolder + "/VFX_R6_WallImpact_FieryDebrisBurst.prefab");
        scSo.FindProperty("vfxCloakCrimsonVeilTear").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_CloakImpactFolder + "/VFX_R6_CloakImpact_CrimsonVeilTear.prefab");
        scSo.FindProperty("vfxSpecialBarrelAura").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_SpecialFolder + "/VFX_R6_SpecialBarrelAura.prefab");
        scSo.FindProperty("vfxSpecialMagIdleGlow").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_SpecialFolder + "/VFX_R6_SpecialMag_IdleGlow.prefab");
        scSo.FindProperty("vfxSpecialMagPickupBurst").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(k_SpecialFolder + "/VFX_R6_SpecialMag_PickupBurst.prefab");
        scSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(showcaseScene, k_ShowcaseScenePath);
        AssetDatabase.SaveAssets();
        return "Created and saved " + k_ShowcaseScenePath + " (ready to press Play immediately)!";
    }

    private static string WireIntoActivePlaygroundScene(
        GameObject p1Cross, GameObject p1Explosion, GameObject p1VortexRing, GameObject p1RisingDust, GameObject p1AngryFace,
        GameObject p2BottomRing, GameObject p2TopRing,
        GameObject p3CageBars, GameObject p3StruggleSparks,
        GameObject p4DisintWhite, GameObject p4DisintRed,
        GameObject p5HolyBurst, GameObject p5BlackHole,
        HolyBulletPickup specialPickupAsset)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/HouseOfGhosts/Scenes/KhamidScenes/KhamidPlayground.unity")
        {
            return "Active scene is " + scene.path + " (skipped scene wiring; open KhamidPlayground.unity and re-run menu item to wire scene).";
        }

        RoundManager rm = Object.FindFirstObjectByType<RoundManager>();
        if (rm == null)
            return "RoundManager not found in KhamidPlayground.unity.";

        GameObject host = rm.gameObject;
        Round6FinaleSequence seq = host.GetComponent<Round6FinaleSequence>();
        if (seq == null) seq = host.AddComponent<Round6FinaleSequence>();

        SerializedObject seqSo = new SerializedObject(seq);
        seqSo.FindProperty("p1SuperHolyCrossPrefab").objectReferenceValue = p1Cross;
        seqSo.FindProperty("p1GoldenExplosionWavePrefab").objectReferenceValue = p1Explosion;
        seqSo.FindProperty("p1CrimsonVortexRingPrefab").objectReferenceValue = p1VortexRing;
        seqSo.FindProperty("p1CrimsonRisingDustPrefab").objectReferenceValue = p1RisingDust;
        seqSo.FindProperty("p1AngrySpectralFacePrefab").objectReferenceValue = p1AngryFace;
        seqSo.FindProperty("p2BottomCrimsonSpikeRingPrefab").objectReferenceValue = p2BottomRing;
        seqSo.FindProperty("p2TopCrimsonHaloRingPrefab").objectReferenceValue = p2TopRing;
        seqSo.FindProperty("p3CrimsonCageBarsPrefab").objectReferenceValue = p3CageBars;
        seqSo.FindProperty("p3CageStruggleSparksPrefab").objectReferenceValue = p3StruggleSparks;
        seqSo.FindProperty("p4DisintegrationWhitePrefab").objectReferenceValue = p4DisintWhite;
        seqSo.FindProperty("p4DisintegrationRedPrefab").objectReferenceValue = p4DisintRed;
        seqSo.FindProperty("p5HolyExplosionBurstPrefab").objectReferenceValue = p5HolyBurst;
        seqSo.FindProperty("p5BlackHoleSingularityPrefab").objectReferenceValue = p5BlackHole;
        seqSo.ApplyModifiedPropertiesWithoutUndo();

        Round6FinaleManager mgr = host.GetComponent<Round6FinaleManager>();
        if (mgr == null) mgr = host.AddComponent<Round6FinaleManager>();

        SerializedObject mgrSo = new SerializedObject(mgr);
        mgrSo.FindProperty("specialFinalBulletPrefab").objectReferenceValue = specialPickupAsset;
        mgrSo.FindProperty("roundManager").objectReferenceValue = rm;
        mgrSo.FindProperty("dangerMeter").objectReferenceValue = Object.FindFirstObjectByType<DangerMeter>();
        GhostAI gAI = Object.FindFirstObjectByType<GhostAI>();
        mgrSo.FindProperty("ghostAI").objectReferenceValue = gAI;
        mgrSo.FindProperty("ghostTarget").objectReferenceValue = gAI != null ? gAI.GetComponent<GhostTarget>() : null;
        mgrSo.FindProperty("bulletSpawner").objectReferenceValue = Object.FindFirstObjectByType<HolyBulletSpawner>();
        mgrSo.FindProperty("holyPistol").objectReferenceValue = Object.FindFirstObjectByType<HolyPistolController>();
        mgrSo.FindProperty("flashlightController").objectReferenceValue = Object.FindFirstObjectByType<FlashlightController>();
        mgrSo.FindProperty("flashlightDetector").objectReferenceValue = Object.FindFirstObjectByType<FlashlightCaptureDetector>();
        mgrSo.FindProperty("finaleSequence").objectReferenceValue = seq;
        mgrSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Wired Round6FinaleSequence (13/13 modular prefabs) + Round6FinaleManager onto RoundManager in KhamidPlayground.unity and saved scene!";
    }
}
#endif
