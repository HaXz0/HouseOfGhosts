using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Standalone VFX Showcase Controller inside Assets/HouseOfGhosts/Khamid/VFX/HolyPistol/TestShowcase/.
/// Drives the Survival Horror Crimson UI Toolkit HUD (Assets/HouseOfGhosts/Khamid/UI/TestShowcase/)
/// alongside all 12 finalized Holy Pistol VFX prefabs without modifying any gameplay scripts or scenes.
/// </summary>
public class HolyPistolVFXShowcaseController : MonoBehaviour
{
    public enum TargetMode { OpenRange = 0, ExposedGhost = 1, CloakedGhost = 2, Wall = 3 }
    public enum CameraPreset { Side = 0, Front = 1, BackVR = 2, MuzzleCloseUp = 3, TargetCloseUp = 4, Overview34 = 5 }

    private sealed class ActiveProjectile
    {
        public GameObject Root;
        public GameObject BulletVisual;
        public TrailRenderer Trail;
        public ParticleSystem[] TrailParticles;
        public Vector3 StartPos;
        public Vector3 EndPos;
        public Vector3 HitNormal;
        public float Distance;
        public float Traveled;
        public float Speed;
        public bool HasImpacted;
        public float PostImpactAge;
        public TargetMode TargetAtFire;
        public bool SpawnCross;
        public bool SpawnImpactFlash;
        public bool SpawnFloorSeal;
    }

    private sealed class TrackedVfx
    {
        public GameObject Instance;
        public float RemainingLifetime;
    }

    [Header("UI Toolkit HUD Document")]
    [SerializeField] private UIDocument hudDocument;

    [Header("Scene Rig References (Auto-Wired by Showcase Scene)")]
    [SerializeField] private Camera showcaseCamera;
    [SerializeField] private Transform primaryPistolPivot;
    [SerializeField] private Transform primaryRecoilHolder;
    [SerializeField] private Transform primaryMuzzlePoint;

    [Header("Toggleable Targets")]
    [SerializeField] private GameObject primaryGhostTarget;
    [SerializeField] private Renderer[] primaryGhostRenderers;
    [SerializeField] private GameObject wallTargetRoot;
    [SerializeField] private GameObject pickupPreviewRoot;

    [Header("Visual Prop Prefabs (Read-Only)")]
    [SerializeField] private GameObject bulletMeshPrefab;
    [SerializeField] private Vector3 bulletMeshRotationOffset = new Vector3(0f, 90f, 0f);
    [SerializeField] private float bulletMeshScale = 1.6f;

    [Header("Holy Pistol VFX Library Prefabs (12 Finalized Standalone Prefabs)")]
    [SerializeField] private GameObject vfxMuzzleSolarCross;
    [SerializeField] private GameObject vfxTrailRibbon;
    [SerializeField] private GameObject vfxGhostHitSacredCross;
    [SerializeField] private GameObject vfxGhostHitImpactFlash;
    [SerializeField] private GameObject vfxGhostHitFloorSeal;
    [SerializeField] private GameObject vfxWallImpactHolyBurst;
    [SerializeField] private GameObject vfxWallImpactRuneScorch;
    [SerializeField] private GameObject vfxCloakDeflect;
    [SerializeField] private GameObject vfxBarrelReadyAura;
    [SerializeField] private GameObject vfxCooldownEmbers;
    [SerializeField] private GameObject vfxPickupIdleGlow;
    [SerializeField] private GameObject vfxPickupBurst;

    // Interactive Studio State
    private bool m_EnableMuzzleSolarCross = true;
    private bool m_EnableTrailRibbon = true;
    private TargetMode m_TargetMode = TargetMode.ExposedGhost;
    private CameraPreset m_CameraPreset = CameraPreset.Side;

    // Ghost Hit Individual Layer Toggles
    private bool m_ShowGhostCross = true;
    private bool m_ShowGhostImpactFlash = true;
    private bool m_ShowGhostFloorSeal = true;

    // Additional Detail Toggles
    private bool m_ShowBarrelAura = false;
    private bool m_ShowCooldownEmbers = false;
    private bool m_ShowPickupIdle = false;

    // Motion & Playback Settings
    private float m_TargetDistance = 3.8f;
    private float m_BulletSpeed = 16.0f;
    private bool m_AutoFire = false;
    private float m_AutoFireInterval = 1.85f;
    private float m_AutoFireTimer = 0f;
    private float m_TimeScale = 1.0f;
    private bool m_IsPaused = false;
    private bool m_SingleStepPending = false;
    private bool m_HideHud = false;
    private float m_SimElapsedSeconds = 0f;

    // Camera Orbit State
    private Vector3 m_OrbitTarget = new Vector3(0f, 1.15f, 1.8f);
    private Vector3 m_DesiredOrbitTarget = new Vector3(0f, 1.15f, 1.8f);
    private float m_OrbitYaw = -90f;
    private float m_DesiredOrbitYaw = -90f;
    private float m_OrbitPitch = 8f;
    private float m_DesiredOrbitPitch = 8f;
    private float m_OrbitDistance = 4.9f;
    private float m_DesiredOrbitDistance = 4.9f;
    private int m_PointerHoverDepth = 0;

    // Runtime Instances
    private readonly List<ActiveProjectile> m_Projectiles = new List<ActiveProjectile>();
    private readonly List<TrackedVfx> m_TrackedVfx = new List<TrackedVfx>();
    private GameObject m_PrimaryAuraInst;
    private GameObject m_PrimaryEmbersInst;
    private GameObject m_PickupIdleInst;

    // Subtle Visual Recoil & Hit Reaction
    private float m_PrimaryRecoil = 0f;
    private float m_GhostHitPunch = 0f;
    private Vector3 m_PrimaryRestPos;

    // UI Toolkit Element References
    private VisualElement m_HudRoot;
    private VisualElement m_RecDot;
    private Label m_LblTimecode;
    private Label m_LblStatusCam;
    private Label m_LblStatusSpd;
    private Label m_LblStatusDist;
    private Button m_BtnShowHud;
    private Button m_BtnAutoFire;
    private Button m_BtnToggleSolarCross;
    private Button m_BtnToggleRibbon;
    private Button m_BtnTgtOpen;
    private Button m_BtnTgtExposed;
    private Button m_BtnTgtCloaked;
    private Button m_BtnTgtWall;
    private VisualElement m_GhostLayersWell;
    private Button m_BtnLayerCross;
    private Button m_BtnLayerFlash;
    private Button m_BtnLayerSeal;
    private Slider m_SliderTargetDist;
    private VisualElement m_FillTargetDist;
    private Label m_LblDistVal;
    private Slider m_SliderBulletSpd;
    private VisualElement m_FillBulletSpd;
    private Label m_LblSpdVal;
    private Button m_BtnAuxAura;
    private Button m_BtnAuxEmbers;
    private Button m_BtnAuxPickup;
    private Button m_BtnCamSide;
    private Button m_BtnCamFront;
    private Button m_BtnCamBack;
    private Button m_BtnCamMuzzle;
    private Button m_BtnCamTarget;
    private Button m_BtnCamOverview;
    private Button m_BtnSpd100;
    private Button m_BtnSpd050;
    private Button m_BtnSpd025;
    private Button m_BtnSpd010;
    private Button m_BtnSpd005;
    private Button m_BtnPause;

    private static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int s_FresnelColorId = Shader.PropertyToID("_FresnelColor");
    private static readonly int s_VisibilityId = Shader.PropertyToID("_Visibility");
    private static readonly int s_WipeProgressId = Shader.PropertyToID("_WipeProgress");
    private static readonly int s_CaptureStrainId = Shader.PropertyToID("_CaptureStrain");

    private MaterialPropertyBlock m_GhostPropBlock;

    private void Awake()
    {
        if (showcaseCamera == null) showcaseCamera = Camera.main;
        if (primaryRecoilHolder != null) m_PrimaryRestPos = primaryRecoilHolder.localPosition;
        m_GhostPropBlock = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        BindHud();
    }

    private void Start()
    {
        ApplyTargetLayout();
        ApplyAdditionalDetailToggles();
        ApplyCameraPreset(CameraPreset.Side, instant: true);
        ApplyTimeScale();
        RefreshHudState();
    }

    private void OnDisable()
    {
        ResetTimeScale();
        m_PointerHoverDepth = 0;
    }

    private void OnDestroy()
    {
        ResetTimeScale();
    }

    private void ResetTimeScale()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    // =========================================================================
    // UI TOOLKIT BINDING (SURVIVAL HORROR CRIMSON HUD)
    // =========================================================================
    private void BindHud()
    {
        if (hudDocument == null) hudDocument = FindFirstObjectByType<UIDocument>();
        if (hudDocument == null) return;

        VisualElement root = hudDocument.rootVisualElement;
        if (root == null) return;

        m_HudRoot = root.Q<VisualElement>("hud-root");
        m_RecDot = root.Q<VisualElement>("rec-dot");
        m_LblTimecode = root.Q<Label>("lbl-timecode");
        m_LblStatusCam = root.Q<Label>("lbl-status-cam");
        m_LblStatusSpd = root.Q<Label>("lbl-status-spd");
        m_LblStatusDist = root.Q<Label>("lbl-status-dist");
        m_BtnShowHud = root.Q<Button>("btn-show-hud");

        // Track pointer hover over interactive HUD panels so sliders/buttons never trigger camera orbit/zoom
        m_PointerHoverDepth = 0;
        RegisterBlockingPanel(root.Q<VisualElement>("title-panel"));
        RegisterBlockingPanel(root.Q<VisualElement>("status-panel"));
        RegisterBlockingPanel(root.Q<VisualElement>("btn-hide-hud"));
        RegisterBlockingPanel(root.Q<VisualElement>("left-panel"));
        RegisterBlockingPanel(root.Q<VisualElement>("bottom-bar"));
        RegisterBlockingPanel(m_BtnShowHud);

        // Hide / Show HUD
        Button btnHide = root.Q<Button>("btn-hide-hud");
        if (btnHide != null) btnHide.clicked += () => { SetHudHidden(true); };
        if (m_BtnShowHud != null) m_BtnShowHud.clicked += () => { SetHudHidden(false); };

        // Primary Fire + Auto-Fire
        Button btnFire = root.Q<Button>("btn-fire-shot");
        if (btnFire != null) btnFire.clicked += FireCurrentSetup;

        m_BtnAutoFire = root.Q<Button>("btn-auto-fire");
        if (m_BtnAutoFire != null)
        {
            m_BtnAutoFire.clicked += () =>
            {
                m_AutoFire = !m_AutoFire;
                m_AutoFireTimer = m_AutoFireInterval * 0.85f;
                RefreshHudState();
            };
        }

        // Shot VFX Toggles (SolarCross + Gold Ribbon)
        m_BtnToggleSolarCross = root.Q<Button>("btn-toggle-solarcross");
        if (m_BtnToggleSolarCross != null)
        {
            m_BtnToggleSolarCross.clicked += () =>
            {
                m_EnableMuzzleSolarCross = !m_EnableMuzzleSolarCross;
                RefreshHudState();
            };
        }

        m_BtnToggleRibbon = root.Q<Button>("btn-toggle-ribbon");
        if (m_BtnToggleRibbon != null)
        {
            m_BtnToggleRibbon.clicked += () =>
            {
                m_EnableTrailRibbon = !m_EnableTrailRibbon;
                RefreshHudState();
            };
        }

        // Range Target Buttons
        m_BtnTgtOpen = root.Q<Button>("btn-tgt-open");
        m_BtnTgtExposed = root.Q<Button>("btn-tgt-exposed");
        m_BtnTgtCloaked = root.Q<Button>("btn-tgt-cloaked");
        m_BtnTgtWall = root.Q<Button>("btn-tgt-wall");
        if (m_BtnTgtOpen != null) m_BtnTgtOpen.clicked += () => SelectTarget(TargetMode.OpenRange);
        if (m_BtnTgtExposed != null) m_BtnTgtExposed.clicked += () => SelectTarget(TargetMode.ExposedGhost);
        if (m_BtnTgtCloaked != null) m_BtnTgtCloaked.clicked += () => SelectTarget(TargetMode.CloakedGhost);
        if (m_BtnTgtWall != null) m_BtnTgtWall.clicked += () => SelectTarget(TargetMode.Wall);

        // Ghost Impact Layers
        m_GhostLayersWell = root.Q<VisualElement>("ghost-layers-well");
        m_BtnLayerCross = root.Q<Button>("btn-layer-cross");
        m_BtnLayerFlash = root.Q<Button>("btn-layer-flash");
        m_BtnLayerSeal = root.Q<Button>("btn-layer-seal");
        if (m_BtnLayerCross != null) m_BtnLayerCross.clicked += () => { m_ShowGhostCross = !m_ShowGhostCross; RefreshHudState(); };
        if (m_BtnLayerFlash != null) m_BtnLayerFlash.clicked += () => { m_ShowGhostImpactFlash = !m_ShowGhostImpactFlash; RefreshHudState(); };
        if (m_BtnLayerSeal != null) m_BtnLayerSeal.clicked += () => { m_ShowGhostFloorSeal = !m_ShowGhostFloorSeal; RefreshHudState(); };

        // Status-Bar Sliders
        m_SliderTargetDist = root.Q<Slider>("slider-target-dist");
        m_FillTargetDist = root.Q<VisualElement>("fill-target-dist");
        m_LblDistVal = root.Q<Label>("lbl-dist-val");
        if (m_SliderTargetDist != null)
        {
            m_SliderTargetDist.SetValueWithoutNotify(m_TargetDistance);
            m_SliderTargetDist.RegisterValueChangedCallback(evt =>
            {
                m_TargetDistance = evt.newValue;
                ApplyTargetLayout();
                RefreshHudState();
            });
        }

        m_SliderBulletSpd = root.Q<Slider>("slider-bullet-spd");
        m_FillBulletSpd = root.Q<VisualElement>("fill-bullet-spd");
        m_LblSpdVal = root.Q<Label>("lbl-spd-val");
        if (m_SliderBulletSpd != null)
        {
            m_SliderBulletSpd.SetValueWithoutNotify(m_BulletSpeed);
            m_SliderBulletSpd.RegisterValueChangedCallback(evt =>
            {
                m_BulletSpeed = evt.newValue;
                RefreshHudState();
            });
        }

        // Auxiliary Effects
        m_BtnAuxAura = root.Q<Button>("btn-aux-aura");
        m_BtnAuxEmbers = root.Q<Button>("btn-aux-embers");
        m_BtnAuxPickup = root.Q<Button>("btn-aux-pickup");
        Button btnAuxBurst = root.Q<Button>("btn-aux-burst");
        if (m_BtnAuxAura != null) m_BtnAuxAura.clicked += () => { m_ShowBarrelAura = !m_ShowBarrelAura; ApplyAdditionalDetailToggles(); RefreshHudState(); };
        if (m_BtnAuxEmbers != null) m_BtnAuxEmbers.clicked += () => { m_ShowCooldownEmbers = !m_ShowCooldownEmbers; ApplyAdditionalDetailToggles(); RefreshHudState(); };
        if (m_BtnAuxPickup != null) m_BtnAuxPickup.clicked += () => { m_ShowPickupIdle = !m_ShowPickupIdle; ApplyAdditionalDetailToggles(); RefreshHudState(); };
        if (btnAuxBurst != null) btnAuxBurst.clicked += TriggerPickupBurstNow;

        // Bottom Bar: Camera Views [1-6]
        m_BtnCamSide = root.Q<Button>("btn-cam-side");
        m_BtnCamFront = root.Q<Button>("btn-cam-front");
        m_BtnCamBack = root.Q<Button>("btn-cam-back");
        m_BtnCamMuzzle = root.Q<Button>("btn-cam-muzzle");
        m_BtnCamTarget = root.Q<Button>("btn-cam-target");
        m_BtnCamOverview = root.Q<Button>("btn-cam-overview");
        if (m_BtnCamSide != null) m_BtnCamSide.clicked += () => ApplyCameraPreset(CameraPreset.Side, false);
        if (m_BtnCamFront != null) m_BtnCamFront.clicked += () => ApplyCameraPreset(CameraPreset.Front, false);
        if (m_BtnCamBack != null) m_BtnCamBack.clicked += () => ApplyCameraPreset(CameraPreset.BackVR, false);
        if (m_BtnCamMuzzle != null) m_BtnCamMuzzle.clicked += () => ApplyCameraPreset(CameraPreset.MuzzleCloseUp, false);
        if (m_BtnCamTarget != null) m_BtnCamTarget.clicked += () => ApplyCameraPreset(CameraPreset.TargetCloseUp, false);
        if (m_BtnCamOverview != null) m_BtnCamOverview.clicked += () => ApplyCameraPreset(CameraPreset.Overview34, false);

        // Bottom Bar: Slow-Mo Speed Chips & Playback
        m_BtnSpd100 = root.Q<Button>("btn-spd-100");
        m_BtnSpd050 = root.Q<Button>("btn-spd-050");
        m_BtnSpd025 = root.Q<Button>("btn-spd-025");
        m_BtnSpd010 = root.Q<Button>("btn-spd-010");
        m_BtnSpd005 = root.Q<Button>("btn-spd-005");
        if (m_BtnSpd100 != null) m_BtnSpd100.clicked += () => SetPlaybackSpeed(1.0f);
        if (m_BtnSpd050 != null) m_BtnSpd050.clicked += () => SetPlaybackSpeed(0.5f);
        if (m_BtnSpd025 != null) m_BtnSpd025.clicked += () => SetPlaybackSpeed(0.25f);
        if (m_BtnSpd010 != null) m_BtnSpd010.clicked += () => SetPlaybackSpeed(0.1f);
        if (m_BtnSpd005 != null) m_BtnSpd005.clicked += () => SetPlaybackSpeed(0.05f);

        m_BtnPause = root.Q<Button>("btn-pause");
        Button btnStep = root.Q<Button>("btn-step");
        Button btnClear = root.Q<Button>("btn-clear");
        if (m_BtnPause != null) m_BtnPause.clicked += TogglePause;
        if (btnStep != null) btnStep.clicked += StepOneFrame;
        if (btnClear != null) btnClear.clicked += ClearActiveVfx;

        RefreshHudState();
    }

    private void RegisterBlockingPanel(VisualElement element)
    {
        if (element == null) return;
        element.RegisterCallback<PointerEnterEvent>(_ => { m_PointerHoverDepth++; });
        element.RegisterCallback<PointerLeaveEvent>(_ => { m_PointerHoverDepth = Mathf.Max(0, m_PointerHoverDepth - 1); });
    }

    private void SetHudHidden(bool hidden)
    {
        m_HideHud = hidden;
        m_PointerHoverDepth = 0;
        if (m_HudRoot != null) m_HudRoot.EnableInClassList("is-hidden", m_HideHud);
        if (m_BtnShowHud != null) m_BtnShowHud.EnableInClassList("is-hidden", !m_HideHud);
    }

    private void SelectTarget(TargetMode mode)
    {
        m_TargetMode = mode;
        ApplyTargetLayout();
        RefreshHudState();
    }

    private void SetPlaybackSpeed(float speed)
    {
        m_TimeScale = speed;
        m_IsPaused = false;
        ApplyTimeScale();
        RefreshHudState();
    }

    private void TogglePause()
    {
        m_IsPaused = !m_IsPaused;
        ApplyTimeScale();
        RefreshHudState();
    }

    private void RefreshHudState()
    {
        SetActive(m_BtnAutoFire, m_AutoFire);
        SetActive(m_BtnToggleSolarCross, m_EnableMuzzleSolarCross);
        SetActive(m_BtnToggleRibbon, m_EnableTrailRibbon);

        SetActive(m_BtnTgtOpen, m_TargetMode == TargetMode.OpenRange);
        SetActive(m_BtnTgtExposed, m_TargetMode == TargetMode.ExposedGhost);
        SetActive(m_BtnTgtCloaked, m_TargetMode == TargetMode.CloakedGhost);
        SetActive(m_BtnTgtWall, m_TargetMode == TargetMode.Wall);

        if (m_GhostLayersWell != null)
            m_GhostLayersWell.EnableInClassList("is-hidden", m_TargetMode != TargetMode.ExposedGhost);

        SetActive(m_BtnLayerCross, m_ShowGhostCross);
        SetActive(m_BtnLayerFlash, m_ShowGhostImpactFlash);
        SetActive(m_BtnLayerSeal, m_ShowGhostFloorSeal);
        if (m_BtnLayerCross != null) m_BtnLayerCross.text = m_ShowGhostCross ? "✓ Cross" : "Cross";
        if (m_BtnLayerFlash != null) m_BtnLayerFlash.text = m_ShowGhostImpactFlash ? "✓ Hit Flash" : "Hit Flash";
        if (m_BtnLayerSeal != null) m_BtnLayerSeal.text = m_ShowGhostFloorSeal ? "✓ Floor Seal" : "Floor Seal";

        if (m_LblDistVal != null) m_LblDistVal.text = m_TargetDistance.ToString("F1") + " m";
        if (m_FillTargetDist != null)
        {
            float pct = Mathf.InverseLerp(1.5f, 7.5f, m_TargetDistance) * 100f;
            m_FillTargetDist.style.width = Length.Percent(pct);
        }

        if (m_LblSpdVal != null) m_LblSpdVal.text = m_BulletSpeed.ToString("F0") + " m/s";
        if (m_FillBulletSpd != null)
        {
            float pct = Mathf.InverseLerp(6f, 35f, m_BulletSpeed) * 100f;
            m_FillBulletSpd.style.width = Length.Percent(pct);
        }

        SetActive(m_BtnAuxAura, m_ShowBarrelAura);
        SetActive(m_BtnAuxEmbers, m_ShowCooldownEmbers);
        SetActive(m_BtnAuxPickup, m_ShowPickupIdle);

        SetActive(m_BtnCamSide, m_CameraPreset == CameraPreset.Side);
        SetActive(m_BtnCamFront, m_CameraPreset == CameraPreset.Front);
        SetActive(m_BtnCamBack, m_CameraPreset == CameraPreset.BackVR);
        SetActive(m_BtnCamMuzzle, m_CameraPreset == CameraPreset.MuzzleCloseUp);
        SetActive(m_BtnCamTarget, m_CameraPreset == CameraPreset.TargetCloseUp);
        SetActive(m_BtnCamOverview, m_CameraPreset == CameraPreset.Overview34);

        SetActive(m_BtnSpd100, !m_IsPaused && Mathf.Abs(m_TimeScale - 1.0f) < 0.015f);
        SetActive(m_BtnSpd050, !m_IsPaused && Mathf.Abs(m_TimeScale - 0.5f) < 0.015f);
        SetActive(m_BtnSpd025, !m_IsPaused && Mathf.Abs(m_TimeScale - 0.25f) < 0.015f);
        SetActive(m_BtnSpd010, !m_IsPaused && Mathf.Abs(m_TimeScale - 0.1f) < 0.015f);
        SetActive(m_BtnSpd005, !m_IsPaused && Mathf.Abs(m_TimeScale - 0.05f) < 0.015f);

        SetActive(m_BtnPause, m_IsPaused);
        if (m_BtnPause != null) m_BtnPause.text = m_IsPaused ? "Resume [P]" : "Pause [P]";
        if (m_RecDot != null) m_RecDot.EnableInClassList("is-paused", m_IsPaused);
        if (m_LblTimecode != null) m_LblTimecode.EnableInClassList("is-paused", m_IsPaused);

        if (m_LblStatusCam != null) m_LblStatusCam.text = GetCameraPresetLabel(m_CameraPreset);
        if (m_LblStatusSpd != null) m_LblStatusSpd.text = m_IsPaused ? "PAUSED" : m_TimeScale.ToString("F2") + "x";
        if (m_LblStatusDist != null) m_LblStatusDist.text = m_TargetDistance.ToString("F1") + "m";
    }

    private static void SetActive(VisualElement el, bool active)
    {
        if (el != null) el.EnableInClassList("is-active", active);
    }

    private static string GetCameraPresetLabel(CameraPreset preset)
    {
        switch (preset)
        {
            case CameraPreset.Side: return "Side View";
            case CameraPreset.Front: return "Front View";
            case CameraPreset.BackVR: return "VR Back";
            case CameraPreset.MuzzleCloseUp: return "Muzzle Cam";
            case CameraPreset.TargetCloseUp: return "Target Cam";
            case CameraPreset.Overview34: return "3/4 View";
            default: return "Side View";
        }
    }

    // =========================================================================
    // RUNTIME LOOP, INPUT & CAMERA ORBIT
    // =========================================================================
    private void Update()
    {
        if (m_SingleStepPending)
        {
            m_SingleStepPending = false;
            m_IsPaused = true;
            ApplyTimeScale();
            RefreshHudState();
        }

        HandleKeyboardAndMouse();
        UpdateCameraOrbit();
        UpdateBodycamTimecode();

        if (!m_IsPaused && m_AutoFire)
        {
            m_AutoFireTimer += Time.deltaTime;
            if (m_AutoFireTimer >= m_AutoFireInterval)
            {
                m_AutoFireTimer = 0f;
                FireCurrentSetup();
            }
        }

        UpdateRecoilAndTargetPulse();
        UpdateProjectiles();
        UpdateTrackedVfx();
    }

    private void UpdateBodycamTimecode()
    {
        if (!m_IsPaused)
            m_SimElapsedSeconds += Time.deltaTime;

        if (m_LblTimecode != null)
        {
            if (m_IsPaused)
            {
                m_LblTimecode.text = "PAUSED";
            }
            else
            {
                int totalSec = Mathf.FloorToInt(m_SimElapsedSeconds);
                int mins = (totalSec / 60) % 60;
                int secs = totalSec % 60;
                int frames = Mathf.FloorToInt((m_SimElapsedSeconds - totalSec) * 30f) % 30;
                m_LblTimecode.text = string.Format("{0:00}:{1:00}:{2:00}", mins, secs, frames);
            }
        }

        if (m_RecDot != null && !m_IsPaused)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.6f);
            m_RecDot.style.opacity = pulse;
        }
        else if (m_RecDot != null)
        {
            m_RecDot.style.opacity = 0.45f;
        }
    }

    private void HandleKeyboardAndMouse()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame)
                FireCurrentSetup();

            if (kb.pKey.wasPressedThisFrame)
                TogglePause();

            if (kb.periodKey.wasPressedThisFrame)
                StepOneFrame();

            if (kb.hKey.wasPressedThisFrame)
                SetHudHidden(!m_HideHud);

            if (kb.rKey.wasPressedThisFrame)
                ApplyCameraPreset(m_CameraPreset, instant: false);

            if (kb.digit1Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.Side, false);
            if (kb.digit2Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.Front, false);
            if (kb.digit3Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.BackVR, false);
            if (kb.digit4Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.MuzzleCloseUp, false);
            if (kb.digit5Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.TargetCloseUp, false);
            if (kb.digit6Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.Overview34, false);
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            bool pointerOverHud = !m_HideHud && m_PointerHoverDepth > 0;

            if (mouse.rightButton.isPressed && !pointerOverHud)
            {
                Vector2 delta = mouse.delta.ReadValue();
                m_DesiredOrbitYaw += delta.x * 0.28f;
                m_DesiredOrbitPitch = Mathf.Clamp(m_DesiredOrbitPitch - delta.y * 0.22f, -35f, 75f);
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f && !pointerOverHud)
            {
                float zoomStep = Mathf.Sign(scrollY) * Mathf.Max(0.18f, m_DesiredOrbitDistance * 0.12f);
                m_DesiredOrbitDistance = Mathf.Clamp(m_DesiredOrbitDistance - zoomStep, 0.35f, 14f);
            }
        }
    }

    private void UpdateCameraOrbit()
    {
        if (showcaseCamera == null) return;

        float dt = Time.unscaledDeltaTime;
        float smooth = 1f - Mathf.Exp(-10f * dt);

        m_OrbitTarget = Vector3.Lerp(m_OrbitTarget, m_DesiredOrbitTarget, smooth);
        m_OrbitYaw = Mathf.LerpAngle(m_OrbitYaw, m_DesiredOrbitYaw, smooth);
        m_OrbitPitch = Mathf.Lerp(m_OrbitPitch, m_DesiredOrbitPitch, smooth);
        m_OrbitDistance = Mathf.Lerp(m_OrbitDistance, m_DesiredOrbitDistance, smooth);

        Quaternion rot = Quaternion.Euler(m_OrbitPitch, m_OrbitYaw, 0f);
        Vector3 offset = rot * new Vector3(0f, 0f, -m_OrbitDistance);
        showcaseCamera.transform.position = m_OrbitTarget + offset;
        showcaseCamera.transform.LookAt(m_OrbitTarget);
    }

    private void ApplyCameraPreset(CameraPreset preset, bool instant)
    {
        m_CameraPreset = preset;

        float muzzleZ = primaryMuzzlePoint != null ? primaryMuzzlePoint.position.z : 0.20f;
        float muzzleY = primaryMuzzlePoint != null ? primaryMuzzlePoint.position.y : 1.18f;
        float targetZ = muzzleZ + (m_TargetMode == TargetMode.OpenRange ? 3.5f : m_TargetDistance);
        float midZ = Mathf.Lerp(muzzleZ, targetZ, 0.48f);

        switch (preset)
        {
            case CameraPreset.Side:
                m_DesiredOrbitTarget = new Vector3(0f, muzzleY - 0.05f, midZ);
                m_DesiredOrbitYaw = -90f;
                m_DesiredOrbitPitch = 7f;
                m_DesiredOrbitDistance = Mathf.Clamp(m_TargetDistance * 1.18f, 3.2f, 8.2f);
                break;

            case CameraPreset.Front:
                m_DesiredOrbitTarget = new Vector3(0f, muzzleY - 0.04f, Mathf.Lerp(muzzleZ, targetZ, 0.55f));
                m_DesiredOrbitYaw = 180f;
                m_DesiredOrbitPitch = 8f;
                m_DesiredOrbitDistance = Mathf.Clamp(m_TargetDistance * 0.92f + 1.4f, 2.8f, 7.5f);
                break;

            case CameraPreset.BackVR:
                m_DesiredOrbitTarget = new Vector3(0f, muzzleY, muzzleZ + 0.65f);
                m_DesiredOrbitYaw = 4f;
                m_DesiredOrbitPitch = 5f;
                m_DesiredOrbitDistance = 1.18f;
                break;

            case CameraPreset.MuzzleCloseUp:
                m_DesiredOrbitTarget = new Vector3(0f, muzzleY, muzzleZ + 0.06f);
                m_DesiredOrbitYaw = -52f;
                m_DesiredOrbitPitch = 9f;
                m_DesiredOrbitDistance = 0.72f;
                break;

            case CameraPreset.TargetCloseUp:
                m_DesiredOrbitTarget = new Vector3(0f, muzzleY - 0.12f, targetZ);
                m_DesiredOrbitYaw = -152f;
                m_DesiredOrbitPitch = 11f;
                m_DesiredOrbitDistance = 2.25f;
                break;

            case CameraPreset.Overview34:
                m_DesiredOrbitTarget = new Vector3(0f, muzzleY - 0.15f, midZ);
                m_DesiredOrbitYaw = -126f;
                m_DesiredOrbitPitch = 24f;
                m_DesiredOrbitDistance = Mathf.Clamp(m_TargetDistance * 1.25f, 3.8f, 8.8f);
                break;
        }

        if (instant)
        {
            m_OrbitTarget = m_DesiredOrbitTarget;
            m_OrbitYaw = m_DesiredOrbitYaw;
            m_OrbitPitch = m_DesiredOrbitPitch;
            m_OrbitDistance = m_DesiredOrbitDistance;
            UpdateCameraOrbit();
        }

        RefreshHudState();
    }

    private void ApplyTimeScale()
    {
        if (m_IsPaused)
        {
            Time.timeScale = 0f;
            Time.fixedDeltaTime = 0.02f;
        }
        else
        {
            Time.timeScale = Mathf.Clamp(m_TimeScale, 0.01f, 2.0f);
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
        }
    }

    private void StepOneFrame()
    {
        m_IsPaused = false;
        m_SingleStepPending = true;
        Time.timeScale = Mathf.Clamp(m_TimeScale, 0.05f, 1.0f);
        Time.fixedDeltaTime = 0.02f * Time.timeScale;
    }

    private void ApplyTargetLayout()
    {
        float muzzleZ = primaryMuzzlePoint != null ? primaryMuzzlePoint.position.z : 0.20f;
        float targetZ = muzzleZ + m_TargetDistance;

        bool showGhost = m_TargetMode == TargetMode.ExposedGhost || m_TargetMode == TargetMode.CloakedGhost;
        bool showWall = m_TargetMode == TargetMode.Wall;

        if (primaryGhostTarget != null)
        {
            primaryGhostTarget.SetActive(showGhost);
            Vector3 p = primaryGhostTarget.transform.position;
            primaryGhostTarget.transform.position = new Vector3(0f, p.y, targetZ);
        }

        if (wallTargetRoot != null)
        {
            wallTargetRoot.SetActive(showWall);
            Vector3 p = wallTargetRoot.transform.position;
            wallTargetRoot.transform.position = new Vector3(0f, p.y, targetZ);
        }

        ApplyGhostAppearance(m_TargetMode == TargetMode.CloakedGhost);
        ApplyAdditionalDetailToggles();
    }

    private void ApplyGhostAppearance(bool isCloaked)
    {
        if (m_GhostPropBlock == null) m_GhostPropBlock = new MaterialPropertyBlock();

        Color baseCol = isCloaked
            ? new Color(0.50f, 0.22f, 0.90f, 1f)
            : new Color(0.36f, 0.72f, 1.00f, 1f);
        Color rimCol = isCloaked
            ? new Color(0.84f, 0.45f, 1.00f, 1f)
            : new Color(0.72f, 0.94f, 1.00f, 1f);
        float vis = isCloaked ? 0.42f : 0.88f;

        if (primaryGhostRenderers == null) return;
        for (int i = 0; i < primaryGhostRenderers.Length; i++)
        {
            if (primaryGhostRenderers[i] == null) continue;
            primaryGhostRenderers[i].GetPropertyBlock(m_GhostPropBlock);
            m_GhostPropBlock.SetColor(s_BaseColorId, baseCol);
            m_GhostPropBlock.SetColor(s_FresnelColorId, rimCol);
            m_GhostPropBlock.SetFloat(s_VisibilityId, vis);
            m_GhostPropBlock.SetFloat(s_WipeProgressId, 1f);
            m_GhostPropBlock.SetFloat(s_CaptureStrainId, 0f);
            primaryGhostRenderers[i].SetPropertyBlock(m_GhostPropBlock);
        }
    }

    private void ApplyAdditionalDetailToggles()
    {
        SyncToggleVfx(ref m_PrimaryAuraInst, vfxBarrelReadyAura, primaryMuzzlePoint, m_ShowBarrelAura, Vector3.zero);
        SyncToggleVfx(ref m_PrimaryEmbersInst, vfxCooldownEmbers, primaryMuzzlePoint, m_ShowCooldownEmbers, new Vector3(0f, 0.015f, -0.02f));

        if (pickupPreviewRoot != null)
        {
            pickupPreviewRoot.SetActive(m_ShowPickupIdle);
            SyncToggleVfx(ref m_PickupIdleInst, vfxPickupIdleGlow, pickupPreviewRoot.transform, m_ShowPickupIdle, new Vector3(0f, 0.02f, 0f));
        }
    }

    private void SyncToggleVfx(ref GameObject inst, GameObject prefab, Transform parent, bool active, Vector3 localOffset)
    {
        if (active && prefab != null && parent != null)
        {
            if (inst == null)
            {
                inst = Instantiate(prefab, parent);
                inst.transform.localPosition = localOffset;
                inst.transform.localRotation = Quaternion.identity;
            }
            if (!inst.activeSelf) inst.SetActive(true);
        }
        else if (inst != null)
        {
            Destroy(inst);
            inst = null;
        }
    }

    private void TriggerPickupBurstNow()
    {
        if (vfxPickupBurst == null || primaryMuzzlePoint == null) return;
        Vector3 pos = primaryPistolPivot != null ? primaryPistolPivot.position + Vector3.up * 0.06f : primaryMuzzlePoint.position;
        SpawnOneShotVfx(vfxPickupBurst, pos, Quaternion.identity, 2.5f);
    }

    public void FireCurrentSetup()
    {
        if (m_IsPaused)
        {
            m_IsPaused = false;
            ApplyTimeScale();
            RefreshHudState();
        }

        FireSingleGun(primaryMuzzlePoint);
    }

    private void FireSingleGun(Transform muzzle)
    {
        if (muzzle == null) return;

        m_PrimaryRecoil = 1f;

        Vector3 startPos = muzzle.position;
        Vector3 forward = muzzle.forward;

        if (m_EnableMuzzleSolarCross && vfxMuzzleSolarCross != null)
            SpawnOneShotVfx(vfxMuzzleSolarCross, startPos, Quaternion.LookRotation(forward, Vector3.up), 1.6f);

        float travelDist = m_TargetMode == TargetMode.OpenRange ? 10.5f : m_TargetDistance;
        if (m_TargetMode == TargetMode.Wall)
            travelDist = Mathf.Max(0.4f, m_TargetDistance - 0.16f);
        else if (m_TargetMode == TargetMode.ExposedGhost || m_TargetMode == TargetMode.CloakedGhost)
            travelDist = Mathf.Max(0.4f, m_TargetDistance - 0.18f);

        Vector3 endPos = startPos + forward * travelDist;
        Vector3 hitNormal = -forward;

        GameObject projRoot = new GameObject("ShowcaseProjectile");
        projRoot.transform.position = startPos;
        projRoot.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        GameObject bulletVis = null;
        if (bulletMeshPrefab != null)
        {
            bulletVis = Instantiate(bulletMeshPrefab, projRoot.transform);
            bulletVis.transform.localPosition = Vector3.zero;
            bulletVis.transform.localRotation = Quaternion.Euler(bulletMeshRotationOffset);
            bulletVis.transform.localScale = Vector3.one * bulletMeshScale;
            Collider[] cols = bulletVis.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);
        }

        TrailRenderer trail = null;
        ParticleSystem[] trailParticles = null;
        if (m_EnableTrailRibbon && vfxTrailRibbon != null)
        {
            GameObject trailInst = Instantiate(vfxTrailRibbon, projRoot.transform);
            trailInst.transform.localPosition = Vector3.zero;
            trailInst.transform.localRotation = Quaternion.identity;
            trail = trailInst.GetComponentInChildren<TrailRenderer>(true);
            trailParticles = trailInst.GetComponentsInChildren<ParticleSystem>(true);
        }

        m_Projectiles.Add(new ActiveProjectile
        {
            Root = projRoot,
            BulletVisual = bulletVis,
            Trail = trail,
            TrailParticles = trailParticles,
            StartPos = startPos,
            EndPos = endPos,
            HitNormal = hitNormal,
            Distance = travelDist,
            Traveled = 0f,
            Speed = Mathf.Max(2f, m_BulletSpeed),
            HasImpacted = false,
            PostImpactAge = 0f,
            TargetAtFire = m_TargetMode,
            SpawnCross = m_ShowGhostCross,
            SpawnImpactFlash = m_ShowGhostImpactFlash,
            SpawnFloorSeal = m_ShowGhostFloorSeal
        });
    }

    private void UpdateProjectiles()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = m_Projectiles.Count - 1; i >= 0; i--)
        {
            ActiveProjectile proj = m_Projectiles[i];
            if (proj.Root == null) { m_Projectiles.RemoveAt(i); continue; }

            if (!proj.HasImpacted)
            {
                proj.Traveled += proj.Speed * dt;
                float t = Mathf.Clamp01(proj.Traveled / Mathf.Max(0.001f, proj.Distance));
                proj.Root.transform.position = Vector3.Lerp(proj.StartPos, proj.EndPos, t);

                if (t >= 1f)
                {
                    proj.HasImpacted = true;
                    if (proj.BulletVisual != null) proj.BulletVisual.SetActive(false);
                    if (proj.Trail != null) proj.Trail.emitting = false;
                    if (proj.TrailParticles != null)
                    {
                        for (int p = 0; p < proj.TrailParticles.Length; p++)
                            if (proj.TrailParticles[p] != null)
                                proj.TrailParticles[p].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                    TriggerImpactVfx(proj);
                }
            }
            else
            {
                proj.PostImpactAge += dt;
                if (proj.PostImpactAge >= 1.25f)
                {
                    Destroy(proj.Root);
                    m_Projectiles.RemoveAt(i);
                }
            }
        }
    }

    private void TriggerImpactVfx(ActiveProjectile proj)
    {
        Quaternion normalRot = Quaternion.LookRotation(proj.HitNormal, Vector3.up);

        switch (proj.TargetAtFire)
        {
            case TargetMode.ExposedGhost:
                m_GhostHitPunch = 1f;
                if (proj.SpawnCross && vfxGhostHitSacredCross != null)
                    SpawnOneShotVfx(vfxGhostHitSacredCross, proj.EndPos + proj.HitNormal * 0.08f, Quaternion.identity, 3.2f);
                if (proj.SpawnImpactFlash && vfxGhostHitImpactFlash != null)
                    SpawnOneShotVfx(vfxGhostHitImpactFlash, proj.EndPos + proj.HitNormal * 0.05f, Quaternion.identity, 1.8f);
                if (proj.SpawnFloorSeal && vfxGhostHitFloorSeal != null)
                    SpawnOneShotVfx(vfxGhostHitFloorSeal, new Vector3(proj.EndPos.x, 0.025f, proj.EndPos.z + 0.18f), Quaternion.identity, 3.2f);
                break;

            case TargetMode.CloakedGhost:
                if (vfxCloakDeflect != null)
                    SpawnOneShotVfx(vfxCloakDeflect, proj.EndPos + proj.HitNormal * 0.04f, normalRot, 2.2f);
                break;

            case TargetMode.Wall:
                if (vfxWallImpactHolyBurst != null)
                    SpawnOneShotVfx(vfxWallImpactHolyBurst, proj.EndPos + proj.HitNormal * 0.02f, normalRot, 2.0f);
                if (vfxWallImpactRuneScorch != null)
                    SpawnOneShotVfx(vfxWallImpactRuneScorch, proj.EndPos + proj.HitNormal * 0.015f, normalRot, 5.2f);
                break;
        }
    }

    private void SpawnOneShotVfx(GameObject prefab, Vector3 pos, Quaternion rot, float lifetime)
    {
        if (prefab == null) return;
        GameObject inst = Instantiate(prefab, pos, rot);
        m_TrackedVfx.Add(new TrackedVfx { Instance = inst, RemainingLifetime = lifetime });
    }

    private void UpdateTrackedVfx()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = m_TrackedVfx.Count - 1; i >= 0; i--)
        {
            TrackedVfx item = m_TrackedVfx[i];
            if (item.Instance == null) { m_TrackedVfx.RemoveAt(i); continue; }
            item.RemainingLifetime -= dt;
            if (item.RemainingLifetime <= 0f)
            {
                Destroy(item.Instance);
                m_TrackedVfx.RemoveAt(i);
            }
        }
    }

    private void ClearActiveVfx()
    {
        for (int i = 0; i < m_Projectiles.Count; i++)
            if (m_Projectiles[i].Root != null) Destroy(m_Projectiles[i].Root);
        m_Projectiles.Clear();

        for (int i = 0; i < m_TrackedVfx.Count; i++)
            if (m_TrackedVfx[i].Instance != null) Destroy(m_TrackedVfx[i].Instance);
        m_TrackedVfx.Clear();
    }

    private void UpdateRecoilAndTargetPulse()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        m_PrimaryRecoil = Mathf.MoveTowards(m_PrimaryRecoil, 0f, dt * 7.5f);
        m_GhostHitPunch = Mathf.MoveTowards(m_GhostHitPunch, 0f, dt * 5.0f);

        if (primaryRecoilHolder != null)
        {
            float kick = m_PrimaryRecoil * m_PrimaryRecoil;
            primaryRecoilHolder.localPosition = m_PrimaryRestPos + new Vector3(0f, kick * 0.006f, -kick * 0.026f);
            primaryRecoilHolder.localRotation = Quaternion.Euler(-kick * 8.5f, 0f, 0f);
        }

        float ghostScale = 1f + Mathf.Sin(m_GhostHitPunch * Mathf.PI) * 0.08f;
        if (primaryGhostTarget != null) primaryGhostTarget.transform.localScale = Vector3.one * ghostScale;
    }
}
