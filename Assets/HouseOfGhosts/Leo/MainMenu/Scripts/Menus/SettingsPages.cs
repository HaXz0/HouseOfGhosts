using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Builds the settings pages shared by the main menu and the pause menu: hub, Movement &amp; Comfort, Audio,
    /// Player &amp; Calibration and Accessibility. Every control is functional; values apply live and are saved with a
    /// short debounce. Controls that do not apply to the current choice are hidden (e.g. snap angle with smooth turning).
    /// </summary>
    public sealed class SettingsPages
    {
        public const string HubId = "settings";
        public const string ComfortId = "comfort";
        public const string AudioId = "audio";
        public const string PlayerId = "player";
        public const string AccessibilityId = "accessibility";
        public const string InteractionId = "interaction";

        const float k_NavWidth = 340f;

        struct Category
        {
            public string id;
            public string title;
            public string navTitle;
            public string description;
            public MenuIcon icon;
        }

        static readonly Category[] k_Categories =
        {
            new Category { id = ComfortId, title = "Movement & comfort", navTitle = "Movement", description = "Walking, turning, vignette and presets", icon = MenuIcon.Move },
            new Category { id = PlayerId, title = "Height & calibration", navTitle = "Height", description = "Your height and arm length", icon = MenuIcon.Person },
            new Category { id = AudioId, title = "Audio", description = "Volume levels", icon = MenuIcon.Speaker },
            new Category { id = InteractionId, title = "Interaction", description = "Controller vibration", icon = MenuIcon.Hand },
            new Category { id = AccessibilityId, title = "Accessibility", description = "Flashing, motion, events and text size", icon = MenuIcon.Eye },
        };

        readonly MenuContext m_Context;

        /// <summary>Main menu only: runs the first-time setup again. Null hides the button.</summary>
        public System.Action RunFirstTimeSetup;

        /// <summary>
        /// The page "Settings" opens: on a wide menu the first category (the category list sits beside it), on a narrow
        /// menu the list of categories.
        /// </summary>
        public string EntryPageId => m_Wide ? ComfortId : HubId;

        bool m_Wide;

        // Comfort
        MenuSegmented m_Preset;
        TMP_Text m_PresetNote;
        MenuSegmented m_Movement;
        MenuSliderFeedback m_MoveSpeed;
        MenuSegmented m_Turning;
        MenuSliderFeedback m_SnapAngle;
        MenuSliderFeedback m_TurnSpeed;
        MenuSwitch m_Vignette;
        MenuSliderFeedback m_VignetteStrength;

        // Audio
        MenuSliderFeedback m_Master;
        MenuSliderFeedback m_Music;
        MenuSliderFeedback m_Ambience;
        MenuSliderFeedback m_Effects;
        MenuSliderFeedback m_Interface;

        // Accessibility
        MenuSwitch m_ReduceFlashing;
        MenuSwitch m_ReduceMotion;
        MenuSwitch m_Supernatural;
        MenuSwitch m_Haptics;
        MenuSliderFeedback m_HapticStrength;
        MenuSwitch m_LargeText;

        // Player
        TMP_Text m_HeightReadout;
        MenuSliderFeedback m_Height;
        TMP_Text m_CalibrationText;
        RectTransform m_ProgressFill;
        GameObject m_ProgressRoot;
        MenuButton m_CalibrateButton;
        MenuButton m_ResetHeightButton;
        MenuButton m_CancelButton;
        Coroutine m_Calibration;
        float m_HeightBeforeCalibration;
        bool m_Refreshing;

        public bool IsCalibrating => m_Calibration != null;

        public SettingsPages(MenuContext context)
        {
            m_Context = context;
        }

        public void Build()
        {
            m_Wide = m_Context.Builder.Wide;
            BuildHub();
            BuildComfort();
            BuildAudio();
            BuildPlayer();
            BuildInteraction();
            BuildAccessibility();
            MenuSettings.Changed += OnSettingsChanged;
            ComfortSettings.Changed += OnComfortChangedElsewhere;
        }

        public void Dispose()
        {
            MenuSettings.Changed -= OnSettingsChanged;
            ComfortSettings.Changed -= OnComfortChangedElsewhere;
            CancelCalibration();
        }

        // ---------- Hub & category navigation ----------

        void BuildHub()
        {
            var b = m_Context.Builder;
            // Narrow menus: a plain list of categories. Wide menus also register it (Back target for old callers).
            var page = b.Page(m_Context.PagesRoot, HubId, "Settings", null, Back);
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 10f;
            foreach (var category in k_Categories)
            {
                var id = category.id;
                var row = b.Button(column, MenuButtonStyle.Row, category.title, category.description, MenuIcon.None, () => m_Context.Navigator.Show(id));
                row.Hint = category.description + ".";
            }
            b.Spacer(column, 10f);
            AddFooterActions(column);
            if (m_Wide)
                page.Opened += () => m_Context.Host.StartCoroutine(RedirectToEntry());
            m_Context.Navigator.Register(page);
        }

        IEnumerator RedirectToEntry()
        {
            yield return null;
            if (m_Context.Navigator.Current != null && m_Context.Navigator.Current.Id == HubId)
                m_Context.Navigator.Show(ComfortId, false);
        }

        void AddFooterActions(Transform parent)
        {
            var b = m_Context.Builder;
            if (RunFirstTimeSetup != null)
            {
                var setup = b.Button(parent, MenuButtonStyle.Secondary, "First-time setup", null, MenuIcon.None, () => RunFirstTimeSetup());
                setup.Hint = "Choose a comfort preset and calibrate again, as on the first launch.";
            }
            var reset = b.Button(parent, MenuButtonStyle.Danger, "Reset settings", null, MenuIcon.None, ConfirmReset);
            reset.Hint = "Movement, comfort, audio, interaction and accessibility go back to their defaults. Your height and training progress are kept.";
        }

        /// <summary>
        /// A settings category page. On wide menus the category list is drawn on the left and the controls on the right;
        /// switching category replaces the page, so Back always leaves Settings.
        /// </summary>
        MenuPage CategoryPage(string id, string title, string subtitle)
        {
            var b = m_Context.Builder;
            var page = b.Page(m_Context.PagesRoot, id, title, subtitle, Back);
            if (!m_Wide)
                return page;
            b.RowWidth = b.ContentWidth - k_NavWidth - 30f - 14f;

            var viewport = (RectTransform)MenuBuilder.ColumnOf(page).parent;
            viewport.offsetMin = new Vector2(viewport.offsetMin.x + k_NavWidth + 30f, viewport.offsetMin.y);

            var nav = MenuBuilder.Rect("Category List", page.Content);
            nav.anchorMin = new Vector2(0f, 0f);
            nav.anchorMax = new Vector2(0f, 1f);
            nav.pivot = new Vector2(0f, 1f);
            nav.offsetMin = new Vector2(MenuBuilder.SidePadding + 20f, MenuBuilder.FooterHeight);
            nav.offsetMax = new Vector2(MenuBuilder.SidePadding + 20f + k_NavWidth, -MenuBuilder.HeaderHeight);
            var layout = nav.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            var line = b.Image(page.Content, "Category Divider", null, b.Theme.Divider);
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(0f, 1f);
            line.rectTransform.offsetMin = new Vector2(MenuBuilder.SidePadding + 20f + k_NavWidth + 14f, MenuBuilder.FooterHeight + 10f);
            line.rectTransform.offsetMax = new Vector2(MenuBuilder.SidePadding + 20f + k_NavWidth + 16f, -MenuBuilder.HeaderHeight - 10f);

            foreach (var category in k_Categories)
            {
                var target = category.id;
                // Short names in the side list so they stay full size with Large Text; the page title says it in full.
                var label = string.IsNullOrEmpty(category.navTitle) ? category.title : category.navTitle;
                var button = b.Button(nav, MenuButtonStyle.Row, label, null, MenuIcon.None, () => m_Context.Navigator.Show(target, false));
                button.Hint = category.description + ".";
                button.IsOn = target == id;
            }
            b.Spacer(nav, 18f);
            AddFooterActions(nav);
            return page;
        }

        void ConfirmReset()
        {
            m_Context.Dialog.Show("Reset settings?",
                "Movement, comfort, audio, interaction and accessibility go back to their defaults. Your height and your training progress are kept.",
                "Reset", () =>
                {
                    var rig = m_Context.Rig;
                    MenuSettings.ResetToDefaults(rig != null ? rig.DefaultMoveSpeed : 2.5f, rig != null ? rig.DefaultSnapAngle : 45f, rig != null ? rig.DefaultTurnSpeed : 60f);
                    ApplyComfort();
                    AudioVolumeSettings.SetMasterVolume(1f);
                    RefreshAll();
                    if (m_Context.RequestRebuild != null && MenuSettings.LargeText == false && m_Context.Builder.TextScale > 1.01f)
                        m_Context.RequestRebuild(m_Context.Navigator.Current != null ? m_Context.Navigator.Current.Id : EntryPageId);
                }, true, "Cancel", MenuIcon.Restart);
        }

        // ---------- Movement & Comfort ----------

        void BuildComfort()
        {
            var b = m_Context.Builder;
            var page = CategoryPage(ComfortId, "Movement & comfort", "Changes apply straight away");
            var column = MenuBuilder.ColumnOf(page);
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;

            m_Preset = b.Segmented(column, "Preset", new[] { "Comfortable", "Balanced", "Experienced" }, index =>
            {
                MenuSettings.ApplyPreset((ComfortPreset)(index + 1));
                ApplyComfort();
                RefreshComfort();
            }, "Comfortable: teleport, snap turning, strong vignette. Balanced: smooth walking, snap turning. Experienced: smooth walking and turning.");
            m_PresetNote = b.Paragraph(column, "", m_Context.Builder.Theme.captionSize, m_Context.Builder.Theme.mutedText, 26f, TextAlignmentOptions.Right);

            m_Movement = b.Segmented(column, "Movement", new[] { "Teleport", "Smooth walk" }, index =>
            {
                MenuSettings.Comfort.SmoothMovement = index == 1;
                ComfortEdited();
            }, "Teleport: aim with the left stick and release. Smooth walk: push the left stick.");
            m_MoveSpeed = b.Slider(column, "Walk speed", ComfortSettings.MinMoveSpeed, ComfortSettings.MaxMoveSpeed, 2.5f, false,
                v => $"{v:0.0} m/s", v =>
                {
                    if (m_Refreshing) return;
                    MenuSettings.Comfort.MoveSpeed = Mathf.Round(v * 10f) / 10f;
                    ComfortEdited(false);
                }, "How fast smooth walking moves you. Lower is more comfortable.");

            m_Turning = b.Segmented(column, "Turning", new[] { "Snap", "Smooth" }, index =>
            {
                MenuSettings.Comfort.SmoothTurning = index == 1;
                ComfortEdited();
            }, "Turn with the right stick. Snap turning is the most comfortable.");
            m_SnapAngle = b.Slider(column, "Snap angle", ComfortSettings.MinSnapAngle, ComfortSettings.MaxSnapAngle, 45f, true,
                v => $"{Mathf.Round(v / 5f) * 5f:0}°", v =>
                {
                    if (m_Refreshing) return;
                    MenuSettings.Comfort.SnapAngle = Mathf.Round(v / 5f) * 5f;
                    ComfortEdited(false);
                }, "How far one snap turn rotates you.", 5f);
            m_TurnSpeed = b.Slider(column, "Turn speed", ComfortSettings.MinTurnSpeed, ComfortSettings.MaxTurnSpeed, 60f, true,
                v => $"{v:0}°/s", v =>
                {
                    if (m_Refreshing) return;
                    MenuSettings.Comfort.TurnSpeed = v;
                    ComfortEdited(false);
                }, "How fast smooth turning rotates you.");

            m_Vignette = b.Toggle(column, "Comfort vignette", "Darkens the edges of your view while you move or turn. Reduces motion sickness.", value =>
            {
                MenuSettings.Comfort.VignetteEnabled = value;
                ComfortEdited();
            });
            m_VignetteStrength = b.Slider(column, "Vignette strength", ComfortSettings.MinVignetteStrength, ComfortSettings.MaxVignetteStrength, 0.55f, false,
                v => $"{Mathf.RoundToInt(v / ComfortSettings.MaxVignetteStrength * 100f)}%", v =>
                {
                    if (m_Refreshing) return;
                    MenuSettings.Comfort.VignetteStrength = v;
                    ComfortEdited(false);
                }, "How much of your view is darkened while moving.");

            page.Opened += RefreshComfort;
            m_Context.Navigator.Register(page);
        }

        void ComfortEdited(bool refreshLayout = true)
        {
            ApplyComfort();
            MenuSettings.ComfortChanged();
            if (refreshLayout)
                RefreshComfort();
            else
                RefreshPresetOnly();
        }

        void ApplyComfort()
        {
            if (MenuSettings.Comfort != null)
                m_Context.Rig?.Apply(MenuSettings.Comfort);
        }

        void RefreshComfort()
        {
            var c = MenuSettings.Comfort;
            if (c == null || m_Movement == null)
                return;
            m_Refreshing = true;
            m_Movement.SetSelected(c.SmoothMovement ? 1 : 0);
            m_Turning.SetSelected(c.SmoothTurning ? 1 : 0);
            m_Vignette.SetValue(c.VignetteEnabled, true);
            m_MoveSpeed.SetValueSilently(c.MoveSpeed);
            m_SnapAngle.SetValueSilently(c.SnapAngle);
            m_TurnSpeed.SetValueSilently(c.TurnSpeed);
            m_VignetteStrength.SetValueSilently(c.VignetteStrength);

            // Only show what applies to the current choices.
            SetRowVisible(m_MoveSpeed, c.SmoothMovement);
            SetRowVisible(m_SnapAngle, !c.SmoothTurning);
            SetRowVisible(m_TurnSpeed, c.SmoothTurning);
            SetRowVisible(m_VignetteStrength, c.VignetteEnabled);
            RefreshPresetOnly();
            m_Refreshing = false;
        }

        void RefreshPresetOnly()
        {
            if (m_Preset == null)
                return;
            var preset = MenuSettings.DetectPreset();
            m_Preset.SetSelected(preset == ComfortPreset.Custom ? -1 : (int)preset - 1);
            m_PresetNote.text = preset == ComfortPreset.Custom ? "Your own mix of settings" : "";
        }

        static void SetRowVisible(MenuSliderFeedback slider, bool visible)
        {
            // Slider -> Control area -> Row
            var row = slider.transform.parent != null ? slider.transform.parent.parent : null;
            if (row != null && row.gameObject.activeSelf != visible)
                row.gameObject.SetActive(visible);
        }

        void OnComfortChangedElsewhere(ComfortSettings changed)
        {
            // The wrist menu (separate ComfortSettings instance) changed something: mirror it.
            if (MenuSettings.Comfort == null || changed == MenuSettings.Comfort)
                return;
            MenuSettings.Comfort.CopyFrom(changed);
            RefreshComfort();
        }

        // ---------- Audio ----------

        void BuildAudio()
        {
            var b = m_Context.Builder;
            var page = CategoryPage(AudioId, "Audio", "Volume levels");
            var column = MenuBuilder.ColumnOf(page);
            m_Master = b.Slider(column, "Master", 0f, 1f, AudioVolumeSettings.MasterVolume, false, Percent, v => { if (!m_Refreshing) MenuSettings.MasterVolume = v; },
                "Overall game volume. Every sound in the game follows this.");
            // Only offer a music slider when the game actually has music (the music slot is empty for now).
            var library = MenuAudio.Instance != null ? MenuAudio.Instance.Library : Resources.Load<MenuAudioLibrary>(MenuAudioLibrary.ResourcePath);
            if (library != null && library.music != null && library.music.clip != null)
            {
                m_Music = b.Slider(column, "Music", 0f, 1f, MenuSettings.MusicVolume, false, Percent, v => { if (!m_Refreshing) MenuSettings.MusicVolume = v; },
                    "Menu music and drones.");
            }
            m_Ambience = b.Slider(column, "Ambience", 0f, 1f, MenuSettings.AmbienceVolume, false, Percent, v => { if (!m_Refreshing) MenuSettings.AmbienceVolume = v; },
                "Wind around the house and room tone in the training facility.");
            m_Effects = b.Slider(column, "Effects", 0f, 1f, MenuSettings.EffectsVolume, false, Percent, v => { if (!m_Refreshing) MenuSettings.EffectsVolume = v; },
                "The front door, creaks and knocks, and the training facility's sounds.");
            m_Interface = b.Slider(column, "Interface", 0f, 1f, MenuSettings.InterfaceVolume, false, Percent, v => { if (!m_Refreshing) MenuSettings.InterfaceVolume = v; },
                "Menu clicks and hover sounds.");
            b.Spacer(column, 6f);
            b.Paragraph(column, "Other gameplay sounds follow the master volume.",
                b.Theme.captionSize, b.Theme.mutedText, 40f, TextAlignmentOptions.Center);
            page.Opened += RefreshAudio;
            m_Context.Navigator.Register(page);
        }

        static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

        void RefreshAudio()
        {
            if (m_Master == null)
                return;
            m_Refreshing = true;
            m_Master.SetValueSilently(AudioVolumeSettings.MasterVolume);
            m_Music?.SetValueSilently(MenuSettings.MusicVolume);
            m_Ambience.SetValueSilently(MenuSettings.AmbienceVolume);
            m_Effects.SetValueSilently(MenuSettings.EffectsVolume);
            m_Interface.SetValueSilently(MenuSettings.InterfaceVolume);
            m_Refreshing = false;
        }

        // ---------- Player & Calibration ----------

        void BuildPlayer()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = CategoryPage(PlayerId, "Height & calibration", "Your height sets the length of your arms");
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 10f;

            m_HeightReadout = b.Paragraph(column, "-- cm", 56f, theme.antiqueGold, 84f, TextAlignmentOptions.Center);
            m_HeightReadout.font = theme.DisplayFont;
            m_Height = b.Slider(column, "Height", ArmsVRController.MinimumHeight * 100f, ArmsVRController.MaximumHeight * 100f, ArmsVRController.DefaultHeight * 100f, true,
                v => $"{v:0} cm", v =>
                {
                    if (m_Refreshing || !m_Context.ArmsAvailable) return;
                    m_Context.Arms.SetPlayerHeight(v / 100f);
                    RefreshHeightReadout();
                    MenuSettings.ComfortChanged(); // schedules the save that also flushes the height keys
                }, "Your standing height (not your eye height). Adjust it if your arms feel too long or too short.", 1f);

            var info = b.InfoPanel(column, MenuIcon.None, "Automatic calibration (standing)", CalibrationIntro, 150f, out m_CalibrationText);
            m_ProgressRoot = MenuBuilder.Rect("Progress", info).gameObject;
            var progressRect = (RectTransform)m_ProgressRoot.transform;
            progressRect.anchorMin = new Vector2(0f, 0f);
            progressRect.anchorMax = new Vector2(1f, 0f);
            progressRect.offsetMin = new Vector2(26f, 12f);
            progressRect.offsetMax = new Vector2(-20f, 20f);
            var track = b.Image(progressRect, "Track", null, theme.Track);
            MenuBuilder.Stretch(track.rectTransform, 0f);
            var fill = b.Image(progressRect, "Fill", null, theme.antiqueGold);
            m_ProgressFill = fill.rectTransform;
            m_ProgressFill.anchorMin = Vector2.zero;
            m_ProgressFill.anchorMax = new Vector2(0f, 1f);
            m_ProgressFill.offsetMin = m_ProgressFill.offsetMax = Vector2.zero;
            m_ProgressRoot.SetActive(false);

            var buttons = b.ButtonRow(column, MenuBuilder.RowHeight);
            m_CalibrateButton = b.Button(buttons, MenuButtonStyle.Secondary, "Calibrate", null, MenuIcon.None, StartCalibration);
            m_CalibrateButton.Hint = "Stand up straight and look ahead. Measures your height in about 4 seconds.";
            m_ResetHeightButton = b.Button(buttons, MenuButtonStyle.Secondary, "Default", null, MenuIcon.None, ResetHeight);
            m_ResetHeightButton.Hint = "Back to the default height (175 cm) and default wrist pose.";
            m_CancelButton = b.Button(buttons, MenuButtonStyle.Secondary, "Cancel", null, MenuIcon.None, CancelCalibration);
            m_CancelButton.Hint = "Stop the measurement. Your previous height is kept.";

            b.Paragraph(column, "Playing seated? Skip the measurement and set your real standing height with the slider or the - and + buttons.",
                theme.captionSize, theme.mutedText, 54f, TextAlignmentOptions.Center);

            page.Opened += RefreshPlayer;
            page.Closed += CancelCalibration;
            m_Context.Navigator.Register(page);
        }

        const string CalibrationIntro = "Stand up straight, look straight ahead and press Calibrate. Hold still for about four seconds.";

        void RefreshPlayer()
        {
            var available = m_Context.ArmsAvailable;
            m_Refreshing = true;
            if (available)
                m_Height.SetValueSilently(m_Context.Arms.PlayerHeight * 100f);
            m_Refreshing = false;
            m_Height.Slider.interactable = available && !IsCalibrating;
            RefreshHeightReadout();
            RefreshCalibrationButtons();
            if (!available)
                SetCalibrationStatus("The player arms are not available in this scene, so height cannot be changed here.", ArmCalibration.NoProgress);
            else if (!IsCalibrating)
                SetCalibrationStatus(CalibrationIntro, ArmCalibration.NoProgress);
        }

        void RefreshHeightReadout()
        {
            if (m_HeightReadout != null)
                m_HeightReadout.text = m_Context.ArmsAvailable ? ArmCalibration.FormatHeight(m_Context.Arms.PlayerHeight) : "-- cm";
        }

        void RefreshCalibrationButtons()
        {
            var available = m_Context.ArmsAvailable;
            m_CalibrateButton.SetInteractable(available && !IsCalibrating);
            m_CalibrateButton.SetText(IsCalibrating ? "Measuring…" : "Calibrate");
            m_ResetHeightButton.SetInteractable(available && !IsCalibrating);
            m_CancelButton.SetInteractable(IsCalibrating);
        }

        void StartCalibration()
        {
            if (IsCalibrating || !m_Context.ArmsAvailable)
                return;
            m_HeightBeforeCalibration = m_Context.Arms.PlayerHeight;
            // No artificial movement while the player stands still for the measurement.
            m_Context.Rig?.SuppressLocomotion(this);
            m_Calibration = m_Context.Host.StartCoroutine(RunCalibration());
            m_Height.Slider.interactable = false;
            RefreshCalibrationButtons();
        }

        IEnumerator RunCalibration()
        {
            yield return ArmCalibration.Run(m_Context.Arms, SetCalibrationStatus, OnCalibrationApplied, FinishCalibration);
        }

        void OnCalibrationApplied()
        {
            m_Refreshing = true;
            m_Height.SetValueSilently(m_Context.Arms.PlayerHeight * 100f);
            m_Refreshing = false;
            RefreshHeightReadout();
            MenuSettings.ComfortChanged();
            MenuFeedback.Sound(MenuSound.Confirm);
        }

        void FinishCalibration(string message)
        {
            m_Calibration = null;
            m_Context.Rig?.RestoreLocomotion(this);
            var success = message != null && message.StartsWith("CALIBRATION COMPLETE");
            if (!success && message != null && message.StartsWith("CALIBRATION FAILED"))
                MenuFeedback.Sound(MenuSound.Error);
            SetCalibrationStatus(Friendly(message) + (success ? "\nFine-tune with the slider if your arms feel off." : ""), ArmCalibration.NoProgress);
            if (m_Height != null && m_Height.Slider != null)
                m_Height.Slider.interactable = m_Context.ArmsAvailable;
            RefreshCalibrationButtons();
        }

        /// <summary>Stops a running measurement, restores the previous height and movement. Safe to call any time.</summary>
        public void CancelCalibration()
        {
            if (m_Calibration == null)
                return;
            if (m_Context.Host != null)
                m_Context.Host.StopCoroutine(m_Calibration);
            m_Calibration = null;
            if (m_Context.ArmsAvailable && !Mathf.Approximately(m_Context.Arms.PlayerHeight, m_HeightBeforeCalibration))
                m_Context.Arms.SetPlayerHeight(m_HeightBeforeCalibration);
            m_Context.Rig?.RestoreLocomotion(this);
            if (m_CalibrationText != null)
            {
                SetCalibrationStatus("Calibration cancelled. Your previous height is kept.", ArmCalibration.NoProgress);
                RefreshPlayer();
            }
        }

        void ResetHeight()
        {
            if (!m_Context.ArmsAvailable)
                return;
            m_Context.Arms.ResetPlayerHeight();
            m_Context.Arms.SetWristRotationOffsets(Vector3.zero, Vector3.zero);
            MenuSettings.ComfortChanged();
            RefreshPlayer();
            SetCalibrationStatus("Height reset to " + ArmCalibration.FormatHeight(m_Context.Arms.PlayerHeight) + ".", ArmCalibration.NoProgress);
        }

        void SetCalibrationStatus(string message, float progress)
        {
            if (m_CalibrationText != null)
                m_CalibrationText.text = Friendly(message);
            if (m_ProgressRoot != null)
            {
                var show = progress >= 0f;
                m_ProgressRoot.SetActive(show);
                if (show)
                    m_ProgressFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            }
        }

        // ArmCalibration reports upper-case status lines for the wrist menu; show them as sentences here.
        static string Friendly(string message)
        {
            if (string.IsNullOrEmpty(message))
                return "";
            return message.Replace("HEIGHT CALIBRATION\n", "")
                .Replace("CALIBRATION COMPLETE\nHEIGHT: ", "Done. Your height is ")
                .Replace("CALIBRATION FAILED\n", "That did not work: ")
                .Replace("ARMS UNAVAILABLE", "The player arms are not available.");
        }

        // ---------- Accessibility ----------

        void BuildInteraction()
        {
            var b = m_Context.Builder;
            var page = CategoryPage(InteractionId, "Interaction", "How the controllers respond");
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 8f;
            m_Haptics = b.Toggle(column, "Menu vibration", "A small controller vibration when you point at or press a menu control.", v => MenuSettings.HapticsEnabled = v);
            m_HapticStrength = b.Slider(column, "Vibration strength", 0.1f, 1f, MenuSettings.HapticStrength, false, Percent, v =>
            {
                if (m_Refreshing) return;
                MenuSettings.HapticStrength = v;
            }, "How strong menu vibrations are.");
            b.Paragraph(column, "Point with either controller and pull the trigger to select. Holding something? The menu still works with that hand while the game is paused.",
                b.Theme.captionSize, b.Theme.mutedText, 70f, TextAlignmentOptions.TopLeft);
            page.Opened += RefreshAccessibility;
            m_Context.Navigator.Register(page);
        }

        void BuildAccessibility()
        {
            var b = m_Context.Builder;
            var page = CategoryPage(AccessibilityId, "Accessibility", "Gentler and easier to read");
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 8f;
            m_ReduceFlashing = b.Toggle(column, "Reduce flashing", "Stops the porch light flickering and dipping.", v => MenuSettings.ReduceFlashing = v);
            m_ReduceMotion = b.Toggle(column, "Reduce menu motion", "Turns off menu fades and slides, the title reveal and the door-opening animation.", v => MenuSettings.ReduceMotion = v);
            m_Supernatural = b.Toggle(column, "Menu ghost events", "Rare knocks, creaks and light dips around the house while you are at the entrance. Never sudden scares.", v => MenuSettings.SupernaturalEvents = v);
            m_LargeText = b.Toggle(column, "Large text", "All menu text 22% larger. Pages get longer instead of squeezing the text.", v =>
            {
                MenuSettings.LargeText = v;
                m_Context.RequestRebuild?.Invoke(AccessibilityId);
            });
            page.Opened += RefreshAccessibility;
            m_Context.Navigator.Register(page);
        }

        void RefreshAccessibility()
        {
            if (m_ReduceFlashing == null)
                return;
            m_Refreshing = true;
            m_ReduceFlashing.SetValue(MenuSettings.ReduceFlashing, true);
            m_ReduceMotion.SetValue(MenuSettings.ReduceMotion, true);
            m_Supernatural.SetValue(MenuSettings.SupernaturalEvents, true);
            m_Haptics.SetValue(MenuSettings.HapticsEnabled, true);
            m_HapticStrength.SetValueSilently(MenuSettings.HapticStrength);
            SetRowVisible(m_HapticStrength, MenuSettings.HapticsEnabled);
            m_LargeText.SetValue(MenuSettings.LargeText, true);
            m_Refreshing = false;
        }

        // ---------- Shared ----------

        void OnSettingsChanged(SettingsArea area)
        {
            if ((area & (SettingsArea.Accessibility | SettingsArea.Haptics)) != 0 && m_Haptics != null)
                SetRowVisible(m_HapticStrength, MenuSettings.HapticsEnabled);
        }

        public void RefreshAll()
        {
            RefreshComfort();
            RefreshAudio();
            RefreshAccessibility();
            RefreshPlayer();
        }

        void Back()
        {
            if (!m_Context.Navigator.Back())
                m_Context.Navigator.ShowRoot("main");
        }
    }
}
