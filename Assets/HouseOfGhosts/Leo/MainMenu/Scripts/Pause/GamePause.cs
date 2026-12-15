using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Implement on any gameplay component that must do extra work when the game pauses
    /// (e.g. something that runs on unscaled time or real-time audio). Register with <see cref="GamePause.Register"/>.
    /// </summary>
    public interface IGamePauseHandler
    {
        void OnGamePaused();
        void OnGameResumed();
    }

    /// <summary>Why the game is paused. Training only credits pauses the player chose.</summary>
    public enum PauseSource
    {
        Player,
        /// <summary>Headset taken off, app lost focus or was suspended.</summary>
        Automatic,
    }

    /// <summary>
    /// Central pause state for gameplay scenes.
    /// Pausing: stores and zeroes Time.timeScale (freezes Update/physics/animation/NavMesh/WaitForSeconds on scaled time),
    /// pauses gameplay audio through AudioListener.pause (menu sounds ignore it), blocks new grabs and trigger
    /// "activate" on held objects, keeps the ArmsVR arms tracking on unscaled time, and notifies registered handlers.
    /// Headset and controller tracking are never touched.
    /// Resuming restores the previous time scale and keeps grabs/activation blocked for a short moment, so the trigger
    /// press on RESUME cannot fire a held object.
    /// </summary>
    public static class GamePause
    {
        const float k_ResumeInteractionGuard = 0.35f;

        static readonly List<IGamePauseHandler> s_Handlers = new List<IGamePauseHandler>();
        static readonly List<XRBaseInteractor> s_LockedInteractors = new List<XRBaseInteractor>();
        static readonly List<XRBaseInputInteractor> s_ActivateBlocked = new List<XRBaseInputInteractor>();
        static readonly InteractionLock s_Lock = new InteractionLock();

        static float s_PreviousTimeScale = 1f;
        static float s_InteractionUnlockTime;

        public static bool IsPaused { get; private set; }

        /// <summary>Why the current (or last) pause started.</summary>
        public static PauseSource Source { get; private set; }

        public static event Action Paused;
        public static event Action Resumed;

        public static void Register(IGamePauseHandler handler)
        {
            if (handler != null && !s_Handlers.Contains(handler))
                s_Handlers.Add(handler);
        }

        public static void Unregister(IGamePauseHandler handler)
        {
            s_Handlers.Remove(handler);
        }

        public static void Pause() => Pause(PauseSource.Player);

        public static void Pause(PauseSource source)
        {
            if (IsPaused)
                return;

            IsPaused = true;
            Source = source;
            s_PreviousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            ArmsVRController.UseUnscaledTime = true;
            LockInteractors();

            Notify(true);
            Paused?.Invoke();
        }

        public static void Resume()
        {
            if (!IsPaused)
                return;

            IsPaused = false;
            // Only restore if nobody else changed the time scale while we were paused.
            if (Mathf.Approximately(Time.timeScale, 0f))
                Time.timeScale = s_PreviousTimeScale;
            AudioListener.pause = false;
            ArmsVRController.UseUnscaledTime = false;
            s_InteractionUnlockTime = Time.unscaledTime + k_ResumeInteractionGuard;

            Notify(false);
            Resumed?.Invoke();
        }

        /// <summary>Resumes and clears every pause side effect immediately (scene loads, quitting, safety net).</summary>
        public static void ForceResume()
        {
            Resume();
            s_InteractionUnlockTime = 0f;
            UnlockInteractors();
            if (Mathf.Approximately(Time.timeScale, 0f))
                Time.timeScale = 1f;
            AudioListener.pause = false;
            ArmsVRController.UseUnscaledTime = false;
        }

        /// <summary>True while new grabs are blocked (paused, or just after resuming).</summary>
        public static bool InteractionLocked => IsPaused || Time.unscaledTime < s_InteractionUnlockTime;

        /// <summary>Call every frame from the pause menu; releases the post-resume interaction guard when it expires.</summary>
        public static void Tick()
        {
            if (!IsPaused && s_LockedInteractors.Count > 0 && Time.unscaledTime >= s_InteractionUnlockTime)
                UnlockInteractors();
        }

        static void Notify(bool paused)
        {
            for (var i = s_Handlers.Count - 1; i >= 0; i--)
            {
                var handler = s_Handlers[i];
                if (handler == null || (handler is UnityEngine.Object unityObject && unityObject == null))
                {
                    s_Handlers.RemoveAt(i);
                    continue;
                }
                try
                {
                    if (paused)
                        handler.OnGamePaused();
                    else
                        handler.OnGameResumed();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        static void LockInteractors()
        {
            UnlockInteractors();
            var interactors = UnityEngine.Object.FindObjectsByType<XRBaseInteractor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var interactor in interactors)
            {
                interactor.hoverFilters.Add(s_Lock);
                interactor.selectFilters.Add(s_Lock);
                s_LockedInteractors.Add(interactor);
                if (interactor is XRBaseInputInteractor inputInteractor && inputInteractor.allowActivate)
                {
                    inputInteractor.allowActivate = false;
                    s_ActivateBlocked.Add(inputInteractor);
                }
            }
        }

        static void UnlockInteractors()
        {
            foreach (var interactor in s_LockedInteractors)
            {
                if (interactor == null)
                    continue;
                interactor.hoverFilters.Remove(s_Lock);
                interactor.selectFilters.Remove(s_Lock);
            }
            s_LockedInteractors.Clear();
            foreach (var interactor in s_ActivateBlocked)
            {
                if (interactor != null)
                    interactor.allowActivate = true;
            }
            s_ActivateBlocked.Clear();
        }

        /// <summary>Rejects new hovers/selections of world objects; objects already held stay held. UI is not affected.</summary>
        sealed class InteractionLock : IXRHoverFilter, IXRSelectFilter
        {
            public bool canProcess => InteractionLocked;

            public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
            {
                return interactor is IXRSelectInteractor selector && interactable is IXRSelectInteractable selectable && selector.IsSelecting(selectable);
            }

            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
            {
                return interactor.IsSelecting(interactable);
            }
        }
    }
}
