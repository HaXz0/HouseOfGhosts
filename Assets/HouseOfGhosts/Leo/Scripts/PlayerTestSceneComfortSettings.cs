using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

public class PlayerTestSceneComfortSettings : MonoBehaviour
{
    [SerializeField] GameObject m_VignettePrefab;
    [SerializeField] Vector3 m_ControllerTopLocalAxis = Vector3.up;
    [SerializeField, Range(0f, 1f)] float m_ControllerSideThreshold = 0.65f;
    [SerializeField, Range(0f, 1f)] float m_GazeThreshold = 0.75f;
    [SerializeField, Min(0f)] float m_HideGracePeriod = 0.25f;
    [SerializeField] Vector3 m_WristMenuOffset = new Vector3(0f, 0.12f, 0.03f);

    static readonly Color k_PanelColor = new Color(0.055f, 0.052f, 0.047f, 0.97f);
    static readonly Color k_ControlColor = new Color(0.16f, 0.15f, 0.13f, 1f);
    static readonly Color k_SelectedColor = new Color(0.43f, 0.34f, 0.21f, 1f);
    static readonly Color k_TextColor = new Color(0.89f, 0.84f, 0.74f, 1f);
    static readonly Color k_AccentColor = new Color(0.72f, 0.58f, 0.36f, 1f);

    PlayerComfortRig m_Rig;
    ComfortSettings m_Settings;
    Camera m_PlayerCamera;
    Transform m_LeftWrist;
    ArmsVRController m_Arms;
    CanvasGroup m_CanvasGroup;
    RectTransform m_CanvasRect;
    RectTransform m_MenuContent;
    GameObject m_MainPage;
    GameObject m_ArmPage;
    GameObject m_WristPosePage;
    GameObject m_CalibrationStatusObject;
    Text m_CalibrationStatusText;
    GameObject m_CalibrationProgressObject;
    RectTransform m_CalibrationProgressFill;
    Text m_HeightReadout;
    Text m_HeightHintLabel;
    Slider m_HeightSlider;
    readonly Slider[] m_WristPoseSliders = new Slider[6];
    readonly Text[] m_WristPoseLabels = new Text[6];
    Coroutine m_CalibrationRoutine;
    Coroutine m_HideCalibrationStatusRoutine;
    Button m_TeleportButton;
    Button m_SmoothMoveButton;
    Button m_SnapTurnButton;
    Button m_SmoothTurnButton;
    Button m_VignetteButton;
    Slider m_MoveSpeedSlider;
    Slider m_SnapAngleSlider;
    Slider m_TurnSpeedSlider;
    Slider m_VignetteStrengthSlider;
    Text m_MoveSpeedLabel;
    Text m_SnapAngleLabel;
    Text m_TurnSpeedLabel;
    Text m_VignetteStrengthLabel;
    Coroutine m_SaveRoutine;

    bool m_MenuVisible;
    bool m_IsCalibrating;
    bool m_LocomotionLocked;
    WristCardHover m_Hover;
    bool m_HideTimerStarted;
    float m_HideTimer;

    void Start()
    {
        var xrOrigin = FindFirstObjectByType<XROrigin>();
        if (xrOrigin == null)
        {
            Debug.LogError("PlayerTestSceneComfortSettings requires an XR Origin in the scene.", this);
            enabled = false;
            return;
        }

        m_PlayerCamera = xrOrigin.Camera != null ? xrOrigin.Camera : Camera.main;
        m_LeftWrist = FindChildByName(xrOrigin.transform, "Left Controller");
        m_Arms = xrOrigin.GetComponentInChildren<ArmsVRController>(true);
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
        {
            BindHandModel(xrOrigin.transform, "Left Controller", "VR_Hand_Blue_Left");
            BindHandModel(xrOrigin.transform, "Right Controller", "VR_Hand_Blue_Right");
        }
        HidePokeVisuals(xrOrigin.transform, "Left Controller");
        HidePokeVisuals(xrOrigin.transform, "Right Controller");
        m_Rig = PlayerComfortRig.FindInScene();
        m_Settings = m_Rig.LoadSettings();
        ApplySettings();
        ApplyTeleportVisualStyle();
        m_Rig.CreateVignette(m_VignettePrefab, m_PlayerCamera != null ? m_PlayerCamera.transform : null, m_Settings);

        if (m_PlayerCamera == null || m_LeftWrist == null)
        {
            Debug.LogError("The XR Origin needs a Main Camera and a child named 'Left Controller' for the wrist settings menu.", this);
            enabled = false;
            return;
        }

        EnsureXRUIInputModule();
        CreateWristMenu();

        // Stay in sync with the pause menu (it edits its own ComfortSettings instance) and hide while paused.
        ComfortSettings.Changed += OnComfortSettingsChangedElsewhere;
        HouseOfGhosts.Menu.GamePause.Paused += OnGamePaused;
    }

    void OnComfortSettingsChangedElsewhere(ComfortSettings changed)
    {
        if (changed == m_Settings || m_Settings == null)
            return;

        m_Settings.CopyFrom(changed);
        ApplySettings();
        if (m_MoveSpeedSlider != null) m_MoveSpeedSlider.SetValueWithoutNotify(m_Settings.MoveSpeed);
        if (m_SnapAngleSlider != null) m_SnapAngleSlider.SetValueWithoutNotify(m_Settings.SnapAngle);
        if (m_TurnSpeedSlider != null) m_TurnSpeedSlider.SetValueWithoutNotify(m_Settings.TurnSpeed);
        if (m_VignetteStrengthSlider != null) m_VignetteStrengthSlider.SetValueWithoutNotify(m_Settings.VignetteStrength);
        UpdateValueLabels();
    }

    void OnGamePaused()
    {
        CancelCalibration();
        SetMenuVisible(false);
    }

    void Update()
    {
        // The pause menu owns the controllers while the game is paused.
        if (HouseOfGhosts.Menu.GamePause.IsPaused)
            return;

        UpdateLocomotionLock();

        if (m_IsCalibrating && m_CalibrationStatusObject != null && m_PlayerCamera != null)
            PlaceCalibrationStatusInFrontOfPlayer();

        if (m_CanvasRect == null || m_LeftWrist == null || m_PlayerCamera == null)
            return;

        var menuPosition = m_LeftWrist.TransformPoint(m_WristMenuOffset);
        m_CanvasRect.position = menuPosition;
        var directionFromCamera = menuPosition - m_PlayerCamera.transform.position;
        if (directionFromCamera.sqrMagnitude > 0.0001f)
            m_CanvasRect.rotation = Quaternion.LookRotation(directionFromCamera, m_PlayerCamera.transform.up);

        var controllerTop = m_LeftWrist.TransformDirection(m_ControllerTopLocalAxis.normalized);
        var controllerFacesRight = Vector3.Dot(controllerTop, m_PlayerCamera.transform.right) >= m_ControllerSideThreshold;
        var gazeDirection = (menuPosition - m_PlayerCamera.transform.position).normalized;
        var isLookingAtWrist = Vector3.Dot(m_PlayerCamera.transform.forward, gazeDirection) >= m_GazeThreshold;

        if (controllerFacesRight && isLookingAtWrist)
        {
            m_HideTimerStarted = false;
            SetMenuVisible(true);
        }
        else if (m_MenuVisible)
        {
            if (!m_HideTimerStarted)
            {
                m_HideTimerStarted = true;
                m_HideTimer = Time.unscaledTime;
            }
            else if (Time.unscaledTime - m_HideTimer >= m_HideGracePeriod)
            {
                SetMenuVisible(false);
            }
        }
    }

    void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            CancelCalibration();
            SaveSettingsNow();
        }
    }

    void OnApplicationQuit()
    {
        SaveSettingsNow();
    }

    void OnDisable()
    {
        if (m_CalibrationRoutine != null)
            StopCoroutine(m_CalibrationRoutine);
        if (m_HideCalibrationStatusRoutine != null)
            StopCoroutine(m_HideCalibrationStatusRoutine);
        m_CalibrationRoutine = null;
        m_HideCalibrationStatusRoutine = null;
        m_IsCalibrating = false;
        if (m_CalibrationStatusObject != null)
            m_CalibrationStatusObject.SetActive(false);
        if (m_CanvasGroup != null)
        {
            m_CanvasGroup.alpha = 0f;
            m_CanvasGroup.interactable = false;
            m_CanvasGroup.blocksRaycasts = false;
        }
        m_MenuVisible = false;
        m_Hover?.Clear();
        ReleaseLocomotionLock();
    }

    void OnDestroy()
    {
        ComfortSettings.Changed -= OnComfortSettingsChangedElsewhere;
        HouseOfGhosts.Menu.GamePause.Paused -= OnGamePaused;
        if (m_CalibrationStatusObject != null)
            Destroy(m_CalibrationStatusObject);

        ReleaseLocomotionLock();
    }

    void ApplySettings()
    {
        m_Rig.Apply(m_Settings);
        UpdateControlStates();
    }

    void ApplyTeleportVisualStyle()
    {
        var lineVisuals = FindObjectsByType<XRInteractorLineVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var lineVisual in lineVisuals)
        {
            var rayInteractor = lineVisual.GetComponent<XRRayInteractor>();
            if (rayInteractor == null || !rayInteractor.gameObject.name.Contains("Teleport"))
                continue;

            lineVisual.validColorGradient = CreateGradient(new Color(0.76f, 0.67f, 0.48f, 0.82f));
            lineVisual.invalidColorGradient = CreateGradient(new Color(0.58f, 0.30f, 0.25f, 0.82f));
            lineVisual.blockedColorGradient = CreateGradient(new Color(0.67f, 0.48f, 0.29f, 0.9f));
        }
    }

    void EnsureXRUIInputModule()
    {
        var eventSystem = FindFirstObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            var eventSystemObject = new GameObject("XR UI Event System", typeof(EventSystem));
            eventSystem = eventSystemObject.GetComponent<EventSystem>();
        }

        if (eventSystem.GetComponent<XRUIInputModule>() != null)
            return;

        foreach (var inputModule in eventSystem.GetComponents<BaseInputModule>())
            inputModule.enabled = false;

        eventSystem.gameObject.AddComponent<XRUIInputModule>();
    }

    void CreateWristMenu()
    {
        var canvasObject = new GameObject("Wrist Settings Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster), typeof(CanvasGroup));
        canvasObject.transform.SetParent(m_LeftWrist, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = m_PlayerCamera;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 20;

        m_CanvasRect = canvasObject.GetComponent<RectTransform>();
        m_CanvasRect.sizeDelta = new Vector2(480f, 660f);
        m_CanvasRect.localScale = Vector3.one * 0.0005f;
        m_CanvasGroup = canvasObject.GetComponent<CanvasGroup>();
        m_CanvasGroup.alpha = 0f;
        m_CanvasGroup.interactable = false;
        m_CanvasGroup.blocksRaycasts = false;

        var canvasScaler = canvasObject.GetComponent<CanvasScaler>();
        canvasScaler.dynamicPixelsPerUnit = 10f;

        var panel = CreateImage("Panel", m_CanvasRect, Vector2.zero, new Vector2(480f, 660f), k_PanelColor);
        // The panel catches the pointer so the card knows when someone is actually using it (see UpdateLocomotionLock).
        panel.raycastTarget = true;
        m_Hover = canvasObject.AddComponent<WristCardHover>();
        m_MainPage = CreateMenuPage("Movement Settings");
        m_MenuContent = m_MainPage.GetComponent<RectTransform>();
        var pause = HouseOfGhosts.Menu.PauseMenuController.Instance;
        if (pause != null)
        {
            // Everything else (audio, accessibility, wrist pose, first-time setup) lives in the shared settings menu.
            CreateText("Title", "QUICK SETTINGS", new Vector2(-12f, 305f), new Vector2(170f, 44f), 22, TextAnchor.MiddleCenter, FontStyle.Bold);
            CreateButton("Open All Settings", "ALL", new Vector2(-175f, 305f), new Vector2(90f, 40f), OpenSharedSettings);
        }
        else
        {
            CreateText("Title", "QUICK SETTINGS", new Vector2(-72f, 305f), new Vector2(285f, 44f), 25, TextAnchor.MiddleCenter, FontStyle.Bold);
        }
        CreateButton("Open Height Settings", "CALIBRATE", new Vector2(158f, 305f), new Vector2(174f, 40f), () => SetArmPage(true));
        CreateText("Movement Label", "MOVEMENT", new Vector2(-190f, 255f), new Vector2(400f, 28f), 19, TextAnchor.MiddleLeft, FontStyle.Bold);
        m_TeleportButton = CreateButton("Teleport", "TELEPORT", new Vector2(-108f, 215f), new Vector2(208f, 44f), () => SetMovementMode(false));
        m_SmoothMoveButton = CreateButton("Smooth Move", "WALK", new Vector2(108f, 215f), new Vector2(208f, 44f), () => SetMovementMode(true));
        CreateText("Turning Label", "TURNING", new Vector2(-190f, 155f), new Vector2(400f, 28f), 19, TextAnchor.MiddleLeft, FontStyle.Bold);
        m_SnapTurnButton = CreateButton("Snap Turn", "SNAP", new Vector2(-108f, 115f), new Vector2(208f, 44f), () => SetTurnMode(false));
        m_SmoothTurnButton = CreateButton("Smooth Turn", "SMOOTH", new Vector2(108f, 115f), new Vector2(208f, 44f), () => SetTurnMode(true));

        m_MoveSpeedLabel = CreateText("Move Speed Label", "WALK SPEED", new Vector2(0f, 52f), new Vector2(400f, 28f), 18, TextAnchor.MiddleLeft, FontStyle.Normal);
        m_MoveSpeedSlider = CreateSlider("Move Speed", new Vector2(0f, 20f), 0.5f, 3.5f, m_Settings.MoveSpeed, value =>
        {
            m_Settings.MoveSpeed = value;
            ApplySettings();
            ScheduleSave();
            UpdateValueLabels();
        });

        m_SnapAngleLabel = CreateText("Snap Angle Label", "SNAP ANGLE", new Vector2(0f, -35f), new Vector2(400f, 28f), 18, TextAnchor.MiddleLeft, FontStyle.Normal);
        m_SnapAngleSlider = CreateSlider("Snap Angle", new Vector2(0f, -67f), 15f, 90f, m_Settings.SnapAngle, value =>
        {
            m_Settings.SnapAngle = value;
            ApplySettings();
            ScheduleSave();
            UpdateValueLabels();
        });

        m_TurnSpeedLabel = CreateText("Turn Speed Label", "SMOOTH TURN SPEED", new Vector2(0f, -122f), new Vector2(400f, 28f), 18, TextAnchor.MiddleLeft, FontStyle.Normal);
        m_TurnSpeedSlider = CreateSlider("Turn Speed", new Vector2(0f, -154f), 20f, 120f, m_Settings.TurnSpeed, value =>
        {
            m_Settings.TurnSpeed = value;
            ApplySettings();
            ScheduleSave();
            UpdateValueLabels();
        });

        m_VignetteButton = CreateButton("Vignette", "VIGNETTE: ON", new Vector2(0f, -210f), new Vector2(420f, 42f), ToggleVignette);
        m_VignetteStrengthLabel = CreateText("Vignette Strength Label", "VIGNETTE STRENGTH", new Vector2(0f, -258f), new Vector2(400f, 28f), 18, TextAnchor.MiddleLeft, FontStyle.Normal);
        m_VignetteStrengthSlider = CreateSlider("Vignette Strength", new Vector2(0f, -290f), 0f, 0.8f, m_Settings.VignetteStrength, value =>
        {
            m_Settings.VignetteStrength = value;
            ApplySettings();
            ScheduleSave();
            UpdateValueLabels();
        });

        m_ArmPage = CreateMenuPage("Height Calibration");
        m_MenuContent = m_ArmPage.GetComponent<RectTransform>();
        CreateText("Height Title", "CALIBRATION", new Vector2(-38f, 305f), new Vector2(320f, 44f), 25, TextAnchor.MiddleCenter, FontStyle.Bold);
        CreateButton("Back to Settings", "BACK", new Vector2(-175f, 305f), new Vector2(90f, 40f), () => SetArmPage(false));
        CreateButton("Open Wrist Pose", "WRIST POSE", new Vector2(150f, 305f), new Vector2(130f, 40f), () => SetWristPosePage(true));
        CreateText("Height Caption", "YOUR HEIGHT", new Vector2(0f, 250f), new Vector2(400f, 28f), 18, TextAnchor.MiddleCenter, FontStyle.Normal);
        m_HeightReadout = CreateText("Height Readout", "--", new Vector2(0f, 200f), new Vector2(400f, 70f), 58, TextAnchor.MiddleCenter, FontStyle.Bold);
        m_HeightReadout.color = k_AccentColor;
        var heightStart = m_Arms != null ? m_Arms.PlayerHeight : ArmsVRController.DefaultHeight;
        CreateText("Height Slider Label", "FINE-TUNE", new Vector2(0f, 140f), new Vector2(400f, 26f), 17, TextAnchor.MiddleLeft, FontStyle.Normal);
        m_HeightSlider = CreateSlider("Player Height", new Vector2(0f, 110f), ArmsVRController.MinimumHeight * 100f, ArmsVRController.MaximumHeight * 100f, heightStart * 100f, SetPlayerHeightCentimeters);
        m_HeightSlider.wholeNumbers = true;
        m_HeightHintLabel = CreateText("Calibration Hint", "Stand up straight, look ahead,\nthen press CALIBRATE", new Vector2(0f, 55f), new Vector2(420f, 50f), 17, TextAnchor.MiddleCenter, FontStyle.Italic);
        var calibrateButton = CreateButton("Calibrate Height", "CALIBRATE", new Vector2(0f, -25f), new Vector2(360f, 48f), StartArmCalibration);
        var resetButton = CreateButton("Reset Height", "RESET", new Vector2(0f, -90f), new Vector2(360f, 48f), ResetArmCalibration);
        CreateButton("Cancel Calibration", "CANCEL CALIBRATION", new Vector2(0f, -155f), new Vector2(360f, 48f), CancelCalibration);
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
        {
            calibrateButton.interactable = false;
            resetButton.interactable = false;
            m_HeightSlider.interactable = false;
        }
        RefreshHeightControls();
        CreateWristPosePage();
        SetArmPage(false);

        UpdateControlStates();
        UpdateValueLabels();
        SetMenuVisible(false);
    }

    void OpenSharedSettings()
    {
        var pause = HouseOfGhosts.Menu.PauseMenuController.Instance;
        if (pause == null)
            return;
        SetMenuVisible(false);
        pause.OpenSettings();
    }

    void SetMovementMode(bool smooth)
    {
        m_Settings.SmoothMovement = smooth;
        ApplySettings();
        ScheduleSave();
    }

    void SetTurnMode(bool smooth)
    {
        m_Settings.SmoothTurning = smooth;
        ApplySettings();
        ScheduleSave();
    }

    void ToggleVignette()
    {
        m_Settings.VignetteEnabled = !m_Settings.VignetteEnabled;
        ApplySettings();
        ScheduleSave();
        UpdateControlStates();
    }

    GameObject CreateMenuPage(string pageName)
    {
        var page = new GameObject(pageName, typeof(RectTransform));
        page.transform.SetParent(m_CanvasRect, false);
        SetRect(page.GetComponent<RectTransform>(), Vector2.zero, m_CanvasRect.sizeDelta);
        return page;
    }

    void SetArmPage(bool showArms)
    {
        m_MainPage.SetActive(!showArms);
        m_ArmPage.SetActive(showArms);
        if (m_WristPosePage != null)
            m_WristPosePage.SetActive(false);
    }

    void SetWristPosePage(bool showWristPose)
    {
        m_ArmPage.SetActive(!showWristPose);
        m_WristPosePage.SetActive(showWristPose);
        if (showWristPose)
            RefreshWristPoseControls();
    }

    void SetPlayerHeightCentimeters(float centimeters)
    {
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
            return;

        m_Arms.SetPlayerHeight(centimeters / 100f);
        RefreshHeightControls();
        ScheduleSave();
    }

    void ResetArmCalibration()
    {
        CancelCalibration();
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
            return;

        m_Arms.ResetPlayerHeight();
        m_Arms.SetWristRotationOffsets(Vector3.zero, Vector3.zero);
        RefreshWristPoseControls();
        RefreshHeightControls();
        ScheduleSave();
    }

    void RefreshHeightControls()
    {
        var available = m_Arms != null && m_Arms.isActiveAndEnabled;
        if (m_HeightReadout != null)
            m_HeightReadout.text = available ? ArmCalibration.FormatHeight(m_Arms.PlayerHeight) : "--";
        if (m_HeightSlider != null && available)
            m_HeightSlider.SetValueWithoutNotify(m_Arms.PlayerHeight * 100f);
        if (m_HeightHintLabel != null && !available)
            m_HeightHintLabel.text = "ARMS UNAVAILABLE";
    }

    void CreateWristPosePage()
    {
        m_WristPosePage = CreateMenuPage("Wrist Pose Adjustment");
        m_MenuContent = m_WristPosePage.GetComponent<RectTransform>();
        CreateText("Wrist Pose Title", "WRIST POSE", new Vector2(0f, 305f), new Vector2(360f, 42f), 25, TextAnchor.MiddleCenter, FontStyle.Bold);
        CreateButton("Back to Arm Calibration", "BACK", new Vector2(-175f, 305f), new Vector2(90f, 40f), () => SetWristPosePage(false));
        CreateText("Left Wrist Heading", "LEFT WRIST", new Vector2(0f, 250f), new Vector2(400f, 28f), 19, TextAnchor.MiddleLeft, FontStyle.Bold);
        var axisNames = new[] { "PITCH", "YAW", "ROLL" };
        var savedLeftRotation = m_Arms != null ? m_Arms.LeftWristRotationOffset : Vector3.zero;
        var savedRightRotation = m_Arms != null ? m_Arms.RightWristRotationOffset : Vector3.zero;
        var wristValues = new[] { savedLeftRotation.x, savedLeftRotation.y, savedLeftRotation.z, savedRightRotation.x, savedRightRotation.y, savedRightRotation.z };
        var rows = new[] { 220f, 165f, 110f, -5f, -60f, -115f };
        for (var index = 0; index < 6; index++)
        {
            if (index == 3)
                CreateText("Right Wrist Heading", "RIGHT WRIST", new Vector2(0f, 40f), new Vector2(400f, 28f), 19, TextAnchor.MiddleLeft, FontStyle.Bold);
            var side = index < 3 ? "LEFT" : "RIGHT";
            var axis = axisNames[index % 3];
            var row = rows[index];
            m_WristPoseLabels[index] = CreateText(side + " " + axis + " Label", side + " " + axis, new Vector2(0f, row), new Vector2(400f, 24f), 16, TextAnchor.MiddleLeft, FontStyle.Normal);
            var capturedIndex = index;
            m_WristPoseSliders[index] = CreateSlider(side + " " + axis, new Vector2(0f, row - 25f), -90f, 90f, wristValues[index], value => SetWristPoseValue(capturedIndex, value));
        }
        var resetButton = CreateButton("Reset Wrist Pose", "RESET WRIST POSE", new Vector2(0f, -230f), new Vector2(360f, 44f), () => SetWristRotations(Vector3.zero, Vector3.zero));
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
        {
            resetButton.interactable = false;
            foreach (var slider in m_WristPoseSliders)
                slider.interactable = false;
        }
        RefreshWristPoseControls();
    }

    void SetWristPoseValue(int index, float value)
    {
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
            return;

        var left = m_Arms.LeftWristRotationOffset;
        var right = m_Arms.RightWristRotationOffset;
        var angles = index < 3 ? left : right;
        var axis = index % 3;
        if (axis == 0) angles.x = value;
        else if (axis == 1) angles.y = value;
        else angles.z = value;
        if (index < 3) left = angles;
        else right = angles;
        SetWristRotations(left, right);
    }

    void SetWristRotations(Vector3 left, Vector3 right)
    {
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
            return;

        m_Arms.SetWristRotationOffsets(left, right);
        RefreshWristPoseControls();
        ScheduleSave();
    }

    void RefreshWristPoseControls()
    {
        if (m_Arms == null || !m_Arms.isActiveAndEnabled)
            return;

        var values = new[]
        {
            m_Arms.LeftWristRotationOffset.x, m_Arms.LeftWristRotationOffset.y, m_Arms.LeftWristRotationOffset.z,
            m_Arms.RightWristRotationOffset.x, m_Arms.RightWristRotationOffset.y, m_Arms.RightWristRotationOffset.z,
        };
        for (var index = 0; index < values.Length; index++)
        {
            if (m_WristPoseSliders[index] != null)
                m_WristPoseSliders[index].SetValueWithoutNotify(values[index]);
            if (m_WristPoseLabels[index] != null)
                m_WristPoseLabels[index].text = $"{(index < 3 ? "LEFT" : "RIGHT")} {(index % 3 == 0 ? "PITCH" : index % 3 == 1 ? "YAW" : "ROLL")}   {values[index]:0} deg";
        }
    }

    void StartArmCalibration()
    {
        if (m_IsCalibrating || m_Arms == null || !m_Arms.isActiveAndEnabled)
            return;

        if (m_HideCalibrationStatusRoutine != null)
        {
            StopCoroutine(m_HideCalibrationStatusRoutine);
            m_HideCalibrationStatusRoutine = null;
        }
        m_IsCalibrating = true;
        if (!m_MenuVisible)
            SuppressLocomotionProviders();
        ShowCalibrationStatus();
        m_CalibrationRoutine = StartCoroutine(CalibrateArms());
    }

    IEnumerator CalibrateArms()
    {
        return ArmCalibration.Run(m_Arms, SetCalibrationStatus, OnArmCalibrationApplied, FinishCalibration);
    }

    void OnArmCalibrationApplied()
    {
        RefreshHeightControls();
        ScheduleSave();
    }

    void CancelCalibration()
    {
        if (!m_IsCalibrating)
            return;

        if (m_CalibrationRoutine != null)
            StopCoroutine(m_CalibrationRoutine);
        FinishCalibration("CALIBRATION CANCELLED");
    }

    void FinishCalibration(string message)
    {
        m_IsCalibrating = false;
        m_CalibrationRoutine = null;
        SetCalibrationStatus(message, ArmCalibration.NoProgress);
        if (!m_MenuVisible)
            RestoreLocomotionProviders();
        m_HideCalibrationStatusRoutine = StartCoroutine(HideCalibrationStatus());
    }

    IEnumerator HideCalibrationStatus()
    {
        yield return new WaitForSecondsRealtime(3f);
        if (m_CalibrationStatusObject != null)
            m_CalibrationStatusObject.SetActive(false);
        m_HideCalibrationStatusRoutine = null;
    }

    void ShowCalibrationStatus()
    {
        if (m_CalibrationStatusObject == null)
        {
            m_CalibrationStatusObject = new GameObject("Arm Calibration Status", typeof(RectTransform), typeof(Canvas));
            var statusRect = m_CalibrationStatusObject.GetComponent<RectTransform>();
            statusRect.sizeDelta = new Vector2(700f, 240f);
            statusRect.localScale = Vector3.one * 0.001f;
            var canvas = m_CalibrationStatusObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = m_PlayerCamera;
            var background = CreateImage("Background", statusRect, Vector2.zero, statusRect.sizeDelta, k_PanelColor);
            background.raycastTarget = false;
            var textObject = new GameObject("Status Text", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(statusRect, false);
            SetRect(textObject.GetComponent<RectTransform>(), new Vector2(0f, 15f), new Vector2(660f, 180f));
            m_CalibrationStatusText = textObject.GetComponent<Text>();
            m_CalibrationStatusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_CalibrationStatusText.fontSize = 34;
            m_CalibrationStatusText.alignment = TextAnchor.MiddleCenter;
            m_CalibrationStatusText.color = k_TextColor;
            m_CalibrationStatusText.raycastTarget = false;

            var progressTrack = CreateImage("Progress Track", statusRect, new Vector2(0f, -90f), new Vector2(560f, 14f), k_ControlColor);
            progressTrack.raycastTarget = false;
            m_CalibrationProgressObject = progressTrack.gameObject;
            var progressFill = CreateImage("Progress Fill", progressTrack.rectTransform, Vector2.zero, Vector2.zero, k_AccentColor);
            progressFill.raycastTarget = false;
            m_CalibrationProgressFill = progressFill.rectTransform;
            m_CalibrationProgressFill.anchorMin = Vector2.zero;
            m_CalibrationProgressFill.anchorMax = new Vector2(0f, 1f);
            m_CalibrationProgressFill.pivot = new Vector2(0f, 0.5f);
            m_CalibrationProgressFill.anchoredPosition = Vector2.zero;
            m_CalibrationProgressFill.sizeDelta = Vector2.zero;
        }

        m_CalibrationStatusObject.SetActive(true);
        SetCalibrationStatus(string.Empty, ArmCalibration.NoProgress);
        PlaceCalibrationStatusInFrontOfPlayer();
    }

    void PlaceCalibrationStatusInFrontOfPlayer()
    {
        var forward = Vector3.ProjectOnPlane(m_PlayerCamera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.forward;
        forward.Normalize();
        m_CalibrationStatusObject.transform.SetPositionAndRotation(
            m_PlayerCamera.transform.position + forward * 1.3f,
            Quaternion.LookRotation(forward, Vector3.up));
    }

    void SetCalibrationStatus(string message, float progress)
    {
        if (m_CalibrationStatusText != null)
            m_CalibrationStatusText.text = message;
        if (m_CalibrationProgressObject != null)
        {
            var showProgress = progress >= 0f;
            m_CalibrationProgressObject.SetActive(showProgress);
            if (showProgress)
                m_CalibrationProgressFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }
    }

    void SetMenuVisible(bool visible)
    {
        if (m_MenuVisible == visible || m_CanvasGroup == null)
            return;

        m_MenuVisible = visible;
        m_CanvasGroup.alpha = visible ? 1f : 0f;
        m_CanvasGroup.interactable = visible;
        m_CanvasGroup.blocksRaycasts = visible;

        if (!visible)
            m_Hover?.Clear();
        UpdateLocomotionLock();
    }

    // Movement used to stop the moment the card appeared, so a glance at the watch froze the player. It now stops
    // only while a pointer is actually on the card (deliberate use) or while height calibration runs.
    void UpdateLocomotionLock()
    {
        var wanted = m_IsCalibrating || (m_MenuVisible && m_Hover != null && m_Hover.IsHovered);
        if (wanted == m_LocomotionLocked || m_Rig == null)
            return;
        m_LocomotionLocked = wanted;
        if (wanted)
            m_Rig.SuppressLocomotion(this);
        else
            m_Rig.RestoreLocomotion(this);
    }

    void SuppressLocomotionProviders()
    {
        UpdateLocomotionLock();
    }

    void RestoreLocomotionProviders()
    {
        UpdateLocomotionLock();
    }

    void ReleaseLocomotionLock()
    {
        if (!m_LocomotionLocked || m_Rig == null)
            return;
        m_LocomotionLocked = false;
        m_Rig.RestoreLocomotion(this);
    }

    /// <summary>Counts the pointers that are on the wrist card (either hand).</summary>
    sealed class WristCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        readonly System.Collections.Generic.HashSet<int> m_Pointers = new System.Collections.Generic.HashSet<int>();
        public bool IsHovered => m_Pointers.Count > 0;
        public void OnPointerEnter(PointerEventData eventData) => m_Pointers.Add(eventData.pointerId);
        public void OnPointerExit(PointerEventData eventData) => m_Pointers.Remove(eventData.pointerId);
        public void Clear() => m_Pointers.Clear();
        void OnDisable() => m_Pointers.Clear();
    }

    void UpdateControlStates()
    {
        SetButtonState(m_TeleportButton, !m_Settings.SmoothMovement);
        SetButtonState(m_SmoothMoveButton, m_Settings.SmoothMovement);
        SetButtonState(m_SnapTurnButton, !m_Settings.SmoothTurning);
        SetButtonState(m_SmoothTurnButton, m_Settings.SmoothTurning);

        if (m_VignetteButton != null)
        {
            var label = m_VignetteButton.GetComponentInChildren<Text>();
            if (label != null)
                label.text = m_Settings.VignetteEnabled ? "VIGNETTE: ON" : "VIGNETTE: OFF";
            SetButtonState(m_VignetteButton, m_Settings.VignetteEnabled);
        }
    }

    void UpdateValueLabels()
    {
        if (m_MoveSpeedLabel != null)
            m_MoveSpeedLabel.text = $"WALK SPEED   {m_Settings.MoveSpeed:0.0} m/s";
        if (m_SnapAngleLabel != null)
            m_SnapAngleLabel.text = $"SNAP ANGLE   {m_Settings.SnapAngle:0} degrees";
        if (m_TurnSpeedLabel != null)
            m_TurnSpeedLabel.text = $"SMOOTH TURN SPEED   {m_Settings.TurnSpeed:0} degrees/s";
        if (m_VignetteStrengthLabel != null)
            m_VignetteStrengthLabel.text = $"VIGNETTE STRENGTH   {m_Settings.VignetteStrength:0.00}";
    }

    void ScheduleSave()
    {
        m_Settings?.NotifyChanged();
        if (m_SaveRoutine != null)
            StopCoroutine(m_SaveRoutine);
        m_SaveRoutine = StartCoroutine(SaveSettingsAfterDelay());
    }

    IEnumerator SaveSettingsAfterDelay()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        SaveSettingsNow();
        m_SaveRoutine = null;
    }

    void SaveSettingsNow()
    {
        m_Settings?.Save();
    }

    void SetButtonState(Button button, bool selected)
    {
        if (button == null)
            return;

        var image = button.GetComponent<Image>();
        if (image != null)
            image.color = selected ? k_SelectedColor : k_ControlColor;
    }

    Button CreateButton(string name, string label, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        var image = CreateImage(name, m_MenuContent, position, size, k_ControlColor);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);
        var text = CreateText(name + " Label", label, position, size, 18, TextAnchor.MiddleCenter, FontStyle.Bold);
        text.transform.SetParent(image.transform, false);
        var textRect = text.rectTransform;
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = size;
        text.color = k_TextColor;
        return button;
    }

    Slider CreateSlider(string name, Vector2 position, float minimum, float maximum, float value, UnityEngine.Events.UnityAction<float> onChanged)
    {
        var sliderObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Slider));
        sliderObject.transform.SetParent(m_MenuContent, false);
        var sliderRect = sliderObject.GetComponent<RectTransform>();
        SetRect(sliderRect, position, new Vector2(360f, 28f));
        var sliderBackground = sliderObject.GetComponent<Image>();
        sliderBackground.color = new Color(0f, 0f, 0f, 0.01f);
        sliderBackground.raycastTarget = true;

        var track = CreateImage(name + " Track", sliderRect, Vector2.zero, new Vector2(360f, 8f), new Color(0.22f, 0.20f, 0.17f, 1f));
        track.raycastTarget = false;
        var fill = CreateImage(name + " Fill", sliderRect, Vector2.zero, Vector2.zero, k_AccentColor);
        fill.raycastTarget = false;
        fill.rectTransform.anchorMin = new Vector2(0f, 0.35f);
        fill.rectTransform.anchorMax = new Vector2(0f, 0.65f);
        fill.rectTransform.pivot = new Vector2(0f, 0.5f);
        var handle = CreateImage(name + " Handle", sliderRect, Vector2.zero, new Vector2(22f, 22f), k_TextColor);
        handle.raycastTarget = false;
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);

        var slider = sliderObject.GetComponent<Slider>();
        slider.minValue = minimum;
        slider.maxValue = maximum;
        slider.direction = Slider.Direction.LeftToRight;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = sliderBackground;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    Text CreateText(string name, string content, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment, FontStyle style)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(m_MenuContent, false);
        var textRect = textObject.GetComponent<RectTransform>();
        SetRect(textRect, position, size);

        var text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = k_TextColor;
        text.raycastTarget = false;
        text.text = content;
        return text;
    }

    Image CreateImage(string name, RectTransform parent, Vector2 position, Vector2 size, Color color)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        var rect = imageObject.GetComponent<RectTransform>();
        SetRect(rect, position, size);
        var image = imageObject.GetComponent<Image>();
        image.color = color;
        return image;
    }

    static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static Transform FindChildByName(Transform parent, string childName)
    {
        foreach (var child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName)
                return child;
        }

        return null;
    }

    void BindHandModel(Transform xrOrigin, string controllerName, string handName)
    {
        var controller = FindChildByName(xrOrigin, controllerName);
        var hand = GameObject.Find(handName);
        if (controller == null || hand == null)
        {
            Debug.LogWarning($"Could not bind {handName} to {controllerName}; check that both objects exist in PlayerTestScene.", this);
            return;
        }

        hand.transform.SetParent(controller, false);
        hand.transform.localPosition = Vector3.zero;
        hand.transform.localRotation = Quaternion.identity;
        hand.transform.localScale = Vector3.one;
    }

    void HidePokeVisuals(Transform xrOrigin, string controllerName)
    {
        var controller = FindChildByName(xrOrigin, controllerName);
        if (controller == null)
            return;
        var pokeInteractor = FindChildByName(controller, "Poke Interactor");
        if (pokeInteractor != null)
        {
            foreach (var renderer in pokeInteractor.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
        }
    }

    static Gradient CreateGradient(Color color)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a, 1f) });
        return gradient;
    }
}