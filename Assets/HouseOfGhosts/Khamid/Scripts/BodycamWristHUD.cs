using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Diegetic VR Paranormal Bodycam Wrist Monitor mounted cleanly on the player's forearm/wrist.
/// Displays Gevaarmeter (12-segment Danger Stability bar + live ECG/EMF waveform), Spookteller
/// (6 Ghost Seal pips with #3 Attic milestone divider + Round/Difficulty), Round 6 Final alert,
/// and optional compact Holy Pistol + Belt Magazine telemetry.
/// Tracks the wrist in world space (LateUpdate + Application.onBeforeRender) to remain immune
/// to Ferron's ArmsVR FBX armature scaling and runtime ArmLengthJob resizing.
/// </summary>
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public sealed class BodycamWristHUD : MonoBehaviour
{
    public enum MountSide
    {
        LeftWrist = 0,
        RightWrist = 1
    }

    public enum HudLanguage
    {
        English = 0,
        Dutch = 1
    }

    [Header("Language & Content")]
    [Tooltip("Switch HUD text between English (matches Main/Pause menus) and Dutch (Kamer vol spoken).")]
    [SerializeField] private HudLanguage language = HudLanguage.English;

    [Tooltip("Shows compact 'PISTOL 2/2 • BELT MAGS 2/2' telemetry footer along the bottom of the wrist screen.")]
    [SerializeField] private bool showAmmoTelemetry = true;

    [Header("Wrist Tracking & Ergonomics")]
    [Tooltip("Which wrist carries the bodycam monitor (LeftWrist recommended so your right trigger hand stays free).")]
    [SerializeField] private MountSide mountSide = MountSide.LeftWrist;

    [Tooltip("Optional explicit forearm bone (auto-finds LowerArm.L / LowerArm.R on PlayerArmsVR if empty).")]
    [SerializeField] private Transform explicitLowerArmBone;

    [Tooltip("Optional explicit hand/wrist bone (auto-finds Hand.L / Hand.R on PlayerArmsVR if empty).")]
    [SerializeField] private Transform explicitHandBone;

    [Tooltip("Optional fallback controller transform when no ArmsVR rig is present (auto-finds Left/Right Controller).")]
    [SerializeField] private Transform fallbackController;

    [Tooltip("Distance (meters) along the forearm from Hand.L wrist crease (negative moves up forearm above glove cuff).")]
    [SerializeField] private float wristAlongForearmOffset = -0.086f;

    [Tooltip("Radial distance (meters) from the forearm centerbone to watch center so the backplate sits flush on the forearm skin/sleeve.")]
    [SerializeField] private float wristRadialOffset = 0.051f;

    [Tooltip("Roll angle (degrees) around the forearm axis (0 = straight back of wrist; +15 tilts slightly toward thumb/inner wrist).")]
    [Range(-90f, 90f)]
    [SerializeField] private float wristRollDegrees = 0f;

    [Tooltip("Optional fine Euler angle tweak applied on top of forearm tangent alignment.")]
    [SerializeField] private Vector3 fineWristEulerOffset = Vector3.zero;

    [Tooltip("Fallback local position offset when tracking a plain XR controller without ArmsVR.")]
    [SerializeField] private Vector3 controllerFallbackOffset = new Vector3(0.032f, 0.015f, -0.075f);

    [Tooltip("Fallback local Euler rotation when tracking a plain XR controller without ArmsVR.")]
    [SerializeField] private Vector3 controllerFallbackEuler = new Vector3(20f, 90f, 0f);

    [Header("Activation & Glance Detection")]
    [Tooltip("Screen brightness when wrist is lowered and player is safe (0 = completely dark stealth, 0.08 = faint standby glint).")]
    [Range(0f, 0.35f)]
    [SerializeField] private float standbyOpacity = 0.08f;

    [Tooltip("Dot product threshold for the watch screen facing the player's eyes to wake up.")]
    [Range(0.25f, 0.90f)]
    [SerializeField] private float wakeFacingDot = 0.54f;

    [Tooltip("Dot product threshold for the player looking toward the watch to wake up.")]
    [Range(0.30f, 0.92f)]
    [SerializeField] private float wakeGazeDot = 0.60f;

    [Tooltip("Maximum distance (meters) from headset eyes to watch for glance wake.")]
    [Range(0.35f, 1.25f)]
    [SerializeField] private float maxGlanceDistance = 0.78f;

    [Tooltip("Grace time (seconds) before dimming after lowering your wrist so it never flickers.")]
    [Range(0.05f, 1.5f)]
    [SerializeField] private float glanceGraceSeconds = 0.35f;

    [Tooltip("Automatically wakes screen to 100% brightness in crimson whenever Danger Meter drops below this level or is actively draining.")]
    [Range(0.15f, 0.95f)]
    [SerializeField] private float emergencyAutoWakeThreshold = 0.48f;

    [Tooltip("Seconds to auto-wake the wrist display after a capture, Attic unlock, or Round 6 start.")]
    [Range(1.0f, 8.0f)]
    [SerializeField] private float eventAutoWakeDuration = 4.0f;

    [Tooltip("Fade speed (opacity per second) for waking and dimming the screen.")]
    [SerializeField] private float fadeSpeed = 6.5f;

    [Header("Palette (Paranormal Bodycam Tactical)")]
    [SerializeField] private Color calmIvoryGold = new Color(0.910f, 0.875f, 0.804f, 1f);
    [SerializeField] private Color antiqueGold = new Color(0.773f, 0.651f, 0.459f, 1f);
    [SerializeField] private Color warningAmber = new Color(0.925f, 0.600f, 0.180f, 1f);
    [SerializeField] private Color criticalCrimson = new Color(0.902f, 0.180f, 0.239f, 1f);
    [SerializeField] private Color segmentEmptyColor = new Color(0.165f, 0.192f, 0.215f, 0.55f);
    [SerializeField] private Color pipLockedOutlineColor = new Color(0.310f, 0.353f, 0.388f, 0.72f);
    [SerializeField] private Color pipCapturedOutlineColor = new Color(0.353f, 0.878f, 0.902f, 1f);
    [SerializeField] private Color pipCapturedCoreColor = new Color(0.949f, 0.902f, 0.788f, 1f);
    [SerializeField] private Color mutedSlateText = new Color(0.600f, 0.584f, 0.545f, 1f);

    [Header("UI & Mesh References (Auto-Wired by Builder)")]
    [SerializeField] private Canvas hudCanvas;
    [SerializeField] private CanvasGroup screenCanvasGroup;
    [SerializeField] private Image screenBackdropImage;
    [SerializeField] private RawImage ecgWaveformImage;
    [SerializeField] private Renderer rimLedRenderer;
    [SerializeField] private Image recDotImage;
    [SerializeField] private TMP_Text headerLeftText;
    [SerializeField] private TMP_Text headerRightText;
    [SerializeField] private GameObject round6AlertStrip;
    [SerializeField] private TMP_Text round6AlertText;
    [SerializeField] private TMP_Text dangerLabelText;
    [SerializeField] private TMP_Text dangerPercentText;
    [SerializeField] private Image[] dangerSegments = new Image[12];
    [SerializeField] private TMP_Text ghostsLabelText;
    [SerializeField] private TMP_Text ghostsCountText;
    [SerializeField] private Image[] ghostPipOutlines = new Image[6];
    [SerializeField] private Image[] ghostPipCores = new Image[6];
    [SerializeField] private TMP_Text atticStatusText;
    [SerializeField] private Image atticLockIcon;
    [SerializeField] private Image atticOpenIcon;
    [SerializeField] private GameObject ammoFooterRow;
    [SerializeField] private TMP_Text ammoFooterText;

    [Header("Gameplay References (Auto-Found If Empty)")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private DangerMeter dangerMeter;
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private Round6FinaleManager round6Manager;
    [SerializeField] private HolyPistolController holyPistol;

    [Header("Editor Live Preview & Testing")]
    [Tooltip("Forces wrist screen awake to 100% for easy inspection or PC testing (also toggleable with 'H' key in Play Mode).")]
    [SerializeField] private bool previewForceWake = false;

    [Tooltip("Enable to override live managers with the preview sliders below in Play Mode.")]
    [SerializeField] private bool usePreviewOverrides = false;

    [Range(0f, 1f)]
    [SerializeField] private float previewMeterNormalized = 1.0f;

    [Range(0, 6)]
    [SerializeField] private int previewCaptures = 2;

    [SerializeField] private bool previewRound6Active = false;
    [SerializeField] private bool enableKeyboardHForceWake = true;

    private Material m_ScreenMatInstance;
    private Material m_EcgMatInstance;
    private Material m_RimLedMatInstance;

    private float m_CurrentOpacity = 0f;
    private float m_SmoothedDanger01 = 0f;
    private float m_GlanceGraceRemaining = 0f;
    private float m_EventWakeRemaining = 0f;
    private bool m_IsGlancing = false;
    private float[] m_PipPopTimers = new float[6];

    // Cached discrete values for zero-GC TMP updates
    private int m_LastDisplayedPercent = -1;
    private int m_LastDisplayedCaptures = -1;
    private int m_LastDisplayedRound = -1;
    private int m_LastDisplayedTotal = -1;
    private int m_LastDisplayedAmmo = -1;
    private int m_LastDisplayedMaxAmmo = -1;
    private int m_LastDisplayedBeltMags = -1;
    private int m_LastDisplayedBeltCapacity = -1;
    private bool m_LastNeedsRack = false;
    private bool m_LastSpecialLoaded = false;
    private bool m_LastAtticUnlocked = false;
    private bool m_LastRound6 = false;
    private bool m_LastDangerHeader = false;
    private DangerMeter.GameDifficulty m_LastDifficulty = DangerMeter.GameDifficulty.Normal;
    private HudLanguage m_LastLanguage = (HudLanguage)(-1);
    private bool m_Subscribed = false;

    private static readonly int s_AlertStrengthId = Shader.PropertyToID("_AlertStrength");
    private static readonly int s_GlitchStrengthId = Shader.PropertyToID("_GlitchStrength");
    private static readonly int s_Danger01Id = Shader.PropertyToID("_Danger01");
    private static readonly int s_HeartRateHzId = Shader.PropertyToID("_HeartRateHz");
    private static readonly int s_WaveColorId = Shader.PropertyToID("_WaveColor");
    private static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int s_EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        CreateRuntimeMaterialInstances();
    }

    private void OnEnable()
    {
        Application.onBeforeRender += OnBeforeRender;
        TrySubscribeToManagers();
    }

    private void Start()
    {
        ResolveTrackingTargets();
        ResolveManagers();
        TrySubscribeToManagers();
        ApplyStaticLanguageLabels();
        RefreshAllTelemetryImmediate();
        UpdateWristPose();
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= OnBeforeRender;
        UnsubscribeFromManagers();
    }

    private void OnDestroy()
    {
        if (m_ScreenMatInstance != null) Destroy(m_ScreenMatInstance);
        if (m_EcgMatInstance != null) Destroy(m_EcgMatInstance);
        if (m_RimLedMatInstance != null) Destroy(m_RimLedMatInstance);
    }

    private void Update()
    {
        if (enableKeyboardHForceWake && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
        {
            previewForceWake = !previewForceWake;
        }

        if (m_LastLanguage != language)
        {
            ApplyStaticLanguageLabels();
            InvalidateAllCaches();
        }

        if (ammoFooterRow != null && ammoFooterRow.activeSelf != showAmmoTelemetry)
        {
            ammoFooterRow.SetActive(showAmmoTelemetry);
        }

        UpdateTelemetryAndVisuals(Time.deltaTime);
    }

    private void LateUpdate()
    {
        UpdateWristPose();
        UpdateActivationAndFade(Time.deltaTime);
    }

    private void OnBeforeRender()
    {
        UpdateWristPose();
    }

    /// <summary>
    /// Immediately applies a specific state to every UI element and shader (works in both Edit Mode previews and Play Mode).
    /// </summary>
    public void ApplyPreviewState(
        float meterNormalized,
        int captures,
        int totalRounds,
        int currentRound,
        DangerMeter.GameDifficulty difficulty,
        bool isRound6,
        bool isDangerAlert,
        int pistolAmmo,
        int pistolMaxAmmo,
        int beltMags,
        int beltCapacity,
        bool forceFullOpacity = true)
    {
        ApplyStaticLanguageLabels();
        InvalidateAllCaches();

        float meterClamped = Mathf.Clamp01(meterNormalized);
        float danger01 = 1.0f - meterClamped;
        bool atticOpen = captures >= 3;

        UpdateHeader(currentRound, totalRounds, difficulty, isRound6, isDangerAlert || danger01 >= 0.55f);
        UpdateDangerVisuals(meterClamped, danger01, isRound6);
        UpdateGhostCounter(captures, totalRounds, atticOpen, isRound6, animateNewPip: false);
        UpdateAmmoFooter(pistolAmmo, pistolMaxAmmo, false, false, beltMags, beltCapacity);
        UpdateShaderStates(danger01, isRound6, isDangerAlert || danger01 >= 0.55f);

        if (forceFullOpacity)
        {
            if (hudCanvas != null) hudCanvas.enabled = true;
            if (screenCanvasGroup != null) screenCanvasGroup.alpha = 1f;
            m_CurrentOpacity = 1f;
        }
    }

    /// <summary>
    /// Temporarily wakes the wrist display (e.g. when a ghost is captured or Attic unlocks).
    /// </summary>
    public void TriggerEventWake(float durationSeconds = -1f)
    {
        float dur = durationSeconds > 0f ? durationSeconds : eventAutoWakeDuration;
        m_EventWakeRemaining = Mathf.Max(m_EventWakeRemaining, dur);
    }

    private void CreateRuntimeMaterialInstances()
    {
        if (screenBackdropImage != null && screenBackdropImage.material != null)
        {
            m_ScreenMatInstance = new Material(screenBackdropImage.material) { name = "BodycamWristScreen_Runtime" };
            screenBackdropImage.material = m_ScreenMatInstance;
        }

        if (ecgWaveformImage != null && ecgWaveformImage.material != null)
        {
            m_EcgMatInstance = new Material(ecgWaveformImage.material) { name = "BodycamEcgWave_Runtime" };
            ecgWaveformImage.material = m_EcgMatInstance;
        }

        if (rimLedRenderer != null && rimLedRenderer.sharedMaterial != null)
        {
            m_RimLedMatInstance = new Material(rimLedRenderer.sharedMaterial) { name = "BodycamWatchRimLed_Runtime" };
            rimLedRenderer.sharedMaterial = m_RimLedMatInstance;
        }
    }

    private void ResolveTrackingTargets()
    {
        if (playerCamera == null)
        {
            XROrigin origin = GetComponentInParent<XROrigin>();
            if (origin != null && origin.Camera != null)
                playerCamera = origin.Camera;
            else if (Camera.main != null)
                playerCamera = Camera.main;
        }

        Transform rigRoot = transform.parent != null ? transform.parent : transform.root;
        bool isLeft = mountSide == MountSide.LeftWrist;

        if (explicitLowerArmBone == null || explicitHandBone == null)
        {
            string lowerName = isLeft ? "LowerArm.L" : "LowerArm.R";
            string handName = isLeft ? "Hand.L" : "Hand.R";

            Transform[] all = rigRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (explicitLowerArmBone == null && all[i].name == lowerName)
                    explicitLowerArmBone = all[i];
                else if (explicitHandBone == null && all[i].name == handName)
                    explicitHandBone = all[i];
            }
        }

        if (fallbackController == null)
        {
            string ctrlName = isLeft ? "Left Controller" : "Right Controller";
            Transform[] all = rigRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == ctrlName)
                {
                    fallbackController = all[i];
                    break;
                }
            }
        }
    }

    private void ResolveManagers()
    {
        if (dangerMeter == null)
            dangerMeter = DangerMeter.Instance != null ? DangerMeter.Instance : FindFirstObjectByType<DangerMeter>();
        if (roundManager == null)
            roundManager = RoundManager.Instance != null ? RoundManager.Instance : FindFirstObjectByType<RoundManager>();
        if (round6Manager == null)
            round6Manager = Round6FinaleManager.Instance != null ? Round6FinaleManager.Instance : FindFirstObjectByType<Round6FinaleManager>();
        if (holyPistol == null)
            holyPistol = HolyPistolController.Instance != null ? HolyPistolController.Instance : FindFirstObjectByType<HolyPistolController>();
    }

    private void TrySubscribeToManagers()
    {
        if (m_Subscribed)
            return;

        if (roundManager != null)
        {
            roundManager.onCaptureCountChanged.AddListener(HandleCaptureCountChanged);
            roundManager.onRoundStarted.AddListener(HandleRoundStarted);
            roundManager.onAtticUnlocked.AddListener(HandleAtticUnlocked);
        }

        if (round6Manager != null)
        {
            round6Manager.onRound6Started.AddListener(HandleRound6Started);
        }

        m_Subscribed = roundManager != null || round6Manager != null;
    }

    private void UnsubscribeFromManagers()
    {
        if (!m_Subscribed)
            return;

        if (roundManager != null)
        {
            roundManager.onCaptureCountChanged.RemoveListener(HandleCaptureCountChanged);
            roundManager.onRoundStarted.RemoveListener(HandleRoundStarted);
            roundManager.onAtticUnlocked.RemoveListener(HandleAtticUnlocked);
        }

        if (round6Manager != null)
        {
            round6Manager.onRound6Started.RemoveListener(HandleRound6Started);
        }

        m_Subscribed = false;
    }

    private void HandleCaptureCountChanged(int captures, int total)
    {
        if (captures > 0)
        {
            TriggerEventWake();
        }
    }

    private void HandleRoundStarted(int roundNum)
    {
        if (roundNum > 1)
        {
            TriggerEventWake(2.5f);
        }
    }

    private void HandleAtticUnlocked()
    {
        TriggerEventWake(eventAutoWakeDuration + 1.0f);
    }

    private void HandleRound6Started()
    {
        TriggerEventWake(eventAutoWakeDuration + 1.5f);
    }

    private void UpdateWristPose()
    {
        // Preferred: Track Ferron's ArmsVR left forearm/wrist world axes directly (zero inherited FBX 100x scale!)
        if (explicitLowerArmBone != null && explicitHandBone != null && explicitHandBone.gameObject.activeInHierarchy)
        {
            Vector3 handPos = explicitHandBone.position;
            Vector3 forearmDir = handPos - explicitLowerArmBone.position;
            if (forearmDir.sqrMagnitude > 0.0001f)
            {
                forearmDir.Normalize();

                // Hand.L local +Z points out of the back (dorsal) side of the hand in Ferron's ArmsVR rig.
                Vector3 dorsalOut = explicitHandBone.forward;
                dorsalOut = Vector3.ProjectOnPlane(dorsalOut, forearmDir);
                if (dorsalOut.sqrMagnitude < 0.0001f)
                {
                    dorsalOut = Vector3.up;
                }
                else
                {
                    dorsalOut.Normalize();
                }

                // Roll smoothly around the forearm axis so the watch backplate & curved strap always stay 100% tangent and flush!
                float signedRoll = mountSide == MountSide.LeftWrist ? wristRollDegrees : -wristRollDegrees;
                Vector3 radialOut = Quaternion.AngleAxis(signedRoll, forearmDir) * dorsalOut;

                // On left wrist: +X (left-to-right text) runs elbow->fingers (+forearmDir), -Z faces outward toward eyes (+radialOut).
                // On right wrist: flip reading direction so text still reads left-to-right when raising the right arm!
                Vector3 watchRight = mountSide == MountSide.LeftWrist ? forearmDir : -forearmDir;
                Vector3 watchForwardIntoWrist = -radialOut;
                Vector3 watchUp = Vector3.Cross(watchForwardIntoWrist, watchRight).normalized;

                Quaternion baseRot = Quaternion.LookRotation(watchForwardIntoWrist, watchUp);
                Quaternion finalRot = baseRot * Quaternion.Euler(fineWristEulerOffset);
                Vector3 finalPos = handPos + forearmDir * wristAlongForearmOffset + radialOut * wristRadialOffset;

                transform.SetPositionAndRotation(finalPos, finalRot);
                transform.localScale = Vector3.one;
                return;
            }
        }

        // Fallback: Follow XR Left/Right Controller directly when no ArmsVR rig is present.
        if (fallbackController != null)
        {
            Vector3 posOff = controllerFallbackOffset;
            Vector3 eulerOff = controllerFallbackEuler;
            if (mountSide == MountSide.RightWrist)
            {
                posOff.x = -posOff.x;
                eulerOff.y = -eulerOff.y;
            }

            Quaternion targetRot = fallbackController.rotation * Quaternion.Euler(eulerOff);
            Vector3 targetPos = fallbackController.TransformPoint(posOff);
            transform.SetPositionAndRotation(targetPos, targetRot);
            transform.localScale = Vector3.one;
        }
    }

    private void UpdateActivationAndFade(float dt)
    {
        if (m_EventWakeRemaining > 0f)
        {
            m_EventWakeRemaining = Mathf.Max(0f, m_EventWakeRemaining - dt);
        }

        bool glanceActive = EvaluateGlanceGesture(dt);
        bool emergencyDanger = IsEmergencyDangerActive();
        bool shouldWake = previewForceWake || usePreviewOverrides || glanceActive || emergencyDanger || m_EventWakeRemaining > 0f;

        float targetOpacity = shouldWake ? 1.0f : standbyOpacity;
        m_CurrentOpacity = Mathf.MoveTowards(m_CurrentOpacity, targetOpacity, fadeSpeed * dt);

        if (screenCanvasGroup != null)
        {
            screenCanvasGroup.alpha = m_CurrentOpacity;
        }

        if (hudCanvas != null)
        {
            bool visible = m_CurrentOpacity > 0.005f;
            if (hudCanvas.enabled != visible)
            {
                hudCanvas.enabled = visible;
            }
        }
    }

    private bool EvaluateGlanceGesture(float dt)
    {
        if (playerCamera == null)
            return false;

        Vector3 camPos = playerCamera.transform.position;
        Vector3 screenPos = transform.position;
        Vector3 toCam = camPos - screenPos;
        float dist = toCam.magnitude;

        if (dist <= 0.01f || dist > maxGlanceDistance)
        {
            if (m_GlanceGraceRemaining > 0f)
            {
                m_GlanceGraceRemaining -= dt;
                return true;
            }
            m_IsGlancing = false;
            return false;
        }

        Vector3 toCamDir = toCam / dist;
        // Standard World-Space Canvas screen normal faces -transform.forward.
        Vector3 screenNormal = -transform.forward;
        float facingDot = Vector3.Dot(screenNormal, toCamDir);
        float gazeDot = Vector3.Dot(playerCamera.transform.forward, -toCamDir);

        float enterFacing = wakeFacingDot;
        float exitFacing = Mathf.Max(0.15f, wakeFacingDot - 0.16f);
        float enterGaze = wakeGazeDot;
        float exitGaze = Mathf.Max(0.20f, wakeGazeDot - 0.14f);

        bool meetsCondition = m_IsGlancing
            ? (facingDot >= exitFacing && gazeDot >= exitGaze)
            : (facingDot >= enterFacing && gazeDot >= enterGaze);

        if (meetsCondition)
        {
            m_IsGlancing = true;
            m_GlanceGraceRemaining = glanceGraceSeconds;
            return true;
        }

        if (m_GlanceGraceRemaining > 0f)
        {
            m_GlanceGraceRemaining -= dt;
            return true;
        }

        m_IsGlancing = false;
        return false;
    }

    private bool IsEmergencyDangerActive()
    {
        if (usePreviewOverrides)
            return previewMeterNormalized < emergencyAutoWakeThreshold || previewRound6Active;

        if (dangerMeter != null)
        {
            if (dangerMeter.IsPlayerInDanger || dangerMeter.CurrentMeterNormalized < emergencyAutoWakeThreshold)
                return true;
        }

        return false;
    }

    private void RefreshAllTelemetryImmediate()
    {
        InvalidateAllCaches();
        UpdateTelemetryAndVisuals(1f);
    }

    private void UpdateTelemetryAndVisuals(float dt)
    {
        if (dangerMeter == null && DangerMeter.Instance != null) dangerMeter = DangerMeter.Instance;
        if (roundManager == null && RoundManager.Instance != null)
        {
            roundManager = RoundManager.Instance;
            TrySubscribeToManagers();
        }
        if (round6Manager == null && Round6FinaleManager.Instance != null)
        {
            round6Manager = Round6FinaleManager.Instance;
            TrySubscribeToManagers();
        }
        if (holyPistol == null && HolyPistolController.Instance != null) holyPistol = HolyPistolController.Instance;

        float meterNorm;
        bool inDanger;
        DangerMeter.GameDifficulty difficulty;
        int captures;
        int totalRounds;
        int currentRound;
        bool atticOpen;
        bool isRound6;

        if (usePreviewOverrides)
        {
            meterNorm = previewMeterNormalized;
            inDanger = previewMeterNormalized < 0.55f;
            difficulty = DangerMeter.GameDifficulty.Normal;
            captures = previewCaptures;
            totalRounds = 6;
            currentRound = previewRound6Active ? 6 : Mathf.Clamp(previewCaptures + 1, 1, 6);
            atticOpen = captures >= 3;
            isRound6 = previewRound6Active;
        }
        else
        {
            meterNorm = dangerMeter != null ? dangerMeter.CurrentMeterNormalized : 1f;
            inDanger = dangerMeter != null && dangerMeter.IsPlayerInDanger;
            difficulty = dangerMeter != null ? dangerMeter.CurrentDifficulty : DangerMeter.PersistentDifficulty;
            captures = roundManager != null ? roundManager.CapturesCompleted : 0;
            totalRounds = roundManager != null ? roundManager.TotalRounds : 6;
            currentRound = roundManager != null ? roundManager.CurrentRound : 1;
            atticOpen = roundManager != null && roundManager.IsAtticUnlocked;
            isRound6 = round6Manager != null && round6Manager.IsRound6Active;
        }

        float targetDanger01 = 1.0f - Mathf.Clamp01(meterNorm);
        m_SmoothedDanger01 = Mathf.MoveTowards(m_SmoothedDanger01, targetDanger01, dt * 4.5f);

        bool showDangerHeader = inDanger || meterNorm <= 0.40f;
        UpdateHeader(currentRound, totalRounds, difficulty, isRound6, showDangerHeader);
        UpdateDangerVisuals(meterNorm, m_SmoothedDanger01, isRound6);
        UpdateGhostCounter(captures, totalRounds, atticOpen, isRound6, animateNewPip: true);

        if (showAmmoTelemetry)
        {
            int ammo = holyPistol != null ? holyPistol.CurrentAmmo : 2;
            int maxAmmo = holyPistol != null ? holyPistol.MaxAmmo : 2;
            bool needsRack = holyPistol != null && holyPistol.NeedsSlideRack;
            bool specialLoaded = holyPistol != null && holyPistol.HasSpecialFinalBulletLoaded;
            int beltStored = BeltMagazineSlot.StoredMagazineCount;
            int beltTotal = Mathf.Max(2, BeltMagazineSlot.ActiveSlots.Count);
            UpdateAmmoFooter(ammo, maxAmmo, needsRack, specialLoaded, beltStored, beltTotal);
        }

        UpdateShaderStates(m_SmoothedDanger01, isRound6, showDangerHeader);
        UpdateContinuousAnimations(dt, captures, isRound6, showDangerHeader);
    }

    private void UpdateHeader(int currentRound, int totalRounds, DangerMeter.GameDifficulty difficulty, bool isRound6, bool dangerAlert)
    {
        if (m_LastDisplayedRound != currentRound || m_LastDisplayedTotal != totalRounds ||
            m_LastDifficulty != difficulty || m_LastRound6 != isRound6 || m_LastDangerHeader != dangerAlert)
        {
            m_LastDisplayedRound = currentRound;
            m_LastDisplayedTotal = totalRounds;
            m_LastDifficulty = difficulty;
            m_LastRound6 = isRound6;
            m_LastDangerHeader = dangerAlert;

            if (headerLeftText != null)
            {
                if (isRound6)
                {
                    headerLeftText.text = "REC";
                    headerLeftText.color = criticalCrimson;
                }
                else if (dangerAlert)
                {
                    headerLeftText.text = language == HudLanguage.Dutch ? "REC   ! GEVAAR !" : "REC   ! PROXIMITY ALERT !";
                    headerLeftText.color = criticalCrimson;
                }
                else
                {
                    headerLeftText.text = "REC   CAM-01";
                    headerLeftText.color = calmIvoryGold;
                }
            }

            if (headerRightText != null)
            {
                if (isRound6)
                {
                    headerRightText.text = language == HudLanguage.Dutch
                        ? $"LAATSTE RONDE {currentRound:00}/{totalRounds:00}"
                        : $"FINAL ROUND {currentRound:00}/{totalRounds:00}";
                    headerRightText.color = criticalCrimson;
                }
                else if (dangerAlert)
                {
                    headerRightText.text = string.Empty;
                }
                else
                {
                    string diffShort = GetDifficultyShortLabel(difficulty);
                    string rndTag = language == HudLanguage.Dutch ? "RND" : "RND";
                    headerRightText.text = $"{rndTag} {currentRound:00}/{totalRounds:00}  {diffShort}";
                    headerRightText.color = mutedSlateText;
                }
            }

            if (round6AlertStrip != null)
            {
                round6AlertStrip.SetActive(isRound6);
            }
        }
    }

    private void UpdateDangerVisuals(float meterNorm, float danger01, bool isRound6)
    {
        int pct = Mathf.RoundToInt(Mathf.Clamp01(meterNorm) * 100f);
        Color activeBarColor = EvaluateDangerColor(meterNorm, isRound6);

        if (m_LastDisplayedPercent != pct)
        {
            m_LastDisplayedPercent = pct;
            if (dangerPercentText != null)
            {
                dangerPercentText.text = $"{pct}%";
            }
        }

        if (dangerPercentText != null)
        {
            dangerPercentText.color = (meterNorm <= 0.45f || isRound6) ? activeBarColor : calmIvoryGold;
        }

        if (dangerSegments != null && dangerSegments.Length > 0)
        {
            int count = dangerSegments.Length;
            float scaled = Mathf.Clamp01(meterNorm) * count;
            float criticalPulse = (meterNorm <= 0.35f || isRound6)
                ? (0.78f + 0.22f * Mathf.Sin(Time.time * 9.5f))
                : 1.0f;

            for (int i = 0; i < count; i++)
            {
                Image seg = dangerSegments[i];
                if (seg == null)
                    continue;

                float fill = Mathf.Clamp01(scaled - i);
                if (fill <= 0.01f)
                {
                    seg.color = segmentEmptyColor;
                }
                else
                {
                    Color c = Color.Lerp(segmentEmptyColor, activeBarColor, fill);
                    c.r *= criticalPulse;
                    c.g *= criticalPulse;
                    c.b *= criticalPulse;
                    seg.color = c;
                }
            }
        }
    }

    private void UpdateGhostCounter(int captures, int totalRounds, bool atticOpen, bool isRound6, bool animateNewPip)
    {
        bool changed = m_LastDisplayedCaptures != captures || m_LastAtticUnlocked != atticOpen;

        if (changed)
        {
            if (animateNewPip && m_LastDisplayedCaptures >= 0 && captures > m_LastDisplayedCaptures)
            {
                int newIdx = captures - 1;
                if (newIdx >= 0 && newIdx < m_PipPopTimers.Length)
                {
                    m_PipPopTimers[newIdx] = 0.55f;
                }
            }

            m_LastDisplayedCaptures = captures;
            m_LastAtticUnlocked = atticOpen;

            if (ghostsCountText != null)
            {
                ghostsCountText.text = $"{captures:00} / {totalRounds:00}";
                ghostsCountText.color = captures >= totalRounds ? pipCapturedOutlineColor : calmIvoryGold;
            }

            if (atticStatusText != null)
            {
                if (language == HudLanguage.Dutch)
                {
                    atticStatusText.text = atticOpen ? "ZOLDER\nOPEN" : "ZOLDER";
                }
                else
                {
                    atticStatusText.text = atticOpen ? "ATTIC\nOPEN" : "ATTIC";
                }
                atticStatusText.color = atticOpen ? antiqueGold : mutedSlateText;
            }

            if (atticLockIcon != null) atticLockIcon.gameObject.SetActive(!atticOpen);
            if (atticOpenIcon != null) atticOpenIcon.gameObject.SetActive(atticOpen);
        }

        if (ghostPipOutlines != null && ghostPipCores != null)
        {
            for (int i = 0; i < ghostPipOutlines.Length; i++)
            {
                bool captured = i < captures;
                bool isFinalTargetPip = isRound6 && i == ghostPipOutlines.Length - 1 && !captured;

                if (ghostPipOutlines[i] != null)
                {
                    if (captured)
                    {
                        ghostPipOutlines[i].color = pipCapturedOutlineColor;
                    }
                    else if (isFinalTargetPip)
                    {
                        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 5.2f);
                        ghostPipOutlines[i].color = new Color(criticalCrimson.r, criticalCrimson.g, criticalCrimson.b, pulse);
                    }
                    else
                    {
                        ghostPipOutlines[i].color = pipLockedOutlineColor;
                    }
                }

                if (ghostPipCores[i] != null)
                {
                    if (captured)
                    {
                        ghostPipCores[i].enabled = true;
                        ghostPipCores[i].color = pipCapturedCoreColor;
                    }
                    else if (isFinalTargetPip)
                    {
                        ghostPipCores[i].enabled = true;
                        float corePulse = 0.12f + 0.18f * Mathf.Sin(Time.time * 5.2f);
                        ghostPipCores[i].color = new Color(criticalCrimson.r, criticalCrimson.g, criticalCrimson.b, corePulse);
                    }
                    else
                    {
                        ghostPipCores[i].enabled = false;
                    }
                }
            }
        }
    }

    private void UpdateAmmoFooter(int ammo, int maxAmmo, bool needsRack, bool specialLoaded, int beltMags, int beltCap)
    {
        if (ammoFooterText == null)
            return;

        if (m_LastDisplayedAmmo == ammo && m_LastDisplayedMaxAmmo == maxAmmo &&
            m_LastNeedsRack == needsRack && m_LastSpecialLoaded == specialLoaded &&
            m_LastDisplayedBeltMags == beltMags && m_LastDisplayedBeltCapacity == beltCap)
            return;

        m_LastDisplayedAmmo = ammo;
        m_LastDisplayedMaxAmmo = maxAmmo;
        m_LastNeedsRack = needsRack;
        m_LastSpecialLoaded = specialLoaded;
        m_LastDisplayedBeltMags = beltMags;
        m_LastDisplayedBeltCapacity = beltCap;

        string pistolPart;
        if (specialLoaded && ammo > 0)
        {
            pistolPart = language == HudLanguage.Dutch ? "SPECIAAL 1/1" : "SPECIAL 1/1";
        }
        else if (needsRack)
        {
            pistolPart = language == HudLanguage.Dutch ? "SLEDE LADEN" : "RACK SLIDE";
        }
        else if (ammo <= 0)
        {
            pistolPart = language == HudLanguage.Dutch ? "HERLADEN 0/" + maxAmmo : "RELOAD 0/" + maxAmmo;
        }
        else
        {
            string pWord = language == HudLanguage.Dutch ? "PISTOOL" : "PISTOL";
            pistolPart = $"{pWord} {ammo}/{maxAmmo}";
        }

        string mWord = language == HudLanguage.Dutch ? "MAGAZIJNEN" : "BELT MAGS";
        ammoFooterText.text = $"{pistolPart}   •   {mWord} {beltMags}/{beltCap}";

        if (specialLoaded)
            ammoFooterText.color = criticalCrimson;
        else if (ammo <= 0 || needsRack)
            ammoFooterText.color = warningAmber;
        else
            ammoFooterText.color = mutedSlateText;
    }

    private void UpdateShaderStates(float danger01, bool isRound6, bool dangerAlert)
    {
        float alertStrength = isRound6 ? Mathf.Max(0.82f, danger01) : (dangerAlert ? Mathf.Max(0.55f, danger01) : danger01 * 0.65f);
        float glitchStrength = isRound6 ? 0.35f : Mathf.InverseLerp(0.60f, 0.95f, danger01) * 0.65f;
        Color waveColor = EvaluateDangerColor(1f - danger01, isRound6);
        float heartRateHz = Mathf.Lerp(1.10f, 3.65f, Mathf.Max(danger01, isRound6 ? 0.45f : 0f));

        if (m_ScreenMatInstance != null)
        {
            m_ScreenMatInstance.SetFloat(s_AlertStrengthId, alertStrength);
            m_ScreenMatInstance.SetFloat(s_GlitchStrengthId, glitchStrength);
        }

        if (m_EcgMatInstance != null)
        {
            m_EcgMatInstance.SetFloat(s_Danger01Id, Mathf.Max(danger01, isRound6 ? 0.52f : 0f));
            m_EcgMatInstance.SetFloat(s_HeartRateHzId, heartRateHz);
            m_EcgMatInstance.SetColor(s_WaveColorId, waveColor);
        }

        if (m_RimLedMatInstance != null)
        {
            float ledPulse = 0.65f + 0.35f * Mathf.Sin(Time.time * Mathf.Lerp(2.0f, 8.5f, alertStrength));
            Color rimCol = Color.Lerp(antiqueGold * 0.45f, criticalCrimson * (1.85f * ledPulse), alertStrength);
            rimCol *= Mathf.Lerp(0.18f, 1.0f, m_CurrentOpacity);
            m_RimLedMatInstance.SetColor(s_BaseColorId, rimCol);
            if (m_RimLedMatInstance.HasProperty(s_EmissionColorId))
            {
                m_RimLedMatInstance.SetColor(s_EmissionColorId, rimCol * 1.4f);
            }
        }
    }

    private void UpdateContinuousAnimations(float dt, int captures, bool isRound6, bool dangerAlert)
    {
        // Classic bodycam blinking red REC dot
        if (recDotImage != null)
        {
            float blinkFreq = (dangerAlert || isRound6) ? 4.2f : 1.4f;
            float blinkAlpha = 0.35f + 0.65f * Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * blinkFreq * Mathf.PI));
            recDotImage.color = new Color(criticalCrimson.r, criticalCrimson.g, criticalCrimson.b, blinkAlpha);
        }

        // Smooth scale pop when a new ghost seal pip illuminates
        for (int i = 0; i < m_PipPopTimers.Length; i++)
        {
            if (m_PipPopTimers[i] <= 0f)
                continue;

            m_PipPopTimers[i] = Mathf.Max(0f, m_PipPopTimers[i] - dt);
            float t = m_PipPopTimers[i] / 0.55f;
            float popScale = 1.0f + Mathf.Sin(t * Mathf.PI) * 0.28f;
            if (ghostPipOutlines != null && i < ghostPipOutlines.Length && ghostPipOutlines[i] != null)
            {
                ghostPipOutlines[i].rectTransform.localScale = Vector3.one * popScale;
            }
        }
    }

    private Color EvaluateDangerColor(float meterNorm, bool isRound6)
    {
        if (isRound6)
            return criticalCrimson;

        if (meterNorm >= 0.62f)
        {
            float t = Mathf.InverseLerp(1.0f, 0.62f, meterNorm);
            return Color.Lerp(calmIvoryGold, antiqueGold, t);
        }

        if (meterNorm >= 0.36f)
        {
            float t = Mathf.InverseLerp(0.62f, 0.36f, meterNorm);
            return Color.Lerp(antiqueGold, warningAmber, t);
        }

        float critT = Mathf.InverseLerp(0.36f, 0.24f, meterNorm);
        return Color.Lerp(warningAmber, criticalCrimson, critT);
    }

    private void ApplyStaticLanguageLabels()
    {
        m_LastLanguage = language;

        if (dangerLabelText != null)
        {
            dangerLabelText.text = language == HudLanguage.Dutch ? "GEVAARMETER" : "DANGER STABILITY";
        }

        if (ghostsLabelText != null)
        {
            ghostsLabelText.text = language == HudLanguage.Dutch ? "SPOKEN GEVANGEN" : "GHOSTS BANISHED";
        }

        if (round6AlertText != null)
        {
            round6AlertText.text = language == HudLanguage.Dutch
                ? "ZAKLAMP DEFECT // SPECIAAL MAGAZIJN NODIG"
                : "FLASHLIGHT OFFLINE // SPECIAL MAG REQUIRED";
        }
    }

    private string GetDifficultyShortLabel(DangerMeter.GameDifficulty diff)
    {
        switch (diff)
        {
            case DangerMeter.GameDifficulty.Easy:
                return language == HudLanguage.Dutch ? "MAKK" : "EASY";
            case DangerMeter.GameDifficulty.Hard:
                return language == HudLanguage.Dutch ? "MOEIL" : "HARD";
            default:
                return "NORM";
        }
    }

    private void InvalidateAllCaches()
    {
        m_LastDisplayedPercent = -1;
        m_LastDisplayedCaptures = -1;
        m_LastDisplayedRound = -1;
        m_LastDisplayedTotal = -1;
        m_LastDisplayedAmmo = -1;
        m_LastDisplayedMaxAmmo = -1;
        m_LastDisplayedBeltMags = -1;
        m_LastDisplayedBeltCapacity = -1;
    }
}
