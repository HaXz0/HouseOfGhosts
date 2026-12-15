using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Makes the pause menu the only thing the controllers can use while it is open, and makes sure both hands can
    /// really click it, also while they hold something.
    /// <list type="bullet">
    /// <item>XRI's near-far interactor normally switches its UI ray off while the hand holds an object
    /// (<c>blockUIOnInteractableSelection</c>) or is next to something grabbable (near casting wins). While paused, near
    /// casting is off and UI is not blocked by a held object, so a held flashlight stays in the hand and the same hand
    /// can still press Resume. The real XRI UI ray does the click; nothing is faked.</item>
    /// <item>Every other world-space menu (training terminals, the wrist card) stops receiving the pointer, so a
    /// click can never land on a panel behind the pause menu.</item>
    /// </list>
    /// Everything is put back exactly as it was when the pause menu closes. Only used by <see cref="PauseMenuController"/>,
    /// so it only affects scenes that opted in to the pause menu.
    /// </summary>
    public sealed class PauseInputScope
    {
        struct InteractorState
        {
            public NearFarInteractor interactor;
            public bool nearCasting;
            public bool blockUI;
        }

        readonly List<InteractorState> m_Interactors = new List<InteractorState>(4);
        readonly List<Behaviour> m_Raycasters = new List<Behaviour>(16);
        Transform m_Keep;

        /// <summary>True while a pause menu owns the controllers (read by the laser pointer).</summary>
        public static bool UiOnly { get; private set; }

        public bool Active { get; private set; }

        /// <summary>Takes the controllers for the menu under <paramref name="keep"/>. Calling it again only picks up new controllers or panels.</summary>
        public void Begin(Transform keep)
        {
            m_Keep = keep;
            Active = true;
            UiOnly = true;
            Refresh();
        }

        /// <summary>Picks up controllers and world menus that appeared while paused (e.g. a controller reconnected).</summary>
        public void Refresh()
        {
            if (!Active)
                return;

            var interactors = Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var interactor in interactors)
            {
                if (Contains(interactor))
                    continue;
                m_Interactors.Add(new InteractorState
                {
                    interactor = interactor,
                    nearCasting = interactor.enableNearCasting,
                    blockUI = interactor.blockUIOnInteractableSelection,
                });
                interactor.enableNearCasting = false;
                interactor.blockUIOnInteractableSelection = false;
            }

            Collect(Object.FindObjectsByType<TrackedDeviceGraphicRaycaster>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            Collect(Object.FindObjectsByType<GraphicRaycaster>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        }

        void Collect(Behaviour[] raycasters)
        {
            foreach (var raycaster in raycasters)
            {
                if (raycaster == null || !raycaster.enabled || m_Raycasters.Contains(raycaster))
                    continue;
                if (m_Keep != null && raycaster.transform.IsChildOf(m_Keep))
                    continue;
                // Screen-space canvases (the loading fader) are not pointed at; leave them alone.
                var canvas = raycaster.GetComponent<Canvas>();
                if (canvas != null && canvas.renderMode != RenderMode.WorldSpace)
                    continue;
                raycaster.enabled = false;
                m_Raycasters.Add(raycaster);
            }
        }

        bool Contains(NearFarInteractor interactor)
        {
            foreach (var state in m_Interactors)
            {
                if (state.interactor == interactor)
                    return true;
            }
            return false;
        }

        /// <summary>Gives everything back. Safe to call more than once.</summary>
        public void End()
        {
            foreach (var state in m_Interactors)
            {
                if (state.interactor == null)
                    continue;
                state.interactor.enableNearCasting = state.nearCasting;
                state.interactor.blockUIOnInteractableSelection = state.blockUI;
            }
            m_Interactors.Clear();
            foreach (var raycaster in m_Raycasters)
            {
                if (raycaster != null)
                    raycaster.enabled = true;
            }
            m_Raycasters.Clear();
            Active = false;
            UiOnly = false;
            m_Keep = null;
        }

        public int InteractorCount => m_Interactors.Count;
        public int BlockedPanelCount => m_Raycasters.Count;
    }
}
