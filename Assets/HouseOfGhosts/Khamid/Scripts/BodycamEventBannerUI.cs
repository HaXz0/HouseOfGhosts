using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Sleek, VR-comfortable lazy-follow world-space bodycam confirmation strip.
/// Remains completely hidden (0 draw calls) during normal exploration and briefly fades in
/// at lower-peripheral distance (1.35 m) on key milestones:
/// - Ghost Capture (e.g. CAPTURE CONFIRMED [ 02 / 06 ])
/// - 3rd Capture Attic Unlock (ATTIC HATCH UNLOCKED — PROCEED UPSTAIRS)
/// - Round 6 Final Confrontation (FLASHLIGHT OFFLINE — FIND THE CRIMSON SPECIAL MAGAZINE)
/// </summary>
[DisallowMultipleComponent]
public sealed class BodycamEventBannerUI : MonoBehaviour
{
    public enum BannerTone
    {
        NormalCapture = 0,
        AtticUnlocked = 1,
        Round6Final = 2,
        VictoryComplete = 3
    }

    private struct BannerRequest
    {
        public string BadgeText;
        public string TitleText;
        public string SubtitleText;
        public BannerTone Tone;
        public float HoldDuration;
    }

    [Header("Language")]
    [SerializeField] private BodycamWristHUD.HudLanguage language = BodycamWristHUD.HudLanguage.English;

    [Header("VR World-Space Placement (Never Glued 1:1 to Face)")]
    [Tooltip("Forward distance from the player's eyes in meters.")]
    [Range(0.8f, 2.2f)]
    [SerializeField] private float worldDistance = 1.35f;

    [Tooltip("Vertical offset relative to eye height (negative keeps center crosshair completely clear).")]
    [Range(-0.45f, 0.25f)]
    [SerializeField] private float eyeHeightOffset = -0.18f;

    [Tooltip("Horizontal yaw deadzone (degrees) before the banner gently glides to stay readable.")]
    [Range(10f, 55f)]
    [SerializeField] private float lazyYawDeadzoneDegrees = 22f;

    [Tooltip("Smooth world-space follow speed when outside the yaw deadzone.")]
    [SerializeField] private float followSharpness = 4.2f;

    [Header("Timing")]
    [SerializeField] private float fadeInSeconds = 0.26f;
    [SerializeField] private float standardHoldSeconds = 3.5f;
    [SerializeField] private float milestoneHoldSeconds = 4.5f;
    [SerializeField] private float fadeOutSeconds = 0.45f;

    [Header("Palette")]
    [SerializeField] private Color ivoryTextColor = new Color(0.910f, 0.875f, 0.804f, 1f);
    [SerializeField] private Color antiqueGoldColor = new Color(0.773f, 0.651f, 0.459f, 1f);
    [SerializeField] private Color spectralCyanColor = new Color(0.353f, 0.878f, 0.902f, 1f);
    [SerializeField] private Color criticalCrimsonColor = new Color(0.902f, 0.180f, 0.239f, 1f);
    [SerializeField] private Color mutedSubtitleColor = new Color(0.70f, 0.68f, 0.64f, 1f);

    [Header("UI References (Auto-Wired by Builder)")]
    [SerializeField] private Canvas bannerCanvas;
    [SerializeField] private CanvasGroup bannerCanvasGroup;
    [SerializeField] private Image backdropImage;
    [SerializeField] private Image[] cornerBrackets = new Image[4];
    [SerializeField] private Image sealOuterImage;
    [SerializeField] private Image sealCoreImage;
    [SerializeField] private TMP_Text badgeCountText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private Image subtitleIcon;

    [Header("Gameplay References (Auto-Found If Empty)")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private Round6FinaleManager round6Manager;

    [Header("Editor Play Mode Testing")]
    [Tooltip("Press J for Capture Banner preview, K for Attic Unlock Banner preview in Play Mode.")]
    [SerializeField] private bool enableKeyboardPreviewHotkeys = true;

    private readonly Queue<BannerRequest> m_Queue = new Queue<BannerRequest>(4);
    private Material m_BackdropMatInstance;
    private bool m_IsShowing = false;
    private float m_StateTimer = 0f;
    private BannerRequest m_ActiveRequest;
    private float m_CurrentYaw = 0f;
    private Vector3 m_TargetWorldPos;
    private bool m_HasInitializedPose = false;
    private bool m_Subscribed = false;
    private int m_LastNotifiedCaptureCount = -1;
    private bool m_AtticBannerShown = false;
    private bool m_Round6BannerShown = false;

    private static readonly int s_AlertStrengthId = Shader.PropertyToID("_AlertStrength");
    private static readonly int s_GlitchStrengthId = Shader.PropertyToID("_GlitchStrength");

    private void Awake()
    {
        if (backdropImage != null && backdropImage.material != null)
        {
            m_BackdropMatInstance = new Material(backdropImage.material) { name = "BodycamBannerGlass_Runtime" };
            backdropImage.material = m_BackdropMatInstance;
        }

        HideImmediate();
    }

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void Start()
    {
        ResolveReferences();
        TrySubscribe();

        // Sync initial capture count without firing a banner on Frame 0
        if (roundManager != null)
        {
            m_LastNotifiedCaptureCount = roundManager.CapturesCompleted;
            m_AtticBannerShown = roundManager.IsAtticUnlocked;
        }

        if (round6Manager != null)
        {
            m_Round6BannerShown = round6Manager.IsRound6Active;
        }

        HideImmediate();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void OnDestroy()
    {
        if (m_BackdropMatInstance != null) Destroy(m_BackdropMatInstance);
    }

    private void Update()
    {
        if (enableKeyboardPreviewHotkeys && Keyboard.current != null)
        {
            if (Keyboard.current.jKey.wasPressedThisFrame)
                PreviewCaptureBanner();
            if (Keyboard.current.kKey.wasPressedThisFrame)
                PreviewAtticUnlockBanner();
        }

        if (!m_Subscribed && (RoundManager.Instance != null || Round6FinaleManager.Instance != null))
        {
            ResolveReferences();
            TrySubscribe();
        }

        if (!m_IsShowing)
        {
            if (m_Queue.Count > 0)
            {
                BeginNextBanner(m_Queue.Dequeue());
            }
            return;
        }

        float dt = Time.deltaTime;
        m_StateTimer += dt;

        float totalDuration = fadeInSeconds + m_ActiveRequest.HoldDuration + fadeOutSeconds;
        float alpha;
        if (m_StateTimer < fadeInSeconds)
        {
            alpha = Mathf.SmoothStep(0f, 1f, m_StateTimer / Mathf.Max(0.01f, fadeInSeconds));
        }
        else if (m_StateTimer < fadeInSeconds + m_ActiveRequest.HoldDuration)
        {
            alpha = 1f;
        }
        else if (m_StateTimer < totalDuration)
        {
            float outT = (m_StateTimer - fadeInSeconds - m_ActiveRequest.HoldDuration) / Mathf.Max(0.01f, fadeOutSeconds);
            alpha = 1f - Mathf.SmoothStep(0f, 1f, outT);
        }
        else
        {
            m_IsShowing = false;
            if (m_Queue.Count > 0)
            {
                BeginNextBanner(m_Queue.Dequeue());
            }
            else
            {
                HideImmediate();
            }
            return;
        }

        if (bannerCanvasGroup != null)
        {
            bannerCanvasGroup.alpha = alpha;
        }

        UpdateLazyWorldPose(dt);
    }

    /// <summary>
    /// Enqueues a world-space bodycam confirmation banner.
    /// </summary>
    public void ShowBanner(string badgeText, string title, string subtitle, BannerTone tone, float holdSeconds = -1f)
    {
        BannerRequest req = new BannerRequest
        {
            BadgeText = badgeText,
            TitleText = title,
            SubtitleText = subtitle,
            Tone = tone,
            HoldDuration = holdSeconds > 0f ? holdSeconds : (tone == BannerTone.NormalCapture ? standardHoldSeconds : milestoneHoldSeconds)
        };

        m_Queue.Enqueue(req);
    }

    /// <summary>
    /// Applies a banner layout immediately at 100% opacity (used by Editor verification previews).
    /// </summary>
    public void ApplyPreviewBannerImmediate(string badgeText, string title, string subtitle, BannerTone tone)
    {
        BannerRequest req = new BannerRequest
        {
            BadgeText = badgeText,
            TitleText = title,
            SubtitleText = subtitle,
            Tone = tone,
            HoldDuration = milestoneHoldSeconds
        };

        ApplyVisualsForRequest(req);
        if (bannerCanvas != null) bannerCanvas.enabled = true;
        if (bannerCanvasGroup != null) bannerCanvasGroup.alpha = 1f;
    }

    [ContextMenu("Preview Capture Banner (02 / 06)")]
    public void PreviewCaptureBanner()
    {
        ShowBanner("02 / 06",
            language == BodycamWristHUD.HudLanguage.Dutch ? "SPOOK GEVANGEN  [ 02 / 06 ]" : "CAPTURE CONFIRMED  [ 02 / 06 ]",
            language == BodycamWristHUD.HudLanguage.Dutch ? "VOLGENDE RONDE START BINNENKORT" : "ENTITY DISPERSED — PREPARE FOR NEXT ROUND",
            BannerTone.NormalCapture);
    }

    [ContextMenu("Preview Attic Unlock Banner (03 / 06)")]
    public void PreviewAtticUnlockBanner()
    {
        ShowBanner("03 / 06",
            language == BodycamWristHUD.HudLanguage.Dutch ? "SPOOK GEVANGEN  [ 03 / 06 ]" : "CAPTURE CONFIRMED  [ 03 / 06 ]",
            language == BodycamWristHUD.HudLanguage.Dutch ? "ZOLDERLUIK GEOPEND — GA NAAR BOVEN" : "ATTIC HATCH UNLOCKED — PROCEED UPSTAIRS",
            BannerTone.AtticUnlocked);
    }

    [ContextMenu("Preview Round 6 Banner")]
    public void PreviewRound6Banner()
    {
        ShowBanner("06 / 06",
            language == BodycamWristHUD.HudLanguage.Dutch ? "LAATSTE RONDE  [ 06 / 06 ]" : "FINAL ROUND  [ 06 / 06 ]",
            language == BodycamWristHUD.HudLanguage.Dutch ? "ZAKLAMP DEFECT — VIND HET SPECIALE MAGAZIJN" : "FLASHLIGHT OFFLINE — FIND THE CRIMSON SPECIAL MAGAZINE",
            BannerTone.Round6Final);
    }

    private void ResolveReferences()
    {
        if (playerCamera == null)
        {
            XROrigin origin = GetComponentInParent<XROrigin>();
            if (origin != null && origin.Camera != null)
                playerCamera = origin.Camera;
            else if (Camera.main != null)
                playerCamera = Camera.main;
        }

        if (roundManager == null)
            roundManager = RoundManager.Instance != null ? RoundManager.Instance : FindFirstObjectByType<RoundManager>();

        if (round6Manager == null)
            round6Manager = Round6FinaleManager.Instance != null ? Round6FinaleManager.Instance : FindFirstObjectByType<Round6FinaleManager>();
    }

    private void TrySubscribe()
    {
        if (m_Subscribed)
            return;

        if (roundManager != null)
        {
            roundManager.onCaptureCountChanged.AddListener(HandleCaptureCountChanged);
            roundManager.onAtticUnlocked.AddListener(HandleAtticUnlocked);
        }

        if (round6Manager != null)
        {
            round6Manager.onRound6Started.AddListener(HandleRound6Started);
        }

        m_Subscribed = roundManager != null || round6Manager != null;
    }

    private void Unsubscribe()
    {
        if (!m_Subscribed)
            return;

        if (roundManager != null)
        {
            roundManager.onCaptureCountChanged.RemoveListener(HandleCaptureCountChanged);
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
        if (captures <= 0 || captures == m_LastNotifiedCaptureCount)
            return;

        m_LastNotifiedCaptureCount = captures;
        string badge = $"{captures:00} / {total:00}";

        if (captures >= total)
        {
            ShowBanner(badge,
                language == BodycamWristHUD.HudLanguage.Dutch ? $"UITDRIJVING VOLTOOID  [ {badge} ]" : $"EXORCISM COMPLETE  [ {badge} ]",
                language == BodycamWristHUD.HudLanguage.Dutch ? "HET SPOOK IS VERBANNEN" : "ENTITY PERMANENTLY BANISHED",
                BannerTone.VictoryComplete, 3.8f);
            return;
        }

        if (captures == 3 && !m_AtticBannerShown)
        {
            m_AtticBannerShown = true;
            ShowBanner(badge,
                language == BodycamWristHUD.HudLanguage.Dutch ? $"SPOOK GEVANGEN  [ {badge} ]" : $"CAPTURE CONFIRMED  [ {badge} ]",
                language == BodycamWristHUD.HudLanguage.Dutch ? "ZOLDERLUIK GEOPEND — GA NAAR BOVEN" : "ATTIC HATCH UNLOCKED — PROCEED UPSTAIRS",
                BannerTone.AtticUnlocked, milestoneHoldSeconds);
            return;
        }

        ShowBanner(badge,
            language == BodycamWristHUD.HudLanguage.Dutch ? $"SPOOK GEVANGEN  [ {badge} ]" : $"CAPTURE CONFIRMED  [ {badge} ]",
            language == BodycamWristHUD.HudLanguage.Dutch ? "VOLGENDE RONDE START BINNENKORT" : "ENTITY DISPERSED — PREPARE FOR NEXT ROUND",
            BannerTone.NormalCapture, standardHoldSeconds);
    }

    private void HandleAtticUnlocked()
    {
        if (m_AtticBannerShown)
            return;

        m_AtticBannerShown = true;
        int captures = roundManager != null ? roundManager.CapturesCompleted : 3;
        int total = roundManager != null ? roundManager.TotalRounds : 6;
        string badge = $"{captures:00} / {total:00}";

        ShowBanner(badge,
            language == BodycamWristHUD.HudLanguage.Dutch ? $"ZOLDER ONTGRENDELD   [ {badge} ]" : $"ATTIC UNLOCKED   [ {badge} ]",
            language == BodycamWristHUD.HudLanguage.Dutch ? "ZOLDERLUIK GEOPEND — GA NAAR BOVEN" : "ATTIC HATCH UNLOCKED — PROCEED UPSTAIRS",
            BannerTone.AtticUnlocked, milestoneHoldSeconds);
    }

    private void HandleRound6Started()
    {
        if (m_Round6BannerShown)
            return;

        m_Round6BannerShown = true;
        ShowBanner("06 / 06",
            language == BodycamWristHUD.HudLanguage.Dutch ? "LAATSTE RONDE   [ 06 / 06 ]" : "FINAL ROUND   [ 06 / 06 ]",
            language == BodycamWristHUD.HudLanguage.Dutch ? "ZAKLAMP DEFECT — VIND HET SPECIALE MAGAZIJN" : "FLASHLIGHT OFFLINE — FIND THE CRIMSON SPECIAL MAGAZINE",
            BannerTone.Round6Final, milestoneHoldSeconds + 0.3f);
    }

    private void BeginNextBanner(BannerRequest req)
    {
        m_ActiveRequest = req;
        m_IsShowing = true;
        m_StateTimer = 0f;
        m_HasInitializedPose = false;

        ApplyVisualsForRequest(req);

        if (bannerCanvas != null) bannerCanvas.enabled = true;
        if (bannerCanvasGroup != null) bannerCanvasGroup.alpha = 0f;

        SnapWorldPoseToPlayer();
    }

    private void ApplyVisualsForRequest(BannerRequest req)
    {
        Color accent;
        Color subColor;
        float alertStrength;
        float glitchStrength;

        switch (req.Tone)
        {
            case BannerTone.Round6Final:
                accent = criticalCrimsonColor;
                subColor = criticalCrimsonColor;
                alertStrength = 0.92f;
                glitchStrength = 0.32f;
                break;
            case BannerTone.AtticUnlocked:
                accent = antiqueGoldColor;
                subColor = antiqueGoldColor;
                alertStrength = 0.0f;
                glitchStrength = 0.0f;
                break;
            case BannerTone.VictoryComplete:
                accent = spectralCyanColor;
                subColor = antiqueGoldColor;
                alertStrength = 0.0f;
                glitchStrength = 0.0f;
                break;
            default:
                accent = spectralCyanColor;
                subColor = mutedSubtitleColor;
                alertStrength = 0.0f;
                glitchStrength = 0.0f;
                break;
        }

        if (badgeCountText != null)
        {
            badgeCountText.text = req.BadgeText;
            badgeCountText.color = ivoryTextColor;
        }

        if (titleText != null)
        {
            titleText.text = req.TitleText;
            titleText.color = req.Tone == BannerTone.Round6Final ? criticalCrimsonColor : ivoryTextColor;
        }

        if (subtitleText != null)
        {
            subtitleText.text = req.SubtitleText;
            subtitleText.color = subColor;
        }

        if (subtitleIcon != null)
        {
            subtitleIcon.gameObject.SetActive(req.Tone == BannerTone.AtticUnlocked || req.Tone == BannerTone.Round6Final);
            subtitleIcon.color = accent;
        }

        if (sealOuterImage != null)
            sealOuterImage.color = accent;

        if (sealCoreImage != null)
            sealCoreImage.color = new Color(accent.r, accent.g, accent.b, 0.22f);

        if (cornerBrackets != null)
        {
            Color bracketCol = req.Tone == BannerTone.Round6Final ? criticalCrimsonColor : antiqueGoldColor;
            for (int i = 0; i < cornerBrackets.Length; i++)
            {
                if (cornerBrackets[i] != null)
                    cornerBrackets[i].color = bracketCol;
            }
        }

        if (m_BackdropMatInstance != null)
        {
            m_BackdropMatInstance.SetFloat(s_AlertStrengthId, alertStrength);
            m_BackdropMatInstance.SetFloat(s_GlitchStrengthId, glitchStrength);
        }
    }

    private void SnapWorldPoseToPlayer()
    {
        if (playerCamera == null)
            ResolveReferences();
        if (playerCamera == null)
            return;

        Vector3 flatFwd = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
        if (flatFwd.sqrMagnitude < 0.001f)
            flatFwd = Vector3.forward;
        flatFwd.Normalize();

        m_CurrentYaw = Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg;
        Quaternion yawRot = Quaternion.Euler(0f, m_CurrentYaw, 0f);
        m_TargetWorldPos = playerCamera.transform.position + yawRot * new Vector3(0f, eyeHeightOffset, worldDistance);

        transform.position = m_TargetWorldPos;
        transform.rotation = Quaternion.LookRotation(transform.position - playerCamera.transform.position, Vector3.up);
        m_HasInitializedPose = true;
    }

    private void UpdateLazyWorldPose(float dt)
    {
        if (playerCamera == null)
            return;

        if (!m_HasInitializedPose)
        {
            SnapWorldPoseToPlayer();
            return;
        }

        Vector3 flatFwd = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
        if (flatFwd.sqrMagnitude > 0.001f)
        {
            flatFwd.Normalize();
            float headYaw = Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg;
            float deltaYaw = Mathf.DeltaAngle(m_CurrentYaw, headYaw);

            if (Mathf.Abs(deltaYaw) > lazyYawDeadzoneDegrees)
            {
                float targetYaw = headYaw - Mathf.Sign(deltaYaw) * lazyYawDeadzoneDegrees;
                float blend = 1f - Mathf.Exp(-followSharpness * dt);
                m_CurrentYaw = Mathf.LerpAngle(m_CurrentYaw, targetYaw, blend);
            }
        }

        Quaternion yawRot = Quaternion.Euler(0f, m_CurrentYaw, 0f);
        m_TargetWorldPos = playerCamera.transform.position + yawRot * new Vector3(0f, eyeHeightOffset, worldDistance);

        float posBlend = 1f - Mathf.Exp(-followSharpness * dt);
        transform.position = Vector3.Lerp(transform.position, m_TargetWorldPos, posBlend);

        Vector3 lookDir = transform.position - playerCamera.transform.position;
        if (lookDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetLook = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetLook, posBlend);
        }
    }

    private void HideImmediate()
    {
        m_IsShowing = false;
        if (bannerCanvasGroup != null) bannerCanvasGroup.alpha = 0f;
        if (bannerCanvas != null) bannerCanvas.enabled = false;
    }
}
