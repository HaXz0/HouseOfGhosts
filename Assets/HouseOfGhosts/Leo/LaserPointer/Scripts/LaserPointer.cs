using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace HouseOfGhosts.Pointer
{
    /// <summary>
    /// The House of Ghosts laser pointer: a bright beam with a dark rim and a cursor that lies on the menu, drawn on
    /// top of every menu. It replaces the thin line that ships with the XR Interaction Toolkit, which this component
    /// removes from the rig when it starts.
    /// Lives on the XR Origin. <see cref="PhysicsPlayerRig"/> adds it automatically, so every scene that uses the
    /// ArmsVR rig gets it. The look is set in the LaserPointerStyle asset; what the pointer may be used on is set by
    /// <see cref="InteractorRayVisibility"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LaserPointer : MonoBehaviour
    {
        const float k_CanvasScanInterval = 0.25f;
        const float k_RigScanInterval = 1f;

        [Tooltip("Leave empty to use the asset in Resources/HouseOfGhostsLaserPointer.")]
        [SerializeField] LaserPointerStyle style;

        static readonly List<NearFarInteractor> s_Interactors = new List<NearFarInteractor>();
        static readonly List<CurveVisualController> s_DefaultVisuals = new List<CurveVisualController>();
        static readonly List<Component> s_HostComponents = new List<Component>();

        readonly List<LaserPointerHand> m_Hands = new List<LaserPointerHand>(2);
        XROrigin m_Origin;
        InteractorRayVisibility m_Rules;
        Transform m_Root;
        float m_NextCanvasScan;
        float m_NextRigScan;

        public LaserPointerStyle Style => style != null ? style : LaserPointerStyle.Current;
        public int HandCount => m_Hands.Count;
        public LaserPointerHand GetHand(int index) => m_Hands[index];

        /// <summary>Adds the pointer to an XR Origin that does not have it yet.</summary>
        public static LaserPointer Install(GameObject xrOrigin)
        {
            return xrOrigin.TryGetComponent(out LaserPointer pointer) ? pointer : xrOrigin.AddComponent<LaserPointer>();
        }

        void OnEnable()
        {
            m_Origin = GetComponent<XROrigin>();
            m_NextCanvasScan = 0f;
            ScanRig();
        }

        void OnDisable()
        {
            foreach (var hand in m_Hands)
                hand.Dispose();
            m_Hands.Clear();
            if (m_Root != null)
                Destroy(m_Root.gameObject);
            m_Root = null;
        }

        void ScanRig()
        {
            m_NextRigScan = Time.unscaledTime + k_RigScanInterval;
            TryGetComponent(out m_Rules);
            GetComponentsInChildren(true, s_Interactors);
            foreach (var interactor in s_Interactors)
            {
                if (HasHand(interactor))
                    continue;

                RemoveDefaultVisual(interactor);
                if (m_Root == null)
                {
                    m_Root = new GameObject("Laser Pointers").transform;
                    m_Root.SetParent(transform, false);
                }
                m_Hands.Add(new LaserPointerHand(interactor, m_Root, Style));
            }
            s_Interactors.Clear();
        }

        bool HasHand(NearFarInteractor interactor)
        {
            foreach (var hand in m_Hands)
            {
                if (hand.Interactor == interactor)
                    return true;
            }

            return false;
        }

        // XRI's own ray (a CurveVisualController with a LineRenderer) sits in a shared package prefab that cannot be
        // edited here, so it is taken out of the running rig instead. Nothing else in XRI refers to it.
        static void RemoveDefaultVisual(NearFarInteractor interactor)
        {
            interactor.GetComponentsInChildren(true, s_DefaultVisuals);
            foreach (var visual in s_DefaultVisuals)
            {
                var host = visual.gameObject;
                var line = visual.lineRenderer;
                // In the XRI prefab the ray has a child object of its own ("LineVisual") that holds nothing but the
                // ray and the sorting group that drew it over the menus: remove all of it.
                var hostIsOnlyTheRay = host != interactor.gameObject && host.transform.childCount == 0;
                host.GetComponents(s_HostComponents);
                foreach (var component in s_HostComponents)
                {
                    if (!(component is Transform) && component != visual && component != line && !(component is SortingGroup))
                        hostIsOnlyTheRay = false;
                }
                s_HostComponents.Clear();
                Destroy(visual);
                if (line != null)
                    Destroy(line);
                if (hostIsOnlyTheRay)
                    Destroy(host);
            }
            s_DefaultVisuals.Clear();
        }

        void LateUpdate()
        {
            var now = Time.unscaledTime;
            // Controllers that are added to the rig later (reconnected, replaced) get their pointer too. This used to
            // rescan only when there were no hands at all, so a second controller that appeared later never got one.
            if (now >= m_NextRigScan)
                ScanRig();

            if (m_Hands.Count == 0)
                return;

            if (now >= m_NextCanvasScan)
            {
                m_NextCanvasScan = now + k_CanvasScanInterval;
                LaserPointerCanvases.Refresh();
                if (m_Rules == null)
                    TryGetComponent(out m_Rules);
            }

            var head = m_Origin != null ? m_Origin.Camera : null;
            if (head == null)
                head = Camera.main;
            var eye = head != null ? head.transform.position : transform.position;

            var hasRules = m_Rules != null && m_Rules.isActiveAndEnabled;
            // The pause menu owns the controllers while it is open: menu pointer only, never a beam to world objects.
            var uiOnly = (hasRules && m_Rules.UiOnly) || HouseOfGhosts.Menu.PauseInputScope.UiOnly;
            var showOnUI = !hasRules || m_Rules.ShowOnUI;
            var showOnInteractable = !hasRules || m_Rules.ShowOnInteractable;

            // Unscaled time: the pointer has to keep working in the pause menu, where time stands still.
            var deltaTime = Time.unscaledDeltaTime;
            var pointerStyle = Style;
            for (var index = m_Hands.Count - 1; index >= 0; index--)
            {
                var hand = m_Hands[index];
                if (hand.Interactor == null)
                {
                    hand.Dispose();
                    m_Hands.RemoveAt(index);
                    continue;
                }

                hand.Tick(deltaTime, eye, pointerStyle, uiOnly, showOnUI, showOnInteractable);
            }
        }
    }
}
