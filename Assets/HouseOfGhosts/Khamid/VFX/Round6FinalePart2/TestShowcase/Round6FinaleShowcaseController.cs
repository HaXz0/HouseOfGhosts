using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Standalone Round 6 Finale Part 2 VFX Studio Controller inside
/// Assets/HouseOfGhosts/Khamid/VFX/Round6FinalePart2/TestShowcase/.
/// Lets you test the complete 5-stage Boss Banishment VFX, every solo phase (P1-P5), the Molten Crater Wall Miss,
/// the Invisible Ghost Crimson Veil Tear, and the Crimson Special Magazine pickup/barrel auras with orbit camera & slow-mo!
/// </summary>
[DisallowMultipleComponent]
public class Round6FinaleShowcaseController : MonoBehaviour
{
    public enum ShowcaseTargetMode
    {
        BossFinaleFull = 0,
        WallCraterMiss = 1,
        CloakedGhostTear = 2
    }

    public enum CameraPreset
    {
        Stage34 = 0,
        Front = 1,
        Side = 2,
        CloseGhost = 3,
        WallCloseUp = 4,
        PistolAndMag = 5
    }

    private sealed class FlyingSpecialRound
    {
        public GameObject Root;
        public Vector3 StartPos;
        public Vector3 EndPos;
        public Vector3 HitNormal;
        public float Travel;
        public float Distance;
        public float Speed;
        public ShowcaseTargetMode Mode;
    }

    private sealed class TrackedOneShot
    {
        public GameObject Instance;
        public float Remaining;
    }

    [Header("UI Toolkit HUD")]
    [SerializeField] private UIDocument hudDocument;

    [Header("Studio Rig References")]
    [SerializeField] private Camera showcaseCamera;
    [SerializeField] private Transform pistolPivot;
    [SerializeField] private Transform pistolMuzzlePoint;
    [SerializeField] private Transform ghostStageAnchor;
    [SerializeField] private GhostTarget showcaseGhostTarget;
    [SerializeField] private GameObject showcaseWallRoot;
    [SerializeField] private Transform wallImpactPoint;
    [SerializeField] private Transform specialMagPreviewAnchor;

    [Header("Round 6 Finale Sequence & Impact Prefabs")]
    [SerializeField] private Round6FinaleSequence finaleSequence;
    [SerializeField] private GameObject vfxMuzzleSolarCross;
    [SerializeField] private GameObject vfxBulletTrailRibbon;
    [SerializeField] private GameObject vfxWallMoltenCraterScorch;
    [SerializeField] private GameObject vfxWallFieryDebrisBurst;
    [SerializeField] private GameObject vfxCloakCrimsonVeilTear;
    [SerializeField] private GameObject vfxSpecialBarrelAura;
    [SerializeField] private GameObject vfxSpecialMagIdleGlow;
    [SerializeField] private GameObject vfxSpecialMagPickupBurst;

    private ShowcaseTargetMode m_TargetMode = ShowcaseTargetMode.BossFinaleFull;
    private CameraPreset m_CameraPreset = CameraPreset.Stage34;
    private float m_TimeScale = 1.0f;
    private bool m_IsPaused = false;
    private bool m_StepOneFrame = false;
    private bool m_HideHud = false;
    private bool m_ShowBarrelAura = true;
    private bool m_ShowPickupGlow = true;
    private float m_ElapsedSimTime = 0f;
    private int m_PointerHoverDepth = 0;
    private Vector3 m_InitialGhostScale = new Vector3(0.62f, 0.92f, 0.62f);

    // Smooth Orbit Camera
    private Vector3 m_OrbitTarget = new Vector3(0f, 1.25f, 3.6f);
    private Vector3 m_DesiredTarget = new Vector3(0f, 1.25f, 3.6f);
    private float m_OrbitYaw = -34f;
    private float m_DesiredYaw = -34f;
    private float m_OrbitPitch = 14f;
    private float m_DesiredPitch = 14f;
    private float m_OrbitDistance = 5.4f;
    private float m_DesiredDistance = 5.4f;

    private readonly List<FlyingSpecialRound> m_FlyingRounds = new List<FlyingSpecialRound>(4);
    private readonly List<TrackedOneShot> m_TrackedVfx = new List<TrackedOneShot>(16);
    private GameObject m_BarrelAuraInst;
    private GameObject m_PickupGlowInst;

    // UI Elements
    private VisualElement m_HudRoot;
    private VisualElement m_RecDot;
    private Label m_LblTimecode;
    private Label m_LblStatusCam;
    private Label m_LblStatusSpd;
    private Label m_LblStatusPhase;
    private Button m_BtnShowHud;
    private Button m_BtnTgtBoss;
    private Button m_BtnTgtWall;
    private Button m_BtnTgtCloak;
    private Button m_BtnAuxAura;
    private Button m_BtnAuxPickup;
    private Button[] m_CamButtons;
    private Button[] m_SpdButtons;
    private Button m_BtnPause;

    private void Start()
    {
        if (showcaseCamera == null)
            showcaseCamera = Camera.main;

        if (showcaseGhostTarget != null)
            m_InitialGhostScale = showcaseGhostTarget.transform.localScale;

        BindHud();
        ApplyCameraPreset(CameraPreset.Stage34, instant: true);
        SyncTargetVisuals();
        SyncAuxiliaryEffects();
        UpdatePhaseLabel("READY");

        if (finaleSequence != null)
        {
            finaleSequence.onPhase1CrossImpact.AddListener(() => UpdatePhaseLabel("PHASE 1: CROSS"));
            finaleSequence.onPhase2RingsSpawned.AddListener(() => UpdatePhaseLabel("PHASE 2: RINGS"));
            finaleSequence.onPhase3CageLocked.AddListener(() => UpdatePhaseLabel("PHASE 3: CAGE"));
            finaleSequence.onPhase4CrushAndScreamStarted.AddListener(() => UpdatePhaseLabel("PHASE 4: CRUSH"));
            finaleSequence.onPhase5HolyExplosion.AddListener(() => UpdatePhaseLabel("PHASE 5: POEF!"));
            finaleSequence.onPhase5BlackHoleCollapse.AddListener(() => UpdatePhaseLabel("PHASE 5: BOEM!"));
            finaleSequence.onFinaleComplete.AddListener(() => UpdatePhaseLabel("VANISHED"));
        }
    }

    private void OnDestroy()
    {
        Time.timeScale = 1.0f;
    }

    private void Update()
    {
        HandleKeyboardShortcuts();
        HandleOrbitCamera();

        if (m_IsPaused && !m_StepOneFrame)
        {
            Time.timeScale = 0f;
        }
        else if (m_StepOneFrame)
        {
            Time.timeScale = 1f;
            m_StepOneFrame = false;
        }
        else
        {
            Time.timeScale = m_TimeScale;
        }

        float dt = Time.deltaTime;
        m_ElapsedSimTime += dt;
        UpdateTimecode();
        UpdateFlyingRounds(dt);
        UpdateTrackedVfx(dt);
    }

    private void BindHud()
    {
        if (hudDocument == null)
            return;

        VisualElement root = hudDocument.rootVisualElement;
        if (root == null)
            return;

        m_HudRoot = root.Q<VisualElement>("hud-root");
        m_RecDot = root.Q<VisualElement>("rec-dot");
        m_LblTimecode = root.Q<Label>("lbl-timecode");
        m_LblStatusCam = root.Q<Label>("lbl-status-cam");
        m_LblStatusSpd = root.Q<Label>("lbl-status-spd");
        m_LblStatusPhase = root.Q<Label>("lbl-status-phase");
        m_BtnShowHud = root.Q<Button>("btn-show-hud");

        // Register pointer hover blockers on interactive panels so orbiting never conflicts with UI clicks
        foreach (string panelName in new[] { "title-panel", "status-panel", "left-panel", "bottom-bar" })
        {
            VisualElement panel = root.Q<VisualElement>(panelName);
            if (panel != null)
            {
                panel.RegisterCallback<PointerEnterEvent>(_ => m_PointerHoverDepth++);
                panel.RegisterCallback<PointerLeaveEvent>(_ => m_PointerHoverDepth = Mathf.Max(0, m_PointerHoverDepth - 1));
            }
        }

        root.Q<Button>("btn-fire-shot")?.RegisterCallback<ClickEvent>(_ => FireSpecialShot());
        root.Q<Button>("btn-stop-finale")?.RegisterCallback<ClickEvent>(_ => ResetStage());
        root.Q<Button>("btn-hide-hud")?.RegisterCallback<ClickEvent>(_ => ToggleHud(true));
        m_BtnShowHud?.RegisterCallback<ClickEvent>(_ => ToggleHud(false));

        m_BtnTgtBoss = root.Q<Button>("btn-tgt-boss");
        m_BtnTgtWall = root.Q<Button>("btn-tgt-wall");
        m_BtnTgtCloak = root.Q<Button>("btn-tgt-cloak");
        m_BtnTgtBoss?.RegisterCallback<ClickEvent>(_ => SetTargetMode(ShowcaseTargetMode.BossFinaleFull));
        m_BtnTgtWall?.RegisterCallback<ClickEvent>(_ => SetTargetMode(ShowcaseTargetMode.WallCraterMiss));
        m_BtnTgtCloak?.RegisterCallback<ClickEvent>(_ => SetTargetMode(ShowcaseTargetMode.CloakedGhostTear));

        root.Q<Button>("btn-phase-1")?.RegisterCallback<ClickEvent>(_ => PreviewSoloPhase(1));
        root.Q<Button>("btn-phase-2")?.RegisterCallback<ClickEvent>(_ => PreviewSoloPhase(2));
        root.Q<Button>("btn-phase-3")?.RegisterCallback<ClickEvent>(_ => PreviewSoloPhase(3));
        root.Q<Button>("btn-phase-4")?.RegisterCallback<ClickEvent>(_ => PreviewSoloPhase(4));
        root.Q<Button>("btn-phase-5")?.RegisterCallback<ClickEvent>(_ => PreviewSoloPhase(5));

        m_BtnAuxAura = root.Q<Button>("btn-aux-aura");
        m_BtnAuxPickup = root.Q<Button>("btn-aux-pickup");
        m_BtnAuxAura?.RegisterCallback<ClickEvent>(_ => { m_ShowBarrelAura = !m_ShowBarrelAura; SyncAuxiliaryEffects(); });
        m_BtnAuxPickup?.RegisterCallback<ClickEvent>(_ => { m_ShowPickupGlow = !m_ShowPickupGlow; SyncAuxiliaryEffects(); });
        root.Q<Button>("btn-aux-burst")?.RegisterCallback<ClickEvent>(_ => TriggerSpecialPickupBurst());

        m_CamButtons = new[]
        {
            root.Q<Button>("btn-cam-1"),
            root.Q<Button>("btn-cam-2"),
            root.Q<Button>("btn-cam-3"),
            root.Q<Button>("btn-cam-4"),
            root.Q<Button>("btn-cam-5"),
            root.Q<Button>("btn-cam-6")
        };
        for (int i = 0; i < m_CamButtons.Length; i++)
        {
            int idx = i;
            m_CamButtons[i]?.RegisterCallback<ClickEvent>(_ => ApplyCameraPreset((CameraPreset)idx, instant: false));
        }

        float[] speeds = { 1.0f, 0.5f, 0.25f, 0.1f };
        m_SpdButtons = new[]
        {
            root.Q<Button>("btn-spd-100"),
            root.Q<Button>("btn-spd-050"),
            root.Q<Button>("btn-spd-025"),
            root.Q<Button>("btn-spd-010")
        };
        for (int i = 0; i < m_SpdButtons.Length; i++)
        {
            float spd = speeds[i];
            int idx = i;
            m_SpdButtons[i]?.RegisterCallback<ClickEvent>(_ => SetSpeed(spd, idx));
        }

        m_BtnPause = root.Q<Button>("btn-pause");
        m_BtnPause?.RegisterCallback<ClickEvent>(_ => TogglePause());
        root.Q<Button>("btn-step")?.RegisterCallback<ClickEvent>(_ => { m_IsPaused = true; m_StepOneFrame = true; RefreshPauseButton(); });
        root.Q<Button>("btn-clear")?.RegisterCallback<ClickEvent>(_ => ResetStage());
    }

    private void HandleKeyboardShortcuts()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.spaceKey.wasPressedThisFrame) FireSpecialShot();
        if (Keyboard.current.pKey.wasPressedThisFrame) TogglePause();
        if (Keyboard.current.periodKey.wasPressedThisFrame) { m_IsPaused = true; m_StepOneFrame = true; RefreshPauseButton(); }
        if (Keyboard.current.hKey.wasPressedThisFrame) ToggleHud(!m_HideHud);
        if (Keyboard.current.rKey.wasPressedThisFrame) ApplyCameraPreset(m_CameraPreset, instant: false);

        if (Keyboard.current.digit1Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.Stage34, false);
        if (Keyboard.current.digit2Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.Front, false);
        if (Keyboard.current.digit3Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.Side, false);
        if (Keyboard.current.digit4Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.CloseGhost, false);
        if (Keyboard.current.digit5Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.WallCloseUp, false);
        if (Keyboard.current.digit6Key.wasPressedThisFrame) ApplyCameraPreset(CameraPreset.PistolAndMag, false);
    }

    private void HandleOrbitCamera()
    {
        if (showcaseCamera == null)
            return;

        if (Mouse.current != null && m_PointerHoverDepth <= 0)
        {
            if (Mouse.current.rightButton.isPressed)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                m_DesiredYaw += delta.x * 0.28f;
                m_DesiredPitch = Mathf.Clamp(m_DesiredPitch - delta.y * 0.24f, -18f, 70f);
            }

            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                m_DesiredDistance = Mathf.Clamp(m_DesiredDistance - scroll * 0.0025f, 1.0f, 11.0f);
            }
        }

        float unscaledDt = Time.unscaledDeltaTime;
        float lerpT = Mathf.Clamp01(unscaledDt * 10f);
        m_OrbitTarget = Vector3.Lerp(m_OrbitTarget, m_DesiredTarget, lerpT);
        m_OrbitYaw = Mathf.LerpAngle(m_OrbitYaw, m_DesiredYaw, lerpT);
        m_OrbitPitch = Mathf.Lerp(m_OrbitPitch, m_DesiredPitch, lerpT);
        m_OrbitDistance = Mathf.Lerp(m_OrbitDistance, m_DesiredDistance, lerpT);

        Quaternion rot = Quaternion.Euler(m_OrbitPitch, m_OrbitYaw, 0f);
        showcaseCamera.transform.position = m_OrbitTarget + rot * (Vector3.back * m_OrbitDistance);
        showcaseCamera.transform.LookAt(m_OrbitTarget);
    }

    public void SetTargetMode(ShowcaseTargetMode mode)
    {
        m_TargetMode = mode;
        m_BtnTgtBoss?.EnableInClassList("is-active", mode == ShowcaseTargetMode.BossFinaleFull);
        m_BtnTgtWall?.EnableInClassList("is-active", mode == ShowcaseTargetMode.WallCraterMiss);
        m_BtnTgtCloak?.EnableInClassList("is-active", mode == ShowcaseTargetMode.CloakedGhostTear);

        SyncTargetVisuals();

        if (mode == ShowcaseTargetMode.WallCraterMiss)
            ApplyCameraPreset(CameraPreset.WallCloseUp, false);
        else
            ApplyCameraPreset(CameraPreset.Stage34, false);
    }

    private void SyncTargetVisuals()
    {
        bool showWall = m_TargetMode == ShowcaseTargetMode.WallCraterMiss;
        if (showcaseWallRoot != null)
        {
            showcaseWallRoot.SetActive(showWall);
        }

        if (showcaseGhostTarget != null)
        {
            showcaseGhostTarget.gameObject.SetActive(!showWall);
            if (!showWall)
            {
                if (m_TargetMode == ShowcaseTargetMode.CloakedGhostTear)
                {
                    // Ghostly faint cloaked silhouette so you see the invisible ghost clearly in the studio!
                    showcaseGhostTarget.SetFinaleVisualOverride(0.20f, 0f, new Color(0.58f, 0.22f, 1f, 1f), Color.white, new Color(0.18f, 0.06f, 0.35f, 1f), false);
                }
                else
                {
                    showcaseGhostTarget.SetFinaleVisualOverride(0.92f, 0f, new Color(1f, 0.14f, 0.12f, 1f), Color.white, new Color(0.22f, 0.02f, 0.02f, 1f), false);
                }
            }
        }
    }

    public void FireSpecialShot()
    {
        if (m_IsPaused)
        {
            m_IsPaused = false;
            RefreshPauseButton();
        }

        Vector3 startPos = pistolMuzzlePoint != null ? pistolMuzzlePoint.position : new Vector3(0f, 1.15f, 0f);
        Vector3 endPos;
        Vector3 hitNormal = Vector3.back;

        if (m_TargetMode == ShowcaseTargetMode.WallCraterMiss && wallImpactPoint != null)
        {
            endPos = wallImpactPoint.position + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(-0.14f, 0.18f), 0f);
            hitNormal = -wallImpactPoint.forward;
        }
        else
        {
            Vector3 anchor = ghostStageAnchor != null ? ghostStageAnchor.position : new Vector3(0f, 0f, 3.8f);
            endPos = anchor + Vector3.up * 1.05f;
        }

        if (vfxMuzzleSolarCross != null)
        {
            SpawnTrackedOneShot(vfxMuzzleSolarCross, startPos, Quaternion.LookRotation((endPos - startPos).normalized), 1.0f);
        }

        GameObject projRoot = new GameObject("SpecialFinalBullet_Projectile");
        projRoot.transform.position = startPos;
        projRoot.transform.rotation = Quaternion.LookRotation((endPos - startPos).normalized);

        if (vfxBulletTrailRibbon != null)
        {
            GameObject trail = Instantiate(vfxBulletTrailRibbon, projRoot.transform, false);
            trail.transform.localPosition = Vector3.zero;
        }

        m_FlyingRounds.Add(new FlyingSpecialRound
        {
            Root = projRoot,
            StartPos = startPos,
            EndPos = endPos,
            HitNormal = hitNormal,
            Travel = 0f,
            Distance = Mathf.Max(0.2f, Vector3.Distance(startPos, endPos)),
            Speed = 16.5f,
            Mode = m_TargetMode
        });
    }

    private void UpdateFlyingRounds(float dt)
    {
        for (int i = m_FlyingRounds.Count - 1; i >= 0; i--)
        {
            FlyingSpecialRound r = m_FlyingRounds[i];
            r.Travel += r.Speed * dt;
            float t = Mathf.Clamp01(r.Travel / r.Distance);

            if (r.Root != null)
            {
                r.Root.transform.position = Vector3.Lerp(r.StartPos, r.EndPos, t);
            }

            if (t >= 1f)
            {
                OnSpecialRoundImpacted(r);
                if (r.Root != null)
                {
                    Destroy(r.Root, 0.65f);
                }
                m_FlyingRounds.RemoveAt(i);
            }
        }
    }

    private void OnSpecialRoundImpacted(FlyingSpecialRound round)
    {
        Quaternion surfaceRot = Quaternion.LookRotation(round.HitNormal.sqrMagnitude > 0.001f ? round.HitNormal.normalized : Vector3.back);

        switch (round.Mode)
        {
            case ShowcaseTargetMode.BossFinaleFull:
                if (finaleSequence != null && ghostStageAnchor != null)
                {
                    finaleSequence.PlayFinale(showcaseGhostTarget, null, ghostStageAnchor.position, showcaseCamera != null ? showcaseCamera.transform : null, () =>
                    {
                        SyncTargetVisuals();
                        UpdatePhaseLabel("READY");
                    });
                }
                break;

            case ShowcaseTargetMode.WallCraterMiss:
                UpdatePhaseLabel("WALL CRATER!");
                if (vfxWallMoltenCraterScorch != null)
                {
                    SpawnTrackedOneShot(vfxWallMoltenCraterScorch, round.EndPos + round.HitNormal * 0.02f, surfaceRot, 5.2f);
                }
                if (vfxWallFieryDebrisBurst != null)
                {
                    SpawnTrackedOneShot(vfxWallFieryDebrisBurst, round.EndPos + round.HitNormal * 0.03f, surfaceRot, 2.5f);
                }
                break;

            case ShowcaseTargetMode.CloakedGhostTear:
                UpdatePhaseLabel("VEIL TEAR!");
                if (vfxCloakCrimsonVeilTear != null)
                {
                    SpawnTrackedOneShot(vfxCloakCrimsonVeilTear, round.EndPos, surfaceRot, 2.2f);
                }
                break;
        }
    }

    public void PreviewSoloPhase(int phase)
    {
        if (m_IsPaused)
        {
            m_IsPaused = false;
            RefreshPauseButton();
        }

        SetTargetMode(ShowcaseTargetMode.BossFinaleFull);
        if (finaleSequence != null && ghostStageAnchor != null)
        {
            UpdatePhaseLabel($"SOLO PHASE {phase}");
            finaleSequence.PlaySoloPhasePreview(phase, showcaseGhostTarget, ghostStageAnchor.position, showcaseCamera != null ? showcaseCamera.transform : null, () =>
            {
                SyncTargetVisuals();
                UpdatePhaseLabel("READY");
            });
        }
    }

    public void ResetStage()
    {
        if (finaleSequence != null)
        {
            finaleSequence.StopAndCleanupImmediate();
        }

        for (int i = m_TrackedVfx.Count - 1; i >= 0; i--)
        {
            if (m_TrackedVfx[i].Instance != null)
                Destroy(m_TrackedVfx[i].Instance);
        }
        m_TrackedVfx.Clear();

        for (int i = m_FlyingRounds.Count - 1; i >= 0; i--)
        {
            if (m_FlyingRounds[i].Root != null)
                Destroy(m_FlyingRounds[i].Root);
        }
        m_FlyingRounds.Clear();

        if (showcaseGhostTarget != null && ghostStageAnchor != null)
        {
            showcaseGhostTarget.transform.position = ghostStageAnchor.position + Vector3.up * 0.95f;
            showcaseGhostTarget.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            showcaseGhostTarget.transform.localScale = m_InitialGhostScale;
        }

        SyncTargetVisuals();
        UpdatePhaseLabel("READY");
    }

    private void SyncAuxiliaryEffects()
    {
        m_BtnAuxAura?.EnableInClassList("is-active", m_ShowBarrelAura);
        m_BtnAuxPickup?.EnableInClassList("is-active", m_ShowPickupGlow);

        if (m_ShowBarrelAura && m_BarrelAuraInst == null && vfxSpecialBarrelAura != null && pistolMuzzlePoint != null)
        {
            m_BarrelAuraInst = Instantiate(vfxSpecialBarrelAura, pistolMuzzlePoint, false);
        }
        if (m_BarrelAuraInst != null)
        {
            m_BarrelAuraInst.SetActive(m_ShowBarrelAura);
        }

        if (m_ShowPickupGlow && m_PickupGlowInst == null && vfxSpecialMagIdleGlow != null && specialMagPreviewAnchor != null)
        {
            m_PickupGlowInst = Instantiate(vfxSpecialMagIdleGlow, specialMagPreviewAnchor, false);
        }
        if (m_PickupGlowInst != null)
        {
            m_PickupGlowInst.SetActive(m_ShowPickupGlow);
        }
    }

    private void TriggerSpecialPickupBurst()
    {
        if (vfxSpecialMagPickupBurst != null && specialMagPreviewAnchor != null)
        {
            SpawnTrackedOneShot(vfxSpecialMagPickupBurst, specialMagPreviewAnchor.position + Vector3.up * 0.08f, Quaternion.identity, 1.5f);
        }
    }

    private void SpawnTrackedOneShot(GameObject prefab, Vector3 pos, Quaternion rot, float life)
    {
        GameObject inst = Instantiate(prefab, pos, rot);
        m_TrackedVfx.Add(new TrackedOneShot { Instance = inst, Remaining = life });
    }

    private void UpdateTrackedVfx(float dt)
    {
        for (int i = m_TrackedVfx.Count - 1; i >= 0; i--)
        {
            m_TrackedVfx[i].Remaining -= dt;
            if (m_TrackedVfx[i].Remaining <= 0f)
            {
                if (m_TrackedVfx[i].Instance != null)
                    Destroy(m_TrackedVfx[i].Instance);
                m_TrackedVfx.RemoveAt(i);
            }
        }
    }

    private void ApplyCameraPreset(CameraPreset preset, bool instant)
    {
        m_CameraPreset = preset;
        string label = "3/4 Stage";

        switch (preset)
        {
            case CameraPreset.Stage34:
                m_DesiredTarget = new Vector3(0f, 1.25f, 3.6f);
                m_DesiredYaw = -34f; m_DesiredPitch = 14f; m_DesiredDistance = 5.4f;
                label = "3/4 Stage";
                break;
            case CameraPreset.Front:
                m_DesiredTarget = new Vector3(0f, 1.28f, 3.8f);
                m_DesiredYaw = 0f; m_DesiredPitch = 9f; m_DesiredDistance = 4.6f;
                label = "Front View";
                break;
            case CameraPreset.Side:
                m_DesiredTarget = new Vector3(0f, 1.20f, 2.4f);
                m_DesiredYaw = -90f; m_DesiredPitch = 10f; m_DesiredDistance = 5.6f;
                label = "Side View";
                break;
            case CameraPreset.CloseGhost:
                m_DesiredTarget = new Vector3(0f, 1.32f, 3.8f);
                m_DesiredYaw = -18f; m_DesiredPitch = 8f; m_DesiredDistance = 2.75f;
                label = "Close Ghost";
                break;
            case CameraPreset.WallCloseUp:
                m_DesiredTarget = wallImpactPoint != null ? wallImpactPoint.position : new Vector3(0f, 1.25f, 4.4f);
                m_DesiredYaw = -12f; m_DesiredPitch = 6f; m_DesiredDistance = 2.15f;
                label = "Wall Crater";
                break;
            case CameraPreset.PistolAndMag:
                m_DesiredTarget = new Vector3(0.42f, 0.95f, 0.25f);
                m_DesiredYaw = -42f; m_DesiredPitch = 16f; m_DesiredDistance = 1.65f;
                label = "Pistol & Mag";
                break;
        }

        if (instant)
        {
            m_OrbitTarget = m_DesiredTarget;
            m_OrbitYaw = m_DesiredYaw;
            m_OrbitPitch = m_DesiredPitch;
            m_OrbitDistance = m_DesiredDistance;
        }

        if (m_LblStatusCam != null) m_LblStatusCam.text = label;
        if (m_CamButtons != null)
        {
            for (int i = 0; i < m_CamButtons.Length; i++)
                m_CamButtons[i]?.EnableInClassList("is-active", i == (int)preset);
        }
    }

    private void SetSpeed(float spd, int btnIndex)
    {
        m_TimeScale = spd;
        m_IsPaused = false;
        RefreshPauseButton();
        if (m_LblStatusSpd != null) m_LblStatusSpd.text = $"{spd:0.00}x";
        if (m_SpdButtons != null)
        {
            for (int i = 0; i < m_SpdButtons.Length; i++)
                m_SpdButtons[i]?.EnableInClassList("is-active", i == btnIndex);
        }
    }

    private void TogglePause()
    {
        m_IsPaused = !m_IsPaused;
        RefreshPauseButton();
    }

    private void RefreshPauseButton()
    {
        m_BtnPause?.EnableInClassList("is-active", m_IsPaused);
    }

    private void ToggleHud(bool hide)
    {
        m_HideHud = hide;
        m_HudRoot?.EnableInClassList("is-hidden", hide);
        m_BtnShowHud?.EnableInClassList("is-hidden", !hide);
    }

    private void UpdatePhaseLabel(string text)
    {
        if (m_LblStatusPhase != null)
            m_LblStatusPhase.text = text;
    }

    private void UpdateTimecode()
    {
        if (m_LblTimecode != null)
        {
            int mins = Mathf.FloorToInt(m_ElapsedSimTime / 60f);
            int secs = Mathf.FloorToInt(m_ElapsedSimTime % 60f);
            int frames = Mathf.FloorToInt((m_ElapsedSimTime * 60f) % 60f);
            m_LblTimecode.text = $"{mins:00}:{secs:00}:{frames:00}";
        }
        if (m_RecDot != null)
        {
            float blink = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f));
            m_RecDot.style.opacity = blink;
        }
    }
}
