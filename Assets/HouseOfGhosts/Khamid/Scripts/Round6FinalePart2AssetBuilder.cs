#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Round 6 Finale PART 2 builder. Generates an improved, fully separate set of modular VFX prefabs in
/// Assets/HouseOfGhosts/Khamid/VFX/Round6FinalePart2/ (Part 1 stays untouched) plus a Part 2 test showcase scene.
/// All temporary objects are built inside a throw-away additive scene, so the scene you have open is never modified or saved.
/// </summary>
public static class Round6FinalePart2AssetBuilder
{
    private const string k_Root = "Assets/HouseOfGhosts/Khamid/VFX/Round6FinalePart2";
    private const string k_Mat = k_Root + "/Materials";
    private const string k_P1 = k_Root + "/Phase1_CrossImpact";
    private const string k_P2 = k_Root + "/Phase2_CounterRings";
    private const string k_P3 = k_Root + "/Phase3_CrimsonCage";
    private const string k_P4 = k_Root + "/Phase4_Disintegration";
    private const string k_P5 = k_Root + "/Phase5_BlackHoleFinale";
    private const string k_Wall = k_Root + "/WallImpact";
    private const string k_Cloak = k_Root + "/CloakImpact";
    private const string k_Pickup = k_Root + "/SpecialPickup";
    private const string k_Showcase = k_Root + "/TestShowcase";
    private const string k_ShowcaseScene = k_Showcase + "/Round6FinalePart2_TestShowcase.unity";
    private const string k_Part1HudPath = "Assets/HouseOfGhosts/Khamid/UI/TestShowcase/Round6ShowcaseHUD.uxml";
    private const string k_Part2HudPath = "Assets/HouseOfGhosts/Khamid/UI/TestShowcase/Round6Part2ShowcaseHUD.uxml";
    private const string k_HolyPistolPrefabPath = "Assets/HouseOfGhosts/Khamid/Prefabs/HolyPistol.prefab";
    private const string k_SpecialPickupPrefabPath = "Assets/HouseOfGhosts/Khamid/Prefabs/SpecialFinalBulletPickup.prefab";
    private const string k_PlaygroundScenePath = "Assets/HouseOfGhosts/Scenes/KhamidScenes/KhamidPlayground.unity";

    // Shader mode ids (must match Round6P2Particle.shader)
    private const float M_SoftGlow = 0f, M_Ember = 1f, M_Smoke = 2f, M_Band = 3f, M_Cross = 4f, M_Face = 5f, M_Arc = 6f,
                        M_Rift = 7f, M_Tooth = 8f, M_Ring = 9f, M_Pillar = 10f, M_CageBar = 11f, M_Shard = 12f,
                        M_Accretion = 13f, M_Supernova = 14f, M_RuneCircle = 15f, M_PlasmaOrb = 16f;

    // Palette (same as Part 1, just better quality)
    private static readonly Color Gold = new Color(1.0f, 0.62f, 0.12f, 1f);
    private static readonly Color GoldCore = new Color(1.0f, 0.95f, 0.75f, 1f);
    private static readonly Color Crimson = new Color(1.0f, 0.07f, 0.04f, 1f);
    private static readonly Color CrimsonCore = new Color(1.0f, 0.55f, 0.35f, 1f);
    private static readonly Color White = new Color(0.92f, 0.95f, 1.0f, 1f);
    private static readonly Color Violet = new Color(0.55f, 0.15f, 1.0f, 1f);
    private static readonly Color Orange = new Color(1.0f, 0.32f, 0.05f, 1f);
    private static readonly Color OrangeCore = new Color(1.0f, 0.8f, 0.4f, 1f);

    private static Shader s_Particle;
    private static Mesh s_Quad;

    private sealed class Mats
    {
        public Material GoldSpark, GoldEmber, GoldRing, GoldPillar, HolyCross, CrystalCross, HolyRuneHalo, HolyFloorCircle, HolyCrossRays, DemonSmoke, VortexSlash;
        public Material CrimsonBand, CrimsonTooth, CrimsonSpark, CrimsonEmber, CrimsonSmoke, AshSmoke, AngryFace;
        public Material CageBar, CageArc, CrimsonRing, CrimsonPillar, MagicRuneCircle, FieryTopBand, ClimbBoundBand;
        public Material WhiteMote, HolyFlash, HolyRing, HolySkyPillar, SupernovaRays, BHLensingHalo, HorizonGold, HorizonCrimson, BlackHole;
        public Material CorePlasmaSmoke, GroundDustSmoke, DeepShadowSmoke, FloorScorch, BaseFissures, HeatRippleRing, MoltenPoolGlow;
        public Material Rift, VioletSmoke, VioletShard;
        public Material VeilOrb, VeilOrbArc, VoidSmoke, VioletRibbon, VioletEmber, VioletGlitter, VeilShockRing, VeilFlashLine, VeilGroundGlow, VeilGroundRing, ScorchDot;
        public Material WallCrater, OrangeGlow, OrangeEmber, Rock;
    }

    private sealed class Meshes
    {
        public Mesh BandRing, BandRingThin, BandSmall, CageRingOuter, CageRingTop, CageClimbBound, HelixRibbons, CrystalCross, VortexSlash, AccretionDisc, SpikeTeeth, CageBars, Rock, Shard;
    }

    // =====================================================================================
    // ENTRY POINTS
    // =====================================================================================
    [MenuItem("HouseOfGhosts/Round 6/Part 2/Build Part 2 VFX Prefabs")]
    public static string BuildPart2Prefabs()
    {
        PrepareCommon();
        return RunInTemporaryScene(() => BuildAllPrefabs());
    }

    [MenuItem("HouseOfGhosts/Round 6/Part 2/Build Part 2 Test Showcase Scene")]
    public static string BuildPart2ShowcaseScene()
    {
        PrepareCommon();
        EnsurePart2Hud();

        Scene active = SceneManager.GetActiveScene();
        bool showcaseIsAlreadyOpen = false;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).path == k_ShowcaseScene)
            {
                showcaseIsAlreadyOpen = true;
                break;
            }
        }

        string result;
        if (showcaseIsAlreadyOpen)
        {
            Scene build = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PopulateShowcaseScene(build);
            EditorSceneManager.SaveScene(build, k_ShowcaseScene);
            AssetDatabase.SaveAssets();
            return "Rebuilt and saved open scene " + k_ShowcaseScene;
        }

        Scene additiveBuild = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(additiveBuild);
        try
        {
            PopulateShowcaseScene(additiveBuild);
            EditorSceneManager.SaveScene(additiveBuild, k_ShowcaseScene);
            result = "Saved " + k_ShowcaseScene;
        }
        finally
        {
            if (active.IsValid() && active.isLoaded)
                SceneManager.SetActiveScene(active);
            EditorSceneManager.CloseScene(additiveBuild, true);
        }
        AssetDatabase.SaveAssets();
        return result + " (your open scene was not modified).";
    }

    [MenuItem("HouseOfGhosts/Round 6/Part 2/Wire Part 2 Into Live Game")]
    public static string WirePart2IntoGame()
    {
        // 1. Wire Part 2 crimson pickup VFX onto SpecialFinalBulletPickup.prefab in place (preserves asset GUID)
        GameObject pickupRoot = PrefabUtility.LoadPrefabContents(k_SpecialPickupPrefabPath);
        try
        {
            HolyBulletPickup pickup = pickupRoot.GetComponent<HolyBulletPickup>();
            if (pickup == null)
                throw new System.Exception("HolyBulletPickup component missing on " + k_SpecialPickupPrefabPath);

            SerializedObject pso = new SerializedObject(pickup);
            pso.FindProperty("isSpecialFinalBullet").boolValue = true;
            pso.FindProperty("ammoAmount").intValue = 1;
            pso.FindProperty("requireEmptyPistolToGrab").boolValue = false;
            pso.FindProperty("idleGlowVfxPrefab").objectReferenceValue = L(k_Pickup + "/VFX_R6P2_SpecialMag_IdleGlow.prefab");
            pso.FindProperty("pickupBurstVfxPrefab").objectReferenceValue = L(k_Pickup + "/VFX_R6P2_SpecialMag_PickupBurst.prefab");
            pso.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(pickupRoot, k_SpecialPickupPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(pickupRoot);
        }

        // 2. Wire Part 2 special barrel aura, wall crater/debris, and cloak veil tear onto HolyPistol.prefab
        GameObject pistolRoot = PrefabUtility.LoadPrefabContents(k_HolyPistolPrefabPath);
        try
        {
            HolyPistolVFXHandler vfx = pistolRoot.GetComponent<HolyPistolVFXHandler>();
            if (vfx == null)
                throw new System.Exception("HolyPistolVFXHandler component missing on " + k_HolyPistolPrefabPath);

            SerializedObject vso = new SerializedObject(vfx);
            vso.FindProperty("specialFinalBarrelAuraPrefab").objectReferenceValue = L(k_Pickup + "/VFX_R6P2_SpecialBarrelAura.prefab");
            vso.FindProperty("specialWallCraterScorchPrefab").objectReferenceValue = L(k_Wall + "/VFX_R6P2_WallImpact_MoltenCraterScorch.prefab");
            vso.FindProperty("specialWallDebrisBurstPrefab").objectReferenceValue = L(k_Wall + "/VFX_R6P2_WallImpact_FieryDebrisBurst.prefab");
            vso.FindProperty("specialCloakVeilTearPrefab").objectReferenceValue = L(k_Cloak + "/VFX_R6P2_CloakImpact_CrimsonVeilTear.prefab");
            vso.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(pistolRoot, k_HolyPistolPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(pistolRoot);
        }

        // 3. Wire all 13 Part 2 boss-finale VFX prefabs into KhamidPlayground.unity without disturbing the open scene
        Scene prevActive = SceneManager.GetActiveScene();
        bool alreadyOpen = false;
        Scene playground = default;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.path == k_PlaygroundScenePath)
            {
                playground = s;
                alreadyOpen = true;
                break;
            }
        }
        if (!alreadyOpen)
            playground = EditorSceneManager.OpenScene(k_PlaygroundScenePath, OpenSceneMode.Additive);

        try
        {
            RoundManager rm = FindInScene<RoundManager>(playground);
            if (rm == null)
                throw new System.Exception("RoundManager not found in " + k_PlaygroundScenePath);

            Round6FinaleSequence seq = rm.GetComponent<Round6FinaleSequence>();
            if (seq == null) seq = rm.gameObject.AddComponent<Round6FinaleSequence>();

            SerializedObject sso = new SerializedObject(seq);
            sso.FindProperty("p1SuperHolyCrossPrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_SuperHolyCross.prefab");
            sso.FindProperty("p1GoldenExplosionWavePrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_GoldenExplosionWave.prefab");
            sso.FindProperty("p1CrimsonVortexRingPrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_CrimsonVortexRing.prefab");
            sso.FindProperty("p1CrimsonRisingDustPrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_CrimsonRisingDust.prefab");
            sso.FindProperty("p1AngrySpectralFacePrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_AngrySpectralFace.prefab");
            sso.FindProperty("p2BottomCrimsonSpikeRingPrefab").objectReferenceValue = L(k_P2 + "/VFX_R6P2_P2_BottomCrimsonSpikeRing.prefab");
            sso.FindProperty("p2TopCrimsonHaloRingPrefab").objectReferenceValue = L(k_P2 + "/VFX_R6P2_P2_TopCrimsonHaloRing.prefab");
            sso.FindProperty("p3CrimsonCageBarsPrefab").objectReferenceValue = L(k_P3 + "/VFX_R6P2_P3_CrimsonEnergyCageBars.prefab");
            sso.FindProperty("p3CageStruggleSparksPrefab").objectReferenceValue = L(k_P3 + "/VFX_R6P2_P3_CageStruggleSparks.prefab");
            sso.FindProperty("p4DisintegrationWhitePrefab").objectReferenceValue = L(k_P4 + "/VFX_R6P2_P4_Disintegration_White.prefab");
            sso.FindProperty("p4DisintegrationRedPrefab").objectReferenceValue = L(k_P4 + "/VFX_R6P2_P4_Disintegration_Red.prefab");
            sso.FindProperty("p5HolyExplosionBurstPrefab").objectReferenceValue = L(k_P5 + "/VFX_R6P2_P5_HolyExplosionBurst.prefab");
            sso.FindProperty("p5BlackHoleSingularityPrefab").objectReferenceValue = L(k_P5 + "/VFX_R6P2_P5_BlackHoleSingularity.prefab");
            sso.ApplyModifiedPropertiesWithoutUndo();

            Round6FinaleManager mgr = rm.GetComponent<Round6FinaleManager>();
            if (mgr == null) mgr = rm.gameObject.AddComponent<Round6FinaleManager>();
            HolyBulletPickup specialPickupAsset = AssetDatabase.LoadAssetAtPath<HolyBulletPickup>(k_SpecialPickupPrefabPath);

            SerializedObject mso = new SerializedObject(mgr);
            mso.FindProperty("specialFinalBulletPrefab").objectReferenceValue = specialPickupAsset;
            mso.FindProperty("roundManager").objectReferenceValue = rm;
            mso.FindProperty("dangerMeter").objectReferenceValue = FindInScene<DangerMeter>(playground);
            GhostAI gAI = FindInScene<GhostAI>(playground);
            mso.FindProperty("ghostAI").objectReferenceValue = gAI;
            mso.FindProperty("ghostTarget").objectReferenceValue = gAI != null ? gAI.GetComponent<GhostTarget>() : null;
            mso.FindProperty("bulletSpawner").objectReferenceValue = FindInScene<HolyBulletSpawner>(playground);
            mso.FindProperty("holyPistol").objectReferenceValue = FindInScene<HolyPistolController>(playground);
            mso.FindProperty("flashlightController").objectReferenceValue = FindInScene<FlashlightController>(playground);
            mso.FindProperty("flashlightDetector").objectReferenceValue = FindInScene<FlashlightCaptureDetector>(playground);
            mso.FindProperty("finaleSequence").objectReferenceValue = seq;
            mso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
        }
        finally
        {
            if (prevActive.IsValid() && prevActive.isLoaded)
                SceneManager.SetActiveScene(prevActive);
            if (!alreadyOpen && playground.IsValid())
                EditorSceneManager.CloseScene(playground, true);
        }

        AssetDatabase.SaveAssets();
        return "Wired Part 2 VFX into SpecialFinalBulletPickup.prefab, HolyPistol.prefab, and KhamidPlayground.unity!";
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    private static void PrepareCommon()
    {
        foreach (string d in new[] { k_Root, k_Mat, k_P1, k_P2, k_P3, k_P4, k_P5, k_Wall, k_Cloak, k_Pickup, k_Showcase })
        {
            if (!Directory.Exists(d)) Directory.CreateDirectory(d);
        }
        AssetDatabase.Refresh();

        s_Particle = Shader.Find("HouseOfGhosts/Round6P2Particle");
        if (s_Particle == null) throw new System.Exception("Round6P2Particle shader not found / not compiled.");

        s_Quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        if (s_Quad == null)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            s_Quad = q.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(q);
        }
    }

    private static string RunInTemporaryScene(System.Func<string> work)
    {
        Scene active = SceneManager.GetActiveScene();
        Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        try
        {
            return work();
        }
        finally
        {
            if (active.IsValid() && active.isLoaded)
                SceneManager.SetActiveScene(active);
            EditorSceneManager.CloseScene(temp, true);
            AssetDatabase.SaveAssets();
        }
    }

    // =====================================================================================
    // PREFABS
    // =====================================================================================
    private static string BuildAllPrefabs()
    {
        Mats m = BuildMaterials();
        Meshes me = BuildMeshes();

        int count = 0;
        // Phase 1
        BuildP1Cross(m, me); count++;
        BuildP1Explosion(m); count++;
        BuildP1VortexRing(m, me); count++;
        BuildP1RisingDust(m); count++;
        BuildP1AngryFace(m); count++;
        // Phase 2
        BuildP2BottomRing(m, me); count++;
        BuildP2TopRing(m, me); count++;
        // Phase 3
        BuildP3CageBars(m, me); count++;
        BuildP3StruggleSparks(m); count++;
        // Phase 4
        BuildP4White(m); count++;
        BuildP4Red(m, me); count++;
        // Phase 5
        BuildP5HolyBurst(m); count++;
        BuildP5BlackHole(m, me); count++;
        // Impacts
        BuildWallCrater(m); count++;
        BuildWallDebris(m, me); count++;
        BuildCloakTear(m, me); count++;
        // Special pickup
        BuildPickupIdle(m); count++;
        BuildPickupBurst(m); count++;
        BuildBarrelAura(m); count++;

        return "Built " + count + " Part 2 modular VFX prefabs in " + k_Root;
    }

    // ---------------- Phase 1 ----------------
    private static void BuildP1Cross(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_P1_SuperHolyCross");

        // 1. True 3D double-beveled shimmering crystalline Holy Cross mesh (renders after smoke so it always blazes crisply in front!)
        AddMesh(root.transform, "HolyCross_Crystal3D", me.CrystalCross, m.CrystalCross, Vector3.zero, Vector3.zero, Vector3.one);

        // 2. Ornate 2D Golden Sacred Rune Halo framing the crystal intersection (rotated gently in Round6FinaleSequence)
        AddQuad(root.transform, "Cross_SacredRuneHalo", m.HolyRuneHalo, new Vector3(0f, 0.20f, 0.09f), Vector3.zero, new Vector3(1.18f, 1.18f, 1f));

        // 3. Soft golden radial sun-rays bursting out behind the crystal cross
        AddQuad(root.transform, "Cross_SunRays", m.HolyCrossRays, new Vector3(0f, 0.20f, 0.11f), Vector3.zero, new Vector3(2.35f, 2.35f, 1f));

        // 4. Vertical Divine Exorcism Beams shooting straight upward from the floor rune circle through the cross
        AddQuad(root.transform, "DivineBeam_A", m.GoldPillar, new Vector3(0f, 0.72f, 0.06f), Vector3.zero, new Vector3(0.46f, 3.65f, 1f));
        AddQuad(root.transform, "DivineBeam_B", m.GoldPillar, new Vector3(0f, 0.72f, 0.06f), new Vector3(0f, 90f, 0f), new Vector3(0.46f, 3.65f, 1f));
        AddQuad(root.transform, "DivineBeam_Wide", m.GoldPillar, new Vector3(0f, 0.58f, 0.12f), Vector3.zero, new Vector3(1.15f, 3.10f, 1f));

        ParticleSystem halo = PS(root.transform, "Cross_SoftHalo", m.GoldSpark);
        var hm = halo.main; Loop(hm, 2f, 4); hm.startLifetime = 1.2f; hm.startSpeed = 0f; hm.startSize = 2.15f; hm.startColor = new Color(1f, 0.72f, 0.24f, 0.34f);
        var he = halo.emission; he.rateOverTime = 3f; he.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        ColorFade(halo, new Color(1f, 0.76f, 0.28f), 0.25f, 0.7f);
        halo.transform.localPosition = new Vector3(0f, 0.20f, 0.10f);

        ParticleSystem motes = PS(root.transform, "Cross_RisingGoldMotes", m.GoldSpark);
        var mm = motes.main; Loop(mm, 2f, 52); mm.simulationSpace = ParticleSystemSimulationSpace.World;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.65f); mm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); mm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.075f);
        var me2 = motes.emission; me2.rateOverTime = 34f; me2.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });
        var ms = motes.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(1.05f, 1.85f, 0.25f);
        var mv = motes.velocityOverLifetime; mv.enabled = true; mv.space = ParticleSystemSimulationSpace.World; VelY(mv, 0.35f, 0.95f);
        ColorFade(motes, GoldCore, 0.12f, 0.62f);
        Noise(motes, 0.28f, 0.9f);
        Ext(motes);

        ParticleSystem glints = PS(root.transform, "Cross_RadiantSparks", m.GoldEmber, ParticleSystemRenderMode.Stretch);
        var gm = glints.main; Loop(gm, 2f, 34); gm.simulationSpace = ParticleSystemSimulationSpace.World;
        gm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f); gm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.15f); gm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.048f);
        var ge = glints.emission; ge.rateOverTime = 28f; ge.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
        var gs = glints.shape; gs.enabled = true; gs.shapeType = ParticleSystemShapeType.Box; gs.scale = new Vector3(1.1f, 1.75f, 0.14f);
        var gv = glints.velocityOverLifetime; gv.enabled = true; gv.space = ParticleSystemSimulationSpace.World; VelY(gv, 0.55f, 1.35f);
        Stretch(glints, 0.08f);
        ColorFade(glints, GoldCore, 0.08f, 0.6f);
        Ext(glints);

        Save(root, k_P1 + "/VFX_R6P2_P1_SuperHolyCross.prefab");
    }

    private static void BuildP1Explosion(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_P1_GoldenExplosionWave");

        ParticleSystem flash = PS(root.transform, "Explosion_SoftFlash", m.HolyFlash);
        var fm = flash.main; Once(fm, 0.6f, 2); fm.startLifetime = 0.34f; fm.startSpeed = 0f; fm.startSize = 2.0f;
        Burst(flash, 1);
        SizeCurve(flash, 0.35f, 1.0f, 1.25f);
        ColorFade(flash, new Color(1f, 0.85f, 0.5f), 0.04f, 0.3f);

        // Ground Anchor 1: Blazing Golden Holy Magic Rune Circle directly beneath the Crystal Cross (world y ≈ 0.015m)
        ParticleSystem floorCircle = PS(root.transform, "Explosion_HolyFloorCircle", m.HolyFloorCircle, ParticleSystemRenderMode.HorizontalBillboard);
        floorCircle.transform.localPosition = new Vector3(0f, -0.902f, 0f);
        var fcm = floorCircle.main; Once(fcm, 2.5f, 2); fcm.startLifetime = 2.35f; fcm.startSpeed = 0f; fcm.startSize = 2.75f;
        Burst(floorCircle, 1);
        var fcs = floorCircle.sizeOverLifetime; fcs.enabled = true;
        fcs.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.10f, 1.0f), new Keyframe(0.84f, 1.04f), new Keyframe(1f, 0.15f)));
        var fcr = floorCircle.rotationOverLifetime; fcr.enabled = true; fcr.z = new ParticleSystem.MinMaxCurve(0.85f);
        ColorFade(floorCircle, Color.white, 0.06f, 0.80f);

        // Ground Anchor 2: Subtle glowing floor heat fissures extending around the golden ritual circle
        ParticleSystem groundHeat = PS(root.transform, "Explosion_GroundHeatFissures", m.BaseFissures, ParticleSystemRenderMode.Mesh, setStreams: false);
        groundHeat.transform.localPosition = new Vector3(0f, -0.910f, 0f);
        groundHeat.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ParticleSystemRenderer ghr = groundHeat.GetComponent<ParticleSystemRenderer>();
        ghr.mesh = s_Quad;
        ghr.alignment = ParticleSystemRenderSpace.Local;
        var ghm = groundHeat.main; Once(ghm, 2.5f, 2); ghm.startLifetime = 2.3f; ghm.startSpeed = 0f; ghm.startSize = 3.15f;
        ghm.startRotation3D = true; ghm.startRotationX = 0f; ghm.startRotationY = 0f;
        ghm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(groundHeat, 1);
        ColorFade(groundHeat, new Color(1f, 0.88f, 0.65f, 0.68f), 0.08f, 0.78f);

        // Ground Anchor 3: Subtle warm atmospheric dust haze kicking up along the floor where the spinning orbit sweeps overhead
        ParticleSystem gDust = PS(root.transform, "Explosion_GroundRingDust", m.GroundDustSmoke);
        gDust.transform.localPosition = new Vector3(0f, -0.87f, 0f);
        var gdm = gDust.main; Loop(gdm, 2.2f, 22); gdm.simulationSpace = ParticleSystemSimulationSpace.World;
        gdm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f); gdm.startSpeed = 0f; gdm.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
        gdm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var gde = gDust.emission; gde.rateOverTime = 14f; gde.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        var gds = gDust.shape; gds.enabled = true; gds.shapeType = ParticleSystemShapeType.Circle; gds.radius = 1.18f; gds.radiusThickness = 0.18f; gds.rotation = new Vector3(90f, 0f, 0f);
        var gdv = gDust.velocityOverLifetime; gdv.enabled = true; gdv.space = ParticleSystemSimulationSpace.Local;
        gdv.radial = new ParticleSystem.MinMaxCurve(0.65f); gdv.orbitalY = new ParticleSystem.MinMaxCurve(2.0f); VelY(gdv, 0.10f, 0.34f);
        SizeCurve(gDust, 0.45f, 1.0f, 1.65f);
        ColorFade(gDust, new Color(1f, 0.78f, 0.45f, 0.36f), 0.16f, 0.50f);

        ParticleSystem ground = PS(root.transform, "Explosion_GroundShockRing", m.GoldRing, ParticleSystemRenderMode.HorizontalBillboard);
        ground.transform.localPosition = new Vector3(0f, -0.88f, 0f);
        var gm = ground.main; Once(gm, 1.2f, 3); gm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.0f); gm.startSpeed = 0f; gm.startSize = 3.8f;
        var ge = ground.emission; ge.rateOverTime = 0f; ge.SetBursts(new[] { new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.14f, 1) });
        SizeCurve(ground, 0.08f, 0.75f, 1.0f);
        ColorFade(ground, Gold, 0.04f, 0.45f);

        ParticleSystem air = PS(root.transform, "Explosion_AirShockRing", m.GoldRing);
        air.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        var am = air.main; Once(am, 0.8f, 2); am.startLifetime = 0.5f; am.startSpeed = 0f; am.startSize = 2.6f;
        Burst(air, 1);
        SizeCurve(air, 0.1f, 0.8f, 1.0f);
        ColorFade(air, new Color(1f, 0.8f, 0.4f), 0.04f, 0.4f);

        ParticleSystem embers = PS(root.transform, "Explosion_GoldEmbers", m.GoldEmber, ParticleSystemRenderMode.Stretch);
        var em = embers.main; Once(em, 1.6f, 70); em.simulationSpace = ParticleSystemSimulationSpace.World;
        em.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f); em.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f); em.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        em.gravityModifier = 0.45f;
        var ee = embers.emission; ee.rateOverTime = 0f; ee.SetBursts(new[] { new ParticleSystem.Burst(0f, 46), new ParticleSystem.Burst(0.12f, 20) });
        var es = embers.shape; es.enabled = true; es.shapeType = ParticleSystemShapeType.Hemisphere; es.radius = 0.25f; es.rotation = new Vector3(-90f, 0f, 0f);
        Stretch(embers, 0.09f);
        ColorFade(embers, Gold, 0.02f, 0.55f);
        Ext(embers);

        // Gravity Struggle: heavy falling embers showering down onto the golden floor circle to contrast rising trails above
        ParticleSystem falling = PS(root.transform, "Explosion_FallingEmbers", m.OrangeEmber, ParticleSystemRenderMode.Stretch);
        falling.transform.localPosition = new Vector3(0f, -0.18f, 0f);
        var flm = falling.main; Loop(flm, 2.2f, 55); flm.simulationSpace = ParticleSystemSimulationSpace.World;
        flm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f); flm.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.45f); flm.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.055f);
        flm.gravityModifier = 0.92f;
        var fle = falling.emission; fle.rateOverTime = 44f; fle.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });
        var fls = falling.shape; fls.enabled = true; fls.shapeType = ParticleSystemShapeType.Circle; fls.radius = 0.95f; fls.radiusThickness = 0.45f; fls.rotation = new Vector3(90f, 0f, 0f);
        var flc = falling.collision; flc.enabled = true; flc.type = ParticleSystemCollisionType.World; flc.mode = ParticleSystemCollisionMode.Collision3D;
        flc.dampen = 0.35f; flc.bounce = 0.42f; flc.lifetimeLoss = 0.1f; flc.quality = ParticleSystemCollisionQuality.Low; flc.maxCollisionShapes = 32; flc.radiusScale = 0.5f;
        Stretch(falling, 0.075f);
        ColorFade(falling, new Color(1f, 0.42f, 0.10f), 0.05f, 0.65f);
        Ext(falling);

        Save(root, k_P1 + "/VFX_R6P2_P1_GoldenExplosionWave.prefab");
    }

    private static void BuildP1VortexRing(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_P1_CrimsonVortexRing");

        // 1. Thick, aggressive multi-layered asymmetric slashing crimson orbital trails (not thin flat hoops!)
        AddMesh(root.transform, "VortexSlash_Main", me.VortexSlash, m.VortexSlash, Vector3.zero, Vector3.zero, Vector3.one);
        AddMesh(root.transform, "VortexBand_Core", me.BandRing, m.CrimsonBand, new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(1.06f, 0.85f, 1.06f));

        // 2. Opposing blazing energy-surge hotspot flares riding the leading slash crests (left/right whip peaks)
        AddQuad(root.transform, "Vortex_HotSpot_A", m.CrimsonSpark, new Vector3(1.12f, 0.02f, 0f), Vector3.zero, new Vector3(0.82f, 0.46f, 1f));
        AddQuad(root.transform, "Vortex_HotSpot_A2", m.CrimsonSpark, new Vector3(1.12f, 0.02f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.88f, 0.52f, 1f));
        AddQuad(root.transform, "Vortex_HotSpot_B", m.CrimsonSpark, new Vector3(-1.08f, -0.02f, 0f), Vector3.zero, new Vector3(0.76f, 0.42f, 1f));
        AddQuad(root.transform, "Vortex_HotSpot_B2", m.CrimsonSpark, new Vector3(-1.08f, -0.02f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.82f, 0.48f, 1f));

        // 3. Four chaotic crackling white-crimson orbital lightning arcs snapping along the spinning perimeter
        for (int i = 0; i < 4; i++)
        {
            float a = (i / 4f) * Mathf.PI * 2f + 0.35f;
            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            Vector3 pos = radial * 1.06f + Vector3.up * ((i % 2 == 0 ? 1f : -1f) * 0.05f);
            GameObject arc = AddQuad(root.transform, "OrbitArc_" + i, m.CageArc, pos, Vector3.zero, new Vector3(0.92f, 0.30f, 1f));
            arc.transform.localRotation = Quaternion.LookRotation(radial, Vector3.up);
            if (Vector3.Dot(arc.transform.right, tangent) < 0f)
                arc.transform.localRotation = Quaternion.LookRotation(-radial, Vector3.up);
        }

        // 4. Snappy aggressive tangential crimson & orange-white slash sparks whipping off the orbit (compact fiery streaks, not stiff laser rods)
        ParticleSystem trail = PS(root.transform, "Vortex_WhippedEmbers", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var tm = trail.main; Loop(tm, 2f, 130); tm.simulationSpace = ParticleSystemSimulationSpace.World;
        tm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.44f); tm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f); tm.startSize = new ParticleSystem.MinMaxCurve(0.026f, 0.062f);
        var te = trail.emission; te.rateOverTime = 165f;
        var ts = trail.shape; ts.enabled = true; ts.shapeType = ParticleSystemShapeType.Circle; ts.radius = 1.06f; ts.radiusThickness = 0.16f; ts.rotation = new Vector3(90f, 0f, 0f);
        var tv = trail.velocityOverLifetime; tv.enabled = true; tv.space = ParticleSystemSimulationSpace.Local; tv.orbitalY = new ParticleSystem.MinMaxCurve(7.5f); tv.radial = new ParticleSystem.MinMaxCurve(1.85f); VelY(tv, 0.10f, 0.65f);
        Stretch(trail, 0.042f);
        ColorFade(trail, new Color(1f, 0.26f, 0.10f), 0.04f, 0.50f);
        Ext(trail);

        Save(root, k_P1 + "/VFX_R6P2_P1_CrimsonVortexRing.prefab");
    }

    private static void BuildP1RisingDust(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_P1_CrimsonRisingDust");

        // Deep charcoal-crimson demonic smoke billows rising dramatically up behind the crystal cross into the demon
        ParticleSystem smoke = PS(root.transform, "Dust_SpiralCrimsonSmoke", m.DemonSmoke);
        var sm = smoke.main; Loop(sm, 2.4f, 58); sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(1.25f, 1.85f); sm.startSpeed = 0f; sm.startSize = new ParticleSystem.MinMaxCurve(0.46f, 0.86f);
        sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var se = smoke.emission; se.rateOverTime = 30f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
        var ss = smoke.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Circle; ss.radius = 0.58f; ss.radiusThickness = 0.42f; ss.rotation = new Vector3(90f, 0f, 0f);
        var sv = smoke.velocityOverLifetime; sv.enabled = true; sv.space = ParticleSystemSimulationSpace.Local;
        sv.orbitalY = new ParticleSystem.MinMaxCurve(2.4f); VelY(sv, 1.25f, 1.95f); sv.radial = new ParticleSystem.MinMaxCurve(0.14f);
        SizeCurve(smoke, 0.62f, 1.0f, 1.62f);
        var sr = smoke.rotationOverLifetime; sr.enabled = true; sr.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
        ColorFade(smoke, Color.white, 0.14f, 0.55f);
        Ext(smoke, 0.8f);

        // Rising golden & crimson energy trails soaring upward at the top to sell the exorcism struggle
        ParticleSystem embers = PS(root.transform, "Dust_RisingCrimsonEmbers", m.OrangeEmber, ParticleSystemRenderMode.Stretch);
        var em = embers.main; Loop(em, 2.4f, 130); em.simulationSpace = ParticleSystemSimulationSpace.World;
        em.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.65f); em.startSpeed = 0f; em.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.068f);
        var ee = embers.emission; ee.rateOverTime = 88f;
        var es = embers.shape; es.enabled = true; es.shapeType = ParticleSystemShapeType.Circle; es.radius = 0.68f; es.radiusThickness = 0.5f; es.rotation = new Vector3(90f, 0f, 0f);
        var ev = embers.velocityOverLifetime; ev.enabled = true; ev.space = ParticleSystemSimulationSpace.Local;
        ev.orbitalY = new ParticleSystem.MinMaxCurve(3.8f); VelY(ev, 1.85f, 3.05f); ev.radial = new ParticleSystem.MinMaxCurve(0.18f);
        Stretch(embers, 0.085f);
        ColorFade(embers, new Color(1f, 0.50f, 0.16f), 0.08f, 0.60f);
        Ext(embers);

        Save(root, k_P1 + "/VFX_R6P2_P1_CrimsonRisingDust.prefab");
    }

    private static void BuildP1AngryFace(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_P1_AngrySpectralFace");

        // 1. Dark charred crimson billowing demon smoke mass framing the face smoothly
        ParticleSystem back = PS(root.transform, "Face_BackSmoke", m.DemonSmoke);
        back.transform.localPosition = new Vector3(0f, 0.08f, 0.16f);
        var bm = back.main; Loop(bm, 2.2f, 24); bm.simulationSpace = ParticleSystemSimulationSpace.World;
        bm.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.55f); bm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f); bm.startSize = new ParticleSystem.MinMaxCurve(0.68f, 1.18f);
        bm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var be = back.emission; be.rateOverTime = 14f; be.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        var bs = back.shape; bs.enabled = true; bs.shapeType = ParticleSystemShapeType.Sphere; bs.radius = 0.44f;
        var bv = back.velocityOverLifetime; bv.enabled = true; bv.space = ParticleSystemSimulationSpace.Local; VelY(bv, 0.22f, 0.58f);
        SizeCurve(back, 0.72f, 1.05f, 1.40f);
        ColorFade(back, Color.white, 0.16f, 0.60f);

        // 2. Alpha-blended charred smoky-ember demon skull with molten eyes, fangs & golden holy burnaway edge
        AddQuad(root.transform, "AngryFace", m.AngryFace, Vector3.zero, Vector3.zero, new Vector3(1.52f, 1.52f, 1f));

        // 3. Swirling fiery embers & sparks tearing directly through the demonic features
        ParticleSystem wisps = PS(root.transform, "Face_EmberWisps", m.OrangeEmber, ParticleSystemRenderMode.Stretch);
        var wm = wisps.main; Loop(wm, 2f, 52); wm.simulationSpace = ParticleSystemSimulationSpace.World;
        wm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f); wm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f); wm.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.055f);
        var we = wisps.emission; we.rateOverTime = 46f; we.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
        var ws = wisps.shape; ws.enabled = true; ws.shapeType = ParticleSystemShapeType.Sphere; ws.radius = 0.56f;
        var wv = wisps.velocityOverLifetime; wv.enabled = true; wv.space = ParticleSystemSimulationSpace.Local;
        wv.orbitalY = new ParticleSystem.MinMaxCurve(3.4f); VelY(wv, 0.45f, 1.15f);
        Stretch(wisps, 0.085f);
        ColorFade(wisps, new Color(1f, 0.48f, 0.12f), 0.08f, 0.60f);
        Ext(wisps);

        // 4. Golden-white fizzling burnaway sparks right along the lower jaw where the Cross's holy light scorches the shadow
        ParticleSystem burnSparks = PS(root.transform, "Face_HolyBurnSparks", m.GoldSpark);
        burnSparks.transform.localPosition = new Vector3(0f, -0.44f, -0.02f);
        var bsm = burnSparks.main; Loop(bsm, 2f, 38); bsm.simulationSpace = ParticleSystemSimulationSpace.World;
        bsm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f); bsm.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f); bsm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
        var bse = burnSparks.emission; bse.rateOverTime = 42f;
        var bss = burnSparks.shape; bss.enabled = true; bss.shapeType = ParticleSystemShapeType.Box; bss.scale = new Vector3(0.62f, 0.14f, 0.14f);
        var bsv = burnSparks.velocityOverLifetime; bsv.enabled = true; bsv.space = ParticleSystemSimulationSpace.World; VelY(bsv, 0.35f, 0.95f);
        ColorFade(burnSparks, GoldCore, 0.05f, 0.55f);
        Noise(burnSparks, 0.45f, 2.2f);
        Ext(burnSparks);

        Save(root, k_P1 + "/VFX_R6P2_P1_AngrySpectralFace.prefab");
    }

    // ---------------- Phase 2 ----------------
    private static void BuildP2BottomRing(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_P2_BottomCrimsonSpikeRing");
        // Subtle broken circular symmetry on base bands & jagged flame spikes for organic ritual power
        AddMesh(root.transform, "Band_Main", me.CageRingOuter, m.FieryTopBand, Vector3.zero, Vector3.zero, Vector3.one);
        AddMesh(root.transform, "Band_Inner", me.BandRingThin, m.CrimsonBand, new Vector3(0f, 0.025f, 0f), new Vector3(0f, 38f, 0f), new Vector3(0.84f, 0.85f, 0.84f));
        AddMesh(root.transform, "Spike_Teeth", me.SpikeTeeth, m.CrimsonTooth, Vector3.zero, Vector3.zero, Vector3.one);

        // Centered multi-ring glowing arcane Magic Rune Circle rotating smoothly on the floor
        ParticleSystem floorRing = PS(root.transform, "Floor_GlyphRing", m.MagicRuneCircle, ParticleSystemRenderMode.HorizontalBillboard);
        floorRing.transform.localPosition = new Vector3(0f, -0.032f, 0f);
        var fm = floorRing.main; Loop(fm, 2f, 2); fm.startLifetime = 2.1f; fm.startSpeed = 0f; fm.startSize = 2.28f; fm.startColor = new Color(1f, 1f, 1f, 0.95f);
        var fe = floorRing.emission; fe.rateOverTime = 1.0f; fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var fr = floorRing.rotationOverLifetime; fr.enabled = true; fr.z = new ParticleSystem.MinMaxCurve(1.4f);
        ColorFade(floorRing, Color.white, 0.14f, 0.84f);

        // Ground Depth 1: Subtle glowing fissures extending outward past the base magic circle
        ParticleSystem baseFissures = PS(root.transform, "Floor_GlowingFissures", m.BaseFissures, ParticleSystemRenderMode.Mesh, setStreams: false);
        baseFissures.transform.localPosition = new Vector3(0f, -0.044f, 0f);
        baseFissures.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ParticleSystemRenderer bfr = baseFissures.GetComponent<ParticleSystemRenderer>();
        bfr.mesh = s_Quad;
        bfr.alignment = ParticleSystemRenderSpace.Local;
        var bfm = baseFissures.main; Once(bfm, 6.5f, 2); bfm.startLifetime = 6.2f; bfm.startSpeed = 0f; bfm.startSize = 2.75f;
        bfm.startRotation3D = true; bfm.startRotationX = 0f; bfm.startRotationY = 0f;
        bfm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(baseFissures, 1);
        var bfsz = baseFissures.sizeOverLifetime; bfsz.enabled = true;
        bfsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.14f, 1.0f), new Keyframe(1f, 1.06f)));
        ColorFade(baseFissures, new Color(1f, 1f, 1f, 0.82f), 0.12f, 0.85f);

        // Ground Depth 2: Expanding ground heat-shimmer ripple moving outward along the floor
        ParticleSystem heatRipple = PS(root.transform, "Floor_HeatRipple", m.HeatRippleRing, ParticleSystemRenderMode.HorizontalBillboard);
        heatRipple.transform.localPosition = new Vector3(0f, -0.036f, 0f);
        var hrm = heatRipple.main; Loop(hrm, 1.8f, 3); hrm.startLifetime = 1.35f; hrm.startSpeed = 0f; hrm.startSize = 3.10f;
        var hre = heatRipple.emission; hre.rateOverTime = 1.6f; hre.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        SizeCurve(heatRipple, 0.62f, 0.96f, 1.18f);
        ColorFade(heatRipple, new Color(1f, 0.52f, 0.18f, 0.42f), 0.14f, 0.45f);

        // Ground Depth 3: Subtle charred pebbles popping off the energized ground around the magic circle
        ParticleSystem pebbles = PS(root.transform, "Floor_PoppingPebbles", m.Rock, ParticleSystemRenderMode.Mesh, setStreams: false);
        pebbles.transform.localPosition = new Vector3(0f, -0.01f, 0f);
        ParticleSystemRenderer pbr = pebbles.GetComponent<ParticleSystemRenderer>();
        pbr.mesh = me.Rock;
        pbr.shadowCastingMode = ShadowCastingMode.Off;
        var pbm = pebbles.main; Loop(pbm, 2.5f, 18); pbm.simulationSpace = ParticleSystemSimulationSpace.World;
        pbm.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f); pbm.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.75f); pbm.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.045f);
        pbm.startRotation3D = true;
        pbm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        pbm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        pbm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        pbm.gravityModifier = 0.95f;
        var pbe = pebbles.emission; pbe.rateOverTime = 11f; pbe.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
        var pbs = pebbles.shape; pbs.enabled = true; pbs.shapeType = ParticleSystemShapeType.Circle; pbs.radius = 0.96f; pbs.radiusThickness = 0.28f; pbs.rotation = new Vector3(-90f, 0f, 0f);
        var pbv = pebbles.velocityOverLifetime; pbv.enabled = true; pbv.space = ParticleSystemSimulationSpace.Local;
        pbv.radial = new ParticleSystem.MinMaxCurve(0.45f); VelY(pbv, 0.4f, 0.95f);
        var pbc = pebbles.collision; pbc.enabled = true; pbc.type = ParticleSystemCollisionType.World; pbc.mode = ParticleSystemCollisionMode.Collision3D;
        pbc.dampen = 0.4f; pbc.bounce = 0.35f; pbc.lifetimeLoss = 0f; pbc.quality = ParticleSystemCollisionQuality.Low; pbc.maxCollisionShapes = 32; pbc.radiusScale = 0.6f;
        ColorFade(pebbles, Color.white, 0.05f, 0.78f);

        // Lower Transition 1: Intense molten energy pooling directly beneath the capsule base (keeps inner runes readable)
        ParticleSystem moltenPool = PS(root.transform, "Base_MoltenPool", m.MoltenPoolGlow, ParticleSystemRenderMode.HorizontalBillboard);
        moltenPool.transform.localPosition = new Vector3(0f, -0.024f, 0f);
        var mpm = moltenPool.main; Loop(mpm, 1.5f, 3); mpm.startLifetime = 1.15f; mpm.startSpeed = 0f; mpm.startSize = 0.98f;
        var mpe = moltenPool.emission; mpe.rateOverTime = 2.0f; mpe.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        SizeCurve(moltenPool, 0.82f, 1.04f, 0.92f);
        ColorFade(moltenPool, new Color(1f, 0.36f, 0.10f, 0.56f), 0.18f, 0.68f);

        // Lower Transition 2: Upward-climbing energetic threads bonding the base magic circle into the capsule
        ParticleSystem climbThreads = PS(root.transform, "Base_ClimbingThreads", m.GoldEmber, ParticleSystemRenderMode.Stretch);
        climbThreads.transform.localPosition = new Vector3(0f, -0.01f, 0f);
        var ctm = climbThreads.main; Loop(ctm, 2f, 64); ctm.simulationSpace = ParticleSystemSimulationSpace.World;
        ctm.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.72f); ctm.startSpeed = 0f; ctm.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.052f);
        var cte = climbThreads.emission; cte.rateOverTime = 72f; cte.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
        var cts = climbThreads.shape; cts.enabled = true; cts.shapeType = ParticleSystemShapeType.Circle; cts.radius = 0.46f; cts.radiusThickness = 0.35f; cts.rotation = new Vector3(90f, 0f, 0f);
        var ctv = climbThreads.velocityOverLifetime; ctv.enabled = true; ctv.space = ParticleSystemSimulationSpace.Local;
        ctv.radial = new ParticleSystem.MinMaxCurve(-0.42f); ctv.orbitalY = new ParticleSystem.MinMaxCurve(3.6f); VelY(ctv, 1.25f, 2.45f);
        Stretch(climbThreads, 0.095f);
        ColorFade(climbThreads, new Color(1f, 0.72f, 0.38f), 0.08f, 0.72f);
        Ext(climbThreads, 1.6f);

        // Phase 2 Stylized Core Variations (counter-rotated & gracefully turned off when Phase 3/4 cage takes over)
        GameObject p2Core = new GameObject("Phase2_CoreEffects");
        p2Core.transform.SetParent(root.transform, false);

        // Sweeping 3D fiery helical energy ribbons wrapping dramatically around both sides of the capsule
        AddMesh(p2Core.transform, "Phase2_HelixRibbons", me.HelixRibbons, m.ClimbBoundBand, Vector3.zero, Vector3.zero, Vector3.one);

        // Random explosive glowing red & orange sparks bursting outward from the capsule's center in all 3D directions
        ParticleSystem coreSparks = PS(p2Core.transform, "Base_CoreBurstSparks", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        coreSparks.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        var csm = coreSparks.main; Loop(csm, 1.8f, 85); csm.simulationSpace = ParticleSystemSimulationSpace.World;
        csm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.78f); csm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f); csm.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.056f);
        var cse = coreSparks.emission; cse.rateOverTime = 48f;
        cse.SetBursts(new[] { new ParticleSystem.Burst(0.15f, 18), new ParticleSystem.Burst(0.65f, 16), new ParticleSystem.Burst(1.20f, 20) });
        var css = coreSparks.shape; css.enabled = true; css.shapeType = ParticleSystemShapeType.Sphere; css.radius = 0.26f;
        Stretch(coreSparks, 0.075f);
        ColorFade(coreSparks, new Color(1f, 0.42f, 0.16f), 0.04f, 0.60f);
        Ext(coreSparks, 1.8f);

        // Fine curling translucent crimson fire wisps hugging the capsule silhouette
        ParticleSystem surfWisps = PS(p2Core.transform, "Base_SurfaceFireWisps", m.CorePlasmaSmoke, ParticleSystemRenderMode.Stretch);
        surfWisps.transform.localPosition = new Vector3(0f, 0.68f, 0f);
        var swm = surfWisps.main; Loop(swm, 2f, 28); swm.simulationSpace = ParticleSystemSimulationSpace.World;
        swm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f); swm.startSpeed = 0f; swm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        var swe = surfWisps.emission; swe.rateOverTime = 22f;
        var sws = surfWisps.shape; sws.enabled = true; sws.shapeType = ParticleSystemShapeType.Circle; sws.radius = 0.34f; sws.radiusThickness = 0.22f; sws.rotation = new Vector3(90f, 0f, 0f);
        var swv = surfWisps.velocityOverLifetime; swv.enabled = true; swv.space = ParticleSystemSimulationSpace.Local;
        swv.orbitalY = new ParticleSystem.MinMaxCurve(3.2f); VelY(swv, 0.75f, 1.55f);
        ParticleSystemRenderer swr = surfWisps.GetComponent<ParticleSystemRenderer>();
        swr.velocityScale = 0.24f; swr.lengthScale = 2.4f;
        ColorFade(surfWisps, new Color(1f, 0.14f, 0.05f, 0.28f), 0.18f, 0.55f);
        Noise(surfWisps, 0.28f, 1.2f);
        Ext(surfWisps, 1.5f);

        ParticleSystem orbit = PS(root.transform, "Ring_OrbitingMotes", m.OrangeEmber, ParticleSystemRenderMode.Stretch);
        var om = orbit.main; Loop(om, 2f, 60); om.simulationSpace = ParticleSystemSimulationSpace.World;
        om.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f); om.startSpeed = 0f; om.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        var oe = orbit.emission; oe.rateOverTime = 68f;
        var os = orbit.shape; os.enabled = true; os.shapeType = ParticleSystemShapeType.Circle; os.radius = 0.95f; os.radiusThickness = 0.08f; os.rotation = new Vector3(90f, 0f, 0f);
        var ov = orbit.velocityOverLifetime; ov.enabled = true; ov.space = ParticleSystemSimulationSpace.Local; ov.orbitalY = new ParticleSystem.MinMaxCurve(5.2f); VelY(ov, 0.25f, 0.85f);
        Stretch(orbit, 0.06f);
        ColorFade(orbit, new Color(1f, 0.55f, 0.18f), 0.1f, 0.55f);
        Ext(orbit);

        Save(root, k_P2 + "/VFX_R6P2_P2_BottomCrimsonSpikeRing.prefab");
    }

    private static void BuildP2TopRing(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_P2_TopCrimsonHaloRing");
        // Thicker, slightly asymmetric fiery swirling crown ring (breaks sterile circular symmetry)
        AddMesh(root.transform, "Halo_Band", me.CageRingTop, m.FieryTopBand, Vector3.zero, Vector3.zero, Vector3.one);
        AddMesh(root.transform, "Halo_BandInner", me.CageRingOuter, m.CrimsonBand, new Vector3(0f, -0.025f, 0f), new Vector3(2.5f, 75f, -2f), new Vector3(0.91f, 0.85f, 0.91f));
        AddMesh(root.transform, "Halo_FlameCrown", me.BandRingThin, m.ClimbBoundBand, new Vector3(0f, 0.035f, 0f), new Vector3(-2f, 140f, 2.5f), new Vector3(1.03f, 1.15f, 1.03f));

        // Upper Transition: 6 crackling lightning tether arcs bonding the floating halo directly to the capsule crown
        GameObject tetherGroup = new GameObject("Halo_TetherArcs");
        tetherGroup.transform.SetParent(root.transform, false);
        for (int i = 0; i < 6; i++)
        {
            float aTop = (i / 6f) * Mathf.PI * 2f;
            float aBot = aTop + 0.28f;
            Vector3 pTop = new Vector3(Mathf.Cos(aTop) * 0.84f, -0.02f, Mathf.Sin(aTop) * 0.84f);
            Vector3 pBot = new Vector3(Mathf.Cos(aBot) * 0.26f, -0.52f, Mathf.Sin(aBot) * 0.26f);
            Vector3 mid = (pTop + pBot) * 0.5f;
            Vector3 axisX = (pBot - pTop).normalized;
            float len = Vector3.Distance(pTop, pBot);
            Vector3 outward = new Vector3(mid.x, 0f, mid.z).normalized;
            Vector3 axisY = Vector3.Cross(outward, axisX).normalized;
            Vector3 axisZ = Vector3.Cross(axisX, axisY).normalized;
            GameObject tether = AddQuad(tetherGroup.transform, "TetherArc_" + i, m.CageArc, mid, Vector3.zero, new Vector3(len, 0.30f, 1f));
            tether.transform.localRotation = Quaternion.LookRotation(axisZ, axisY);
        }

        ParticleSystem drip = PS(root.transform, "Halo_DrippingEmbers", m.OrangeEmber, ParticleSystemRenderMode.Stretch);
        var dm = drip.main; Loop(dm, 2f, 45); dm.simulationSpace = ParticleSystemSimulationSpace.World;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); dm.startSpeed = 0f; dm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f); dm.gravityModifier = 0.35f;
        var de = drip.emission; de.rateOverTime = 38f;
        var ds = drip.shape; ds.enabled = true; ds.shapeType = ParticleSystemShapeType.Circle; ds.radius = 0.94f; ds.radiusThickness = 0.06f; ds.rotation = new Vector3(90f, 0f, 0f);
        Stretch(drip, 0.06f);
        ColorFade(drip, Orange, 0.05f, 0.55f);
        Ext(drip);

        Save(root, k_P2 + "/VFX_R6P2_P2_TopCrimsonHaloRing.prefab");
    }

    // ---------------- Phase 3 ----------------
    private static void BuildP3CageBars(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_P3_CrimsonEnergyCageBars");
        // Varied vertical beams: alternating thick anchor conduits & thinner energy filaments with climbing shader nodes
        AddMesh(root.transform, "Cage_Bars", me.CageBars, m.CageBar, Vector3.zero, Vector3.zero, Vector3.one);

        // Two circular structural energy bound rings that climb continuously up the cage height
        AddMesh(root.transform, "ClimbBound_A", me.CageClimbBound, m.ClimbBoundBand, new Vector3(0f, 0.45f, 0f), Vector3.zero, Vector3.one);
        AddMesh(root.transform, "ClimbBound_B", me.CageClimbBound, m.ClimbBoundBand, new Vector3(0f, 1.35f, 0f), new Vector3(0f, 120f, 0f), new Vector3(0.98f, 0.85f, 0.98f));

        // Fierce jagged lightning arcs jumping between neighbouring bars
        const int bars = 15;
        const float radius = 0.92f;
        Random.State prevState = Random.state;
        Random.InitState(6060);
        for (int i = 0; i < bars; i++)
        {
            float a0 = (i / (float)bars) * Mathf.PI * 2f;
            float a1 = ((i + 1) / (float)bars) * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
            Vector3 p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
            Vector3 mid = (p0 + p1) * 0.5f;
            float h = Random.Range(0.32f, 1.62f);
            float chord = Vector3.Distance(p0, p1) * 1.15f;
            Vector3 tangent = (p1 - p0).normalized;
            Vector3 outward = new Vector3(mid.x, 0f, mid.z).normalized;
            GameObject arc = AddQuad(root.transform, "Arc_" + i, m.CageArc, mid + Vector3.up * h, Vector3.zero, new Vector3(chord, 0.36f, 1f));
            arc.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
            if (Vector3.Dot(arc.transform.right, tangent) < 0f)
                arc.transform.localRotation = Quaternion.LookRotation(-outward, Vector3.up);
        }

        // Six jagged outward-snapping lightning tendrils arcing slightly past the outer cage perimeter
        for (int j = 0; j < 6; j++)
        {
            float a = (j / 6f) * Mathf.PI * 2f + 0.25f;
            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            float h = Random.Range(0.45f, 1.48f);
            float tilt = Random.Range(-22f, 22f);
            GameObject outerArc = AddQuad(root.transform, "OuterArc_" + j, m.CageArc, radial * (radius + 0.24f) + Vector3.up * h, Vector3.zero, new Vector3(0.68f, 0.32f, 1f));
            outerArc.transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, tilt);
        }
        Random.state = prevState;

        Save(root, k_P3 + "/VFX_R6P2_P3_CrimsonEnergyCageBars.prefab");
    }

    private static void BuildP3StruggleSparks(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_P3_CageStruggleSparks");

        ParticleSystem flash = PS(root.transform, "Impact_Flash", m.CrimsonSpark);
        var fm = flash.main; Once(fm, 0.4f, 2); fm.playOnAwake = false; fm.startLifetime = 0.16f; fm.startSpeed = 0f; fm.startSize = 0.55f;
        Burst(flash, 1);
        ColorFade(flash, new Color(1f, 0.35f, 0.2f), 0.02f, 0.3f);

        ParticleSystem sparks = PS(root.transform, "Impact_StretchedSparks", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var sm = sparks.main; Once(sm, 0.7f, 30); sm.playOnAwake = false; sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f); sm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.0f); sm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
        sm.gravityModifier = 0.6f;
        Burst(sparks, 24);
        var ss = sparks.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = 0.08f;
        Stretch(sparks, 0.07f);
        ColorFade(sparks, new Color(1f, 0.4f, 0.15f), 0.02f, 0.5f);
        Ext(sparks);

        Save(root, k_P3 + "/VFX_R6P2_P3_CageStruggleSparks.prefab");
    }

    // ---------------- Phase 4 (Floor-Origin Modular Ritual Core Feed, Upward Eruption, Ground & Contrast) ----------------
    private static void BuildP4White(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_P4_Disintegration_White");

        // 1. Base-to-Core Energy Feed: glowing streams pulling inward & upward from the floor runes directly into the core
        ParticleSystem runeFeed = PS(root.transform, "RuneFeed_CoreInflow", m.OrangeEmber, ParticleSystemRenderMode.Stretch);
        runeFeed.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        var rfm = runeFeed.main; Loop(rfm, 3f, 80); rfm.simulationSpace = ParticleSystemSimulationSpace.World;
        rfm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f); rfm.startSpeed = 0f; rfm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        var rfe = runeFeed.emission; rfe.rateOverTime = 72f; rfe.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
        var rfs = runeFeed.shape; rfs.enabled = true; rfs.shapeType = ParticleSystemShapeType.Circle; rfs.radius = 0.88f; rfs.radiusThickness = 0.14f; rfs.rotation = new Vector3(90f, 0f, 0f);
        var rfv = runeFeed.velocityOverLifetime; rfv.enabled = true; rfv.space = ParticleSystemSimulationSpace.Local;
        rfv.radial = new ParticleSystem.MinMaxCurve(-1.65f); rfv.orbitalY = new ParticleSystem.MinMaxCurve(2.4f); VelY(rfv, 0.95f, 1.85f);
        Stretch(runeFeed, 0.09f);
        ColorFade(runeFeed, new Color(1f, 0.72f, 0.28f), 0.1f, 0.75f);
        Ext(runeFeed, 1.8f);

        // Child pivot that follows the crushing core height downwards
        GameObject corePivot = new GameObject("Core_EruptionOrigin");
        corePivot.transform.SetParent(root.transform, false);
        corePivot.transform.localPosition = new Vector3(0f, 0.78f, 0f);

        // 2. Slender wispy crimson-red plasma tendrils spiraling high out the top of the cage (no chunky round clouds!)
        ParticleSystem plume = PS(corePivot.transform, "Core_UpwardPlasmaPlume", m.CorePlasmaSmoke, ParticleSystemRenderMode.Stretch);
        var pm = plume.main; Loop(pm, 3f, 52); pm.simulationSpace = ParticleSystemSimulationSpace.World;
        pm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.75f); pm.startSpeed = 0f; pm.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
        var pe = plume.emission; pe.rateOverTime = 34f; pe.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
        var ps = plume.shape; ps.enabled = true; ps.shapeType = ParticleSystemShapeType.Circle; ps.radius = 0.22f; ps.radiusThickness = 0.55f; ps.rotation = new Vector3(90f, 0f, 0f);
        var pv = plume.velocityOverLifetime; pv.enabled = true; pv.space = ParticleSystemSimulationSpace.Local;
        pv.orbitalY = new ParticleSystem.MinMaxCurve(3.6f); pv.radial = new ParticleSystem.MinMaxCurve(-0.14f); VelY(pv, 1.65f, 2.85f);
        ParticleSystemRenderer plumeR = plume.GetComponent<ParticleSystemRenderer>();
        plumeR.velocityScale = 0.28f;
        plumeR.lengthScale = 2.6f;
        SizeCurve(plume, 0.55f, 1.0f, 1.45f);
        ColorFade(plume, new Color(1f, 0.22f, 0.08f, 0.52f), 0.14f, 0.58f);
        Noise(plume, 0.42f, 1.1f);
        Ext(plume, 1.6f);

        // 3. Crisp glowing pure-white soul orbs soaring upward through & high above the cage
        ParticleSystem motes = PS(corePivot.transform, "White_SoulMotes", m.WhiteMote);
        var mm = motes.main; Loop(mm, 3f, 160); mm.simulationSpace = ParticleSystemSimulationSpace.World;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 2.15f); mm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); mm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.105f);
        var me = motes.emission; me.rateOverTime = 95f; me.SetBursts(new[] { new ParticleSystem.Burst(0.04f, 34) });
        var ms = motes.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Sphere; ms.radius = 0.42f;
        var mv = motes.velocityOverLifetime; mv.enabled = true; mv.space = ParticleSystemSimulationSpace.Local;
        mv.orbitalY = new ParticleSystem.MinMaxCurve(2.2f); mv.radial = new ParticleSystem.MinMaxCurve(0.18f); VelY(mv, 0.95f, 1.85f);
        ColorFade(motes, White, 0.08f, 0.72f);
        Noise(motes, 0.32f, 0.95f);
        Ext(motes, 2.1f);

        // 4. Blazing golden-orange streaks spiraling upward inside the plasma eruption
        ParticleSystem upSparks = PS(corePivot.transform, "Core_UpwardFireSparks", m.GoldEmber, ParticleSystemRenderMode.Stretch);
        var um = upSparks.main; Loop(um, 3f, 90); um.simulationSpace = ParticleSystemSimulationSpace.World;
        um.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.55f); um.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.7f); um.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        var ue = upSparks.emission; ue.rateOverTime = 62f;
        var us = upSparks.shape; us.enabled = true; us.shapeType = ParticleSystemShapeType.Sphere; us.radius = 0.36f;
        var uv = upSparks.velocityOverLifetime; uv.enabled = true; uv.space = ParticleSystemSimulationSpace.Local;
        uv.orbitalY = new ParticleSystem.MinMaxCurve(3.6f); VelY(uv, 1.25f, 2.4f);
        Stretch(upSparks, 0.08f);
        ColorFade(upSparks, new Color(1f, 0.62f, 0.18f), 0.06f, 0.65f);
        Ext(upSparks, 2.1f);

        Save(root, k_P4 + "/VFX_R6P2_P4_Disintegration_White.prefab");
    }

    private static void BuildP4Red(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_P4_Disintegration_Red");

        // 1. Ground Interaction — Crackling charred scorch mark + glowing molten ground fissures under & around the magic circle
        ParticleSystem floorScorch = PS(root.transform, "Ground_ScorchFissures", m.FloorScorch, ParticleSystemRenderMode.Mesh, setStreams: false);
        floorScorch.transform.localPosition = new Vector3(0f, 0.008f, 0f);
        floorScorch.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ParticleSystemRenderer fsr = floorScorch.GetComponent<ParticleSystemRenderer>();
        fsr.mesh = s_Quad;
        fsr.alignment = ParticleSystemRenderSpace.Local;
        var fsm = floorScorch.main; Once(fsm, 4.5f, 2); fsm.startLifetime = 4.2f; fsm.startSpeed = 0f; fsm.startSize = 2.95f;
        fsm.startRotation3D = true; fsm.startRotationX = 0f; fsm.startRotationY = 0f;
        fsm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(floorScorch, 1);
        var fsz = floorScorch.sizeOverLifetime; fsz.enabled = true;
        fsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.62f), new Keyframe(0.18f, 1.0f), new Keyframe(1f, 1.08f)));
        ColorFade(floorScorch, Color.white, 0.12f, 0.78f);

        // 2. Ground Interaction — Dark charcoal ash-dust billowing softly outward from the magic circle's perimeter
        ParticleSystem ringDust = PS(root.transform, "Ground_CircleDust", m.GroundDustSmoke);
        ringDust.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        var dm = ringDust.main; Loop(dm, 3f, 24); dm.simulationSpace = ParticleSystemSimulationSpace.World;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f); dm.startSpeed = 0f; dm.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.46f);
        dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var de = ringDust.emission; de.rateOverTime = 16f; de.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        var ds = ringDust.shape; ds.enabled = true; ds.shapeType = ParticleSystemShapeType.Circle; ds.radius = 1.05f; ds.radiusThickness = 0.14f; ds.rotation = new Vector3(90f, 0f, 0f);
        var dv = ringDust.velocityOverLifetime; dv.enabled = true; dv.space = ParticleSystemSimulationSpace.Local;
        dv.radial = new ParticleSystem.MinMaxCurve(0.75f); VelY(dv, 0.06f, 0.24f);
        SizeCurve(ringDust, 0.45f, 1.0f, 1.75f);
        ColorFade(ringDust, new Color(1f, 1f, 1f, 0.55f), 0.15f, 0.50f);
        Ext(ringDust, 0.8f);

        // 3. Ground Interaction — Crumbling charred stone debris popping & bouncing around the base of the cage
        ParticleSystem debris = PS(root.transform, "Ground_CrumblingDebris", m.Rock, ParticleSystemRenderMode.Mesh, setStreams: false);
        debris.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        ParticleSystemRenderer dr = debris.GetComponent<ParticleSystemRenderer>();
        dr.mesh = me.Rock;
        dr.shadowCastingMode = ShadowCastingMode.Off;
        var dbm = debris.main; Loop(dbm, 3f, 26); dbm.simulationSpace = ParticleSystemSimulationSpace.World;
        dbm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.85f); dbm.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.4f); dbm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        dbm.startRotation3D = true;
        dbm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        dbm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        dbm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        dbm.gravityModifier = 0.95f;
        var dbe = debris.emission; dbe.rateOverTime = 14f; dbe.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
        var dbs = debris.shape; dbs.enabled = true; dbs.shapeType = ParticleSystemShapeType.Circle; dbs.radius = 0.94f; dbs.radiusThickness = 0.55f; dbs.rotation = new Vector3(-90f, 0f, 0f);
        var dbv = debris.velocityOverLifetime; dbv.enabled = true; dbv.space = ParticleSystemSimulationSpace.Local;
        dbv.radial = new ParticleSystem.MinMaxCurve(0.65f); VelY(dbv, 0.6f, 1.3f);
        var dbr = debris.rotationOverLifetime; dbr.enabled = true; dbr.separateAxes = true;
        dbr.x = new ParticleSystem.MinMaxCurve(-7f, 7f); dbr.y = new ParticleSystem.MinMaxCurve(-7f, 7f); dbr.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
        var dbc = debris.collision; dbc.enabled = true; dbc.type = ParticleSystemCollisionType.World; dbc.mode = ParticleSystemCollisionMode.Collision3D;
        dbc.dampen = 0.4f; dbc.bounce = 0.35f; dbc.lifetimeLoss = 0f; dbc.quality = ParticleSystemCollisionQuality.Low; dbc.maxCollisionShapes = 32; dbc.radiusScale = 0.6f;
        ColorFade(debris, Color.white, 0.05f, 0.80f);
        Ext(debris, 1.2f);

        // 4. Atmospheric Contrast — Deepened dark volumetric shadow haze ringing the outer edge so red/orange/white pop!
        ParticleSystem shadowHaze = PS(root.transform, "Outer_DeepShadowHaze", m.DeepShadowSmoke);
        shadowHaze.transform.localPosition = new Vector3(0f, 0.72f, 0f);
        var shm = shadowHaze.main; Loop(shm, 3f, 22); shm.simulationSpace = ParticleSystemSimulationSpace.World;
        shm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f); shm.startSpeed = 0f; shm.startSize = new ParticleSystem.MinMaxCurve(1.25f, 1.95f);
        shm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var she = shadowHaze.emission; she.rateOverTime = 11f; she.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
        var shs = shadowHaze.shape; shs.enabled = true; shs.shapeType = ParticleSystemShapeType.Circle; shs.radius = 1.65f; shs.radiusThickness = 0.30f; shs.rotation = new Vector3(90f, 0f, 0f);
        var shv = shadowHaze.velocityOverLifetime; shv.enabled = true; shv.space = ParticleSystemSimulationSpace.Local;
        shv.orbitalY = new ParticleSystem.MinMaxCurve(0.55f); VelY(shv, 0.05f, 0.22f);
        SizeCurve(shadowHaze, 0.75f, 1.0f, 1.25f);
        ColorFade(shadowHaze, Color.white, 0.22f, 0.65f);

        // 5. Atmospheric Contrast — Small glowing floating embers outside the cage that flare & quickly burn out
        ParticleSystem outerEmbers = PS(root.transform, "Outer_BurnoutEmbers", m.OrangeGlow);
        outerEmbers.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        var oem = outerEmbers.main; Loop(oem, 3f, 80); oem.simulationSpace = ParticleSystemSimulationSpace.World;
        oem.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.72f); oem.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.30f); oem.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
        var oee = outerEmbers.emission; oee.rateOverTime = 68f;
        var oes = outerEmbers.shape; oes.enabled = true; oes.shapeType = ParticleSystemShapeType.Circle; oes.radius = 1.85f; oes.radiusThickness = 0.42f; oes.rotation = new Vector3(90f, 0f, 0f);
        var oev = outerEmbers.velocityOverLifetime; oev.enabled = true; oev.space = ParticleSystemSimulationSpace.World; VelY(oev, 0.35f, 0.95f);
        var oec = outerEmbers.colorOverLifetime; oec.enabled = true;
        Gradient burnGrad = new Gradient();
        burnGrad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.78f, 0.32f), 0f), new GradientColorKey(new Color(1f, 0.26f, 0.04f), 0.45f), new GradientColorKey(new Color(0.35f, 0.02f, 0.01f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.48f), new GradientAlphaKey(0f, 1f) });
        oec.color = new ParticleSystem.MinMaxGradient(burnGrad);
        Noise(outerEmbers, 0.35f, 1.6f);
        Ext(outerEmbers, 2.0f);

        // 6. Core-following furious crimson embers erupting off the disintegrating core
        GameObject corePivot = new GameObject("Core_EruptionOrigin");
        corePivot.transform.SetParent(root.transform, false);
        corePivot.transform.localPosition = new Vector3(0f, 0.78f, 0f);

        ParticleSystem embers = PS(corePivot.transform, "Red_StretchedEmbers", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var em = embers.main; Loop(em, 3f, 150); em.simulationSpace = ParticleSystemSimulationSpace.World;
        em.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.55f); em.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f); em.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        var ee = embers.emission; ee.rateOverTime = 115f;
        var es = embers.shape; es.enabled = true; es.shapeType = ParticleSystemShapeType.Sphere; es.radius = 0.42f;
        var ev = embers.velocityOverLifetime; ev.enabled = true; ev.space = ParticleSystemSimulationSpace.Local;
        ev.orbitalY = new ParticleSystem.MinMaxCurve(3.4f); ev.radial = new ParticleSystem.MinMaxCurve(0.25f); VelY(ev, 0.55f, 1.45f);
        Stretch(embers, 0.075f);
        ColorFade(embers, Crimson, 0.06f, 0.65f);
        Ext(embers, 2.1f);

        Save(root, k_P4 + "/VFX_R6P2_P4_Disintegration_Red.prefab");
    }

    // ---------------- Phase 5 ----------------
    private static void BuildP5HolyBurst(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_P5_HolyExplosionBurst");

        // 1. Massive blinding golden-white supernova core flash
        ParticleSystem flash = PS(root.transform, "POEF_Flash", m.HolyFlash);
        var fm = flash.main; Once(fm, 0.8f, 2); fm.startLifetime = 0.54f; fm.startSpeed = 0f; fm.startSize = 4.6f;
        Burst(flash, 1);
        SizeCurve(flash, 0.22f, 1.0f, 1.35f);
        ColorFade(flash, Color.white, 0.03f, 0.28f);

        // 2. Huge blazing radial golden-white starburst rays
        ParticleSystem rays = PS(root.transform, "POEF_StarburstRays", m.SupernovaRays);
        var rm = rays.main; Once(rm, 0.9f, 2); rm.startLifetime = 0.62f; rm.startSpeed = 0f; rm.startSize = 5.8f;
        rm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(rays, 1);
        SizeCurve(rays, 0.14f, 0.92f, 1.18f);
        var rrot = rays.rotationOverLifetime; rrot.enabled = true; rrot.z = new ParticleSystem.MinMaxCurve(0.85f);
        ColorFade(rays, Color.white, 0.03f, 0.35f);

        // 3. Broad heaven-piercing golden-white pillar of holy light erupting directly from the core
        ParticleSystem skyPillar = PS(root.transform, "POEF_HolySkyPillar", m.HolySkyPillar, ParticleSystemRenderMode.VerticalBillboard);
        skyPillar.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        var pm = skyPillar.main; Once(pm, 0.95f, 2); pm.startLifetime = 0.72f; pm.startSpeed = 0f;
        pm.startSize3D = true; pm.startSizeX = 2.65f; pm.startSizeY = 7.4f; pm.startSizeZ = 1f;
        Burst(skyPillar, 1);
        var psz = skyPillar.sizeOverLifetime; psz.enabled = true; psz.separateAxes = true;
        psz.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.20f), new Keyframe(0.14f, 1.15f), new Keyframe(0.65f, 0.72f), new Keyframe(1f, 0.04f)));
        psz.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.18f, 1.0f), new Keyframe(1f, 1.08f)));
        psz.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
        ColorFade(skyPillar, Color.white, 0.04f, 0.42f);

        // 4. Massive vertical shockwave ring
        ParticleSystem vRing = PS(root.transform, "POEF_ShockRing_Vertical", m.HolyRing);
        var vm = vRing.main; Once(vm, 0.95f, 2); vm.startLifetime = 0.65f; vm.startSpeed = 0f; vm.startSize = 5.8f;
        Burst(vRing, 1);
        SizeCurve(vRing, 0.08f, 0.78f, 1.0f);
        ColorFade(vRing, Color.white, 0.03f, 0.42f);

        // 5. Double staggered room-sweeping horizontal holy shockwaves
        ParticleSystem hRing = PS(root.transform, "POEF_ShockRing_Horizontal", m.HolyRing, ParticleSystemRenderMode.HorizontalBillboard);
        var hm = hRing.main; Once(hm, 1.1f, 3); hm.startLifetime = 0.85f; hm.startSpeed = 0f; hm.startSize = 8.8f;
        var he = hRing.emission; he.rateOverTime = 0f; he.SetBursts(new[] { new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.11f, 1) });
        SizeCurve(hRing, 0.06f, 0.76f, 1.0f);
        ColorFade(hRing, Color.white, 0.03f, 0.42f);

        // 6. Crimson-gold secondary aftershock ring bridging into the dark singularity
        ParticleSystem cRing = PS(root.transform, "POEF_AftershockRing_Crimson", m.CrimsonRing);
        var cm = cRing.main; Once(cm, 1.0f, 2); cm.startLifetime = 0.70f; cm.startSpeed = 0f; cm.startSize = 4.6f;
        var ce = cRing.emission; ce.rateOverTime = 0f; ce.SetBursts(new[] { new ParticleSystem.Burst(0.09f, 1) });
        SizeCurve(cRing, 0.08f, 0.80f, 1.0f);
        ColorFade(cRing, Color.white, 0.04f, 0.48f);

        // 7. Dense wide-flying golden-white sparks (strong External Forces so the Black Hole yanks them all back in!)
        ParticleSystem sparks = PS(root.transform, "POEF_GoldSparks", m.GoldEmber, ParticleSystemRenderMode.Stretch);
        var sm = sparks.main; Once(sm, 2.2f, 110); sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.1f); sm.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 9.2f); sm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.085f);
        Burst(sparks, 95);
        var ss = sparks.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = 0.16f;
        var sl = sparks.limitVelocityOverLifetime; sl.enabled = true; sl.dampen = 0.22f; sl.limit = 3.2f;
        Stretch(sparks, 0.10f);
        ColorFade(sparks, GoldCore, 0.02f, 0.82f);
        Ext(sparks, 2.5f);

        // 8. Fierce crimson sparks spraying outward before getting pulled back into the void
        ParticleSystem cSparks = PS(root.transform, "POEF_CrimsonSparks", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var csm = cSparks.main; Once(csm, 2.1f, 55); csm.simulationSpace = ParticleSystemSimulationSpace.World;
        csm.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.0f); csm.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.6f); csm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
        Burst(cSparks, 45);
        var css = cSparks.shape; css.enabled = true; css.shapeType = ParticleSystemShapeType.Sphere; css.radius = 0.18f;
        var csl = cSparks.limitVelocityOverLifetime; csl.enabled = true; csl.dampen = 0.22f; csl.limit = 2.8f;
        Stretch(cSparks, 0.09f);
        ColorFade(cSparks, Crimson, 0.02f, 0.80f);
        Ext(cSparks, 2.6f);

        Save(root, k_P5 + "/VFX_R6P2_P5_HolyExplosionBurst.prefab");
    }

    private static void BuildP5BlackHole(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_P5_BlackHoleSingularity");

        Mesh sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
        if (sphere == null)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere = s.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(s);
        }

        // 1. Larger pitch-black depth-writing void sphere with blazing single-pass event-horizon rim
        AddMesh(root.transform, "BlackHole_Core", sphere, m.BlackHole, Vector3.zero, Vector3.zero, Vector3.one * 1.15f);

        // 2. Camera-facing Gravitational Lensing Halo wrapping around the black core from every VR angle
        ParticleSystem lensHalo = PS(root.transform, "BH_LensingHalo", m.BHLensingHalo);
        var lm = lensHalo.main; Loop(lm, 2f, 2); lm.startLifetime = 1.6f; lm.startSpeed = 0f; lm.startSize = 2.65f;
        var le = lensHalo.emission; le.rateOverTime = 1.5f; le.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        ColorFade(lensHalo, Color.white, 0.12f, 0.82f);

        // 3. Tilted Interstellar-style flat 3D swirling Accretion Discs (rotated cleanly in Round6FinaleSequence)
        GameObject accPivot = new GameObject("Accretion_Pivot");
        accPivot.transform.SetParent(root.transform, false);
        accPivot.transform.localRotation = Quaternion.Euler(17f, 0f, -9f);
        AddMesh(accPivot.transform, "Accretion_Gold", me.AccretionDisc, m.HorizonGold, Vector3.zero, Vector3.zero, new Vector3(1.05f, 1f, 1.05f));
        AddMesh(accPivot.transform, "Accretion_Crimson", me.AccretionDisc, m.HorizonCrimson, new Vector3(0f, -0.02f, 0f), new Vector3(5f, 0f, 3f), new Vector3(1.22f, 1f, 1.22f));

        // 4. Dense inward golden streaks spiraling cleanly from 3.2m straight into the event horizon
        ParticleSystem streaks = PS(root.transform, "Inward_Streaks", m.GoldEmber, ParticleSystemRenderMode.Stretch);
        var sm = streaks.main; Loop(sm, 1.5f, 120); sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.72f); sm.startSpeed = new ParticleSystem.MinMaxCurve(-5.6f, -3.8f); sm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
        var se = streaks.emission; se.rateOverTime = 140f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
        var ss = streaks.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = 3.1f; ss.radiusThickness = 0.12f;
        var sv = streaks.velocityOverLifetime; sv.enabled = true; sv.space = ParticleSystemSimulationSpace.Local; sv.orbitalY = new ParticleSystem.MinMaxCurve(1.35f);
        Stretch(streaks, 0.09f);
        ColorFade(streaks, new Color(1f, 0.75f, 0.34f), 0.12f, 0.85f);

        // 5. Furious crimson energy wisps curving cleanly inward into the void
        ParticleSystem cStreaks = PS(root.transform, "Inward_CrimsonWisps", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var cm = cStreaks.main; Loop(cm, 1.5f, 95); cm.simulationSpace = ParticleSystemSimulationSpace.World;
        cm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.68f); cm.startSpeed = new ParticleSystem.MinMaxCurve(-5.2f, -3.4f); cm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
        var ce = cStreaks.emission; ce.rateOverTime = 110f; ce.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        var cs = cStreaks.shape; cs.enabled = true; cs.shapeType = ParticleSystemShapeType.Sphere; cs.radius = 2.75f; cs.radiusThickness = 0.15f;
        var cv = cStreaks.velocityOverLifetime; cv.enabled = true; cv.space = ParticleSystemSimulationSpace.Local; cv.orbitalY = new ParticleSystem.MinMaxCurve(-1.55f);
        Stretch(cStreaks, 0.085f);
        ColorFade(cStreaks, Crimson, 0.12f, 0.85f);

        // 6. Massive gravity vacuum field pulling every explosion spark & ghost particle across the room straight in!
        GameObject ffObj = new GameObject("BlackHole_VacuumForceField");
        ffObj.transform.SetParent(root.transform, false);
        ParticleSystemForceField ff = ffObj.AddComponent<ParticleSystemForceField>();
        ff.shape = ParticleSystemForceFieldShape.Sphere;
        ff.startRange = 0f;
        ff.endRange = 14.0f;
        ff.gravity = -46f;
        ff.gravityFocus = 0f;
        ff.rotationSpeed = 7.5f;
        ff.drag = 0.65f;
        ff.multiplyDragByParticleVelocity = false;

        Save(root, k_P5 + "/VFX_R6P2_P5_BlackHoleSingularity.prefab");
    }

    // ---------------- Wall / Cloak impacts ----------------
    private static void BuildWallCrater(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_WallImpact_MoltenCraterScorch");
        ParticleSystem ps = PS(root.transform, "Crater_MoltenFissures", m.WallCrater, ParticleSystemRenderMode.Mesh, setStreams: false);
        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.mesh = s_Quad;
        pr.alignment = ParticleSystemRenderSpace.Local;
        var mm = ps.main; Once(mm, 4.6f, 2); mm.startLifetime = 4.5f; mm.startSpeed = 0f; mm.startSize = 1.5f;
        // Spin ONLY around the wall normal (local Z) so the crater stays flush on the wall (no diagonal clipping)
        mm.startRotation3D = true;
        mm.startRotationX = 0f;
        mm.startRotationY = 0f;
        mm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ps.transform.localPosition = new Vector3(0f, 0f, -0.006f);
        Burst(ps, 1);
        var sl = ps.sizeOverLifetime; sl.enabled = true;
        sl.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.05f, 1f), new Keyframe(1f, 1.03f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.92f, 0.15f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0.28f, 0.82f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        Save(root, k_Wall + "/VFX_R6P2_WallImpact_MoltenCraterScorch.prefab");
    }

    private static void BuildWallDebris(Mats m, Meshes me)
    {
        GameObject root = new GameObject("VFX_R6P2_WallImpact_FieryDebrisBurst");

        ParticleSystem glow = PS(root.transform, "Impact_OrangeGlowPuff", m.OrangeGlow);
        var gm = glow.main; Once(gm, 0.6f, 2); gm.startLifetime = 0.35f; gm.startSpeed = 0f; gm.startSize = 1.0f;
        Burst(glow, 1);
        SizeCurve(glow, 0.4f, 1.0f, 1.2f);
        ColorFade(glow, new Color(1f, 0.55f, 0.2f), 0.03f, 0.35f);

        ParticleSystem smoke = PS(root.transform, "Impact_BlackSmoke", m.AshSmoke);
        var sm = smoke.main; Once(sm, 2.2f, 10); sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.0f); sm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f); sm.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
        sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(smoke, 8);
        var ss = smoke.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 35f; ss.radius = 0.1f;
        var sv = smoke.velocityOverLifetime; sv.enabled = true; sv.space = ParticleSystemSimulationSpace.World; VelY(sv, 0.25f, 0.5f);
        SizeCurve(smoke, 0.5f, 1.0f, 1.8f);
        ColorFade(smoke, Color.white, 0.08f, 0.5f);

        ParticleSystem embers = PS(root.transform, "Impact_MoltenEmbers", m.OrangeEmber, ParticleSystemRenderMode.Stretch);
        var em = embers.main; Once(em, 1.5f, 50); em.simulationSpace = ParticleSystemSimulationSpace.World;
        em.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.0f); em.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 5.5f); em.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
        em.gravityModifier = 0.7f;
        Burst(embers, 44);
        var es = embers.shape; es.enabled = true; es.shapeType = ParticleSystemShapeType.Cone; es.angle = 65f; es.radius = 0.08f;
        Stretch(embers, 0.07f);
        ColorFade(embers, Orange, 0.02f, 0.55f);

        // Real low-poly charred rock chunks (lit, so they read as solid debris) that fall and bounce off the floor
        ParticleSystem rocks = PS(root.transform, "Impact_CharredRockDebris", m.Rock, ParticleSystemRenderMode.Mesh, setStreams: false);
        ParticleSystemRenderer rr = rocks.GetComponent<ParticleSystemRenderer>();
        rr.mesh = me.Rock;
        rr.shadowCastingMode = ShadowCastingMode.Off;
        var rm = rocks.main; Once(rm, 2.2f, 24); rm.simulationSpace = ParticleSystemSimulationSpace.World;
        rm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.1f); rm.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.0f); rm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
        rm.startRotation3D = true;
        rm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        rm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        rm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        rm.gravityModifier = 1.0f;
        Burst(rocks, 20);
        var rs = rocks.shape; rs.enabled = true; rs.shapeType = ParticleSystemShapeType.Cone; rs.angle = 55f; rs.radius = 0.1f;
        var rro = rocks.rotationOverLifetime; rro.enabled = true; rro.separateAxes = true;
        rro.x = new ParticleSystem.MinMaxCurve(-8f, 8f); rro.y = new ParticleSystem.MinMaxCurve(-8f, 8f); rro.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        var rc = rocks.collision; rc.enabled = true; rc.type = ParticleSystemCollisionType.World; rc.mode = ParticleSystemCollisionMode.Collision3D;
        rc.dampen = 0.45f; rc.bounce = 0.3f; rc.lifetimeLoss = 0f; rc.quality = ParticleSystemCollisionQuality.Low; rc.maxCollisionShapes = 32; rc.radiusScale = 0.6f;
        var rcol = rocks.colorOverLifetime; rcol.enabled = true;
        Gradient rg = new Gradient();
        rg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        rcol.color = new ParticleSystem.MinMaxGradient(rg);

        Save(root, k_Wall + "/VFX_R6P2_WallImpact_FieryDebrisBurst.prefab");
    }

    private static void BuildCloakTear(Mats m, Meshes me)
    {
        // Local +Z of this prefab = hit surface normal (toward the shooter). Everything finishes within ~1.85 s (pool lifetime).
        GameObject root = new GameObject("VFX_R6P2_CloakImpact_CrimsonVeilTear");

        // ---------------- 1. Dimensional tear ----------------
        // Faint dark violet void haze giving the cluster depth behind the orbs
        ParticleSystem haze = PS(root.transform, "Veil_VoidHaze", m.VioletSmoke);
        var hzm = haze.main; Once(hzm, 0.4f, 5); hzm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f); hzm.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        hzm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.68f); hzm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(haze, 4);
        var hzs = haze.shape; hzs.enabled = true; hzs.shapeType = ParticleSystemShapeType.Sphere; hzs.radius = 0.18f;
        SizeCurve(haze, 0.6f, 1.0f, 1.3f);
        ColorFade(haze, new Color(1f, 1f, 1f, 0.55f), 0.1f, 0.45f);

        // Torn-reality slash with branching lightning filaments & glowing cross-stitched sutures (Mode 7)
        ParticleSystem rift = PS(root.transform, "Veil_CrimsonRift", m.Rift);
        var rm = rift.main; Once(rm, 1.3f, 2); rm.startLifetime = 1.1f; rm.startSpeed = 0f;
        rm.startSize3D = true; rm.startSizeX = 0.62f; rm.startSizeY = 1.5f; rm.startSizeZ = 1f;
        rm.startRotation = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        Burst(rift, 1);
        var rsz = rift.sizeOverLifetime; rsz.enabled = true; rsz.separateAxes = true;
        rsz.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.08f, 1.15f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.05f)));
        rsz.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.06f, 1f), new Keyframe(1f, 1.05f)));
        rsz.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
        ColorFade(rift, Color.white, 0.02f, 0.7f);

        // Instant planar shockwave lying flat in the hit surface plane (two quick violent pulses)
        ParticleSystem shock = PS(root.transform, "Veil_PlanarShockwave", m.VeilShockRing, ParticleSystemRenderMode.Mesh);
        ParticleSystemRenderer shr = shock.GetComponent<ParticleSystemRenderer>();
        shr.mesh = s_Quad; shr.alignment = ParticleSystemRenderSpace.Local;
        var shm = shock.main; Once(shm, 0.3f, 3); shm.startLifetime = 0.34f; shm.startSpeed = 0f; shm.startSize = 1.15f;
        var she = shock.emission; she.rateOverTime = 0f; she.SetBursts(new[] { new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.09f, 1) });
        SizeCurve(shock, 0.08f, 0.8f, 1.0f);
        ColorFade(shock, new Color(1f, 1f, 1f, 0.75f), 0.02f, 0.3f);

        // Flattened elliptical ripple + razor horizontal flash line cutting across the middle of the slash
        ParticleSystem ripple = PS(root.transform, "Veil_HorizontalRipple", m.VeilShockRing, ParticleSystemRenderMode.Mesh);
        ParticleSystemRenderer rpr = ripple.GetComponent<ParticleSystemRenderer>();
        rpr.mesh = s_Quad; rpr.alignment = ParticleSystemRenderSpace.Local;
        var rpm = ripple.main; Once(rpm, 0.2f, 2); rpm.startLifetime = 0.42f; rpm.startSpeed = 0f;
        rpm.startSize3D = true; rpm.startSizeX = 1.65f; rpm.startSizeY = 0.32f; rpm.startSizeZ = 1f;
        Burst(ripple, 1);
        SizeCurve(ripple, 0.1f, 0.85f, 1.0f);
        ColorFade(ripple, new Color(1f, 0.85f, 1f, 0.85f), 0.02f, 0.3f);

        ParticleSystem flash = PS(root.transform, "Veil_HorizontalFlashLine", m.VeilFlashLine);
        var flm = flash.main; Once(flm, 0.2f, 2); flm.startLifetime = 0.2f; flm.startSpeed = 0f;
        flm.startSize3D = true; flm.startSizeX = 1.9f; flm.startSizeY = 0.09f; flm.startSizeZ = 1f;
        Burst(flash, 1);
        var fls = flash.sizeOverLifetime; fls.enabled = true; fls.separateAxes = true;
        fls.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1.1f)));
        fls.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1.4f), new Keyframe(1f, 0.2f)));
        fls.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
        ColorFade(flash, Color.white, 0.02f, 0.25f);

        // ---------------- 2. Energy orbs feeding the tear ----------------
        // Plasma orbs bloom out, then get dragged into the slash, stretching along their motion & shrinking as they feed it
        ParticleSystem orbs = PS(root.transform, "Veil_PlasmaOrbs", m.VeilOrb, ParticleSystemRenderMode.Stretch);
        var om = orbs.main; Once(om, 0.3f, 10); om.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.05f); om.startSpeed = 0f;
        om.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.32f);
        var oe = orbs.emission; oe.rateOverTime = 0f; oe.SetBursts(new[] { new ParticleSystem.Burst(0f, 6), new ParticleSystem.Burst(0.05f, 2) });
        var os = orbs.shape; os.enabled = true; os.shapeType = ParticleSystemShapeType.Sphere; os.radius = 0.34f; os.radiusThickness = 0.35f;
        var ov = orbs.velocityOverLifetime; ov.enabled = true; ov.space = ParticleSystemSimulationSpace.Local;
        // NOTE: radial & orbital must share the same curve mode, otherwise Unity silently ignores the whole module.
        // Radial stays slightly negative from frame 1 so the stretched billboards never collapse at zero velocity.
        ov.radial = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, -0.05f), new Keyframe(0.35f, -0.22f), new Keyframe(1f, -0.78f)));
        ov.orbitalX = new ParticleSystem.MinMaxCurve(0f, AnimationCurve.Constant(0f, 1f, 0f));
        ov.orbitalY = new ParticleSystem.MinMaxCurve(0f, AnimationCurve.Constant(0f, 1f, 0f));
        ov.orbitalZ = new ParticleSystem.MinMaxCurve(1.1f, AnimationCurve.Constant(0f, 1f, 1f));
        var osz = orbs.sizeOverLifetime; osz.enabled = true;
        osz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.18f, 1.0f), new Keyframe(0.62f, 0.85f), new Keyframe(1f, 0.08f)));
        ParticleSystemRenderer orr = orbs.GetComponent<ParticleSystemRenderer>();
        orr.velocityScale = 0.30f; orr.lengthScale = 1.0f;
        ColorFade(orbs, Color.white, 0.06f, 0.78f);

        // Chaotic violet electrical arcs jumping between the orbs (tie the cluster into one living phenomenon)
        ParticleSystem arcs = PS(root.transform, "Veil_OrbJumpArcs", m.VeilOrbArc);
        var am = arcs.main; Once(am, 0.75f, 10); am.startLifetime = new ParticleSystem.MinMaxCurve(0.07f, 0.14f); am.startSpeed = 0f;
        am.startSize3D = true;
        am.startSizeX = new ParticleSystem.MinMaxCurve(0.32f, 0.62f); am.startSizeY = new ParticleSystem.MinMaxCurve(0.11f, 0.18f); am.startSizeZ = new ParticleSystem.MinMaxCurve(1f, 1f);
        am.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var ae = arcs.emission; ae.rateOverTime = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 60f), new Keyframe(0.7f, 45f), new Keyframe(1f, 0f)));
        ae.SetBursts(new[] { new ParticleSystem.Burst(0f, 3) });
        var ash = arcs.shape; ash.enabled = true; ash.shapeType = ParticleSystemShapeType.Sphere; ash.radius = 0.24f;

        // Dark smoky tendrils curling inward into the tear
        ParticleSystem tendrils = PS(root.transform, "Veil_VoidTendrils", m.VoidSmoke, ParticleSystemRenderMode.Stretch);
        var tdm = tendrils.main; Once(tdm, 0.35f, 12); tdm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.95f); tdm.startSpeed = 0f;
        tdm.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.17f);
        var tde = tendrils.emission; tde.rateOverTime = 0f; tde.SetBursts(new[] { new ParticleSystem.Burst(0f, 6), new ParticleSystem.Burst(0.12f, 4) });
        var tds = tendrils.shape; tds.enabled = true; tds.shapeType = ParticleSystemShapeType.Sphere; tds.radius = 0.46f; tds.radiusThickness = 0.25f;
        var tdv = tendrils.velocityOverLifetime; tdv.enabled = true; tdv.space = ParticleSystemSimulationSpace.Local;
        tdv.radial = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, -0.25f), new Keyframe(1f, -0.6f)));
        tdv.orbitalX = new ParticleSystem.MinMaxCurve(0f, AnimationCurve.Constant(0f, 1f, 0f));
        tdv.orbitalY = new ParticleSystem.MinMaxCurve(0f, AnimationCurve.Constant(0f, 1f, 0f));
        tdv.orbitalZ = new ParticleSystem.MinMaxCurve(-1.4f, AnimationCurve.Constant(0f, 1f, 1f));
        ParticleSystemRenderer tdr = tendrils.GetComponent<ParticleSystemRenderer>();
        tdr.velocityScale = 0.32f; tdr.lengthScale = 1.5f;
        SizeCurve(tendrils, 0.6f, 1.0f, 0.35f);
        ColorFade(tendrils, Color.white, 0.12f, 0.55f);
        Noise(tendrils, 0.45f, 1.6f);

        // ---------------- 3. High-velocity shards, streaks & micro-shrapnel ----------------
        ParticleSystem shards = PS(root.transform, "Veil_VioletGlassShards", m.VioletShard, ParticleSystemRenderMode.Mesh);
        ParticleSystemRenderer sr = shards.GetComponent<ParticleSystemRenderer>();
        sr.mesh = me.Shard;
        sr.trailMaterial = m.VioletRibbon;
        var shm2 = shards.main; Once(shm2, 1.4f, 24); shm2.simulationSpace = ParticleSystemSimulationSpace.World;
        shm2.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f); shm2.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.8f); shm2.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
        shm2.startRotation3D = true;
        shm2.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        shm2.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        shm2.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        shm2.gravityModifier = 0.3f;
        Burst(shards, 20);
        var shs = shards.shape; shs.enabled = true; shs.shapeType = ParticleSystemShapeType.Sphere; shs.radius = 0.2f;
        var sro = shards.rotationOverLifetime; sro.enabled = true; sro.separateAxes = true;
        sro.x = new ParticleSystem.MinMaxCurve(-9f, 9f); sro.y = new ParticleSystem.MinMaxCurve(-9f, 9f); sro.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
        var sdrag = shards.limitVelocityOverLifetime; sdrag.enabled = true; sdrag.limit = new ParticleSystem.MinMaxCurve(4f); sdrag.drag = new ParticleSystem.MinMaxCurve(1.2f);
        ColorFade(shards, Color.white, 0.03f, 0.6f);
        // Glowing violet light ribbons trailing ~45% of the spinning shards
        var trl = shards.trails; trl.enabled = true; trl.mode = ParticleSystemTrailMode.PerParticle; trl.ratio = 0.45f;
        trl.lifetime = new ParticleSystem.MinMaxCurve(0.32f); trl.minVertexDistance = 0.02f; trl.textureMode = ParticleSystemTrailTextureMode.Stretch;
        trl.dieWithParticles = true; trl.sizeAffectsWidth = true; trl.inheritParticleColor = true;
        trl.widthOverTrail = new ParticleSystem.MinMaxCurve(0.9f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        Gradient trg = new Gradient();
        trg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.35f, 1f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        trl.colorOverTrail = new ParticleSystem.MinMaxGradient(trg);

        // Luminous high-speed violet-white motion streaks bursting out with the shards
        ParticleSystem streaks = PS(root.transform, "Veil_LuminousStreaks", m.VioletEmber, ParticleSystemRenderMode.Stretch);
        var stm = streaks.main; Once(stm, 0.3f, 32); stm.simulationSpace = ParticleSystemSimulationSpace.World;
        stm.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.36f); stm.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 5.6f); stm.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.04f);
        var ste = streaks.emission; ste.rateOverTime = 0f; ste.SetBursts(new[] { new ParticleSystem.Burst(0f, 20), new ParticleSystem.Burst(0.04f, 8) });
        var sts = streaks.shape; sts.enabled = true; sts.shapeType = ParticleSystemShapeType.Sphere; sts.radius = 0.08f;
        Stretch(streaks, 0.055f);
        ColorFade(streaks, Color.white, 0.02f, 0.5f);

        // Tiny glittering micro-shrapnel dust specks drifting outward
        ParticleSystem glitter = PS(root.transform, "Veil_MicroShrapnel", m.VioletGlitter);
        var glm = glitter.main; Once(glm, 0.3f, 70); glm.simulationSpace = ParticleSystemSimulationSpace.World;
        glm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); glm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.6f); glm.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
        glm.gravityModifier = 0.12f;
        var gle = glitter.emission; gle.rateOverTime = 0f; gle.SetBursts(new[] { new ParticleSystem.Burst(0f, 44), new ParticleSystem.Burst(0.06f, 16) });
        var gls = glitter.shape; gls.enabled = true; gls.shapeType = ParticleSystemShapeType.Sphere; gls.radius = 0.16f;
        var gld = glitter.limitVelocityOverLifetime; gld.enabled = true; gld.limit = new ParticleSystem.MinMaxCurve(3f); gld.drag = new ParticleSystem.MinMaxCurve(2.2f);
        ColorFade(glitter, Color.white, 0.03f, 0.55f);
        Noise(glitter, 0.35f, 2.4f);

        // ---------------- 4. Falling crimson sparks that bounce / ricochet off the floor ----------------
        ParticleSystem sparks = PS(root.transform, "Veil_CrimsonSparks", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var spm = sparks.main; Once(spm, 0.3f, 48); spm.simulationSpace = ParticleSystemSimulationSpace.World;
        spm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.45f); spm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.9f); spm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
        spm.gravityModifier = 1.05f;
        var spe = sparks.emission; spe.rateOverTime = 0f; spe.SetBursts(new[] { new ParticleSystem.Burst(0f, 30), new ParticleSystem.Burst(0.07f, 14) });
        var sps = sparks.shape; sps.enabled = true; sps.shapeType = ParticleSystemShapeType.Box; sps.scale = new Vector3(0.12f, 0.9f, 0.08f); sps.randomDirectionAmount = 0.75f;
        var spc = sparks.collision; spc.enabled = true; spc.type = ParticleSystemCollisionType.World; spc.mode = ParticleSystemCollisionMode.Collision3D;
        spc.dampen = new ParticleSystem.MinMaxCurve(0.2f, 0.35f); spc.bounce = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); spc.lifetimeLoss = 0.22f;
        spc.quality = ParticleSystemCollisionQuality.Low; spc.maxCollisionShapes = 16; spc.radiusScale = 0.4f;
        Stretch(sparks, 0.05f);
        ColorFade(sparks, new Color(1f, 0.3f, 0.2f), 0.02f, 0.6f);

        // ---------------- 5. Ground contact (snapped onto the floor below by Round6GroundAnchor) ----------------
        GameObject ground = new GameObject("Veil_GroundAnchor");
        ground.transform.SetParent(root.transform, false);
        ground.transform.localPosition = new Vector3(0f, -1.2f, 0f);

        // Faint pulsing red-purple light projection directly under the impact
        ParticleSystem glow = PS(ground.transform, "Ground_PulseGlow", m.VeilGroundGlow, ParticleSystemRenderMode.HorizontalBillboard);
        var ggm = glow.main; Once(ggm, 0.2f, 2); ggm.startLifetime = 1.65f; ggm.startSpeed = 0f; ggm.startSize = 1.25f;
        Burst(glow, 1);
        var ggc = glow.colorOverLifetime; ggc.enabled = true;
        Gradient gg = new Gradient();
        gg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.25f, 0.45f), 0f), new GradientColorKey(new Color(0.75f, 0.3f, 1f), 0.5f), new GradientColorKey(new Color(1f, 0.2f, 0.4f), 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.62f, 0.06f), new GradientAlphaKey(0.26f, 0.24f), new GradientAlphaKey(0.52f, 0.42f),
                           new GradientAlphaKey(0.2f, 0.6f), new GradientAlphaKey(0.38f, 0.76f), new GradientAlphaKey(0f, 1f) });
        ggc.color = new ParticleSystem.MinMaxGradient(gg);
        SizeCurve(glow, 0.6f, 1.0f, 1.08f);

        // Expanding red-purple echo ripples pulsing outward across the floor
        ParticleSystem echo = PS(ground.transform, "Ground_EchoRipples", m.VeilGroundRing, ParticleSystemRenderMode.HorizontalBillboard);
        var egm = echo.main; Once(egm, 0.8f, 4); egm.startLifetime = 0.6f; egm.startSpeed = 0f; egm.startSize = 1.3f;
        var ege = echo.emission; ege.rateOverTime = 0f;
        ege.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 1), new ParticleSystem.Burst(0.38f, 1), new ParticleSystem.Burst(0.74f, 1) });
        SizeCurve(echo, 0.18f, 0.75f, 1.0f);
        ColorFade(echo, new Color(1f, 1f, 1f, 0.7f), 0.05f, 0.4f);

        // Tiny circular splash ripples where the falling sparks hit the floor
        ParticleSystem splash = PS(ground.transform, "Ground_SparkSplashRings", m.CrimsonRing, ParticleSystemRenderMode.HorizontalBillboard);
        var slm = splash.main; Once(slm, 0.75f, 24); slm.startDelay = 0.3f;
        slm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.32f); slm.startSpeed = 0f; slm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        var sle = splash.emission; sle.rateOverTime = 26f;
        var sls = splash.shape; sls.enabled = true; sls.shapeType = ParticleSystemShapeType.Circle; sls.radius = 0.42f; sls.radiusThickness = 1f; sls.rotation = new Vector3(90f, 0f, 0f);
        SizeCurve(splash, 0.3f, 1.0f, 1.45f);
        ColorFade(splash, Color.white, 0.04f, 0.4f);

        // Small ricocheting embers kicked back up off the floor
        ParticleSystem rico = PS(ground.transform, "Ground_RicochetEmbers", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var rcm = rico.main; Once(rcm, 0.75f, 30); rcm.startDelay = 0.32f;
        rcm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f); rcm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f); rcm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.026f);
        rcm.gravityModifier = 1.4f;
        var rce = rico.emission; rce.rateOverTime = 34f;
        var rcs = rico.shape; rcs.enabled = true; rcs.shapeType = ParticleSystemShapeType.Circle; rcs.radius = 0.42f; rcs.radiusThickness = 1f; rcs.rotation = new Vector3(90f, 0f, 0f);
        var rcv = rico.velocityOverLifetime; rcv.enabled = true; rcv.space = ParticleSystemSimulationSpace.World; VelY(rcv, 0.8f, 1.6f);
        Stretch(rico, 0.05f);
        ColorFade(rico, new Color(1f, 0.45f, 0.2f), 0.02f, 0.55f);

        // Brief scorch marks with dying ember cores left on the floor
        ParticleSystem scorch = PS(ground.transform, "Ground_ScorchMarks", m.ScorchDot, ParticleSystemRenderMode.HorizontalBillboard);
        var scm = scorch.main; Once(scm, 0.55f, 8); scm.startDelay = 0.32f;
        scm.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 0.95f); scm.startSpeed = 0f; scm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        scm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var sce = scorch.emission; sce.rateOverTime = 12f;
        var scs = scorch.shape; scs.enabled = true; scs.shapeType = ParticleSystemShapeType.Circle; scs.radius = 0.4f; scs.radiusThickness = 1f; scs.rotation = new Vector3(90f, 0f, 0f);
        ColorFade(scorch, Color.white, 0.06f, 0.55f);

        Round6GroundAnchor anchor = root.AddComponent<Round6GroundAnchor>();
        SerializedObject aso = new SerializedObject(anchor);
        aso.FindProperty("groundAnchor").objectReferenceValue = ground.transform;
        aso.ApplyModifiedPropertiesWithoutUndo();

        Save(root, k_Cloak + "/VFX_R6P2_CloakImpact_CrimsonVeilTear.prefab");
    }

    // ---------------- Special crimson pickup ----------------
    private static void BuildPickupIdle(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_SpecialMag_IdleGlow");

        ParticleSystem halo = PS(root.transform, "Pickup_FloorCrimsonRing", m.CrimsonRing, ParticleSystemRenderMode.HorizontalBillboard);
        halo.transform.localPosition = new Vector3(0f, -0.04f, 0f);
        var hm = halo.main; Loop(hm, 2f, 3); hm.prewarm = true; hm.startLifetime = 1.6f; hm.startSpeed = 0f; hm.startSize = 0.5f;
        var he = halo.emission; he.rateOverTime = 1.4f;
        SizeCurve(halo, 0.7f, 1.0f, 1.25f);
        ColorFade(halo, Color.white, 0.2f, 0.6f);

        ParticleSystem motes = PS(root.transform, "Pickup_RisingCrimsonMotes", m.CrimsonSpark);
        var mm = motes.main; Loop(mm, 2f, 24); mm.prewarm = true; mm.simulationSpace = ParticleSystemSimulationSpace.World;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.7f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
        var me = motes.emission; me.rateOverTime = 14f;
        var ms = motes.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Circle; ms.radius = 0.16f; ms.rotation = new Vector3(90f, 0f, 0f);
        var mv = motes.velocityOverLifetime; mv.enabled = true; mv.space = ParticleSystemSimulationSpace.Local; mv.orbitalY = new ParticleSystem.MinMaxCurve(1.6f); VelY(mv, 0.18f, 0.38f);
        ColorFade(motes, Crimson, 0.15f, 0.65f);

        ParticleSystem beam = PS(root.transform, "Pickup_CrimsonBeam", m.CrimsonPillar, ParticleSystemRenderMode.VerticalBillboard);
        beam.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        var bm = beam.main; Loop(bm, 2f, 3); bm.prewarm = true; bm.startLifetime = 2f; bm.startSpeed = 0f;
        bm.startSize3D = true; bm.startSizeX = 0.22f; bm.startSizeY = 0.9f; bm.startSizeZ = 1f;
        var be = beam.emission; be.rateOverTime = 1.2f;
        ColorFade(beam, Color.white, 0.25f, 0.7f);

        Save(root, k_Pickup + "/VFX_R6P2_SpecialMag_IdleGlow.prefab");
    }

    private static void BuildPickupBurst(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_SpecialMag_PickupBurst");

        ParticleSystem flash = PS(root.transform, "Burst_Flash", m.CrimsonSpark);
        var fm = flash.main; Once(fm, 0.5f, 2); fm.startLifetime = 0.22f; fm.startSpeed = 0f; fm.startSize = 0.5f;
        Burst(flash, 1);
        ColorFade(flash, new Color(1f, 0.4f, 0.25f), 0.03f, 0.3f);

        ParticleSystem ring = PS(root.transform, "Burst_Ring", m.CrimsonRing);
        var rm = ring.main; Once(rm, 0.6f, 2); rm.startLifetime = 0.4f; rm.startSpeed = 0f; rm.startSize = 0.7f;
        Burst(ring, 1);
        SizeCurve(ring, 0.15f, 0.8f, 1.0f);
        ColorFade(ring, Color.white, 0.03f, 0.4f);

        ParticleSystem sparks = PS(root.transform, "Burst_Sparks", m.CrimsonEmber, ParticleSystemRenderMode.Stretch);
        var sm = sparks.main; Once(sm, 0.9f, 24); sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f); sm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
        Burst(sparks, 20);
        var ss = sparks.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = 0.05f;
        Stretch(sparks, 0.05f);
        ColorFade(sparks, Crimson, 0.03f, 0.55f);

        Save(root, k_Pickup + "/VFX_R6P2_SpecialMag_PickupBurst.prefab");
    }

    private static void BuildBarrelAura(Mats m)
    {
        GameObject root = new GameObject("VFX_R6P2_SpecialBarrelAura");

        ParticleSystem glow = PS(root.transform, "Aura_SoftGlow", m.CrimsonSpark);
        var gm = glow.main; Loop(gm, 1.6f, 3); gm.startLifetime = 1.2f; gm.startSpeed = 0f; gm.startSize = 0.13f;
        var ge = glow.emission; ge.rateOverTime = 2.5f; ge.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        ColorFade(glow, new Color(1f, 0.3f, 0.2f), 0.2f, 0.7f);

        ParticleSystem motes = PS(root.transform, "Aura_Motes", m.CrimsonSpark);
        var mm = motes.main; Loop(mm, 1.6f, 14); mm.simulationSpace = ParticleSystemSimulationSpace.World;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); mm.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.15f); mm.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.025f);
        var me = motes.emission; me.rateOverTime = 10f;
        var ms = motes.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Sphere; ms.radius = 0.04f;
        ColorFade(motes, Crimson, 0.15f, 0.65f);

        Save(root, k_Pickup + "/VFX_R6P2_SpecialBarrelAura.prefab");
    }

    // =====================================================================================
    // MATERIALS
    // =====================================================================================
    private static Mats BuildMaterials()
    {
        Mats m = new Mats();
        m.GoldSpark = Mat("Mat_R6P2_GoldSpark", M_SoftGlow, Gold, GoldCore, Violet, 1.8f);
        m.GoldEmber = Mat("Mat_R6P2_GoldEmber", M_Ember, Gold, GoldCore, Violet, 2.0f);
        m.GoldRing = Mat("Mat_R6P2_GoldShockRing", M_Ring, Gold, GoldCore, Violet, 1.8f);
        m.GoldPillar = Mat("Mat_R6P2_GoldPillar", M_Pillar, new Color(1f, 0.66f, 0.14f, 1f), new Color(1f, 0.96f, 0.76f, 1f), Gold, 1.38f, speed: 1.8f);
        m.GoldPillar.renderQueue = 3054;
        m.HolyCross = Mat("Mat_R6P2_HolyCross", M_Cross, new Color(1f, 0.52f, 0.06f, 1f), new Color(1f, 0.98f, 0.88f, 1f), new Color(1f, 0.78f, 0.24f, 1f), 2.15f, speed: 1.1f);
        m.HolyRuneHalo = Mat("Mat_R6P2_HolyRuneHalo", M_RuneCircle, new Color(1f, 0.62f, 0.10f, 1f), new Color(1f, 0.98f, 0.86f, 1f), new Color(1f, 0.80f, 0.28f, 1f), 1.85f, speed: 0.75f);
        m.HolyFloorCircle = Mat("Mat_R6P2_HolyFloorCircle", M_RuneCircle, new Color(1f, 0.60f, 0.10f, 1f), new Color(1f, 0.98f, 0.86f, 1f), new Color(1f, 0.82f, 0.30f, 1f), 2.45f, speed: 0.95f);
        m.HolyCrossRays = Mat("Mat_R6P2_HolyCrossRays", M_Supernova, new Color(1f, 0.62f, 0.12f, 1f), new Color(1f, 0.96f, 0.80f, 1f), new Color(1f, 0.80f, 0.32f, 1f), 1.55f, speed: 0.65f, detail: 3f);

        // 3D shimmering crystalline cross material (renders in Transparent+62 after smoke so facets blaze crisply with warm gold bevels & white-gold spine!)
        Shader crystalSh = Shader.Find("HouseOfGhosts/Round6P2CrystalCross");
        if (crystalSh == null) throw new System.Exception("HouseOfGhosts/Round6P2CrystalCross shader not found / not compiled.");
        m.CrystalCross = LoadOrCreateMat("Mat_R6P2_CrystalCross3D", crystalSh);
        m.CrystalCross.SetColor("_GoldColor", new Color(0.95f, 0.42f, 0.03f, 1f));
        m.CrystalCross.SetColor("_CoreColor", new Color(1f, 0.99f, 0.92f, 1f));
        m.CrystalCross.SetColor("_FacetColor", new Color(1f, 0.80f, 0.32f, 1f));
        m.CrystalCross.SetFloat("_Intensity", 1.82f);
        m.CrystalCross.SetFloat("_PulseSpeed", 3.4f);
        m.CrystalCross.renderQueue = 3062;
        EditorUtility.SetDirty(m.CrystalCross);

        m.CrimsonBand = Mat("Mat_R6P2_CrimsonEnergyBand", M_Band, Crimson, CrimsonCore, Violet, 2.4f, speed: 1.2f, detail: 3f);
        m.VortexSlash = Mat("Mat_R6P2_CrimsonVortexSlash", M_Band, new Color(1f, 0.06f, 0.02f, 1f), new Color(1f, 0.92f, 0.78f, 1f), Orange, 3.0f, speed: 2.8f, detail: 2f);
        m.CrimsonTooth = Mat("Mat_R6P2_CrimsonSpikeTooth", M_Tooth, Crimson, CrimsonCore, Violet, 1.9f);
        m.CrimsonSpark = Mat("Mat_R6P2_CrimsonSpark", M_SoftGlow, Crimson, CrimsonCore, Violet, 2.0f);
        m.CrimsonEmber = Mat("Mat_R6P2_CrimsonEmber", M_Ember, Crimson, CrimsonCore, Violet, 2.2f);
        m.CrimsonSmoke = Mat("Mat_R6P2_CrimsonSmoke", M_Smoke, new Color(0.4f, 0.03f, 0.02f, 0.8f), new Color(1.0f, 0.1f, 0.04f, 1f), Violet, 1f, smoke: true);
        m.DemonSmoke = Mat("Mat_R6P2_DemonStormSmoke", M_Smoke, new Color(0.085f, 0.012f, 0.008f, 0.88f), new Color(0.32f, 0.035f, 0.012f, 1f), Crimson, 0.85f, speed: 1.2f, detail: 1.65f, smoke: true);
        m.DemonSmoke.renderQueue = 3046;
        m.AshSmoke = Mat("Mat_R6P2_DarkAshSmoke", M_Smoke, new Color(0.035f, 0.025f, 0.025f, 0.9f), new Color(0.45f, 0.05f, 0.02f, 1f), Violet, 1f, smoke: true);
        m.AngryFace = Mat("Mat_R6P2_AngryFace", M_Face, new Color(1f, 0.12f, 0.02f, 1f), new Color(1f, 0.95f, 0.65f, 1f), Orange, 2.5f, smoke: true);
        m.AngryFace.renderQueue = 3056;
        m.CageBar = Mat("Mat_R6P2_CageBar", M_CageBar, new Color(1f, 0.06f, 0.02f, 1f), new Color(1f, 0.78f, 0.58f, 1f), Violet, 2.35f, speed: 1.2f);
        m.CageArc = Mat("Mat_R6P2_CageArc", M_Arc, new Color(1f, 0.07f, 0.03f, 1f), new Color(1f, 0.94f, 0.88f, 1f), Violet, 2.5f, speed: 1.15f);
        m.CrimsonRing = Mat("Mat_R6P2_CrimsonShockRing", M_Ring, Crimson, CrimsonCore, Violet, 1.9f);
        m.CrimsonPillar = Mat("Mat_R6P2_CrimsonPillar", M_Pillar, Crimson, CrimsonCore, Violet, 1.1f);
        m.MagicRuneCircle = Mat("Mat_R6P2_MagicRuneCircle", M_RuneCircle, new Color(1f, 0.09f, 0.02f, 1f), new Color(1f, 0.93f, 0.62f, 1f), Orange, 2.35f, speed: 1.15f);
        m.FieryTopBand = Mat("Mat_R6P2_FieryTopBand", M_Band, new Color(1f, 0.10f, 0.02f, 1f), new Color(1f, 0.72f, 0.30f, 1f), Crimson, 2.55f, speed: 2.0f, detail: 4f);
        m.ClimbBoundBand = Mat("Mat_R6P2_ClimbBoundBand", M_Band, new Color(1f, 0.08f, 0.02f, 1f), new Color(1f, 0.85f, 0.62f, 1f), Orange, 2.35f, speed: 2.4f, detail: 3f);

        m.CorePlasmaSmoke = Mat("Mat_R6P2_CorePlasmaSmoke", M_Pillar, new Color(0.95f, 0.09f, 0.02f, 1f), new Color(1.0f, 0.56f, 0.18f, 1f), Orange, 1.45f, speed: 1.8f);
        m.GroundDustSmoke = Mat("Mat_R6P2_GroundDustSmoke", M_Smoke, new Color(0.035f, 0.015f, 0.015f, 0.58f), new Color(0.11f, 0.022f, 0.008f, 1f), Color.black, 0.7f, smoke: true);
        m.GroundDustSmoke.renderQueue = 3048;
        m.DeepShadowSmoke = Mat("Mat_R6P2_DeepShadowSmoke", M_Smoke, new Color(0.006f, 0.003f, 0.006f, 0.82f), new Color(0.010f, 0.003f, 0.004f, 1f), Color.black, 0.35f, smoke: true);
        m.DeepShadowSmoke.renderQueue = 3044;

        m.WhiteMote = Mat("Mat_R6P2_WhiteSoulMote", M_SoftGlow, White, Color.white, Violet, 1.8f);
        m.HolyFlash = Mat("Mat_R6P2_HolyFlash", M_SoftGlow, new Color(1f, 0.78f, 0.36f, 1f), Color.white, Violet, 2.8f);
        m.HolyRing = Mat("Mat_R6P2_HolyShockRing", M_Ring, new Color(1f, 0.78f, 0.38f, 1f), Color.white, Violet, 2.35f);
        m.HolySkyPillar = Mat("Mat_R6P2_HolySkyPillar", M_Pillar, new Color(1f, 0.76f, 0.32f, 1f), Color.white, Gold, 2.2f, speed: 1.8f);
        m.SupernovaRays = Mat("Mat_R6P2_SupernovaRays", M_Supernova, new Color(1f, 0.65f, 0.14f, 1f), Color.white, new Color(1f, 0.86f, 0.42f, 1f), 2.6f, speed: 1.8f, detail: 3f);
        m.BHLensingHalo = Mat("Mat_R6P2_BHLensingHalo", M_Supernova, new Color(1f, 0.56f, 0.10f, 1f), new Color(1f, 0.97f, 0.82f, 1f), Crimson, 2.4f, speed: 1.6f, detail: 1f);
        m.HorizonGold = Mat("Mat_R6P2_AccretionGold", M_Accretion, new Color(1f, 0.58f, 0.10f, 1f), new Color(1f, 0.97f, 0.82f, 1f), Crimson, 2.5f, speed: 1.4f, detail: 2f);
        m.HorizonCrimson = Mat("Mat_R6P2_AccretionCrimson", M_Accretion, new Color(1f, 0.14f, 0.04f, 1f), Gold, new Color(0.55f, 0.02f, 0.06f, 1f), 2.1f, speed: -1.1f, detail: 3f);

        m.Rift = Mat("Mat_R6P2_CrimsonRift", M_Rift, Crimson, new Color(1f, 0.95f, 0.8f, 1f), Violet, 2.2f);
        m.VioletSmoke = Mat("Mat_R6P2_VioletSmoke", M_Smoke, new Color(0.12f, 0.03f, 0.2f, 0.75f), new Color(0.35f, 0.08f, 0.7f, 1f), Violet, 1f, smoke: true);
        m.VioletShard = Mat("Mat_R6P2_VioletGlassShard", M_Shard, Violet, new Color(0.9f, 0.8f, 1f, 1f), Crimson, 1.8f);

        // Invisible-ghost Veil Tear upgrade materials
        m.VeilOrb = Mat("Mat_R6P2_VeilPlasmaOrb", M_PlasmaOrb, new Color(0.52f, 0.10f, 1f, 1f), new Color(1f, 0.86f, 1f, 1f), new Color(1f, 0.22f, 0.78f, 1f), 1.9f, speed: 1.2f);
        m.VeilOrbArc = Mat("Mat_R6P2_VeilOrbArc", M_Arc, new Color(0.62f, 0.14f, 1f, 1f), new Color(0.98f, 0.92f, 1f, 1f), Violet, 2.6f, speed: 1.3f);
        m.VoidSmoke = Mat("Mat_R6P2_VeilVoidTendrils", M_Smoke, new Color(0.035f, 0.006f, 0.06f, 0.78f), new Color(0.15f, 0.02f, 0.26f, 1f), Violet, 0.85f, speed: 1.6f, detail: 1.4f, smoke: true);
        m.VoidSmoke.renderQueue = 3048;
        m.VioletRibbon = Mat("Mat_R6P2_VeilShardRibbon", M_Band, new Color(0.58f, 0.12f, 1f, 1f), new Color(0.96f, 0.86f, 1f, 1f), new Color(1f, 0.25f, 0.7f, 1f), 2.0f, speed: 2.2f, detail: 2f);
        m.VioletEmber = Mat("Mat_R6P2_VeilLuminousStreak", M_Ember, new Color(0.62f, 0.16f, 1f, 1f), new Color(1f, 0.92f, 1f, 1f), Violet, 2.3f);
        m.VioletGlitter = Mat("Mat_R6P2_VeilMicroGlitter", M_SoftGlow, new Color(0.75f, 0.45f, 1f, 1f), Color.white, Violet, 2.2f);
        m.VeilShockRing = Mat("Mat_R6P2_VeilPlanarShock", M_Ring, new Color(0.62f, 0.14f, 1f, 1f), new Color(1f, 0.85f, 1f, 1f), Crimson, 2.0f, speed: 2.0f);
        m.VeilFlashLine = Mat("Mat_R6P2_VeilRippleFlash", M_Ember, new Color(0.85f, 0.28f, 1f, 1f), new Color(1f, 0.95f, 1f, 1f), Violet, 2.4f);
        m.VeilGroundGlow = Mat("Mat_R6P2_VeilGroundGlow", M_SoftGlow, new Color(0.85f, 0.05f, 0.32f, 1f), new Color(0.72f, 0.22f, 1f, 1f), Violet, 1.25f);
        m.VeilGroundRing = Mat("Mat_R6P2_VeilGroundRipple", M_Ring, new Color(1f, 0.08f, 0.22f, 1f), new Color(0.85f, 0.45f, 1f, 1f), Violet, 1.7f, speed: 1.5f);
        m.ScorchDot = Mat("Mat_R6P2_VeilScorchDot", M_Smoke, new Color(0.03f, 0.01f, 0.012f, 0.85f), new Color(0.75f, 0.10f, 0.03f, 1f), Crimson, 1f, detail: 2.2f, smoke: true);
        m.ScorchDot.renderQueue = 3040;

        m.OrangeGlow = Mat("Mat_R6P2_OrangeGlow", M_SoftGlow, Orange, OrangeCore, Violet, 1.8f);
        m.OrangeEmber = Mat("Mat_R6P2_OrangeEmber", M_Ember, Orange, OrangeCore, Violet, 2.2f);

        // Black hole (dedicated single-pass URP 17 void + photon ring shader)
        Shader bh = Shader.Find("HouseOfGhosts/Round6P2BlackHole");
        m.BlackHole = LoadOrCreateMat("Mat_R6P2_BlackHoleCore", bh);
        m.BlackHole.SetColor("_RimColor", new Color(1f, 0.92f, 0.64f, 1f));
        m.BlackHole.SetColor("_InnerRimColor", new Color(1f, 0.09f, 0.03f, 1f));
        m.BlackHole.SetFloat("_RimPower", 3.2f);
        m.BlackHole.SetFloat("_RimIntensity", 3.4f);
        EditorUtility.SetDirty(m.BlackHole);

        // Wall crater shader (stored inside Round6FinalePart2/Shaders/Round6WallCrater.shader, tuned dark soot + molten red/orange)
        Shader crater = Shader.Find("HouseOfGhosts/Round6WallCrater");
        if (crater == null) throw new System.Exception("HouseOfGhosts/Round6WallCrater shader not found / not compiled.");
        m.WallCrater = LoadOrCreateMat("Mat_R6P2_WallMoltenCrater", crater);
        m.WallCrater.SetColor("_SootColor", new Color(0.03f, 0.01f, 0.008f, 0.97f));
        m.WallCrater.SetColor("_CrimsonColor", new Color(0.85f, 0.05f, 0.02f, 1f));
        m.WallCrater.SetColor("_OrangeColor", new Color(1f, 0.36f, 0.03f, 1f));
        m.WallCrater.SetColor("_HotCoreColor", new Color(1f, 0.8f, 0.35f, 1f));
        m.WallCrater.SetFloat("_HeatBoost", 2.1f);
        m.WallCrater.SetFloat("_CrackCount", 12f);
        EditorUtility.SetDirty(m.WallCrater);

        // Floor scorch fissures underneath & outside the magic circle during Phase 4 crush
        m.FloorScorch = LoadOrCreateMat("Mat_R6P2_CrushFloorScorch", crater);
        m.FloorScorch.SetColor("_SootColor", new Color(0.015f, 0.006f, 0.006f, 0.94f));
        m.FloorScorch.SetColor("_CrimsonColor", new Color(0.95f, 0.06f, 0.02f, 1f));
        m.FloorScorch.SetColor("_OrangeColor", new Color(1f, 0.42f, 0.04f, 1f));
        m.FloorScorch.SetColor("_HotCoreColor", new Color(1f, 0.92f, 0.55f, 1f));
        m.FloorScorch.SetFloat("_HeatBoost", 2.4f);
        m.FloorScorch.SetFloat("_CrackCount", 14f);
        m.FloorScorch.renderQueue = 3038;
        EditorUtility.SetDirty(m.FloorScorch);

        // Phase 2 subtle glowing floor fissures, ground heat ripple, and base molten energy pool
        m.BaseFissures = LoadOrCreateMat("Mat_R6P2_BaseFloorFissures", crater);
        m.BaseFissures.SetColor("_SootColor", new Color(0.015f, 0.006f, 0.006f, 0.72f));
        m.BaseFissures.SetColor("_CrimsonColor", new Color(0.95f, 0.08f, 0.02f, 1f));
        m.BaseFissures.SetColor("_OrangeColor", new Color(1f, 0.38f, 0.04f, 1f));
        m.BaseFissures.SetColor("_HotCoreColor", new Color(1f, 0.85f, 0.45f, 1f));
        m.BaseFissures.SetFloat("_HeatBoost", 1.85f);
        m.BaseFissures.SetFloat("_CrackCount", 10f);
        m.BaseFissures.renderQueue = 3036;
        EditorUtility.SetDirty(m.BaseFissures);

        m.HeatRippleRing = Mat("Mat_R6P2_HeatRippleRing", M_Ring, new Color(1f, 0.22f, 0.04f, 1f), new Color(1f, 0.62f, 0.20f, 1f), Crimson, 1.45f, speed: 1.8f);
        m.MoltenPoolGlow = Mat("Mat_R6P2_MoltenPoolGlow", M_SoftGlow, new Color(1f, 0.14f, 0.03f, 1f), new Color(1f, 0.76f, 0.28f, 1f), Orange, 2.0f);

        // Lit charred rock for debris chunks
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        m.Rock = LoadOrCreateMat("Mat_R6P2_CharredRock", lit);
        m.Rock.SetColor("_BaseColor", new Color(0.06f, 0.04f, 0.035f, 1f));
        m.Rock.SetFloat("_Smoothness", 0.12f);
        m.Rock.EnableKeyword("_EMISSION");
        m.Rock.SetColor("_EmissionColor", new Color(0.45f, 0.08f, 0.01f, 1f));
        m.Rock.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        m.Rock.enableInstancing = true;
        EditorUtility.SetDirty(m.Rock);

        return m;
    }

    private static Material LoadOrCreateMat(string name, Shader shader)
    {
        string path = k_Mat + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }
        return mat;
    }

    private static Material Mat(string name, float mode, Color col, Color core, Color accent, float intensity,
                                float speed = 1f, float detail = 1f, bool smoke = false)
    {
        Material mat = LoadOrCreateMat(name, s_Particle);
        mat.SetFloat("_Mode", mode);
        mat.SetColor("_Color", col);
        mat.SetColor("_CoreColor", core);
        mat.SetColor("_AccentColor", accent);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_Speed", speed);
        mat.SetFloat("_Detail", detail);
        mat.SetFloat("_StretchAxis", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", smoke ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
        mat.renderQueue = smoke ? 3050 : 3060;
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // =====================================================================================
    // MESHES
    // =====================================================================================
    private static Meshes BuildMeshes()
    {
        Meshes me = new Meshes();
        me.BandRing = SaveMesh(BandRingMesh("Mesh_R6P2_BandRing", 0.92f, 0.15f, 72, 4f), "Mesh_R6P2_BandRing");
        me.BandRingThin = SaveMesh(BandRingMesh("Mesh_R6P2_BandRingThin", 0.92f, 0.06f, 72, 6f), "Mesh_R6P2_BandRingThin");
        me.BandSmall = SaveMesh(BandRingMesh("Mesh_R6P2_BandSmall", 1.0f, 0.08f, 56, 3f), "Mesh_R6P2_BandSmall");
        me.CageRingOuter = SaveMesh(BandRingMesh("Mesh_R6P2_CageRingOuter", 0.93f, 0.16f, 72, 4f, 0.042f, 0.022f), "Mesh_R6P2_CageRingOuter");
        me.CageRingTop = SaveMesh(BandRingMesh("Mesh_R6P2_CageRingTop", 0.94f, 0.24f, 72, 4f, 0.052f, 0.032f), "Mesh_R6P2_CageRingTop");
        me.CageClimbBound = SaveMesh(BandRingMesh("Mesh_R6P2_CageClimbBound", 0.935f, 0.085f, 72, 4f, 0.038f, 0.018f), "Mesh_R6P2_CageClimbBound");
        me.HelixRibbons = SaveMesh(HelixRibbonsMesh("Mesh_R6P2_HelixRibbons", 56), "Mesh_R6P2_HelixRibbons");
        me.CrystalCross = SaveMesh(CrystalCrossMesh("Mesh_R6P2_CrystalCross"), "Mesh_R6P2_CrystalCross");
        me.VortexSlash = SaveMesh(VortexSlashMesh("Mesh_R6P2_VortexSlash", 48), "Mesh_R6P2_VortexSlash");
        me.AccretionDisc = SaveMesh(AccretionDiscMesh("Mesh_R6P2_AccretionDisc", 0.56f, 2.25f, 72, 6), "Mesh_R6P2_AccretionDisc");
        me.SpikeTeeth = SaveMesh(SpikeTeethMesh("Mesh_R6P2_SpikeTeeth", 28, 0.96f, 0.30f, 0.12f, 30f), "Mesh_R6P2_SpikeTeeth");
        me.CageBars = SaveMesh(CageBarsMesh("Mesh_R6P2_CageBars", 15, 0.92f, 1.88f, 0.12f), "Mesh_R6P2_CageBars");
        me.Rock = SaveMesh(RockMesh("Mesh_R6P2_RockChunk"), "Mesh_R6P2_RockChunk");
        me.Shard = SaveMesh(ShardMesh("Mesh_R6P2_GlassShard"), "Mesh_R6P2_GlassShard");
        return me;
    }

    private static Mesh SaveMesh(Mesh fresh, string name)
    {
        string path = k_Mat + "/" + name + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }
        existing.Clear();
        existing.vertices = fresh.vertices;
        existing.normals = fresh.normals;
        existing.uv = fresh.uv;
        existing.triangles = fresh.triangles;
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(fresh);
        return existing;
    }

    // Short vertical cylinder strip: u = around ring (repeated), v = height. Optional subtle organic radial/vertical asymmetry.
    private static Mesh BandRingMesh(string name, float radius, float height, int seg, float uRepeat,
                                     float radialAsymmetry = 0f, float verticalWave = 0f)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Vector3> n = new List<Vector3>();
        List<int> t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float rMod = 1f + radialAsymmetry * (0.65f * Mathf.Sin(a * 3f + 0.4f) + 0.35f * Mathf.Cos(a * 5f - 0.8f));
            float yMod = verticalWave * Mathf.Sin(a * 3f + 1.1f);
            float u = i / (float)seg * uRepeat;
            v.Add(dir * (radius * rMod) + Vector3.up * (-height * 0.5f + yMod)); uv.Add(new Vector2(u, 0f)); n.Add(dir);
            v.Add(dir * (radius * rMod) + Vector3.up * (height * 0.5f + yMod)); uv.Add(new Vector2(u, 1f)); n.Add(dir);
        }
        for (int i = 0; i < seg; i++)
        {
            int b = i * 2;
            t.Add(b); t.Add(b + 1); t.Add(b + 2);
            t.Add(b + 1); t.Add(b + 3); t.Add(b + 2);
        }
        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    // Two intertwined graceful 3D sweeping energy ribbons wrapping organically around the Phase 2 core
    private static Mesh HelixRibbonsMesh(string name, int segs)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Vector3> n = new List<Vector3>();
        List<int> t = new List<int>();

        for (int strand = 0; strand < 2; strand++)
        {
            float baseAngle = strand * Mathf.PI + 0.15f;
            float sweepRad = (strand == 0 ? 4.45f : 4.10f);
            float yStart = strand == 0 ? 0.10f : 0.18f;
            float yEnd = strand == 0 ? 1.46f : 1.34f;
            float maxRad = strand == 0 ? 1.12f : 0.98f;
            float baseWidth = strand == 0 ? 0.145f : 0.125f;
            int startV = v.Count;

            for (int i = 0; i <= segs; i++)
            {
                float s = i / (float)segs;
                float a = baseAngle + s * sweepRad;
                float env = Mathf.Max(0f, Mathf.Sin(s * Mathf.PI));
                float r = Mathf.Lerp(0.46f, maxRad, Mathf.Pow(env, 0.58f));
                float y = Mathf.Lerp(yStart, yEnd, s) + 0.08f * Mathf.Sin(s * Mathf.PI * 2.0f + strand);
                Vector3 center = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // Tilted ribbon normal so it reads cleanly from both side & high angles
                Vector3 halfW = (Vector3.up * 0.80f + radial * 0.60f).normalized * (baseWidth * (0.20f + 0.80f * env));
                v.Add(center - halfW); uv.Add(new Vector2(s * 2.0f, 0f)); n.Add(radial);
                v.Add(center + halfW); uv.Add(new Vector2(s * 2.0f, 1f)); n.Add(radial);
            }
            for (int i = 0; i < segs; i++)
            {
                int b = startV + i * 2;
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
                t.Add(b + 1); t.Add(b + 3); t.Add(b + 2);
            }
        }
        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    // Flat 3D annulus disc (uv.x = 0..1 around disc, uv.y = 0 inner edge -> 1 outer edge) for seamless swirling accretion plasma.
    private static Mesh AccretionDiscMesh(string name, float innerRadius, float outerRadius, int seg, int radialRings)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Vector3> n = new List<Vector3>();
        List<int> t = new List<int>();
        int ringCols = radialRings + 1;
        for (int i = 0; i <= seg; i++)
        {
            float u = i / (float)seg;
            float a = u * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (int r = 0; r <= radialRings; r++)
            {
                float rv = r / (float)radialRings;
                float rad = Mathf.Lerp(innerRadius, outerRadius, rv);
                v.Add(dir * rad);
                uv.Add(new Vector2(u, rv));
                n.Add(Vector3.up);
            }
        }
        for (int i = 0; i < seg; i++)
        {
            int rowA = i * ringCols;
            int rowB = (i + 1) * ringCols;
            for (int r = 0; r < radialRings; r++)
            {
                int a0 = rowA + r;
                int a1 = rowA + r + 1;
                int b0 = rowB + r;
                int b1 = rowB + r + 1;
                t.Add(a0); t.Add(a1); t.Add(b0);
                t.Add(a1); t.Add(b1); t.Add(b0);
            }
        }
        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    // Flat-shaded double-beveled 3D crystalline Holy Cross with crisp diamond ridge facets and pointed spear tips.
    private static Mesh CrystalCrossMesh(string name)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();

        Vector3 c = new Vector3(0f, 0.20f, 0f);
        float zRidge = 0.095f;
        float cornerW = 0.080f;
        Vector3 cFront = c + new Vector3(0f, 0f, zRidge);
        Vector3 cBack = c + new Vector3(0f, 0f, -zRidge);

        // Four sleek gothic spear-tipped beveled arms: Up, Down (longer Latin stem), Right, Left
        Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.right, Vector3.left };
        Vector3[] sides = { Vector3.right, Vector3.left, Vector3.down, Vector3.up };
        float[] armLens = { 0.56f, 0.96f, 0.48f, 0.48f };
        float[] tipLens = { 0.24f, 0.28f, 0.22f, 0.22f };
        float[] flareWs = { 0.104f, 0.108f, 0.100f, 0.100f };

        for (int k = 0; k < 4; k++)
        {
            Vector3 d = dirs[k];
            Vector3 s = sides[k];
            float len = armLens[k];
            float tipL = tipLens[k];
            float fw = flareWs[k];

            Vector3 shoulderL = c + d * cornerW - s * cornerW;
            Vector3 shoulderR = c + d * cornerW + s * cornerW;
            Vector3 neckL = c + d * len - s * fw;
            Vector3 neckR = c + d * len + s * fw;
            Vector3 neckFront = c + d * len + new Vector3(0f, 0f, zRidge * 0.72f);
            Vector3 neckBack = c + d * len + new Vector3(0f, 0f, -zRidge * 0.72f);
            Vector3 tip = c + d * (len + tipL);

            // Front faceted bevel planes (+Z)
            AddFacetTri(v, uv, t, cFront, shoulderL, neckL, 1f, 0f, 0f, Vector3.forward);
            AddFacetTri(v, uv, t, cFront, neckL, neckFront, 1f, 0f, 1f, Vector3.forward);
            AddFacetTri(v, uv, t, cFront, neckFront, neckR, 1f, 1f, 0f, Vector3.forward);
            AddFacetTri(v, uv, t, cFront, neckR, shoulderR, 1f, 0f, 0f, Vector3.forward);
            AddFacetTri(v, uv, t, neckFront, neckL, tip, 1f, 0f, 0.25f, Vector3.forward);
            AddFacetTri(v, uv, t, neckFront, tip, neckR, 1f, 0.25f, 0f, Vector3.forward);

            // Back faceted bevel planes (-Z)
            AddFacetTri(v, uv, t, cBack, shoulderL, neckL, 1f, 0f, 0f, Vector3.back);
            AddFacetTri(v, uv, t, cBack, neckL, neckBack, 1f, 0f, 1f, Vector3.back);
            AddFacetTri(v, uv, t, cBack, neckBack, neckR, 1f, 1f, 0f, Vector3.back);
            AddFacetTri(v, uv, t, cBack, neckR, shoulderR, 1f, 0f, 0f, Vector3.back);
            AddFacetTri(v, uv, t, neckBack, neckL, tip, 1f, 0f, 0.25f, Vector3.back);
            AddFacetTri(v, uv, t, neckBack, tip, neckR, 1f, 0.25f, 0f, Vector3.back);
        }

        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static void AddFacetTri(List<Vector3> v, List<Vector2> uv, List<int> t,
                                    Vector3 a, Vector3 b, Vector3 c, float uvA, float uvB, float uvC, Vector3 outDir)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), outDir) < 0f)
        {
            Vector3 tmp = b; b = c; c = tmp;
            float tmpU = uvB; uvB = uvC; uvC = tmpU;
        }
        int s = v.Count;
        v.Add(a); uv.Add(new Vector2(uvA, 0.5f));
        v.Add(b); uv.Add(new Vector2(uvB, 0.5f));
        v.Add(c); uv.Add(new Vector2(uvC, 0.5f));
        t.Add(s); t.Add(s + 1); t.Add(s + 2);
    }

    // Thick, overlapping aggressive crimson slash ribbon arcs for Phase 1's fast-spinning orbital ring
    private static Mesh VortexSlashMesh(string name, int segs)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Vector3> n = new List<Vector3>();
        List<int> t = new List<int>();

        float[] startAngles = { 0.0f, 1.55f, 3.10f, 4.70f };
        float[] sweepAngles = { 4.35f, 3.95f, 4.20f, 3.65f };
        float[] radii = { 1.08f, 0.92f, 1.18f, 0.84f };
        float[] widths = { 0.32f, 0.25f, 0.23f, 0.18f };
        float[] yOffsets = { 0.0f, 0.045f, -0.045f, 0.08f };

        for (int arc = 0; arc < 4; arc++)
        {
            int startV = v.Count;
            for (int i = 0; i <= segs; i++)
            {
                float s = i / (float)segs;
                float a = startAngles[arc] + s * sweepAngles[arc];
                float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(s * Mathf.PI)), 0.55f);
                float r = radii[arc] * (0.95f + 0.09f * Mathf.Sin(s * Mathf.PI * 1.5f));
                float y = yOffsets[arc] + Mathf.Sin(a * 2f + arc) * 0.045f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 center = dir * r + Vector3.up * y;
                // Wide tilted ribbon blade so the crimson slash reads thickly from both high & eye-level VR views
                Vector3 halfW = (dir * 0.80f + Vector3.up * 0.60f).normalized * (widths[arc] * 0.5f * (0.14f + 0.86f * env));
                v.Add(center - halfW); uv.Add(new Vector2(s * 2.5f, 0f)); n.Add(Vector3.up);
                v.Add(center + halfW); uv.Add(new Vector2(s * 2.5f, 1f)); n.Add(Vector3.up);
            }
            for (int i = 0; i < segs; i++)
            {
                int b = startV + i * 2;
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
                t.Add(b + 1); t.Add(b + 3); t.Add(b + 2);
            }
        }
        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    private static Mesh SpikeTeethMesh(string name, int count, float radius, float height, float baseWidth, float outwardTiltDeg)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();
        float tilt = outwardTiltDeg * Mathf.Deg2Rad;
        for (int i = 0; i < count; i++)
        {
            float a = i / (float)count * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tan = new Vector3(-dir.z, 0f, dir.x);
            float rMod = 1f + 0.042f * (0.65f * Mathf.Sin(a * 3f + 0.4f) + 0.35f * Mathf.Cos(a * 5f - 0.8f));
            Vector3 basePos = dir * (radius * rMod);
            // Varied flame-like irregular spike heights & lean
            float h = height * (0.62f + 0.68f * Mathf.Abs(Mathf.Sin(i * 1.9f + 0.5f)));
            float localTilt = tilt * (0.75f + 0.45f * Mathf.Abs(Mathf.Cos(i * 2.3f)));
            Vector3 tip = basePos + Vector3.up * (h * Mathf.Cos(localTilt)) + dir * (h * Mathf.Sin(localTilt));
            int s = v.Count;
            v.Add(basePos - tan * baseWidth * 0.5f); uv.Add(new Vector2(0f, 0f));
            v.Add(basePos + tan * baseWidth * 0.5f); uv.Add(new Vector2(1f, 0f));
            v.Add(tip); uv.Add(new Vector2(0.5f, 1f));
            t.Add(s); t.Add(s + 2); t.Add(s + 1);
        }
        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh CageBarsMesh(string name, int bars, float radius, float height, float width)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();
        for (int b = 0; b < bars; b++)
        {
            float a = b / (float)bars * Mathf.PI * 2f;
            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            float rMod = 1f + 0.042f * (0.65f * Mathf.Sin(a * 3f + 0.4f) + 0.35f * Mathf.Cos(a * 5f - 0.8f));
            Vector3 basePos = radial * (radius * rMod);
            // Alternate thick structural conduit pillars (every 3rd beam) and slimmer secondary energy filaments
            bool isPrimaryPillar = (b % 3 == 0);
            float barHalfW = isPrimaryPillar ? (width * 0.82f) : (width * 0.36f);
            for (int q = 0; q < 2; q++)
            {
                Vector3 right = q == 0 ? tangent : radial;
                int s = v.Count;
                v.Add(basePos - right * barHalfW + Vector3.up * 0.04f); uv.Add(new Vector2(0f, 0f));
                v.Add(basePos + right * barHalfW + Vector3.up * 0.04f); uv.Add(new Vector2(1f, 0f));
                v.Add(basePos + right * barHalfW + Vector3.up * height); uv.Add(new Vector2(1f, 1f));
                v.Add(basePos - right * barHalfW + Vector3.up * height); uv.Add(new Vector2(0f, 1f));
                t.Add(s); t.Add(s + 1); t.Add(s + 2);
                t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }
        }
        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // Flat-shaded jittered icosahedron = cheap convincing rock chunk
    private static Mesh RockMesh(string name)
    {
        float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] baseV =
        {
            new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
            new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
            new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1)
        };
        int[] f =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };
        Random.State prev = Random.state;
        Random.InitState(4242);
        for (int i = 0; i < baseV.Length; i++)
        {
            baseV[i] = baseV[i].normalized * Random.Range(0.72f, 1.12f) * 0.5f;
            baseV[i].y *= 0.75f;
        }
        Random.state = prev;

        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();
        for (int i = 0; i < f.Length; i++)
        {
            v.Add(baseV[f[i]]);
            t.Add(i);
        }
        Mesh m = new Mesh { name = name };
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh ShardMesh(string name)
    {
        Mesh m = new Mesh { name = name };
        m.vertices = new[] { new Vector3(-0.35f, -0.5f, 0f), new Vector3(0.4f, -0.45f, 0f), new Vector3(0.05f, 0.55f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f) };
        m.triangles = new[] { 0, 2, 1 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // =====================================================================================
    // SHOWCASE SCENE
    // =====================================================================================
    private static void EnsurePart2Hud()
    {
        if (File.Exists(k_Part2HudPath))
            return;
        string txt = File.ReadAllText(k_Part1HudPath);
        txt = txt.Replace("Round 6 Finale VFX Range", "Round 6 Finale \u00B7 Part 2");
        File.WriteAllText(k_Part2HudPath, txt);
        AssetDatabase.ImportAsset(k_Part2HudPath);
    }

    private static GameObject L(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void PopulateShowcaseScene(Scene scene)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.055f, 0.048f, 0.068f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.025f, 0.02f, 0.032f, 1f);
        RenderSettings.fogDensity = 0.032f;

        GameObject camObj = new GameObject("Showcase Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.022f, 0.018f, 0.03f, 1f);
        cam.fieldOfView = 52f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 60f;
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();

        GameObject key = new GameObject("Studio_MoonKeyLight");
        key.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        Light kl = key.AddComponent<Light>();
        kl.type = LightType.Directional; kl.color = new Color(0.72f, 0.78f, 0.96f); kl.intensity = 0.42f;

        GameObject accent = new GameObject("Studio_StageAccentLight");
        accent.transform.position = new Vector3(0f, 3.2f, 3.2f);
        Light al = accent.AddComponent<Light>();
        al.type = LightType.Point; al.color = new Color(1f, 0.45f, 0.35f); al.range = 9f; al.intensity = 1.6f;

        Material matFloor = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/TestShowcase/Mat_ShowcaseFloor.mat");
        Material matWall = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/TestShowcase/Mat_ShowcaseWall.mat");
        Material matStand = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/TestShowcase/Mat_ShowcaseStand.mat");

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Studio_Floor";
        floor.transform.position = new Vector3(0f, -0.05f, 2.5f);
        floor.transform.localScale = new Vector3(16f, 0.1f, 16f);
        if (matFloor != null) floor.GetComponent<MeshRenderer>().sharedMaterial = matFloor;

        GameObject stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stand.name = "Pistol_Stand";
        stand.transform.position = new Vector3(0f, 0.5f, 0f);
        stand.transform.localScale = new Vector3(0.32f, 0.5f, 0.32f);
        if (matStand != null) stand.GetComponent<MeshRenderer>().sharedMaterial = matStand;

        GameObject pistolPivot = new GameObject("Showcase_HolyPistol");
        pistolPivot.transform.position = new Vector3(0f, 1.1f, 0f);
        GameObject glock = L("Assets/HouseOfGhosts/Ferron/Models/Prefabs/Glock19.prefab");
        if (glock != null)
        {
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(glock, scene);
            g.transform.SetParent(pistolPivot.transform, false);
            g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }
        GameObject muzzle = new GameObject("MuzzlePoint");
        muzzle.transform.SetParent(pistolPivot.transform, false);
        muzzle.transform.localPosition = new Vector3(0f, 0.045f, 0.13f);

        GameObject magStand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        magStand.name = "CrimsonMag_Stand";
        magStand.transform.position = new Vector3(0.75f, 0.36f, 0.35f);
        magStand.transform.localScale = new Vector3(0.3f, 0.36f, 0.3f);
        if (matStand != null) magStand.GetComponent<MeshRenderer>().sharedMaterial = matStand;

        GameObject magAnchor = new GameObject("SpecialMag_PreviewAnchor");
        magAnchor.transform.position = new Vector3(0.75f, 0.8f, 0.35f);
        GameObject magModel = L("Assets/HouseOfGhosts/Khamid/Prefabs/Magazine (1).prefab");
        if (magModel != null)
        {
            GameObject mv = (GameObject)PrefabUtility.InstantiatePrefab(magModel, scene);
            mv.transform.SetParent(magAnchor.transform, false);
            mv.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            mv.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            mv.transform.localScale = Vector3.one * 1.15f;
        }

        GameObject ghostAnchor = new GameObject("Ghost_StageAnchor");
        ghostAnchor.transform.position = new Vector3(0f, 0f, 3.85f);

        GameObject ghost = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        ghost.name = "Showcase_GhostDummy";
        ghost.transform.position = new Vector3(0f, 0.95f, 3.85f);
        ghost.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        ghost.transform.localScale = new Vector3(0.62f, 0.92f, 0.62f);
        GhostTarget dummy = ghost.AddComponent<GhostTarget>();
        SerializedObject dso = new SerializedObject(dummy);
        dso.FindProperty("isTestDummy").boolValue = true;
        dso.FindProperty("spectralMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/HouseOfGhosts/Khamid/Materials/Mat_GhostSpectral.mat");
        dso.ApplyModifiedPropertiesWithoutUndo();

        GameObject wallRoot = new GameObject("Showcase_WallTarget");
        wallRoot.transform.position = new Vector3(0f, 1.55f, 4.35f);
        GameObject wallMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallMesh.name = "Wall_Backdrop";
        wallMesh.transform.SetParent(wallRoot.transform, false);
        wallMesh.transform.localScale = new Vector3(4.6f, 3.1f, 0.22f);
        if (matWall != null) wallMesh.GetComponent<MeshRenderer>().sharedMaterial = matWall;
        GameObject wallHit = new GameObject("Wall_ImpactPoint");
        wallHit.transform.SetParent(wallRoot.transform, false);
        wallHit.transform.localPosition = new Vector3(0f, -0.2f, -0.115f);
        wallRoot.SetActive(false);

        GameObject ctrlObj = new GameObject("Round6P2_VFXShowcaseController");
        Round6FinaleSequence seq = ctrlObj.AddComponent<Round6FinaleSequence>();
        SerializedObject sso = new SerializedObject(seq);
        sso.FindProperty("p1SuperHolyCrossPrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_SuperHolyCross.prefab");
        sso.FindProperty("p1GoldenExplosionWavePrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_GoldenExplosionWave.prefab");
        sso.FindProperty("p1CrimsonVortexRingPrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_CrimsonVortexRing.prefab");
        sso.FindProperty("p1CrimsonRisingDustPrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_CrimsonRisingDust.prefab");
        sso.FindProperty("p1AngrySpectralFacePrefab").objectReferenceValue = L(k_P1 + "/VFX_R6P2_P1_AngrySpectralFace.prefab");
        sso.FindProperty("p2BottomCrimsonSpikeRingPrefab").objectReferenceValue = L(k_P2 + "/VFX_R6P2_P2_BottomCrimsonSpikeRing.prefab");
        sso.FindProperty("p2TopCrimsonHaloRingPrefab").objectReferenceValue = L(k_P2 + "/VFX_R6P2_P2_TopCrimsonHaloRing.prefab");
        sso.FindProperty("p3CrimsonCageBarsPrefab").objectReferenceValue = L(k_P3 + "/VFX_R6P2_P3_CrimsonEnergyCageBars.prefab");
        sso.FindProperty("p3CageStruggleSparksPrefab").objectReferenceValue = L(k_P3 + "/VFX_R6P2_P3_CageStruggleSparks.prefab");
        sso.FindProperty("p4DisintegrationWhitePrefab").objectReferenceValue = L(k_P4 + "/VFX_R6P2_P4_Disintegration_White.prefab");
        sso.FindProperty("p4DisintegrationRedPrefab").objectReferenceValue = L(k_P4 + "/VFX_R6P2_P4_Disintegration_Red.prefab");
        sso.FindProperty("p5HolyExplosionBurstPrefab").objectReferenceValue = L(k_P5 + "/VFX_R6P2_P5_HolyExplosionBurst.prefab");
        sso.FindProperty("p5BlackHoleSingularityPrefab").objectReferenceValue = L(k_P5 + "/VFX_R6P2_P5_BlackHoleSingularity.prefab");
        sso.ApplyModifiedPropertiesWithoutUndo();

        UIDocument hud = ctrlObj.AddComponent<UIDocument>();
        hud.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/HouseOfGhosts/Khamid/UI/TestShowcase/ShowcasePanelSettings.asset");
        hud.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(k_Part2HudPath);

        Round6FinaleShowcaseController sc = ctrlObj.AddComponent<Round6FinaleShowcaseController>();
        SerializedObject cso = new SerializedObject(sc);
        cso.FindProperty("hudDocument").objectReferenceValue = hud;
        cso.FindProperty("showcaseCamera").objectReferenceValue = cam;
        cso.FindProperty("pistolPivot").objectReferenceValue = pistolPivot.transform;
        cso.FindProperty("pistolMuzzlePoint").objectReferenceValue = muzzle.transform;
        cso.FindProperty("ghostStageAnchor").objectReferenceValue = ghostAnchor.transform;
        cso.FindProperty("showcaseGhostTarget").objectReferenceValue = dummy;
        cso.FindProperty("showcaseWallRoot").objectReferenceValue = wallRoot;
        cso.FindProperty("wallImpactPoint").objectReferenceValue = wallHit.transform;
        cso.FindProperty("specialMagPreviewAnchor").objectReferenceValue = magAnchor.transform;
        cso.FindProperty("finaleSequence").objectReferenceValue = seq;
        cso.FindProperty("vfxMuzzleSolarCross").objectReferenceValue = L("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/MuzzleFlash/VFX_HolyPistol_MuzzleFlash_SolarCross.prefab");
        cso.FindProperty("vfxBulletTrailRibbon").objectReferenceValue = L("Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/BulletTrail/VFXHolyPistolBulletTrailRibbon.prefab");
        cso.FindProperty("vfxWallMoltenCraterScorch").objectReferenceValue = L(k_Wall + "/VFX_R6P2_WallImpact_MoltenCraterScorch.prefab");
        cso.FindProperty("vfxWallFieryDebrisBurst").objectReferenceValue = L(k_Wall + "/VFX_R6P2_WallImpact_FieryDebrisBurst.prefab");
        cso.FindProperty("vfxCloakCrimsonVeilTear").objectReferenceValue = L(k_Cloak + "/VFX_R6P2_CloakImpact_CrimsonVeilTear.prefab");
        cso.FindProperty("vfxSpecialBarrelAura").objectReferenceValue = L(k_Pickup + "/VFX_R6P2_SpecialBarrelAura.prefab");
        cso.FindProperty("vfxSpecialMagIdleGlow").objectReferenceValue = L(k_Pickup + "/VFX_R6P2_SpecialMag_IdleGlow.prefab");
        cso.FindProperty("vfxSpecialMagPickupBurst").objectReferenceValue = L(k_Pickup + "/VFX_R6P2_SpecialMag_PickupBurst.prefab");
        cso.ApplyModifiedPropertiesWithoutUndo();
    }

    // =====================================================================================
    // SMALL HELPERS
    // =====================================================================================
    private static void Save(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    private static GameObject AddQuad(Transform parent, string name, Material mat, Vector3 pos, Vector3 euler, Vector3 scale)
    {
        return AddMesh(parent, name, s_Quad, mat, pos, euler, scale);
    }

    private static GameObject AddMesh(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 euler, Vector3 scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    private static ParticleSystem PS(Transform parent, string name, Material mat,
                                     ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard, bool setStreams = true)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = Color.white;
        var shape = ps.shape;
        shape.enabled = false;

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = mode;
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.lightProbeUsage = LightProbeUsage.Off;
        pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        if (setStreams)
        {
            pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.StableRandomX
            });
        }
        return ps;
    }

    private static void Loop(ParticleSystem.MainModule m, float duration, int maxParticles)
    {
        m.duration = duration;
        m.loop = true;
        m.playOnAwake = true;
        m.maxParticles = maxParticles;
    }

    private static void Once(ParticleSystem.MainModule m, float duration, int maxParticles)
    {
        m.duration = duration;
        m.loop = false;
        m.playOnAwake = true;
        m.maxParticles = maxParticles;
    }

    private static void Burst(ParticleSystem ps, int count)
    {
        var e = ps.emission;
        e.rateOverTime = 0f;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
    }

    private static void Stretch(ParticleSystem ps, float velocityScale)
    {
        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.velocityScale = velocityScale;
        pr.lengthScale = 1.2f;
    }

    private static void SizeCurve(ParticleSystem ps, float start, float mid, float end)
    {
        var s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, start), new Keyframe(0.35f, mid), new Keyframe(1f, end)));
    }

    private static void ColorFade(ParticleSystem ps, Color col, float fadeInEnd, float fadeOutStart)
    {
        var c = ps.colorOverLifetime;
        c.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeInEnd), new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        c.color = new ParticleSystem.MinMaxGradient(g);
    }

    private static void Noise(ParticleSystem ps, float strength, float frequency)
    {
        var n = ps.noise;
        n.enabled = true;
        n.strength = strength;
        n.frequency = frequency;
        n.quality = ParticleSystemNoiseQuality.Low;
    }

    private static void Ext(ParticleSystem ps, float multiplier = 1.4f)
    {
        var x = ps.externalForces;
        x.enabled = true;
        x.multiplier = multiplier;
    }

    // Linear velocity X/Y/Z must all use the same curve mode, so set all three as TwoConstants.
    private static void VelY(ParticleSystem.VelocityOverLifetimeModule v, float min, float max)
    {
        v.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        v.y = new ParticleSystem.MinMaxCurve(min, max);
        v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
    }
}
#endif
