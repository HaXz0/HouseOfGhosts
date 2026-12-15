using System;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    public enum ComfortPreset
    {
        Custom,
        Comfortable,
        Balanced,
        Experienced,
    }

    [Flags]
    public enum SettingsArea
    {
        None = 0,
        Comfort = 1,
        Audio = 2,
        Accessibility = 4,
        Haptics = 8,
        Onboarding = 16,
        All = ~0,
    }

    /// <summary>
    /// The menu's settings service. It owns only the NEW preferences (audio categories, haptics, accessibility,
    /// onboarding) and wraps the existing <see cref="ComfortSettings"/> and <see cref="AudioVolumeSettings"/>
    /// without changing their PlayerPrefs keys, so old saves and the wrist menu keep working.
    /// Values are validated on load, clamped on write and saved with a short debounce (never every frame).
    /// </summary>
    public static class MenuSettings
    {
        // New keys all share this prefix so a reset can never touch anyone else's preferences.
        const string k_Prefix = "HouseOfGhosts.Settings.";
        const string k_MusicKey = k_Prefix + "MusicVolume";
        const string k_AmbienceKey = k_Prefix + "AmbienceVolume";
        const string k_EffectsKey = k_Prefix + "EffectsVolume";
        const string k_InterfaceKey = k_Prefix + "InterfaceVolume";
        const string k_HapticsKey = k_Prefix + "MenuHaptics";
        const string k_HapticStrengthKey = k_Prefix + "HapticStrength";
        const string k_ReduceFlashingKey = k_Prefix + "ReduceFlashing";
        const string k_ReduceMotionKey = k_Prefix + "ReduceMenuMotion";
        const string k_SupernaturalKey = k_Prefix + "MenuSupernaturalEvents";
        const string k_LargeTextKey = k_Prefix + "LargeText";
        const string k_SchemaKey = k_Prefix + "SchemaVersion";
        // Onboarding is progress, not a setting: it has its own prefix and is never reset with the settings.
        const string k_OnboardingKey = "HouseOfGhosts.Onboarding.Completed";

        const int k_SchemaVersion = 1;
        public const float SaveDelay = 0.6f;

        public const float DefaultMusicVolume = 0.55f;
        public const float DefaultAmbienceVolume = 0.8f;
        public const float DefaultEffectsVolume = 0.85f;
        public const float DefaultInterfaceVolume = 0.6f;
        public const float DefaultHapticStrength = 0.6f;

        static bool s_Loaded;
        static float s_MusicVolume;
        static float s_AmbienceVolume;
        static float s_EffectsVolume;
        static float s_InterfaceVolume;
        static bool s_HapticsEnabled;
        static float s_HapticStrength;
        static bool s_ReduceFlashing;
        static bool s_ReduceMotion;
        static bool s_SupernaturalEvents;
        static bool s_LargeText;
        static bool s_Dirty;
        static float s_SaveAt;

        /// <summary>Raised after any value changed (also after a reset or preset). Listeners should refresh, not save.</summary>
        public static event Action<SettingsArea> Changed;

        /// <summary>The comfort settings shared by every menu in the current scene (see <see cref="BindComfort"/>).</summary>
        public static ComfortSettings Comfort { get; private set; }

        public static float MasterVolume
        {
            get => AudioVolumeSettings.MasterVolume;
            set { AudioVolumeSettings.SetMasterVolume(value); MarkDirty(SettingsArea.Audio); }
        }

        public static float MusicVolume { get { EnsureLoaded(); return s_MusicVolume; } set => SetFloat(ref s_MusicVolume, value, SettingsArea.Audio); }
        public static float AmbienceVolume { get { EnsureLoaded(); return s_AmbienceVolume; } set => SetFloat(ref s_AmbienceVolume, value, SettingsArea.Audio); }
        public static float EffectsVolume { get { EnsureLoaded(); return s_EffectsVolume; } set => SetFloat(ref s_EffectsVolume, value, SettingsArea.Audio); }
        public static float InterfaceVolume { get { EnsureLoaded(); return s_InterfaceVolume; } set => SetFloat(ref s_InterfaceVolume, value, SettingsArea.Audio); }
        public static bool HapticsEnabled { get { EnsureLoaded(); return s_HapticsEnabled; } set => SetBool(ref s_HapticsEnabled, value, SettingsArea.Haptics); }
        public static float HapticStrength { get { EnsureLoaded(); return s_HapticStrength; } set => SetFloat(ref s_HapticStrength, value, SettingsArea.Haptics); }
        public static bool ReduceFlashing { get { EnsureLoaded(); return s_ReduceFlashing; } set => SetBool(ref s_ReduceFlashing, value, SettingsArea.Accessibility); }
        public static bool ReduceMotion { get { EnsureLoaded(); return s_ReduceMotion; } set => SetBool(ref s_ReduceMotion, value, SettingsArea.Accessibility); }
        public static bool SupernaturalEvents { get { EnsureLoaded(); return s_SupernaturalEvents; } set => SetBool(ref s_SupernaturalEvents, value, SettingsArea.Accessibility); }
        public static bool LargeText { get { EnsureLoaded(); return s_LargeText; } set => SetBool(ref s_LargeText, value, SettingsArea.Accessibility); }

        /// <summary>Text size multiplier for every menu: Large Text makes all text 22% bigger (layouts reflow, they do not shrink it back).</summary>
        public const float LargeTextScale = 1.22f;
        public static float TextScale => LargeText ? LargeTextScale : 1f;

        public static bool OnboardingCompleted
        {
            get => PlayerPrefs.GetInt(k_OnboardingKey, 0) == 1;
            set { PlayerPrefs.SetInt(k_OnboardingKey, value ? 1 : 0); MarkDirty(SettingsArea.Onboarding); }
        }

        public static bool HasPendingSave => s_Dirty;

        /// <summary>
        /// Uses <paramref name="comfort"/> (normally from <see cref="PlayerComfortRig.LoadSettings"/>) as the shared comfort settings.
        /// Invalid saved values are clamped to the supported ranges.
        /// </summary>
        public static void BindComfort(ComfortSettings comfort)
        {
            Comfort = comfort;
            if (comfort == null)
                return;

            comfort.MoveSpeed = ClampOr(comfort.MoveSpeed, ComfortSettings.MinMoveSpeed, ComfortSettings.MaxMoveSpeed, 2.5f);
            comfort.SnapAngle = ClampOr(comfort.SnapAngle, ComfortSettings.MinSnapAngle, ComfortSettings.MaxSnapAngle, 45f);
            comfort.TurnSpeed = ClampOr(comfort.TurnSpeed, ComfortSettings.MinTurnSpeed, ComfortSettings.MaxTurnSpeed, 60f);
            comfort.VignetteStrength = ClampOr(comfort.VignetteStrength, ComfortSettings.MinVignetteStrength, ComfortSettings.MaxVignetteStrength, 0.55f);
        }

        /// <summary>Call after changing a value on <see cref="Comfort"/>.</summary>
        public static void ComfortChanged()
        {
            Comfort?.NotifyChanged();
            MarkDirty(SettingsArea.Comfort);
        }

        public static ComfortPreset DetectPreset()
        {
            var c = Comfort;
            if (c == null)
                return ComfortPreset.Custom;

            foreach (ComfortPreset preset in Enum.GetValues(typeof(ComfortPreset)))
            {
                if (preset == ComfortPreset.Custom)
                    continue;
                GetPresetValues(preset, out var smoothMove, out var smoothTurn, out var vignette, out var strength, out _);
                if (c.SmoothMovement == smoothMove && c.SmoothTurning == smoothTurn && c.VignetteEnabled == vignette && Mathf.Abs(c.VignetteStrength - strength) < 0.01f)
                    return preset;
            }
            return ComfortPreset.Custom;
        }

        /// <summary>
        /// Applies a comfort preset. Only movement mode, turn mode, vignette and (for Comfortable) reduced menu motion change;
        /// walk speed, snap angle and turn speed keep the player's own values.
        /// </summary>
        public static void ApplyPreset(ComfortPreset preset)
        {
            if (preset == ComfortPreset.Custom || Comfort == null)
                return;

            GetPresetValues(preset, out var smoothMove, out var smoothTurn, out var vignette, out var strength, out var reduceMotion);
            Comfort.SmoothMovement = smoothMove;
            Comfort.SmoothTurning = smoothTurn;
            Comfort.VignetteEnabled = vignette;
            Comfort.VignetteStrength = strength;
            ComfortChanged();
            // Presets only change movement and comfort. Accessibility choices (such as Reduce Menu Motion) are the
            // player's own and are never switched on or off by picking a preset.
        }

        public static void GetPresetValues(ComfortPreset preset, out bool smoothMove, out bool smoothTurn, out bool vignette, out float vignetteStrength, out bool reduceMotion)
        {
            switch (preset)
            {
                case ComfortPreset.Balanced:
                    smoothMove = true; smoothTurn = false; vignette = true; vignetteStrength = 0.45f; reduceMotion = false;
                    break;
                case ComfortPreset.Experienced:
                    smoothMove = true; smoothTurn = true; vignette = true; vignetteStrength = 0.15f; reduceMotion = false;
                    break;
                default:
                    smoothMove = false; smoothTurn = false; vignette = true; vignetteStrength = 0.75f; reduceMotion = true;
                    break;
            }
        }

        /// <summary>
        /// Restores defaults for every setting this service manages (comfort, audio, haptics, accessibility).
        /// Player height, wrist pose, onboarding progress and every other PlayerPrefs key are left alone.
        /// </summary>
        public static void ResetToDefaults(float defaultMoveSpeed, float defaultSnapAngle, float defaultTurnSpeed)
        {
            EnsureLoaded();
            if (Comfort != null)
            {
                Comfort.SmoothMovement = false;
                Comfort.SmoothTurning = false;
                Comfort.MoveSpeed = Mathf.Clamp(defaultMoveSpeed, ComfortSettings.MinMoveSpeed, ComfortSettings.MaxMoveSpeed);
                Comfort.SnapAngle = Mathf.Clamp(defaultSnapAngle, ComfortSettings.MinSnapAngle, ComfortSettings.MaxSnapAngle);
                Comfort.TurnSpeed = Mathf.Clamp(defaultTurnSpeed, ComfortSettings.MinTurnSpeed, ComfortSettings.MaxTurnSpeed);
                Comfort.VignetteEnabled = true;
                Comfort.VignetteStrength = 0.55f;
                Comfort.NotifyChanged();
            }

            AudioVolumeSettings.SetMasterVolume(1f);
            s_MusicVolume = DefaultMusicVolume;
            s_AmbienceVolume = DefaultAmbienceVolume;
            s_EffectsVolume = DefaultEffectsVolume;
            s_InterfaceVolume = DefaultInterfaceVolume;
            s_HapticsEnabled = true;
            s_HapticStrength = DefaultHapticStrength;
            s_ReduceFlashing = false;
            s_ReduceMotion = false;
            s_SupernaturalEvents = true;
            s_LargeText = false;
            MarkDirty(SettingsArea.All);
        }

        /// <summary>Saves now if anything changed. Called on scene transitions, application pause and quit.</summary>
        public static void SaveNow()
        {
            EnsureLoaded();
            PlayerPrefs.SetInt(k_SchemaKey, k_SchemaVersion);
            PlayerPrefs.SetFloat(k_MusicKey, s_MusicVolume);
            PlayerPrefs.SetFloat(k_AmbienceKey, s_AmbienceVolume);
            PlayerPrefs.SetFloat(k_EffectsKey, s_EffectsVolume);
            PlayerPrefs.SetFloat(k_InterfaceKey, s_InterfaceVolume);
            PlayerPrefs.SetInt(k_HapticsKey, s_HapticsEnabled ? 1 : 0);
            PlayerPrefs.SetFloat(k_HapticStrengthKey, s_HapticStrength);
            PlayerPrefs.SetInt(k_ReduceFlashingKey, s_ReduceFlashing ? 1 : 0);
            PlayerPrefs.SetInt(k_ReduceMotionKey, s_ReduceMotion ? 1 : 0);
            PlayerPrefs.SetInt(k_SupernaturalKey, s_SupernaturalEvents ? 1 : 0);
            PlayerPrefs.SetInt(k_LargeTextKey, s_LargeText ? 1 : 0);
            // ComfortSettings.Save also calls PlayerPrefs.Save, which flushes the master volume and height keys too.
            if (Comfort != null)
                Comfort.Save();
            else
                PlayerPrefs.Save();
            s_Dirty = false;
        }

        /// <summary>Saves once the debounce delay has passed. Driven by <see cref="MenuSettingsSaver"/>.</summary>
        public static void TickSave(float unscaledTime)
        {
            if (s_Dirty && unscaledTime >= s_SaveAt)
                SaveNow();
        }

        /// <summary>Forgets cached values so the next read comes from PlayerPrefs (used by tests and after scene loads).</summary>
        public static void Reload()
        {
            s_Loaded = false;
            EnsureLoaded();
            Changed?.Invoke(SettingsArea.All);
        }

        static void EnsureLoaded()
        {
            if (s_Loaded)
                return;

            s_Loaded = true;
            s_MusicVolume = ReadVolume(k_MusicKey, DefaultMusicVolume);
            s_AmbienceVolume = ReadVolume(k_AmbienceKey, DefaultAmbienceVolume);
            s_EffectsVolume = ReadVolume(k_EffectsKey, DefaultEffectsVolume);
            s_InterfaceVolume = ReadVolume(k_InterfaceKey, DefaultInterfaceVolume);
            s_HapticsEnabled = PlayerPrefs.GetInt(k_HapticsKey, 1) != 0;
            s_HapticStrength = ReadVolume(k_HapticStrengthKey, DefaultHapticStrength);
            s_ReduceFlashing = PlayerPrefs.GetInt(k_ReduceFlashingKey, 0) != 0;
            s_ReduceMotion = PlayerPrefs.GetInt(k_ReduceMotionKey, 0) != 0;
            s_SupernaturalEvents = PlayerPrefs.GetInt(k_SupernaturalKey, 1) != 0;
            s_LargeText = PlayerPrefs.GetInt(k_LargeTextKey, 0) != 0;
        }

        static float ReadVolume(string key, float fallback)
        {
            return ClampOr(PlayerPrefs.GetFloat(key, fallback), 0f, 1f, fallback);
        }

        static float ClampOr(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return fallback;
            return Mathf.Clamp(value, min, max);
        }

        static void SetFloat(ref float field, float value, SettingsArea area)
        {
            EnsureLoaded();
            value = ClampOr(value, 0f, 1f, field);
            if (Mathf.Approximately(field, value))
                return;
            field = value;
            MarkDirty(area);
        }

        static void SetBool(ref bool field, bool value, SettingsArea area)
        {
            EnsureLoaded();
            if (field == value)
                return;
            field = value;
            MarkDirty(area);
        }

        static void MarkDirty(SettingsArea area)
        {
            s_Dirty = true;
            s_SaveAt = Time.unscaledTime + SaveDelay;
            MenuSettingsSaver.Wake();
            Changed?.Invoke(area);
        }
    }
}
