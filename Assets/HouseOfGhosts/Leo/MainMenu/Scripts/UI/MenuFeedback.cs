using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace HouseOfGhosts.Menu
{
    public enum MenuHaptic
    {
        Hover,
        Select,
        Toggle,
        SliderStep,
        Destructive,
        Invalid,
    }

    /// <summary>
    /// Sound + controller haptics for menu interactions. Haptics go only to the controller whose laser caused the event
    /// (read from the XR UI event data), are scaled by the haptic strength setting and are rate-limited per controller.
    /// </summary>
    public static class MenuFeedback
    {
        const float k_MinimumHapticInterval = 0.04f;

        static readonly Dictionary<Component, HapticImpulsePlayer> s_Players = new Dictionary<Component, HapticImpulsePlayer>();
        static Component s_LastInteractor;
        static float s_LastHapticTime = -1f;

        public static void Play(MenuSound sound, BaseEventData eventData, MenuHaptic haptic)
        {
            var audio = MenuAudio.Instance;
            if (audio != null)
                audio.PlayInterface(sound);
            Haptic(eventData, haptic);
        }

        public static void Sound(MenuSound sound)
        {
            var audio = MenuAudio.Instance;
            if (audio != null)
                audio.PlayInterface(sound);
        }

        public static void Haptic(BaseEventData eventData, MenuHaptic haptic)
        {
            if (!MenuSettings.HapticsEnabled || MenuSettings.HapticStrength <= 0.001f)
                return;
            if (!(eventData is TrackedDeviceEventData trackedData) || !(trackedData.interactor is Component interactor) || interactor == null)
                return;

            var now = Time.unscaledTime;
            if (interactor == s_LastInteractor && now - s_LastHapticTime < k_MinimumHapticInterval)
                return;
            s_LastInteractor = interactor;
            s_LastHapticTime = now;

            // Same route as the flashlight pickup haptics: the controller's HapticImpulsePlayer.
            if (s_Players.Count > 16)
                s_Players.Clear();
            if (!s_Players.TryGetValue(interactor, out var player) || player == null)
            {
                player = interactor.GetComponentInParent<HapticImpulsePlayer>();
                s_Players[interactor] = player;
            }
            if (player == null)
                return;

            GetPulse(haptic, out var amplitude, out var duration);
            player.SendHapticImpulse(Mathf.Clamp01(amplitude * MenuSettings.HapticStrength), duration);
        }

        /// <summary>Base pulse per interaction type, before the player's haptic strength is applied.</summary>
        public static void GetPulse(MenuHaptic haptic, out float amplitude, out float duration)
        {
            switch (haptic)
            {
                case MenuHaptic.Hover: amplitude = 0.12f; duration = 0.02f; break;
                case MenuHaptic.Select: amplitude = 0.35f; duration = 0.05f; break;
                case MenuHaptic.Toggle: amplitude = 0.3f; duration = 0.04f; break;
                case MenuHaptic.SliderStep: amplitude = 0.1f; duration = 0.015f; break;
                case MenuHaptic.Destructive: amplitude = 0.55f; duration = 0.09f; break;
                default: amplitude = 0.25f; duration = 0.12f; break;
            }
        }
    }
}
