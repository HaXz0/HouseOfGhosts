#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds Quest-3-optimized procedural VFX prefabs for ghost hiding inside cupboards and drawers
/// under Assets/HouseOfGhosts/Khamid/VFX/GhostFurnitureHide/ and wires GhostFurnitureContainer +
/// GhostHidingSpot + UV handprint clues into CupboardStation.prefab and DrawerStation.prefab.
/// Never touches teammate folders (Leo/, Ferron/, Pascal/) or PlayerTestScene.unity.
/// </summary>
public static class GhostFurnitureVfxBuilder
{
    private const string k_Root = "Assets/HouseOfGhosts/Khamid/VFX/GhostFurnitureHide";
    private const string k_Mat = k_Root + "/Materials";
    private const string k_Prefabs = k_Root + "/Prefabs";
    private const string k_CupboardPrefab = "Assets/HouseOfGhosts/Khamid/Prefabs/CupboardStation.prefab";
    private const string k_DrawerPrefab = "Assets/HouseOfGhosts/Khamid/Prefabs/DrawerStation.prefab";
    private const string k_UvTraceMatPath = "Assets/HouseOfGhosts/Khamid/Materials/Mat_UVGhostTrace.mat";

    private const float M_Mist = 0f;
    private const float M_Eyes = 1f;
    private const float M_Streak = 2f;
    private const float M_Flash = 3f;

    private static Shader s_Shader;

    [MenuItem("HouseOfGhosts/Ghost Furniture/Build Furniture Hide VFX & Wire Prefabs")]
    public static string BuildAllAndWire()
    {
        EnsureFolders();
        s_Shader = Shader.Find("HouseOfGhosts/GhostFurnitureVfx");
        if (s_Shader == null)
            throw new System.Exception("Shader 'HouseOfGhosts/GhostFurnitureVfx' not found or failed to compile.");

        // 1. Materials
        Material matDarkMist = CreateOrUpdateMat("Mat_GhostHide_DarkMist", M_Mist,
            new Color(0.035f, 0.055f, 0.11f, 0.78f),
            new Color(0.24f, 0.56f, 0.78f, 1f),
            new Color(0.14f, 0.06f, 0.28f, 1f),
            intensity: 0.95f, speed: 0.9f, detail: 1.45f, smoke: true, queue: 3048);

        Material matColdWisp = CreateOrUpdateMat("Mat_GhostHide_ColdWisp", M_Mist,
            new Color(0.16f, 0.70f, 1.0f, 0.75f),
            new Color(0.82f, 0.96f, 1.0f, 1f),
            new Color(0.52f, 0.24f, 0.98f, 1f),
            intensity: 1.55f, speed: 1.25f, detail: 1.35f, smoke: false, queue: 3055);

        Material matEerieEyes = CreateOrUpdateMat("Mat_GhostHide_EerieEyes", M_Eyes,
            new Color(0.20f, 0.80f, 1.0f, 1.0f),
            new Color(0.95f, 0.99f, 1.0f, 1f),
            new Color(0.54f, 0.22f, 1.0f, 1f),
            intensity: 2.35f, speed: 1.15f, detail: 1.2f, smoke: true, queue: 3060);

        Material matPhantomStreak = CreateOrUpdateMat("Mat_GhostHide_PhantomStreak", M_Streak,
            new Color(0.18f, 0.76f, 1.0f, 1.0f),
            new Color(0.94f, 0.99f, 1.0f, 1f),
            new Color(0.56f, 0.22f, 1.0f, 1f),
            intensity: 2.25f, speed: 1.8f, detail: 1.2f, smoke: false, queue: 3058);

        Material matColdFlash = CreateOrUpdateMat("Mat_GhostHide_ColdFlash", M_Flash,
            new Color(0.22f, 0.78f, 1.0f, 1.0f),
            new Color(0.96f, 0.99f, 1.0f, 1f),
            new Color(0.52f, 0.20f, 0.96f, 1f),
            intensity: 1.95f, speed: 1.4f, detail: 1.2f, smoke: false, queue: 3059);

        // 2. VFX Prefabs
        GameObject leakPrefab = BuildCrackLeakPrefab(matDarkMist, matColdWisp);
        GameObject essencePrefab = BuildInteriorEssencePrefab(matDarkMist, matColdWisp, matEerieEyes);
        GameObject burstPrefab = BuildBurstEmergePrefab(matDarkMist, matPhantomStreak, matColdFlash);
        GameObject suckPrefab = BuildSuckInPrefab(matDarkMist, matPhantomStreak, matColdFlash);

        AssetDatabase.SaveAssets();

        // 3. Wire CupboardStation.prefab and DrawerStation.prefab (Khamid-owned)
        WireCupboardPrefab(leakPrefab, essencePrefab, burstPrefab, suckPrefab);
        WireDrawerPrefab(leakPrefab, essencePrefab, burstPrefab, suckPrefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Built 4 GhostFurnitureHide VFX prefabs and wired CupboardStation.prefab & DrawerStation.prefab.";
    }

    private static void EnsureFolders()
    {
        foreach (string dir in new[] { k_Root, k_Mat, k_Prefabs })
        {
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
        }
    }

    private static Material CreateOrUpdateMat(
        string name, float mode, Color col, Color core, Color accent,
        float intensity, float speed, float detail, bool smoke, int queue)
    {
        string path = k_Mat + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(s_Shader) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = s_Shader;
        }

        mat.SetFloat("_Mode", mode);
        mat.SetColor("_Color", col);
        mat.SetColor("_CoreColor", core);
        mat.SetColor("_AccentColor", accent);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_Speed", speed);
        mat.SetFloat("_Detail", detail);
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", smoke ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
        mat.renderQueue = queue;
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject BuildCrackLeakPrefab(Material darkMist, Material coldWisp)
    {
        GameObject root = new GameObject("VFX_GhostHide_CrackLeak");

        // Subtle dark cold shadow wisps curling out of the closed door/drawer seam (+Z = outward)
        ParticleSystem dark = PS(root.transform, "Crack_DarkShadowMist", darkMist);
        var dm = dark.main;
        dm.duration = 3.0f; dm.loop = true; dm.playOnAwake = true; dm.maxParticles = 10;
        dm.simulationSpace = ParticleSystemSimulationSpace.World;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var de = dark.emission; de.rateOverTime = 4.2f;
        var ds = dark.shape; ds.enabled = true; ds.shapeType = ParticleSystemShapeType.Box; ds.scale = new Vector3(0.08f, 0.26f, 0.02f);
        var dv = dark.velocityOverLifetime; dv.enabled = true; dv.space = ParticleSystemSimulationSpace.Local;
        dv.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
        dv.y = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        dv.z = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        SizeCurve(dark, 0.45f, 1.0f, 1.65f);
        ColorFade(dark, new Color(1f, 1f, 1f, 0.62f), 0.18f, 0.55f);
        Noise(dark, 0.08f, 1.1f);

        // Delicate pale icy spectral tendrils catching the dim room light
        ParticleSystem wisp = PS(root.transform, "Crack_ColdCyanWisps", coldWisp);
        var wm = wisp.main;
        wm.duration = 3.0f; wm.loop = true; wm.playOnAwake = true; wm.maxParticles = 8;
        wm.simulationSpace = ParticleSystemSimulationSpace.World;
        wm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
        wm.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        wm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        wm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var we = wisp.emission; we.rateOverTime = 3.5f;
        var ws = wisp.shape; ws.enabled = true; ws.shapeType = ParticleSystemShapeType.Box; ws.scale = new Vector3(0.06f, 0.22f, 0.02f);
        var wv = wisp.velocityOverLifetime; wv.enabled = true; wv.space = ParticleSystemSimulationSpace.Local;
        wv.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        wv.y = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        wv.z = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
        SizeCurve(wisp, 0.4f, 1.0f, 1.55f);
        ColorFade(wisp, new Color(0.85f, 0.96f, 1f, 0.42f), 0.20f, 0.55f);
        Noise(wisp, 0.09f, 1.4f);

        return SavePrefab(root, k_Prefabs + "/VFX_GhostHide_CrackLeak.prefab");
    }

    private static GameObject BuildInteriorEssencePrefab(Material darkMist, Material coldWisp, Material eerieEyes)
    {
        GameObject root = new GameObject("VFX_GhostHide_InteriorEssence");

        // 1. Coiled dark shadow fog inside the drawer / cupboard compartment
        ParticleSystem dark = PS(root.transform, "Essence_DarkVoidMist", darkMist);
        var dm = dark.main;
        dm.duration = 1.6f; dm.loop = true; dm.playOnAwake = true; dm.maxParticles = 12;
        dm.simulationSpace = ParticleSystemSimulationSpace.Local;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        dm.startSpeed = 0f;
        dm.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
        dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var de = dark.emission; de.rateOverTime = 16f; de.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
        var ds = dark.shape; ds.enabled = true; ds.shapeType = ParticleSystemShapeType.Sphere; ds.radius = 0.12f;
        var dv = dark.velocityOverLifetime; dv.enabled = true; dv.space = ParticleSystemSimulationSpace.Local;
        dv.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
        SizeCurve(dark, 0.65f, 1.05f, 1.35f);
        ColorFade(dark, new Color(1f, 1f, 1f, 0.92f), 0.12f, 0.60f);

        // 2. Swirling icy-cyan/violet spirit core churning inside the dark cavity
        ParticleSystem core = PS(root.transform, "Essence_SpectralCore", coldWisp);
        var cm = core.main;
        cm.duration = 1.6f; cm.loop = true; cm.playOnAwake = true; cm.maxParticles = 12;
        cm.simulationSpace = ParticleSystemSimulationSpace.Local;
        cm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.75f);
        cm.startSpeed = 0f;
        cm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
        cm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var ce = core.emission; ce.rateOverTime = 18f; ce.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
        var cs = core.shape; cs.enabled = true; cs.shapeType = ParticleSystemShapeType.Sphere; cs.radius = 0.10f;
        var cv = core.velocityOverLifetime; cv.enabled = true; cv.space = ParticleSystemSimulationSpace.Local;
        cv.orbitalY = new ParticleSystem.MinMaxCurve(-3.0f);
        SizeCurve(core, 0.55f, 1.0f, 1.3f);
        ColorFade(core, new Color(0.85f, 0.95f, 1f, 0.85f), 0.10f, 0.60f);

        // 3. Two haunting glowing eyes locked straight onto the player out of the dark interior!
        ParticleSystem eyes = PS(root.transform, "Essence_EerieEyes", eerieEyes);
        eyes.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        var em = eyes.main;
        em.duration = 1.2f; em.loop = false; em.playOnAwake = true; em.maxParticles = 2;
        em.simulationSpace = ParticleSystemSimulationSpace.Local;
        em.startLifetime = 0.75f;
        em.startSpeed = 0f;
        em.startSize = 0.28f;
        var ee = eyes.emission; ee.rateOverTime = 0f; ee.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        SizeCurve(eyes, 0.65f, 1.05f, 1.18f);
        ColorFade(eyes, Color.white, 0.08f, 0.62f);

        return SavePrefab(root, k_Prefabs + "/VFX_GhostHide_InteriorEssence.prefab");
    }

    private static GameObject BuildBurstEmergePrefab(Material darkMist, Material phantomStreak, Material coldFlash)
    {
        GameObject root = new GameObject("VFX_GhostHide_BurstEmerge");

        // 1. Instant icy spectral bloom at the doorway / drawer mouth
        ParticleSystem flash = PS(root.transform, "Burst_ColdFlash", coldFlash);
        var fm = flash.main;
        fm.duration = 0.45f; fm.loop = false; fm.playOnAwake = true; fm.maxParticles = 2;
        fm.startLifetime = 0.34f; fm.startSpeed = 0f; fm.startSize = 0.68f;
        var fe = flash.emission; fe.rateOverTime = 0f; fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        SizeCurve(flash, 0.28f, 1.05f, 1.30f);
        ColorFade(flash, Color.white, 0.06f, 0.35f);

        // 2. Swirling dark-indigo & icy mist plume erupting forward along +Z into the room
        ParticleSystem plume = PS(root.transform, "Burst_DarkShadowPlume", darkMist);
        var pm = plume.main;
        pm.duration = 0.6f; pm.loop = false; pm.playOnAwake = true; pm.maxParticles = 16;
        pm.simulationSpace = ParticleSystemSimulationSpace.World;
        pm.startLifetime = new ParticleSystem.MinMaxCurve(0.60f, 1.05f);
        pm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
        pm.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
        pm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var pe = plume.emission; pe.rateOverTime = 0f; pe.SetBursts(new[] { new ParticleSystem.Burst(0f, 10), new ParticleSystem.Burst(0.08f, 6) });
        var ps = plume.shape; ps.enabled = true; ps.shapeType = ParticleSystemShapeType.Cone; ps.angle = 26f; ps.radius = 0.12f;
        var pd = plume.limitVelocityOverLifetime; pd.enabled = true; pd.limit = new ParticleSystem.MinMaxCurve(3.2f); pd.drag = new ParticleSystem.MinMaxCurve(2.4f);
        SizeCurve(plume, 0.45f, 1.05f, 1.65f);
        ColorFade(plume, new Color(1f, 1f, 1f, 0.85f), 0.08f, 0.50f);
        Noise(plume, 0.25f, 1.3f);

        // 3. High-speed stretched ghostly cyan-violet ribbons whipping out toward the forming ghost body
        ParticleSystem ribbons = PS(root.transform, "Burst_PhantomRibbons", phantomStreak, ParticleSystemRenderMode.Stretch);
        var rm = ribbons.main;
        rm.duration = 0.5f; rm.loop = false; rm.playOnAwake = true; rm.maxParticles = 18;
        rm.simulationSpace = ParticleSystemSimulationSpace.World;
        rm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        rm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
        rm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        var re = ribbons.emission; re.rateOverTime = 0f; re.SetBursts(new[] { new ParticleSystem.Burst(0f, 12), new ParticleSystem.Burst(0.06f, 6) });
        var rs = ribbons.shape; rs.enabled = true; rs.shapeType = ParticleSystemShapeType.Cone; rs.angle = 24f; rs.radius = 0.10f;
        var rd = ribbons.limitVelocityOverLifetime; rd.enabled = true; rd.limit = new ParticleSystem.MinMaxCurve(4.5f); rd.drag = new ParticleSystem.MinMaxCurve(2.2f);
        ParticleSystemRenderer rr = ribbons.GetComponent<ParticleSystemRenderer>();
        rr.velocityScale = 0.085f; rr.lengthScale = 1.65f;
        ColorFade(ribbons, Color.white, 0.05f, 0.55f);
        Noise(ribbons, 0.32f, 1.8f);

        // 4. Lingering icy-blue floating soul specks hanging softly in the air after emergence
        ParticleSystem embers = PS(root.transform, "Burst_SoulEmbers", coldFlash);
        var em = embers.main;
        em.duration = 0.5f; em.loop = false; em.playOnAwake = true; em.maxParticles = 20;
        em.simulationSpace = ParticleSystemSimulationSpace.World;
        em.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
        em.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.0f);
        em.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.045f);
        em.gravityModifier = -0.05f;
        var ee = embers.emission; ee.rateOverTime = 0f; ee.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 18) });
        var es = embers.shape; es.enabled = true; es.shapeType = ParticleSystemShapeType.Cone; es.angle = 38f; es.radius = 0.14f;
        var ed = embers.limitVelocityOverLifetime; ed.enabled = true; ed.limit = new ParticleSystem.MinMaxCurve(2.4f); ed.drag = new ParticleSystem.MinMaxCurve(2.6f);
        ColorFade(embers, new Color(0.85f, 0.96f, 1f, 0.9f), 0.06f, 0.55f);
        Noise(embers, 0.22f, 2.0f);

        return SavePrefab(root, k_Prefabs + "/VFX_GhostHide_BurstEmerge.prefab");
    }

    private static GameObject BuildSuckInPrefab(Material darkMist, Material phantomStreak, Material coldFlash)
    {
        GameObject root = new GameObject("VFX_GhostHide_SuckIn");

        // Oriented so +Z points INTO the furniture seam and -Z is outside in front of the furniture
        ParticleSystem mist = PS(root.transform, "Suck_VortexMist", darkMist);
        mist.transform.localPosition = new Vector3(0f, 0f, -0.58f);
        var mm = mist.main;
        mm.duration = 0.45f; mm.loop = false; mm.playOnAwake = true; mm.maxParticles = 14;
        mm.simulationSpace = ParticleSystemSimulationSpace.Local;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
        mm.startSpeed = 0f;
        mm.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
        mm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var me = mist.emission; me.rateOverTime = 0f; me.SetBursts(new[] { new ParticleSystem.Burst(0f, 8), new ParticleSystem.Burst(0.08f, 6) });
        var ms = mist.shape; ms.enabled = true; ms.shapeType = ParticleSystemShapeType.Sphere; ms.radius = 0.28f;
        var mv = mist.velocityOverLifetime; mv.enabled = true; mv.space = ParticleSystemSimulationSpace.Local;
        mv.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        mv.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        mv.z = new ParticleSystem.MinMaxCurve(1.6f, 2.5f);
        SizeCurve(mist, 1.0f, 0.65f, 0.12f);
        ColorFade(mist, new Color(1f, 1f, 1f, 0.85f), 0.06f, 0.65f);

        ParticleSystem streaks = PS(root.transform, "Suck_VortexRibbons", phantomStreak, ParticleSystemRenderMode.Stretch);
        streaks.transform.localPosition = new Vector3(0f, 0f, -0.62f);
        var sm = streaks.main;
        sm.duration = 0.4f; sm.loop = false; sm.playOnAwake = true; sm.maxParticles = 16;
        sm.simulationSpace = ParticleSystemSimulationSpace.Local;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.35f);
        sm.startSpeed = 0f;
        sm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        var se = streaks.emission; se.rateOverTime = 0f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 10), new ParticleSystem.Burst(0.07f, 6) });
        var ss = streaks.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = 0.32f;
        var sv = streaks.velocityOverLifetime; sv.enabled = true; sv.space = ParticleSystemSimulationSpace.Local;
        sv.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
        sv.y = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
        sv.z = new ParticleSystem.MinMaxCurve(2.0f, 3.0f);
        ParticleSystemRenderer sr = streaks.GetComponent<ParticleSystemRenderer>();
        sr.velocityScale = 0.09f; sr.lengthScale = 1.5f;
        SizeCurve(streaks, 1.0f, 0.7f, 0.1f);
        ColorFade(streaks, Color.white, 0.05f, 0.70f);

        ParticleSystem seamFlash = PS(root.transform, "Suck_SeamFlash", coldFlash);
        var fm = seamFlash.main;
        fm.duration = 0.45f; fm.loop = false; fm.playOnAwake = true; fm.maxParticles = 2;
        fm.startDelay = 0.18f; fm.startLifetime = 0.26f; fm.startSpeed = 0f; fm.startSize = 0.38f;
        var fe = seamFlash.emission; fe.rateOverTime = 0f; fe.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        SizeCurve(seamFlash, 0.25f, 1.0f, 0.15f);
        ColorFade(seamFlash, new Color(0.75f, 0.92f, 1f, 0.85f), 0.10f, 0.50f);

        return SavePrefab(root, k_Prefabs + "/VFX_GhostHide_SuckIn.prefab");
    }

    private static void WireCupboardPrefab(GameObject leakPrefab, GameObject essencePrefab, GameObject burstPrefab, GameObject suckPrefab)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(k_CupboardPrefab);
        try
        {
            GhostFurnitureContainer container = root.GetComponent<GhostFurnitureContainer>();
            if (container == null) container = root.AddComponent<GhostFurnitureContainer>();

            Transform hinge = root.transform.Find("Cupboard Hinge");
            Transform door = hinge != null ? hinge.Find("Cupboard Door") : null;

            // Upper dark cupboard shelf compartment (0.78m wide x 0.75m tall x 0.50m deep)
            Transform interior = FindOrCreateChild(root.transform, "InteriorAnchor", new Vector3(0f, 1.24f, 0.14f), Vector3.zero);
            // Comfortable standing emerge point in front of cupboard (y = 1.0m matches Ghost body center height)
            Transform emerge = FindOrCreateChild(root.transform, "EmergePoint", new Vector3(0f, 1.0f, -0.95f), Vector3.zero);
            // Right-edge door seam facing outward (+Z points toward -Z world front via 180° Y rotation)
            Transform crack = FindOrCreateChild(root.transform, "CrackLeakPoint", new Vector3(0.36f, 0.96f, -0.17f), new Vector3(0f, 180f, 0f));
            // Child GhostHidingSpot linked to this furniture container
            Transform spotTr = FindOrCreateChild(root.transform, "CupboardHidingSpot", new Vector3(0f, 1.0f, 0.14f), Vector3.zero);
            GhostHidingSpot spot = spotTr.GetComponent<GhostHidingSpot>();
            if (spot == null) spot = spotTr.gameObject.AddComponent<GhostHidingSpot>();

            // Purple UV handprint clue attached to Cupboard Hinge right next to the yellow handle (moves with door!)
            Transform uvParent = hinge != null ? hinge : root.transform;
            GhostTrace uvTrace = EnsureUvHandprintChild(uvParent, "UVClueHandprint", new Vector3(0.51f, 0.92f, -0.033f), new Vector3(0.18f, 0.22f, 1f));

            SerializedObject cso = new SerializedObject(container);
            cso.FindProperty("containerType").enumValueIndex = (int)GhostFurnitureContainer.ContainerType.HingedDoor;
            cso.FindProperty("revealStyle").enumValueIndex = (int)GhostFurnitureContainer.RevealStyle.MistBurstOut;
            cso.FindProperty("openTriggerRatio").floatValue = 0.22f;
            cso.FindProperty("maxClosedRatioToHide").floatValue = 0.15f;
            cso.FindProperty("hingeTransform").objectReferenceValue = hinge;
            cso.FindProperty("fullOpenAngle").floatValue = 105f;
            cso.FindProperty("interiorAnchor").objectReferenceValue = interior;
            cso.FindProperty("emergePoint").objectReferenceValue = emerge;
            cso.FindProperty("crackLeakPoint").objectReferenceValue = crack;
            cso.FindProperty("uvClueTrace").objectReferenceValue = uvTrace;
            cso.FindProperty("uvClueSurfaceCollider").objectReferenceValue = door != null ? door.GetComponent<Collider>() : null;
            cso.FindProperty("crackLeakVfxPrefab").objectReferenceValue = leakPrefab;
            cso.FindProperty("interiorEssenceVfxPrefab").objectReferenceValue = essencePrefab;
            cso.FindProperty("burstEmergeVfxPrefab").objectReferenceValue = burstPrefab;
            cso.FindProperty("suckInVfxPrefab").objectReferenceValue = suckPrefab;
            cso.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject sso = new SerializedObject(spot);
            sso.FindProperty("spotName").stringValue = "Cupboard";
            sso.FindProperty("furnitureContainer").objectReferenceValue = container;
            sso.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, k_CupboardPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void WireDrawerPrefab(GameObject leakPrefab, GameObject essencePrefab, GameObject burstPrefab, GameObject suckPrefab)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(k_DrawerPrefab);
        try
        {
            GhostFurnitureContainer container = root.GetComponent<GhostFurnitureContainer>();
            if (container == null) container = root.AddComponent<GhostFurnitureContainer>();

            Transform slidingDrawer = root.transform.Find("Sliding Drawer");
            Transform drawerFront = slidingDrawer != null ? slidingDrawer.Find("Drawer Front") : null;
            Transform closedPos = root.transform.Find("Closed Position");
            Transform openPos = root.transform.Find("Open Position");
            XRSlider slider = root.GetComponentInChildren<XRSlider>(true);

            // Parent InteriorAnchor directly under Sliding Drawer so the glowing eyes & coiled mist slide out WITH the drawer!
            // Raised to y=0.13 so a standing VR player looking down sees the full glowing eyes cleanly over the front lip.
            Transform interiorParent = slidingDrawer != null ? slidingDrawer : root.transform;
            Transform interior = FindOrCreateChild(interiorParent, "InteriorAnchor", new Vector3(0f, 0.13f, 0.17f), Vector3.zero);
            // Comfortable standing emerge point in front of drawer (y = 1.0m matches Ghost body center height)
            Transform emerge = FindOrCreateChild(root.transform, "EmergePoint", new Vector3(0f, 1.0f, -0.95f), Vector3.zero);
            // Top seam of the closed drawer facing outward (+Z points toward -Z front via 180° Y rotation)
            Transform crack = FindOrCreateChild(root.transform, "CrackLeakPoint", new Vector3(0f, 0.74f, -0.04f), new Vector3(0f, 180f, 0f));
            // Child GhostHidingSpot linked to this furniture container
            Transform spotTr = FindOrCreateChild(root.transform, "DrawerHidingSpot", new Vector3(0f, 1.0f, 0.16f), Vector3.zero);
            GhostHidingSpot spot = spotTr.GetComponent<GhostHidingSpot>();
            if (spot == null) spot = spotTr.gameObject.AddComponent<GhostHidingSpot>();

            // Purple UV handprint clue attached to Sliding Drawer right next to the yellow handle (slides with drawer!)
            GhostTrace uvTrace = EnsureUvHandprintChild(interiorParent, "UVClueHandprint", new Vector3(0.22f, 0.0f, -0.036f), new Vector3(0.17f, 0.21f, 1f));

            SerializedObject cso = new SerializedObject(container);
            cso.FindProperty("containerType").enumValueIndex = (int)GhostFurnitureContainer.ContainerType.SlidingDrawer;
            cso.FindProperty("revealStyle").enumValueIndex = (int)GhostFurnitureContainer.RevealStyle.MistBurstOut;
            cso.FindProperty("openTriggerRatio").floatValue = 0.25f;
            cso.FindProperty("maxClosedRatioToHide").floatValue = 0.15f;
            cso.FindProperty("drawerSlider").objectReferenceValue = slider;
            cso.FindProperty("slidingDrawerTransform").objectReferenceValue = slidingDrawer;
            cso.FindProperty("closedPositionRef").objectReferenceValue = closedPos;
            cso.FindProperty("openPositionRef").objectReferenceValue = openPos;
            cso.FindProperty("interiorAnchor").objectReferenceValue = interior;
            cso.FindProperty("emergePoint").objectReferenceValue = emerge;
            cso.FindProperty("crackLeakPoint").objectReferenceValue = crack;
            cso.FindProperty("uvClueTrace").objectReferenceValue = uvTrace;
            cso.FindProperty("uvClueSurfaceCollider").objectReferenceValue = drawerFront != null ? drawerFront.GetComponent<Collider>() : null;
            cso.FindProperty("crackLeakVfxPrefab").objectReferenceValue = leakPrefab;
            cso.FindProperty("interiorEssenceVfxPrefab").objectReferenceValue = essencePrefab;
            cso.FindProperty("burstEmergeVfxPrefab").objectReferenceValue = burstPrefab;
            cso.FindProperty("suckInVfxPrefab").objectReferenceValue = suckPrefab;
            cso.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject sso = new SerializedObject(spot);
            sso.FindProperty("spotName").stringValue = "Drawer";
            sso.FindProperty("furnitureContainer").objectReferenceValue = container;
            sso.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, k_DrawerPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform FindOrCreateChild(Transform parent, string name, Vector3 localPos, Vector3 localEuler)
    {
        Transform tr = parent.Find(name);
        if (tr == null)
        {
            GameObject go = new GameObject(name);
            tr = go.transform;
            tr.SetParent(parent, false);
        }
        tr.localPosition = localPos;
        tr.localRotation = Quaternion.Euler(localEuler);
        tr.localScale = Vector3.one;
        return tr;
    }

    private static GhostTrace EnsureUvHandprintChild(Transform parent, string name, Vector3 localPos, Vector3 localScale)
    {
        Transform existing = parent.Find(name);
        GameObject quad;
        if (existing != null)
        {
            quad = existing.gameObject;
        }
        else
        {
            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            Collider col = quad.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }

        quad.transform.localPosition = localPos;
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = localScale;

        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Material uvMat = AssetDatabase.LoadAssetAtPath<Material>(k_UvTraceMatPath);
            if (uvMat != null) mr.sharedMaterial = uvMat;
        }

        GhostTrace trace = quad.GetComponent<GhostTrace>();
        if (trace == null) trace = quad.AddComponent<GhostTrace>();

        SerializedObject tso = new SerializedObject(trace);
        tso.FindProperty("traceType").enumValueIndex = (int)GhostTrace.TraceVisualType.Handprint;
        tso.FindProperty("uvFluorescentColor").colorValue = new Color(0.62f, 0.22f, 1.0f, 1.0f);
        tso.FindProperty("isPermanentTrace").boolValue = false;
        Material customUvMat = AssetDatabase.LoadAssetAtPath<Material>(k_UvTraceMatPath);
        if (customUvMat != null) tso.FindProperty("customTraceMaterial").objectReferenceValue = customUvMat;
        tso.ApplyModifiedPropertiesWithoutUndo();

        // Hidden until the ghost actually occupies this furniture container!
        quad.SetActive(false);
        return trace;
    }

    private static ParticleSystem PS(Transform parent, string name, Material mat,
        ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard)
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
        pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.StableRandomX
        });
        return ps;
    }

    private static void SizeCurve(ParticleSystem ps, float start, float mid, float end)
    {
        var s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, start), new Keyframe(0.35f, mid), new Keyframe(1f, end)));
    }

    private static void ColorFade(ParticleSystem ps, Color col, float fadeInEnd, float fadeOutStart)
    {
        var c = ps.colorOverLifetime;
        c.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(col.a, fadeInEnd), new GradientAlphaKey(col.a, fadeOutStart), new GradientAlphaKey(0f, 1f) });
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

    private static GameObject SavePrefab(GameObject root, string path)
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return saved;
    }
}
#endif
