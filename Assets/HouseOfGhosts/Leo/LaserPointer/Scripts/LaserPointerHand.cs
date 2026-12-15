using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace HouseOfGhosts.Pointer
{
    /// <summary>What the pointer of one hand is doing right now.</summary>
    public enum LaserPointerState
    {
        /// <summary>Not shown: nothing to point at, or the hand is busy holding something.</summary>
        Hidden,
        /// <summary>On a menu, but not on anything that reacts.</summary>
        Aiming,
        /// <summary>On a part of a menu that receives the pointer, such as a button.</summary>
        OnUI,
        /// <summary>On an object that can be grabbed from a distance (only when the pointer is not limited to UI).</summary>
        OnInteractable,
        /// <summary>Holding an object from a distance.</summary>
        Holding,
    }

    /// <summary>
    /// The beam and the cursor of one hand. Reads where XRI's near-far interactor points and draws it; it never changes
    /// what the interactor hits, so what you see is exactly what a trigger press will click.
    /// Created and updated by <see cref="LaserPointer"/>.
    /// </summary>
    public sealed class LaserPointerHand
    {
        static readonly int k_CoreColor = Shader.PropertyToID("_CoreColor");
        static readonly int k_GlowColor = Shader.PropertyToID("_GlowColor");
        static readonly int k_RimColor = Shader.PropertyToID("_RimColor");
        static readonly int k_Alpha = Shader.PropertyToID("_Alpha");
        static readonly int k_CoreWidth = Shader.PropertyToID("_CoreWidth");
        static readonly int k_Length = Shader.PropertyToID("_Length");
        static readonly int k_StartFade = Shader.PropertyToID("_StartFade");
        static readonly int k_EndBrightness = Shader.PropertyToID("_EndBrightness");
        static readonly int k_Shimmer = Shader.PropertyToID("_Shimmer");
        static readonly int k_Phase = Shader.PropertyToID("_Phase");
        static readonly int k_Hover = Shader.PropertyToID("_Hover");
        static readonly int k_Press = Shader.PropertyToID("_Press");
        static readonly int k_Ripple = Shader.PropertyToID("_Ripple");

        // The beam shader makes one wave of light every 2*pi/7 metres; see LaserPointerBeam.shader.
        const float k_ShimmerWaveNumber = 7f;
        const float k_FallbackCastDistance = 10f;

        static Mesh s_Quad;

        readonly NearFarInteractor m_Interactor;
        readonly ICurveInteractionDataProvider m_Curve;
        readonly GameObject m_Root;
        readonly LineRenderer m_Beam;
        readonly MeshRenderer m_Cursor;
        readonly Transform m_CursorTransform;
        readonly Material m_BeamMaterial;
        readonly Material m_CursorMaterial;

        LaserPointerStyle m_AppliedStyle;
        int m_AppliedVersion = -1;

        Vector3 m_RayOrigin;
        Vector3 m_RayDirection = Vector3.forward;
        Vector3 m_End;
        Vector3 m_Normal = Vector3.back;
        float m_Alpha;
        float m_Hover;
        float m_Press;
        float m_Ripple;
        float m_Phase;
        bool m_WasPressed;

        GameObject m_LastUIObject;
        GameObject m_LastHandler;
        Selectable m_LastSelectable;

        public NearFarInteractor Interactor => m_Interactor;
        public LaserPointerState State { get; private set; }
        /// <summary>True while the pointer is on something that reacts to a press.</summary>
        public bool IsOverClickable { get; private set; }
        /// <summary>True while anything of this pointer is drawn, including while it fades out.</summary>
        public bool IsVisible => m_Alpha > 0.001f;
        public float Opacity => m_Alpha;
        public float PressAmount => m_Press;
        public float HoverAmount => m_Hover;
        /// <summary>Where the cursor is, in world space. Only meaningful while the pointer is visible.</summary>
        public Vector3 CursorPosition => m_End;
        public LineRenderer Beam => m_Beam;
        public MeshRenderer Cursor => m_Cursor;

        public LaserPointerHand(NearFarInteractor interactor, Transform parent, LaserPointerStyle style)
        {
            m_Interactor = interactor;
            m_Curve = interactor;

            m_Root = new GameObject("Laser Pointer " + interactor.handedness);
            m_Root.transform.SetParent(parent, false);
            m_Root.layer = interactor.gameObject.layer;

            m_BeamMaterial = new Material(style.BeamShader) { name = "Laser Pointer Beam (runtime)", hideFlags = HideFlags.HideAndDontSave };
            m_CursorMaterial = new Material(style.CursorShader) { name = "Laser Pointer Cursor (runtime)", hideFlags = HideFlags.HideAndDontSave };

            var beamObject = new GameObject("Beam");
            beamObject.transform.SetParent(m_Root.transform, false);
            beamObject.layer = m_Root.layer;
            m_Beam = beamObject.AddComponent<LineRenderer>();
            m_Beam.useWorldSpace = true;
            m_Beam.positionCount = 2;
            m_Beam.alignment = LineAlignment.View;
            m_Beam.textureMode = LineTextureMode.Stretch;
            m_Beam.numCapVertices = 0;
            m_Beam.numCornerVertices = 0;
            m_Beam.startColor = m_Beam.endColor = Color.white;
            m_Beam.sharedMaterial = m_BeamMaterial;
            SetUpRenderer(m_Beam);

            var cursorObject = new GameObject("Cursor");
            cursorObject.transform.SetParent(m_Root.transform, false);
            cursorObject.layer = m_Root.layer;
            cursorObject.AddComponent<MeshFilter>().sharedMesh = Quad;
            m_Cursor = cursorObject.AddComponent<MeshRenderer>();
            m_Cursor.sharedMaterial = m_CursorMaterial;
            SetUpRenderer(m_Cursor);
            m_CursorTransform = cursorObject.transform;

            ApplyStyle(style);
        }

        static void SetUpRenderer(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = false;
            renderer.enabled = false;
        }

        static Mesh Quad
        {
            get
            {
                if (s_Quad != null)
                    return s_Quad;

                s_Quad = new Mesh { name = "Laser Pointer Cursor", hideFlags = HideFlags.HideAndDontSave };
                s_Quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) });
                s_Quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
                s_Quad.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
                s_Quad.RecalculateBounds();
                return s_Quad;
            }
        }

        public void Dispose()
        {
            if (m_Root != null)
                Object.Destroy(m_Root);
            Object.Destroy(m_BeamMaterial);
            Object.Destroy(m_CursorMaterial);
        }

        void ApplyStyle(LaserPointerStyle style)
        {
            m_AppliedStyle = style;
            m_AppliedVersion = style.Version;

            m_BeamMaterial.SetColor(k_CoreColor, style.core);
            m_BeamMaterial.SetColor(k_GlowColor, style.glow);
            m_BeamMaterial.SetColor(k_RimColor, style.rim);
            m_BeamMaterial.SetFloat(k_CoreWidth, style.beamCore);
            m_BeamMaterial.SetFloat(k_StartFade, style.beamStartFade);
            m_BeamMaterial.SetFloat(k_EndBrightness, style.beamEndBrightness);
            m_BeamMaterial.SetFloat(k_Shimmer, style.shimmer);
            m_CursorMaterial.SetColor(k_CoreColor, style.core);
            m_CursorMaterial.SetColor(k_GlowColor, style.glow);
            m_CursorMaterial.SetColor(k_RimColor, style.rim);

            m_Beam.sortingOrder = style.sortingOrder;
            m_Cursor.sortingOrder = style.sortingOrder + 1;
        }

        /// <summary>
        /// Call once per frame after XRI and the UI have updated (LateUpdate). <paramref name="eye"/> is the head position;
        /// beam width and cursor size follow the distance to it so both look the same at any range.
        /// </summary>
        public void Tick(float deltaTime, Vector3 eye, LaserPointerStyle style, bool uiOnly, bool showOnUI, bool showOnInteractable)
        {
            if (style != m_AppliedStyle || style.Version != m_AppliedVersion)
                ApplyStyle(style);

            var state = Resolve(style, uiOnly, showOnUI, showOnInteractable, out var clickable);
            State = state;
            IsOverClickable = clickable;

            var target = state == LaserPointerState.Hidden ? 0f : state == LaserPointerState.Aiming ? style.aimOpacity : 1f;
            var time = target > m_Alpha ? style.fadeInTime : style.fadeOutTime;
            m_Alpha = time > 0f ? Mathf.MoveTowards(m_Alpha, target, deltaTime / time) : target;

            if (m_Alpha <= 0.001f)
            {
                m_Alpha = 0f;
                m_Hover = m_Press = m_Ripple = 0f;
                m_WasPressed = false;
                if (m_Beam.enabled)
                    m_Beam.enabled = false;
                if (m_Cursor.enabled)
                    m_Cursor.enabled = false;
                return;
            }

            var onUI = state == LaserPointerState.OnUI || state == LaserPointerState.Aiming;
            var pressed = onUI && m_Interactor.uiPressInput.ReadIsPerformed();
            if (pressed && !m_WasPressed && clickable)
                m_Ripple = 0.0001f;
            m_WasPressed = pressed;

            m_Hover = Damp(m_Hover, clickable || state == LaserPointerState.OnInteractable ? 1f : 0f, style.hoverSpeed, deltaTime);
            m_Press = Damp(m_Press, pressed ? 1f : 0f, style.pressSpeed, deltaTime);
            if (m_Ripple > 0f)
            {
                m_Ripple += deltaTime / style.rippleTime;
                if (m_Ripple >= 1f)
                    m_Ripple = 0f;
            }

            m_Phase = Mathf.Repeat(m_Phase + deltaTime * style.shimmerSpeed * k_ShimmerWaveNumber, Mathf.PI * 2f);
            Draw(eye, style);
        }

        static float Damp(float current, float target, float speed, float deltaTime)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * deltaTime));
        }

        LaserPointerState Resolve(LaserPointerStyle style, bool uiOnly, bool showOnUI, bool showOnInteractable, out bool clickable)
        {
            clickable = false;
            if (m_Interactor == null || !m_Interactor.isActiveAndEnabled)
                return LaserPointerState.Hidden;

            var caster = m_Interactor.farInteractionCaster;
            if (caster == null || !caster.isInitialized)
                return LaserPointerState.Hidden;

            var origin = caster.effectiveCastOrigin;
            if (origin == null)
                return LaserPointerState.Hidden;

            // While fading out the beam keeps leaving from the hand, so follow the hand in every state.
            m_RayOrigin = origin.position;
            m_RayDirection = origin.forward;

            // Pause menu open (UI-only): the pause menu lets a hand that holds something still use the menu, so show the
            // pointer on the menu from the real UI raycast even though XRI's curve is inactive while holding.
            if (uiOnly && showOnUI && (m_Interactor.hasSelection || !m_Curve.isActive) &&
                m_Interactor.TryGetCurrentUIRaycastResult(out var uiHit) && uiHit.gameObject != null)
            {
                m_End = uiHit.worldPosition;
                m_Normal = uiHit.worldNormal.sqrMagnitude > 0.5f ? uiHit.worldNormal : -m_RayDirection;
                clickable = IsClickable();
                return LaserPointerState.OnUI;
            }

            // False while the hand is next to something it can grab or is holding something: XRI then switches the
            // far ray off, so a press would not reach the menu either.
            if (!m_Curve.isActive)
                return LaserPointerState.Hidden;

            if (m_Interactor.hasSelection)
            {
                if (!showOnInteractable || m_Interactor.TryGetCurveEndPoint(out var held, true) == EndPointType.None)
                    return LaserPointerState.Hidden;

                m_End = held;
                m_Normal = -m_RayDirection;
                return LaserPointerState.Holding;
            }

            var type = m_Interactor.TryGetCurveEndPoint(out var end);
            if (type == EndPointType.UI && showOnUI)
            {
                m_End = end;
                m_Interactor.TryGetCurveEndNormal(out m_Normal);
                clickable = IsClickable();
                return LaserPointerState.OnUI;
            }

            if (type == EndPointType.ValidCastHit && showOnInteractable && !uiOnly)
            {
                m_End = end;
                m_Interactor.TryGetCurveEndNormal(out m_Normal);
                return LaserPointerState.OnInteractable;
            }

            var maxDistance = caster is CurveInteractionCaster curve ? curve.castDistance : k_FallbackCastDistance;
            if (showOnUI && LaserPointerCanvases.TryAim(m_RayOrigin, m_RayDirection, maxDistance, style.aimMargin, out end, out var normal))
            {
                m_End = end;
                m_Normal = normal;
                return LaserPointerState.Aiming;
            }

            return LaserPointerState.Hidden;
        }

        // Clickable means: the UI element under the pointer, or one of its parents, handles a press or a drag and is
        // not disabled. The lookup only runs when the pointer moves onto another element.
        bool IsClickable()
        {
            if (!m_Interactor.TryGetCurrentUIRaycastResult(out var result) || result.gameObject == null)
            {
                m_LastUIObject = null;
                return false;
            }

            if (result.gameObject != m_LastUIObject)
            {
                m_LastUIObject = result.gameObject;
                m_LastHandler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(m_LastUIObject);
                if (m_LastHandler == null)
                    m_LastHandler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(m_LastUIObject);
                if (m_LastHandler == null)
                    m_LastHandler = ExecuteEvents.GetEventHandler<IDragHandler>(m_LastUIObject);
                m_LastSelectable = m_LastHandler != null ? m_LastHandler.GetComponent<Selectable>() : null;
            }

            if (m_LastHandler == null)
                return false;

            return m_LastSelectable == null || m_LastSelectable.IsInteractable();
        }

        void Draw(Vector3 eye, LaserPointerStyle style)
        {
            var start = m_RayOrigin + m_RayDirection * style.beamStartOffset;
            var length = Vector3.Distance(start, m_End);

            // Too short to read as a beam when the hand is almost on the menu; the cursor is enough then.
            var showBeam = length > 0.05f && Vector3.Dot(m_End - start, m_RayDirection) > 0f;
            if (showBeam)
            {
                m_Beam.SetPosition(0, start);
                m_Beam.SetPosition(1, m_End);
                m_Beam.startWidth = Width(Vector3.Distance(eye, start), style);
                m_Beam.endWidth = Width(Vector3.Distance(eye, m_End), style);
                m_BeamMaterial.SetFloat(k_Length, length);
                m_BeamMaterial.SetFloat(k_Alpha, m_Alpha);
                m_BeamMaterial.SetFloat(k_Press, m_Press);
                m_BeamMaterial.SetFloat(k_Phase, m_Phase);
            }

            if (m_Beam.enabled != showBeam)
                m_Beam.enabled = showBeam;

            var showCursor = State != LaserPointerState.Holding;
            if (showCursor)
            {
                var normal = m_Normal.sqrMagnitude > 0.5f ? m_Normal : -m_RayDirection;
                // Always lift the cursor toward the side the hand is on.
                if (Vector3.Dot(normal, m_RayDirection) > 0f)
                    normal = -normal;

                var radius = Mathf.Clamp(Vector3.Distance(eye, m_End) * style.cursorRadiusPerMetre, style.cursorMinRadius, style.cursorMaxRadius);
                var parentScale = Mathf.Max(m_Root.transform.lossyScale.x, 0.0001f);
                var up = Mathf.Abs(normal.y) > 0.99f ? Vector3.forward : Vector3.up;
                m_CursorTransform.SetPositionAndRotation(m_End + normal * style.cursorLift, Quaternion.LookRotation(-normal, up));
                m_CursorTransform.localScale = Vector3.one * (radius * 2f / parentScale);
                m_CursorMaterial.SetFloat(k_Alpha, m_Alpha);
                m_CursorMaterial.SetFloat(k_Hover, m_Hover);
                m_CursorMaterial.SetFloat(k_Press, m_Press);
                m_CursorMaterial.SetFloat(k_Ripple, m_Ripple);
            }

            if (m_Cursor.enabled != showCursor)
                m_Cursor.enabled = showCursor;
        }

        static float Width(float distanceToEye, LaserPointerStyle style)
        {
            return Mathf.Clamp(distanceToEye * style.beamWidthPerMetre, style.beamMinWidth, style.beamMaxWidth);
        }
    }
}
