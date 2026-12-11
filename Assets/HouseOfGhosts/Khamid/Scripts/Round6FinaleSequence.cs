using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

/// <summary>
/// Choreographs the 5-stage Round 6 Final Banishment VFX climax using 13 separate modular VFX prefabs
/// stored under Assets/HouseOfGhosts/Khamid/VFX/Round6Finale/:
///   Phase 1: Super-bright Golden Holy Cross + Golden Explosion + Fast Off-Center Crimson Vortex + Rising Red Dust + Angry Face
///   Phase 2: Ghost materializes inside dual counter-rotating Crimson Rings (bottom clockwise, top counter-clockwise)
///   Phase 3: Vertical Crimson Energy Cage seals around the ghost; ghost struggles violently against the bars
///   Phase 4: Cage crushes narrower along the Z-axis while the ghost disintegrates into white & crimson-red particles
///   Phase 5: POEF! Blinding Holy Explosion -> BOEM! Black-Hole Singularity sucks everything inward & vanishes cleanly
/// No audio code yet — clean UnityEvent hooks are provided for future sound effects.
/// </summary>
[DisallowMultipleComponent]
public class Round6FinaleSequence : MonoBehaviour
{
    [Header("Phase 1 Modular VFX Prefabs (Cross, Explosion, Red Vortex & Angry Face)")]
    [Tooltip("Center super-bright golden holy cross + vertical light pillar.")]
    [SerializeField] private GameObject p1SuperHolyCrossPrefab;

    [Tooltip("Expanding golden explosion shockwaves and erupting side flares around the cross.")]
    [SerializeField] private GameObject p1GoldenExplosionWavePrefab;

    [Tooltip("Off-center ultra-fast spinning crimson vortex ring around the cross.")]
    [SerializeField] private GameObject p1CrimsonVortexRingPrefab;

    [Tooltip("Swirling crimson-red dust plumes whipped high ABOVE the top of the cross.")]
    [SerializeField] private GameObject p1CrimsonRisingDustPrefab;

    [Tooltip("Angry glowing crimson spectral face hovering above the cross.")]
    [SerializeField] private GameObject p1AngrySpectralFacePrefab;

    [Header("Phase 2 Modular VFX Prefabs (Counter-Rotating Crimson Rings)")]
    [Tooltip("Wide serrated crimson ring at the ghost's feet (spins fast clockwise).")]
    [SerializeField] private GameObject p2BottomCrimsonSpikeRingPrefab;

    [Tooltip("Upper crimson halo ring above the ghost's head (spins fast counter-clockwise).")]
    [SerializeField] private GameObject p2TopCrimsonHaloRingPrefab;

    [Header("Phase 3 Modular VFX Prefabs (Crimson Energy Cage & Struggle)")]
    [Tooltip("14 glowing vertical crimson energy bars shooting between the bottom & top rings.")]
    [SerializeField] private GameObject p3CrimsonCageBarsPrefab;

    [Tooltip("Crimson-gold barrier sparks bursting whenever the trapped ghost slams into the cage walls.")]
    [SerializeField] private GameObject p3CageStruggleSparksPrefab;

    [Header("Phase 4 Modular VFX Prefabs (White & Red Ghost Disintegration)")]
    [Tooltip("Dense pure-white particles tearing off the ghost as the cage crushes her (External Forces enabled).")]
    [SerializeField] private GameObject p4DisintegrationWhitePrefab;

    [Tooltip("Dense crimson-red particles tearing off the ghost as the cage crushes her (External Forces enabled).")]
    [SerializeField] private GameObject p4DisintegrationRedPrefab;

    [Header("Phase 5 Modular VFX Prefabs (POEF Holy Explosion -> BOEM Black Hole)")]
    [Tooltip("Blinding golden-white holy explosion bursting outward the instant the cage seals shut.")]
    [SerializeField] private GameObject p5HolyExplosionBurstPrefab;

    [Tooltip("Pitch-black singularity sphere + event horizon ring + ParticleSystemForceField vacuum suction.")]
    [SerializeField] private GameObject p5BlackHoleSingularityPrefab;

    [Header("Phase Timings (Seconds)")]
    [SerializeField] private float phase1CrossDuration = 2.25f;
    [SerializeField] private float phase2RingsDuration = 1.45f;
    [SerializeField] private float phase3CageStruggleDuration = 2.40f;
    [SerializeField] private float phase4ZCrushDuration = 2.50f;
    [SerializeField] private float phase5HolyExplosionDuration = 0.62f;
    [SerializeField] private float phase5BlackHoleVacuumDuration = 1.50f;

    [Header("Spin Speeds & Cage Geometry")]
    [Tooltip("Spin speed (deg/s) of the off-center Phase 1 crimson vortex ring.")]
    [SerializeField] private float phase1VortexSpinSpeed = 1320f;

    [Tooltip("Base spin speed (deg/s) of the Phase 2/3 bottom (CW) and top (CCW) crimson rings.")]
    [SerializeField] private float cageRingBaseSpinSpeed = 1080f;

    [Tooltip("Peak spin speed (deg/s) reached while the cage crushes shut in Phase 4.")]
    [SerializeField] private float cageRingMaxCrushSpinSpeed = 1880f;

    [Tooltip("Height (meters) from floor to upper crimson cage ring.")]
    [SerializeField] private float cageHeight = 1.88f;

    [Tooltip("Inner struggle radius (meters) the trapped ghost bounces within during Phase 3.")]
    [SerializeField] private float ghostStruggleRadius = 0.42f;

    public enum CageCrushDirection
    {
        TopToBottom = 0,
        SideToSide = 1
    }

    [Tooltip("Phase 4 crush direction. TopToBottom = the top ring slams down onto the bottom ring. SideToSide = legacy Z-axis squeeze.")]
    [SerializeField] private CageCrushDirection crushDirection = CageCrushDirection.TopToBottom;

    [Tooltip("TopToBottom: final cage height scale when the top ring has come all the way down (0.06 = 6% of full height).")]
    [Range(0.02f, 0.3f)]
    [SerializeField] private float cageFinalYScale = 0.06f;

    [Tooltip("TopToBottom: how much the cage also tightens inward at the very end of the crush (1 = no tightening).")]
    [Range(0.2f, 1.0f)]
    [SerializeField] private float topDownRadialSqueeze = 0.75f;

    [Tooltip("TopToBottom: height (meters) of the POEF holy explosion and black hole, lifted cleanly above the floor.")]
    [Range(0.3f, 1.6f)]
    [SerializeField] private float crushedSingularityHeight = 1.05f;

    [Tooltip("Final Z-axis scale of the crimson cage right before it slams completely closed.")]
    [Range(0.005f, 0.15f)]
    [SerializeField] private float cageFinalZScale = 0.015f;

    [Tooltip("Final X-axis pinch scale at the very end of the Z-crush so the cage seals tightly.")]
    [Range(0.02f, 1.0f)]
    [SerializeField] private float cageFinalXPinchScale = 0.18f;

    [Header("VR Controller Haptics (Zero Forced Camera Movement)")]
    [SerializeField] private bool enableControllerHaptics = true;

    [Header("Timeline Events (Ready for Future Audio / Lighting Hooks)")]
    public UnityEvent onPhase1CrossImpact;
    public UnityEvent onPhase2RingsSpawned;
    public UnityEvent onPhase3CageLocked;
    public UnityEvent onPhase4CrushAndScreamStarted;
    public UnityEvent onPhase5HolyExplosion;
    public UnityEvent onPhase5BlackHoleCollapse;
    public UnityEvent onFinaleComplete;

    private readonly List<GameObject> m_SpawnedObjects = new List<GameObject>(16);
    private readonly List<ParticleSystem> m_ActiveParticleSystems = new List<ParticleSystem>(32);
    private Coroutine m_ActiveSequenceCoroutine;
    private HapticImpulsePlayer[] m_HapticPlayers;
    private bool m_IsPlaying = false;

    public bool IsPlaying => m_IsPlaying;

    private void OnDisable()
    {
        StopAndCleanupImmediate();
    }

    public void PlayFinale(
        GhostTarget ghostTarget,
        GhostAI ghostAI,
        Vector3 floorAnchorPos,
        Transform playerHead,
        Action onSequenceFinished)
    {
        StopAndCleanupImmediate();
        m_HapticPlayers = FindObjectsByType<HapticImpulsePlayer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        m_ActiveSequenceCoroutine = StartCoroutine(RunFinaleRoutine(ghostTarget, ghostAI, floorAnchorPos, playerHead, onSequenceFinished, soloPhase: 0));
    }

    /// <summary>
    /// Previews a single individual phase (1..5) in isolation for the Round 6 VFX Test Showcase scene!
    /// </summary>
    public void PlaySoloPhasePreview(
        int phaseNumber,
        GhostTarget ghostTarget,
        Vector3 floorAnchorPos,
        Transform viewerCamera,
        Action onSequenceFinished)
    {
        StopAndCleanupImmediate();
        m_HapticPlayers = null;
        int clampedPhase = Mathf.Clamp(phaseNumber, 1, 5);
        m_ActiveSequenceCoroutine = StartCoroutine(RunFinaleRoutine(ghostTarget, null, floorAnchorPos, viewerCamera, onSequenceFinished, soloPhase: clampedPhase));
    }

    public void StopAndCleanupImmediate()
    {
        if (m_ActiveSequenceCoroutine != null)
        {
            StopCoroutine(m_ActiveSequenceCoroutine);
            m_ActiveSequenceCoroutine = null;
        }

        for (int i = m_SpawnedObjects.Count - 1; i >= 0; i--)
        {
            if (m_SpawnedObjects[i] != null)
            {
                Destroy(m_SpawnedObjects[i]);
            }
        }
        m_SpawnedObjects.Clear();
        m_ActiveParticleSystems.Clear();
        m_IsPlaying = false;
    }

    private IEnumerator RunFinaleRoutine(
        GhostTarget ghostTarget,
        GhostAI ghostAI,
        Vector3 floorAnchorPos,
        Transform playerHead,
        Action onSequenceFinished,
        int soloPhase = 0)
    {
        m_IsPlaying = true;

        // Orient the entire finale stage horizontally toward the VR player so the Cross, Angry Face,
        // and Z-axis cage compression read unmistakably from the player's viewpoint!
        Vector3 toPlayer = playerHead != null ? (playerHead.position - floorAnchorPos) : -Vector3.forward;
        toPlayer.y = 0f;
        Quaternion stageRotation = toPlayer.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(toPlayer.normalized, Vector3.up)
            : Quaternion.identity;

        GameObject stageRoot = new GameObject("Round6_FinaleStage_Runtime");
        stageRoot.transform.SetPositionAndRotation(floorAnchorPos, stageRotation);
        m_SpawnedObjects.Add(stageRoot);

        // Lock ghost at floor center and hide her briefly during Phase 1 so she dramatically emerges in Phase 2!
        Vector3 ghostRestPos = floorAnchorPos;
        Vector3 ghostRestScale = ghostTarget != null ? ghostTarget.transform.localScale : Vector3.one;
        float ghostPivotOffsetY = 0f;
        if (ghostTarget != null)
        {
            ghostPivotOffsetY = ComputeGhostPivotOffsetY(ghostTarget);
            ghostRestPos = floorAnchorPos + Vector3.up * ghostPivotOffsetY;
            ghostTarget.transform.SetPositionAndRotation(ghostRestPos, stageRotation);
            if (soloPhase == 0 || soloPhase == 1 || soloPhase == 2)
            {
                ghostTarget.SetFinaleVisualOverride(0f, 0f, Color.red, Color.white, Color.black, useBottomUpWipe: true);
            }
            else if (soloPhase == 3 || soloPhase == 4)
            {
                ghostTarget.SetFinaleVisualOverride(1f, 0.2f, Color.red, Color.white, Color.red * 0.35f, useBottomUpWipe: false);
            }
            else
            {
                ghostTarget.SetFinaleVisualOverride(0f, 1f, Color.white, Color.white, Color.white, useBottomUpWipe: false);
            }
        }

        float elapsed = 0f;

        // =========================================================================
        // PHASE 1: SUPER-BRIGHT HOLY CROSS + GOLDEN EXPLOSION + FAST OFF-CENTER
        //          CRIMSON VORTEX + RISING RED DUST ABOVE CROSS + ANGRY FACE
        // =========================================================================
        if (soloPhase == 0 || soloPhase == 1)
        {
        onPhase1CrossImpact?.Invoke();
        SendHapticsAllHands(0.85f, 0.22f);

        GameObject p1Cross = SpawnModular(p1SuperHolyCrossPrefab, stageRoot.transform, new Vector3(0f, 1.06f, 0f), Quaternion.identity);
        GameObject p1Explosion = SpawnModular(p1GoldenExplosionWavePrefab, stageRoot.transform, new Vector3(0f, 0.92f, 0f), Quaternion.identity);

        // Slightly off-center crimson vortex spinning at extreme speed around the lower/mid cross (Sketch #3)
        GameObject p1VortexPivot = new GameObject("P1_CrimsonVortexPivot");
        p1VortexPivot.transform.SetParent(stageRoot.transform, false);
        p1VortexPivot.transform.localPosition = new Vector3(0.14f, 0.78f, -0.05f);
        p1VortexPivot.transform.localRotation = Quaternion.Euler(7f, 0f, -10f);
        GameObject p1VortexRing = SpawnModular(p1CrimsonVortexRingPrefab, p1VortexPivot.transform, Vector3.zero, Quaternion.identity);

        // Swirling crimson dust whipped violently UPWARD past the top of the cross
        GameObject p1RisingDust = SpawnModular(p1CrimsonRisingDustPrefab, stageRoot.transform, new Vector3(0.08f, 0.55f, 0f), Quaternion.identity);

        // Angry horned demon face emerging out of dark crimson smoke right where the Cross's top tip burns its jaw!
        GameObject p1AngryFace = SpawnModular(p1AngrySpectralFacePrefab, stageRoot.transform, new Vector3(0f, 2.40f, 0.04f), Quaternion.identity);
        Transform p1RuneHalo = p1Cross != null ? p1Cross.transform.Find("Cross_SacredRuneHalo") : null;
        Vector3 angryFaceBaseScale = p1AngryFace != null ? p1AngryFace.transform.localScale : Vector3.one;
        Vector3 crossBaseScale = p1Cross != null ? p1Cross.transform.localScale : Vector3.one;

        elapsed = 0f;
        float p1Dur = Mathf.Max(0.8f, phase1CrossDuration);
        while (elapsed < p1Dur)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / p1Dur);

            // Spin the off-center crimson vortex ring at extreme speed
            if (p1VortexRing != null)
            {
                p1VortexRing.transform.Rotate(Vector3.up, phase1VortexSpinSpeed * dt, Space.Self);
            }

            // Dramatic punch-in & hold on 3D Crystal Holy Cross + gently rotating sacred rune halo behind it
            if (p1Cross != null)
            {
                float punch = t < 0.14f ? Mathf.SmoothStep(0.15f, 1.12f, t / 0.14f) : Mathf.Lerp(1.12f, 1.0f, Mathf.Clamp01((t - 0.14f) / 0.20f));
                float outro = t > 0.80f ? Mathf.SmoothStep(1.0f, 0.0f, (t - 0.80f) / 0.20f) : 1.0f;
                p1Cross.transform.localScale = crossBaseScale * (punch * outro);
                if (p1RuneHalo != null) p1RuneHalo.Rotate(Vector3.forward, -38f * dt, Space.Self);
            }

            // Smoky-ember demon face tears out of the storm right above the Cross's burning tip and glares toward the VR player
            if (p1AngryFace != null)
            {
                float faceIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.14f) / 0.22f));
                float faceOut = t > 0.78f ? Mathf.SmoothStep(1f, 0f, (t - 0.78f) / 0.22f) : 1f;
                float scalePulse = 1.0f + 0.07f * Mathf.Sin(elapsed * 18f);
                p1AngryFace.transform.localScale = angryFaceBaseScale * (faceIn * faceOut * scalePulse);
                p1AngryFace.transform.localPosition = new Vector3(
                    Mathf.Sin(elapsed * 22f) * 0.025f,
                    2.34f + faceIn * 0.12f + Mathf.Cos(elapsed * 15f) * 0.02f,
                    0.04f);

                if (playerHead != null)
                {
                    Vector3 faceToCam = playerHead.position - p1AngryFace.transform.position;
                    if (faceToCam.sqrMagnitude > 0.001f)
                    {
                        p1AngryFace.transform.rotation = Quaternion.LookRotation(-faceToCam.normalized, Vector3.up);
                    }
                }
            }

            // Fade vortex ring out right at the handoff to Phase 2
            if (p1VortexRing != null && t > 0.80f)
            {
                float fadeOut = Mathf.SmoothStep(1f, 0f, (t - 0.80f) / 0.20f);
                p1VortexRing.transform.localScale = Vector3.one * fadeOut;
            }

            yield return null;
        }

        StopEmissionOnObject(p1RisingDust);
        if (p1Cross != null) p1Cross.SetActive(false);
        if (p1VortexRing != null) p1VortexRing.SetActive(false);
        if (p1AngryFace != null) p1AngryFace.SetActive(false);

        if (soloPhase == 1)
        {
            yield return new WaitForSeconds(0.55f);
            StopAndCleanupImmediate();
            onSequenceFinished?.Invoke();
            yield break;
        }
        }

        // =========================================================================
        // PHASE 2: GHOST MATERIALIZES INSIDE DUAL COUNTER-ROTATING CRIMSON RINGS
        //          (BOTTOM SPIKED RING = CLOCKWISE, TOP HALO = COUNTER-CLOCKWISE)
        // =========================================================================
        onPhase2RingsSpawned?.Invoke();
        SendHapticsAllHands(0.45f, 0.14f);

        GameObject cageRoot = new GameObject("Round6_CrimsonCageRoot");
        cageRoot.transform.SetParent(stageRoot.transform, false);
        cageRoot.transform.localPosition = Vector3.zero;
        cageRoot.transform.localRotation = Quaternion.identity;
        cageRoot.transform.localScale = Vector3.one;

        GameObject bottomRing = SpawnModular(p2BottomCrimsonSpikeRingPrefab, cageRoot.transform, new Vector3(0f, 0.05f, 0f), Quaternion.identity);
        GameObject topRing = SpawnModular(p2TopCrimsonHaloRingPrefab, cageRoot.transform, new Vector3(0f, cageHeight, 0f), Quaternion.identity);

        Vector3 bottomRingBaseScale = bottomRing != null ? bottomRing.transform.localScale : Vector3.one;
        Vector3 topRingBaseScale = topRing != null ? topRing.transform.localScale : Vector3.one;
        Transform haloTetherArcs = topRing != null ? topRing.transform.Find("Halo_TetherArcs") : null;
        Transform p2CoreEffects = bottomRing != null ? bottomRing.transform.Find("Phase2_CoreEffects") : null;
        Transform baseFloorFissures = bottomRing != null ? bottomRing.transform.Find("Floor_GlowingFissures") : null;

        Color crimsonRim = new Color(1.0f, 0.10f, 0.08f, 1.0f);
        Color whiteCrack = new Color(1.0f, 0.96f, 0.92f, 1.0f);

        if (soloPhase == 0 || soloPhase == 2)
        {
        elapsed = 0f;
        float p2Dur = Mathf.Max(0.6f, phase2RingsDuration);
        while (elapsed < p2Dur)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / p2Dur);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            // Bottom ring spins fast CLOCKWISE (+Y); top halo spins fast COUNTER-CLOCKWISE (-Y)!
            if (bottomRing != null)
            {
                bottomRing.transform.Rotate(Vector3.up, cageRingBaseSpinSpeed * dt, Space.Self);
                bottomRing.transform.localScale = bottomRingBaseScale * Mathf.Lerp(0.15f, 1.0f, easeOut);
                // Counter-rotate the sweeping helical ribbons so they glide majestically around the core (~190 deg/s)
                if (p2CoreEffects != null)
                    p2CoreEffects.Rotate(Vector3.up, -cageRingBaseSpinSpeed * 0.82f * dt, Space.Self);
            }
            if (topRing != null)
            {
                topRing.transform.Rotate(Vector3.up, -cageRingBaseSpinSpeed * dt, Space.Self);
                // Starts as an iconic smaller crimson halo right above her head (Sketch #2) before expanding into the full cage!
                topRing.transform.localScale = topRingBaseScale * Mathf.Lerp(0.10f, 0.56f, easeOut);
            }

            // Materialize the ghost dramatically into a 3D multi-layered churning volumetric lightning core
            if (ghostTarget != null)
            {
                float vis = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.65f));
                float coreEnergy = Mathf.SmoothStep(0.35f, 1.0f, vis);
                ghostTarget.SetFinaleVisualOverride(
                    vis,
                    0.22f * vis,
                    crimsonRim * 1.65f,
                    whiteCrack,
                    new Color(0.18f, 0.018f, 0.014f, 1f) * vis,
                    useBottomUpWipe: true,
                    finaleMagmaMode: 0f,
                    finaleCoreEnergy: coreEnergy);
            }

            yield return null;
        }

        if (soloPhase == 2)
        {
            yield return new WaitForSeconds(0.45f);
            StopAndCleanupImmediate();
            onSequenceFinished?.Invoke();
            yield break;
        }
        }
        else
        {
            // Solo Phase 3/4/5 preview skips Phase 2, so disable Phase 2-only halo tethers & helix ribbons cleanly
            if (haloTetherArcs != null) haloTetherArcs.gameObject.SetActive(false);
            if (p2CoreEffects != null) p2CoreEffects.gameObject.SetActive(false);
        }

        // =========================================================================
        // PHASE 3: VERTICAL CRIMSON BARS FORM THE CAGE & GHOST STRUGGLES TO ESCAPE
        // =========================================================================
        GameObject cageBars = SpawnModular(p3CrimsonCageBarsPrefab, cageRoot.transform, Vector3.zero, Quaternion.identity);
        Vector3 cageBarsBaseScale = cageBars != null ? cageBars.transform.localScale : Vector3.one;
        Transform climbBoundA = cageBars != null ? cageBars.transform.Find("ClimbBound_A") : null;
        Transform climbBoundB = cageBars != null ? cageBars.transform.Find("ClimbBound_B") : null;
        Vector3 currentLocalOffset = Vector3.zero;
        float climbCycle = 0f;

        // Pre-spawn reusable barrier spark impact effect for Phase 3 bar slams & Phase 4 pressure slams
        GameObject struggleSparks = (soloPhase == 0 || soloPhase == 3 || soloPhase == 4)
            ? SpawnModular(p3CageStruggleSparksPrefab, stageRoot.transform, Vector3.up, Quaternion.identity)
            : null;
        ParticleSystem[] sparkSystems = struggleSparks != null ? struggleSparks.GetComponentsInChildren<ParticleSystem>(true) : null;
        if (sparkSystems != null)
        {
            for (int i = 0; i < sparkSystems.Length; i++)
            {
                sparkSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (soloPhase == 0 || soloPhase == 3)
        {
        onPhase3CageLocked?.Invoke();
        SendHapticsAllHands(0.68f, 0.16f);

        if (cageBars != null)
        {
            cageBars.transform.localScale = new Vector3(cageBarsBaseScale.x, 0.01f, cageBarsBaseScale.z);
        }

        elapsed = 0f;
        float p3Dur = Mathf.Max(1.0f, phase3CageStruggleDuration);
        float nextLungeTime = 0.38f;
        Vector3 lungeLocalTarget = Vector3.zero;
        bool hasSlammedThisLunge = false;

        while (elapsed < p3Dur)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / p3Dur);

            float spinNow = Mathf.Lerp(cageRingBaseSpinSpeed, cageRingBaseSpinSpeed * 1.30f, t);
            if (bottomRing != null)
            {
                bottomRing.transform.Rotate(Vector3.up, spinNow * dt, Space.Self);
            }
            if (topRing != null)
            {
                topRing.transform.Rotate(Vector3.up, -spinNow * dt, Space.Self);
                // Expand the upper halo to full cage diameter as vertical bars shoot upward (Sketch #2 -> Sketch #1)
                float topExpand = Mathf.SmoothStep(0.56f, 1.0f, Mathf.Clamp01(t / 0.24f));
                topRing.transform.localScale = topRingBaseScale * topExpand;
                if (t > 0.16f && haloTetherArcs != null && haloTetherArcs.gameObject.activeSelf)
                    haloTetherArcs.gameObject.SetActive(false);
                if (t > 0.22f && p2CoreEffects != null && p2CoreEffects.gameObject.activeSelf)
                    p2CoreEffects.gameObject.SetActive(false);
            }
            if (cageBars != null)
            {
                float barGrowY = Mathf.SmoothStep(0.01f, 1.0f, Mathf.Clamp01(t / 0.22f));
                cageBars.transform.localScale = new Vector3(cageBarsBaseScale.x, cageBarsBaseScale.y * barGrowY, cageBarsBaseScale.z);
                // Slight counter-shimmer rotation on the bars
                cageBars.transform.Rotate(Vector3.up, spinNow * 0.14f * dt, Space.Self);
                climbCycle += dt * 0.55f;
                AnimateClimbingBounds(climbBoundA, climbBoundB, climbCycle, dt, 1.0f);
            }

            // Ghost frantically lunges at alternating cage bars trying to escape — slamming & bouncing back!
            if (ghostTarget != null && elapsed >= 0.28f)
            {
                if (elapsed >= nextLungeTime)
                {
                    nextLungeTime = elapsed + UnityEngine.Random.Range(0.32f, 0.48f);
                    float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    lungeLocalTarget = new Vector3(Mathf.Cos(angle) * ghostStruggleRadius, UnityEngine.Random.Range(0.02f, 0.16f), Mathf.Sin(angle) * ghostStruggleRadius);
                    hasSlammedThisLunge = false;
                }

                currentLocalOffset = Vector3.Lerp(currentLocalOffset, lungeLocalTarget, Mathf.Clamp01(dt * 12f));

                if (!hasSlammedThisLunge && Vector3.Distance(currentLocalOffset, lungeLocalTarget) < 0.09f)
                {
                    hasSlammedThisLunge = true;
                    // Rebound sharply off the crimson energy bar + flash barrier impact sparks!
                    Vector3 worldImpactPos = stageRoot.transform.TransformPoint(lungeLocalTarget * 1.45f + Vector3.up * 1.0f);
                    TriggerBarrierImpactSparks(struggleSparks, sparkSystems, worldImpactPos);
                    SendHapticsAllHands(0.32f, 0.06f);
                    lungeLocalTarget *= -0.35f;
                }

                Vector3 franticShake = new Vector3(
                    Mathf.Sin(elapsed * 46f) * 0.032f,
                    Mathf.Cos(elapsed * 39f) * 0.022f,
                    Mathf.Sin(elapsed * 51f) * 0.032f);

                ghostTarget.transform.position = stageRoot.transform.TransformPoint(currentLocalOffset + franticShake) + Vector3.up * ghostPivotOffsetY;

                float tiltZ = Mathf.Sin(elapsed * 24f) * 14f;
                float yawJitter = Mathf.Cos(elapsed * 19f) * 24f;
                ghostTarget.transform.rotation = stageRotation * Quaternion.Euler(0f, yawJitter, tiltZ);

                float strainPulse = 0.28f + 0.18f * Mathf.Sin(elapsed * 22f);
                ghostTarget.SetFinaleVisualOverride(1.0f, strainPulse, crimsonRim * 1.85f, whiteCrack, new Color(0.22f, 0.02f, 0.015f, 1f), useBottomUpWipe: false, finaleMagmaMode: 0f, finaleCoreEnergy: 0.72f);
            }

            yield return null;
        }

        if (soloPhase == 3)
        {
            if (ghostTarget != null)
            {
                ghostTarget.transform.position = ghostRestPos;
                ghostTarget.transform.rotation = stageRotation;
            }
            yield return new WaitForSeconds(0.35f);
            StopAndCleanupImmediate();
            onSequenceFinished?.Invoke();
            yield break;
        }
        }

        // =========================================================================
        // PHASE 4: TOP-TO-BOTTOM RITUAL CRUSH + RUNE FEED + MOLTEN CORE FRACTURES
        //          + GROUND SCORCH/DUST/DEBRIS + WHITE & RED DISINTEGRATION!
        // =========================================================================
        if (soloPhase == 0 || soloPhase == 4 || soloPhase == 5)
        {
        // Spawn at floor origin (Vector3.zero) so ground scorch, dust, crumbling debris, rune inflow,
        // and outer contrast haze stay firmly grounded while Core_EruptionOrigin tracks the crushing core!
        if (haloTetherArcs != null) haloTetherArcs.gameObject.SetActive(false);
        if (p2CoreEffects != null) p2CoreEffects.gameObject.SetActive(false);
        if (baseFloorFissures != null) baseFloorFissures.gameObject.SetActive(false);
        GameObject disintWhite = SpawnModular(p4DisintegrationWhitePrefab, stageRoot.transform, Vector3.zero, Quaternion.identity);
        GameObject disintRed = SpawnModular(p4DisintegrationRedPrefab, stageRoot.transform, Vector3.zero, Quaternion.identity);
        Transform whiteCoreOrigin = disintWhite != null ? disintWhite.transform.Find("Core_EruptionOrigin") : null;
        Transform redCoreOrigin = disintRed != null ? disintRed.transform.Find("Core_EruptionOrigin") : null;

        if (soloPhase == 5)
        {
            // Seed white & red particles briefly for 0.35s so Phase 5's Black Hole visibly vacuums them all in!
            cageRoot.transform.localScale = GetCrushScale(1f, 1f);
            yield return new WaitForSeconds(0.35f);
        }
        else
        {
            onPhase4CrushAndScreamStarted?.Invoke();
            SendHapticsAllHands(0.55f, 0.20f);

            elapsed = 0f;
            float p4Dur = Mathf.Max(1.0f, phase4ZCrushDuration);
            float nextCrushHapticTime = 0.22f;
            bool slamSpark1 = false, slamSpark2 = false;

            while (elapsed < p4Dur)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / p4Dur);
                // Heavy stepped hydraulic crush curve with brief resistance beats before slamming fully flat
                float smoothT = t * t * (3f - 2f * t);
                float pulseBeat = Mathf.Sin(t * Mathf.PI * 3f) * 0.045f * (1f - t);
                float crushEase = Mathf.Clamp01(smoothT + pulseBeat);
                float accelCrush = Mathf.Pow(t, 1.45f);

                float spinNow = Mathf.Lerp(cageRingBaseSpinSpeed * 1.30f, cageRingMaxCrushSpinSpeed, t);
                if (bottomRing != null) bottomRing.transform.Rotate(Vector3.up, spinNow * dt, Space.Self);
                if (topRing != null) topRing.transform.Rotate(Vector3.up, -spinNow * dt, Space.Self);
                if (cageBars != null)
                {
                    cageBars.transform.Rotate(Vector3.up, spinNow * 0.22f * dt, Space.Self);
                    climbCycle += dt * Mathf.Lerp(0.75f, 1.85f, t);
                    AnimateClimbingBounds(climbBoundA, climbBoundB, climbCycle, dt, 1.0f + t * 0.8f);
                }

                // Trigger perimeter energy-slam spark bursts on the two heavy downward resistance slams
                if (!slamSpark1 && t >= 0.30f)
                {
                    slamSpark1 = true;
                    TriggerBarrierImpactSparks(struggleSparks, sparkSystems, stageRoot.transform.TransformPoint(new Vector3(0.85f, cageHeight * 0.55f, 0.2f)));
                    SendHapticsAllHands(0.65f, 0.09f);
                }
                if (!slamSpark2 && t >= 0.62f)
                {
                    slamSpark2 = true;
                    TriggerBarrierImpactSparks(struggleSparks, sparkSystems, stageRoot.transform.TransformPoint(new Vector3(-0.82f, cageHeight * 0.30f, -0.2f)));
                    SendHapticsAllHands(0.82f, 0.11f);
                }

                float xPinchT = Mathf.Clamp01((t - 0.55f) / 0.45f);
                Vector3 crushScale = GetCrushScale(crushEase, xPinchT * xPinchT);
                cageRoot.transform.localScale = crushScale;
                bool topDown = crushDirection == CageCrushDirection.TopToBottom;
                float scaleZ = crushScale.z;
                float heightScale = topDown ? Mathf.Max(0.06f, crushScale.y) : 1f;

                if (topDown)
                {
                    // Keep ring bands readable as cage height collapses, tapering cleanly at the seal seam
                    float invY = Mathf.Lerp(1f, 0.58f, accelCrush) / Mathf.Max(0.05f, crushScale.y);
                    if (bottomRing != null) bottomRing.transform.localScale = new Vector3(bottomRingBaseScale.x, bottomRingBaseScale.y * invY, bottomRingBaseScale.z);
                    if (topRing != null) topRing.transform.localScale = new Vector3(topRingBaseScale.x, topRingBaseScale.y * invY, topRingBaseScale.z);

                    // Move only the core eruption emitters downward with the crushed core; ground scorch/dust/debris stay on floor!
                    Vector3 coreLocalPos = new Vector3(0f, Mathf.Max(0.24f, cageHeight * 0.44f * heightScale), 0f);
                    if (whiteCoreOrigin != null) whiteCoreOrigin.localPosition = coreLocalPos;
                    if (redCoreOrigin != null) redCoreOrigin.localPosition = coreLocalPos;
                }

                if (ghostTarget != null)
                {
                    currentLocalOffset = Vector3.Lerp(currentLocalOffset, Vector3.zero, Mathf.Clamp01(dt * 9f));
                    float violentAmp = Mathf.Lerp(0.030f, 0.070f, t) * (1f - accelCrush * 0.55f);
                    Vector3 screamTremor = new Vector3(
                        Mathf.Sin(elapsed * 68f) * violentAmp,
                        Mathf.Cos(elapsed * 61f) * violentAmp * 0.50f * heightScale,
                        Mathf.Sin(elapsed * 73f) * violentAmp * scaleZ);

                    // Feet stay grounded while she is compressed downward into a blazing fractured molten core
                    ghostTarget.transform.position = stageRoot.transform.TransformPoint(currentLocalOffset + screamTremor) + Vector3.up * (ghostPivotOffsetY * heightScale);
                    ghostTarget.transform.rotation = stageRotation * Quaternion.Euler(Mathf.Sin(elapsed * 30f) * 8f, 0f, Mathf.Cos(elapsed * 34f) * 10f);
                    if (topDown)
                    {
                        float bulge = Mathf.Lerp(1.0f, 1.32f, accelCrush);
                        ghostTarget.transform.localScale = new Vector3(ghostRestScale.x * bulge, ghostRestScale.y * heightScale, ghostRestScale.z * bulge);
                    }
                    else
                    {
                        ghostTarget.transform.localScale = new Vector3(
                            ghostRestScale.x * Mathf.Lerp(1.0f, 0.72f, accelCrush),
                            ghostRestScale.y * Mathf.Lerp(1.0f, 1.12f, accelCrush),
                            ghostRestScale.z * Mathf.Max(0.08f, scaleZ));
                    }

                    // Keep the fractured magma core vividly visible until the final disintegration surge (t = 0.45 -> 0.97)
                    float ghostVis = Mathf.Clamp01(1.0f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.45f) / 0.52f)));
                    float magmaStrength = Mathf.SmoothStep(0.35f, 1.0f, Mathf.Clamp01(t * 1.5f));
                    Color flareCol = Color.Lerp(crimsonRim, new Color(1f, 0.36f, 0.05f, 1f), accelCrush * 0.65f);
                    ghostTarget.SetFinaleVisualOverride(
                        ghostVis,
                        Mathf.Lerp(0.35f, 0.85f, t),
                        flareCol * 1.85f,
                        whiteCrack * 1.35f,
                        new Color(0.18f, 0.015f, 0.008f, 1f) * (1f + t * 0.8f),
                        useBottomUpWipe: false,
                        finaleMagmaMode: magmaStrength,
                        finaleCoreEnergy: Mathf.Lerp(0.45f, 0f, Mathf.Clamp01(t * 2.2f)));
                }

                if (elapsed >= nextCrushHapticTime)
                {
                    nextCrushHapticTime = elapsed + Mathf.Lerp(0.24f, 0.09f, t);
                    SendHapticsAllHands(Mathf.Lerp(0.32f, 0.75f, t), 0.06f);
                }

                yield return null;
            }
        }

        if (ghostTarget != null)
        {
            ghostTarget.SetFinaleVisualOverride(0f, 1f, whiteCrack, whiteCrack, whiteCrack, useBottomUpWipe: false, finaleMagmaMode: 0f);
            ghostTarget.transform.localScale = ghostRestScale;
            ghostTarget.transform.position = ghostRestPos;
        }

        StopEmissionOnObject(disintWhite);
        StopEmissionOnObject(disintRed);

        if (soloPhase == 4)
        {
            yield return new WaitForSeconds(0.55f);
            StopAndCleanupImmediate();
            onSequenceFinished?.Invoke();
            yield break;
        }
        }

        // =========================================================================
        // PHASE 5A: "POEF!" — MASSIVE CINEMATIC HOLY EXPLOSION AS THE CAGE SEALS!
        // =========================================================================
        onPhase5HolyExplosion?.Invoke();
        SendHapticsAllHands(1.0f, 0.30f);

        Vector3 singularityCenterLocal = crushDirection == CageCrushDirection.TopToBottom
            ? new Vector3(0f, crushedSingularityHeight, 0f)
            : new Vector3(0f, cageHeight * 0.52f, 0f);
        GameObject holyBurst = SpawnModular(p5HolyExplosionBurstPrefab, stageRoot.transform, singularityCenterLocal, Quaternion.identity);
        Vector3 sealedScale = GetCrushScale(1f, 1f);
        Vector3 poefTightScale = crushDirection == CageCrushDirection.TopToBottom
            ? new Vector3(sealedScale.x * 0.36f, sealedScale.y, sealedScale.z * 0.36f)
            : new Vector3(0.08f, 1f, cageFinalZScale);
        Vector3 cagePoefStartPos = cageRoot.transform.localPosition;
        Vector3 cagePoefLiftPos = Vector3.Lerp(cagePoefStartPos, singularityCenterLocal, 0.55f);

        float poefElapsed = 0f;
        float poefDur = Mathf.Max(0.28f, phase5HolyExplosionDuration);
        while (poefElapsed < poefDur)
        {
            float dt = Time.deltaTime;
            poefElapsed += dt;
            float t = Mathf.Clamp01(poefElapsed / poefDur);
            float ease = t * t * (3f - 2f * t);

            if (bottomRing != null) bottomRing.transform.Rotate(Vector3.up, cageRingMaxCrushSpinSpeed * 1.35f * dt, Space.Self);
            if (topRing != null) topRing.transform.Rotate(Vector3.up, -cageRingMaxCrushSpinSpeed * 1.35f * dt, Space.Self);
            cageRoot.transform.localPosition = Vector3.Lerp(cagePoefStartPos, cagePoefLiftPos, ease);
            cageRoot.transform.localScale = Vector3.Lerp(sealedScale, poefTightScale, ease);
            yield return null;
        }

        // =========================================================================
        // PHASE 5B: "BOEM!" — CINEMATIC BLACK-HOLE SINGULARITY VACUUMS EVERYTHING
        //           INWARD, SWELLS, THEN SNAPS TO ZERO IN ONE INSTANT COLLAPSE!
        // =========================================================================
        GameObject blackHole = SpawnModular(p5BlackHoleSingularityPrefab, stageRoot.transform, singularityCenterLocal, Quaternion.identity);
        Vector3 bhBaseScale = blackHole != null ? blackHole.transform.localScale : Vector3.one;
        ParticleSystemForceField bhForceField = blackHole != null ? blackHole.GetComponentInChildren<ParticleSystemForceField>(true) : null;
        Transform accPivot = blackHole != null ? blackHole.transform.Find("Accretion_Pivot") : null;
        Transform accGold = accPivot != null ? accPivot.Find("Accretion_Gold") : null;
        Transform accCrimson = accPivot != null ? accPivot.Find("Accretion_Crimson") : null;
        if (blackHole != null)
        {
            blackHole.transform.localScale = Vector3.one * 0.01f;
        }

        Vector3 cageStartPos = cageRoot.transform.localPosition;
        Vector3 cageStartScale = cageRoot.transform.localScale;

        float bhElapsed = 0f;
        float bhDur = Mathf.Max(0.75f, phase5BlackHoleVacuumDuration);
        bool triggeredSnapHaptic = false;

        while (bhElapsed < bhDur)
        {
            float dt = Time.deltaTime;
            bhElapsed += dt;
            float t = Mathf.Clamp01(bhElapsed / bhDur);

            // Cinematic black hole envelope:
            //   0.00 -> 0.18: Violent tear-open with dramatic overshoot (0.02 -> 1.14 -> 1.00)
            //   0.18 -> 0.76: Roaring vacuum vortex pulling every spark & bar inward (pulsing 1.00 -> 1.12)
            //   0.76 -> 0.87: Final cinematic inhale swell (1.12 -> 1.26) before collapse
            //   0.87 -> 1.00: Razor-fast BOEM! implosion snap to 0
            if (blackHole != null)
            {
                float bhScaleFactor;
                if (t < 0.18f)
                {
                    float openT = t / 0.18f;
                    bhScaleFactor = openT < 0.72f
                        ? Mathf.SmoothStep(0.02f, 1.14f, openT / 0.72f)
                        : Mathf.Lerp(1.14f, 1.00f, (openT - 0.72f) / 0.28f);
                }
                else if (t < 0.76f)
                {
                    float pullT = (t - 0.18f) / 0.58f;
                    bhScaleFactor = Mathf.Lerp(1.00f, 1.12f, pullT) + 0.035f * Mathf.Sin(bhElapsed * 42f);
                }
                else if (t < 0.87f)
                {
                    float swellT = (t - 0.76f) / 0.11f;
                    bhScaleFactor = Mathf.SmoothStep(1.12f, 1.26f, swellT) + 0.02f * Mathf.Sin(bhElapsed * 68f);
                }
                else
                {
                    if (!triggeredSnapHaptic)
                    {
                        triggeredSnapHaptic = true;
                        onPhase5BlackHoleCollapse?.Invoke();
                        SendHapticsAllHands(1.0f, 0.20f);
                    }
                    float snapT = (t - 0.87f) / 0.13f;
                    bhScaleFactor = Mathf.Lerp(1.26f, 0.0f, snapT * snapT * snapT);
                }

                blackHole.transform.localScale = bhBaseScale * Mathf.Max(0.0001f, bhScaleFactor);

                // Spin the Interstellar-style accretion discs furiously faster as the collapse approaches!
                float discSpin = Mathf.Lerp(340f, 1180f, t * t);
                if (accGold != null) accGold.Rotate(Vector3.up, discSpin * dt, Space.Self);
                if (accCrimson != null) accCrimson.Rotate(Vector3.up, -discSpin * 0.78f * dt, Space.Self);

                // Ramp ParticleSystemForceField inward vacuum strength hard so EVERY explosion spark & ghost mote gets swallowed!
                if (bhForceField != null)
                {
                    bhForceField.gravity = Mathf.Lerp(-44f, -115f, t);
                    bhForceField.rotationSpeed = Mathf.Lerp(6.5f, 13.0f, t);
                }
            }

            // Collapse the crimson cage bars and spinning rings violently straight into the black-hole pinpoint!
            float suckT = Mathf.Clamp01(t / 0.62f);
            float suckEase = suckT * suckT * suckT;
            cageRoot.transform.localPosition = Vector3.Lerp(cageStartPos, singularityCenterLocal, suckEase);
            cageRoot.transform.localScale = Vector3.Lerp(cageStartScale, Vector3.zero, suckEase);

            if (bottomRing != null) bottomRing.transform.Rotate(Vector3.up, 2600f * dt, Space.Self);
            if (topRing != null) topRing.transform.Rotate(Vector3.up, -2600f * dt, Space.Self);

            yield return null;
        }

        // Instant clean vanish — everything gone at once like a black hole collapsing into nothing!
        for (int i = 0; i < m_ActiveParticleSystems.Count; i++)
        {
            if (m_ActiveParticleSystems[i] != null)
            {
                m_ActiveParticleSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (holyBurst != null) holyBurst.SetActive(false);
        if (blackHole != null) blackHole.SetActive(false);
        cageRoot.SetActive(false);

        yield return new WaitForSeconds(0.18f);

        StopAndCleanupImmediate();
        onFinaleComplete?.Invoke();
        onSequenceFinished?.Invoke();
    }

    /// <summary>
    /// Cage scale during the Phase 4 crush. crushT = 0..1 main crush progress, pinchT = 0..1 end-of-crush tightening.
    /// </summary>
    private Vector3 GetCrushScale(float crushT, float pinchT)
    {
        if (crushDirection == CageCrushDirection.TopToBottom)
        {
            float radial = Mathf.Lerp(1.0f, topDownRadialSqueeze, pinchT);
            return new Vector3(radial, Mathf.Lerp(1.0f, cageFinalYScale, crushT), radial);
        }

        return new Vector3(Mathf.Lerp(1.0f, cageFinalXPinchScale, pinchT), 1.0f, Mathf.Lerp(1.0f, cageFinalZScale, crushT));
    }

    private void AnimateClimbingBounds(Transform boundA, Transform boundB, float cycle, float dt, float speedMult)
    {
        if (boundA != null)
        {
            float pA = Mathf.Repeat(cycle, 1f);
            float yA = Mathf.Lerp(0.08f, cageHeight - 0.08f, pA);
            float sA = Mathf.Sin(pA * Mathf.PI);
            boundA.localPosition = new Vector3(0f, yA, 0f);
            boundA.localScale = new Vector3(1.0f, Mathf.Lerp(0.25f, 1.15f, sA), 1.0f);
            boundA.Rotate(Vector3.up, 260f * speedMult * dt, Space.Self);
        }
        if (boundB != null)
        {
            float pB = Mathf.Repeat(cycle + 0.5f, 1f);
            float yB = Mathf.Lerp(0.08f, cageHeight - 0.08f, pB);
            float sB = Mathf.Sin(pB * Mathf.PI);
            boundB.localPosition = new Vector3(0f, yB, 0f);
            boundB.localScale = new Vector3(0.98f, Mathf.Lerp(0.25f, 1.05f, sB), 0.98f);
            boundB.Rotate(Vector3.up, -220f * speedMult * dt, Space.Self);
        }
    }

    private GameObject SpawnModular(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot)
    {
        if (prefab == null)
            return null;

        GameObject inst = Instantiate(prefab, parent, false);
        inst.transform.localPosition = localPos;
        inst.transform.localRotation = localRot;
        m_SpawnedObjects.Add(inst);

        ParticleSystem[] systems = inst.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null)
            {
                m_ActiveParticleSystems.Add(systems[i]);
            }
        }

        return inst;
    }

    private static void StopEmissionOnObject(GameObject obj)
    {
        if (obj == null)
            return;

        ParticleSystem[] systems = obj.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null)
            {
                systems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    private static void TriggerBarrierImpactSparks(GameObject sparkRoot, ParticleSystem[] systems, Vector3 worldPos)
    {
        if (sparkRoot == null || systems == null)
            return;

        sparkRoot.transform.position = worldPos;
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null)
            {
                systems[i].Play(true);
            }
        }
    }

    private static float ComputeGhostPivotOffsetY(GhostTarget ghostTarget)
    {
        if (ghostTarget == null)
            return 0f;

        Collider ghostCol = ghostTarget.GetComponent<Collider>();
        if (ghostCol != null)
        {
            // Unity collapses Collider.bounds to zero size when enabled == false (CaptureBySpecialFinalBullet disables it
            // before launching the finale), so read local collider geometry directly whenever disabled.
            if (ghostCol.enabled && ghostCol.bounds.size.sqrMagnitude > 0.0001f)
            {
                return Mathf.Max(0f, ghostTarget.transform.position.y - ghostCol.bounds.min.y);
            }

            float scaleY = Mathf.Abs(ghostTarget.transform.lossyScale.y);
            if (ghostCol is CapsuleCollider cap)
            {
                float halfH = Mathf.Max(cap.height * 0.5f, cap.radius);
                return Mathf.Max(0f, (halfH - cap.center.y) * scaleY);
            }
            if (ghostCol is BoxCollider box)
            {
                return Mathf.Max(0f, (box.size.y * 0.5f - box.center.y) * scaleY);
            }
            if (ghostCol is SphereCollider sph)
            {
                return Mathf.Max(0f, (sph.radius - sph.center.y) * scaleY);
            }
        }

        // Fallback for future 3D ghost models using child meshes (works even if renderers are disabled)
        Renderer[] renderers = ghostTarget.GetComponentsInChildren<Renderer>(true);
        float lowestOffset = 0f;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r is ParticleSystemRenderer)
                continue;

            float worldMinY = r.transform.TransformPoint(new Vector3(0f, r.localBounds.min.y, 0f)).y;
            float offset = ghostTarget.transform.position.y - worldMinY;
            if (offset > lowestOffset)
            {
                lowestOffset = offset;
            }
        }

        return Mathf.Max(0f, lowestOffset);
    }

    private void SendHapticsAllHands(float amplitude, float duration)
    {
        if (!enableControllerHaptics || m_HapticPlayers == null)
            return;

        for (int i = 0; i < m_HapticPlayers.Length; i++)
        {
            if (m_HapticPlayers[i] != null && m_HapticPlayers[i].isActiveAndEnabled)
            {
                m_HapticPlayers[i].SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
