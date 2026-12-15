using System;
using HouseOfGhosts.Menu;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Watches one real gameplay outcome and reports when it happened. It listens to the production components
    /// (XR grab events, Leo's flashlight, belt slots and pause system, Khamid's pistol and ghost targets, the range and
    /// the lab) and never to raw controller buttons, so an exercise only completes when the action really worked.
    /// It does nothing until a module arms it.
    /// </summary>
    public sealed class TrainingObjective : MonoBehaviour
    {
        public enum Kind
        {
            ReachZone,
            Grab,
            Release,
            HandSwap,
            FlashlightOn,
            FlashlightOff,
            FlashlightUv,
            Holster,
            Unholster,
            RotatePart,
            SlidePart,
            LightToggled,
            PauseMenuUsed,
            ComfortChanged,
            Turn,
            Teleport,
            PistolShot,
            PistolSlideRacked,
            PistolMagazineInserted,
            TargetHit,
            RangeChallengeFinished,
            GhostIlluminated,
            GhostCaptured,
            LabScenarioCompleted,
            InvestigationFinished,
            EquipmentRecalled,
        }

        [Tooltip("Must match an objective id in the module definition.")]
        public string objectiveId;
        public Kind kind;

        [Header("Used by some kinds")]
        public TrainingZone zone;
        public XRGrabInteractable[] grabbables = Array.Empty<XRGrabInteractable>();
        public FlashlightController flashlight;
        public BeltSlot beltSlot;
        [Tooltip("Hinge or drawer that must move (RotatePart: degrees, SlidePart: metres).")]
        public Transform movingPart;
        public Light lamp;
        public RangeController range;
        public GhostTarget[] ghosts = Array.Empty<GhostTarget>();
        public GhostLabController lab;
        public InvestigationSimulationController investigation;
        [Tooltip("Degrees, metres or seconds depending on the kind.")]
        public float threshold = 1f;
        [Min(1)] public int count = 1;
        [Tooltip("Turn only. View: where the player looks (head, body or stick all count, so it works seated). " +
                 "Rig: only turning with the thumbstick counts.")]
        public TurnSource turnSource = TurnSource.View;

        public enum TurnSource
        {
            View,
            Rig,
        }

        /// <summary>A yaw change bigger than this in one frame is a tracking jump or recenter, not a turn.</summary>
        public const float MaxTurnStep = 120f;

        [Header("Guidance")]
        [Tooltip("What the highlight marker points at when the player needs help.")]
        public Transform[] highlightTargets = Array.Empty<Transform>();

        public event Action<TrainingObjective> Satisfied;

        public bool IsArmed => m_Armed;

        bool m_Armed;
        int m_Progress;
        float m_Accumulated;
        Quaternion m_StartRotation;
        Vector3 m_StartPosition;
        bool m_StartFlag;
        float m_LastYaw;
        float m_UnwrappedYaw;
        float m_MinYaw;
        float m_MaxYaw;
        bool m_RebaselineTurn;
        Vector3 m_LastOrigin;
        InteractorHandedness m_FirstHand;
        bool m_WasHeld;
        HolyPistolController m_Pistol;
        HolyPistolReloadController m_Reloader;

        /// <summary>False when the scene objects this step needs are missing; the module then skips it and says so.</summary>
        public bool IsAvailable
        {
            get
            {
                switch (kind)
                {
                    case Kind.Grab:
                    case Kind.Release:
                    case Kind.HandSwap:
                        return grabbables.Length > 0 && grabbables[0] != null;
                    case Kind.FlashlightOn:
                    case Kind.FlashlightOff:
                    case Kind.FlashlightUv:
                        return flashlight != null;
                    case Kind.Holster:
                    case Kind.Unholster:
                        return beltSlot != null;
                    case Kind.RotatePart:
                    case Kind.SlidePart:
                        return movingPart != null;
                    case Kind.LightToggled:
                        return lamp != null;
                    case Kind.PistolShot:
                    case Kind.PistolSlideRacked:
                    case Kind.PistolMagazineInserted:
                    case Kind.TargetHit:
                        return FindPistol() != null;
                    case Kind.RangeChallengeFinished:
                        return range != null;
                    case Kind.GhostIlluminated:
                    case Kind.GhostCaptured:
                        return ghosts.Length > 0 && ghosts[0] != null;
                    case Kind.LabScenarioCompleted:
                        return lab != null;
                    case Kind.InvestigationFinished:
                        return investigation != null;
                    default:
                        return true;
                }
            }
        }

        HolyPistolController FindPistol()
        {
            if (m_Pistol == null)
            {
                var relay = HolyPistolShotRelay.Instance;
                m_Pistol = relay != null && relay.FirstPistol != null ? relay.FirstPistol : FindFirstObjectByType<HolyPistolController>(FindObjectsInactive.Include);
                m_Reloader = m_Pistol != null ? m_Pistol.GetComponent<HolyPistolReloadController>() : null;
            }
            return m_Pistol;
        }

        void Awake()
        {
            enabled = false;
        }

        void OnDestroy()
        {
            Disarm();
        }

        /// <summary>Starts watching. Baselines are taken now, so only what happens after this counts.</summary>
        public void Arm()
        {
            if (m_Armed)
                Disarm();
            m_Armed = true;
            m_Progress = 0;
            m_Accumulated = 0f;
            m_WasHeld = false;
            m_FirstHand = InteractorHandedness.None;
            enabled = true;

            switch (kind)
            {
                case Kind.Grab:
                case Kind.Release:
                case Kind.HandSwap:
                    foreach (var grabbable in grabbables)
                    {
                        if (grabbable == null)
                            continue;
                        grabbable.selectEntered.AddListener(OnSelectEntered);
                        grabbable.selectExited.AddListener(OnSelectExited);
                    }
                    break;
                case Kind.FlashlightOn:
                case Kind.FlashlightOff:
                    m_StartFlag = flashlight != null && flashlight.IsOn;
                    break;
                case Kind.FlashlightUv:
                    if (flashlight != null)
                        flashlight.UvModeChanged += OnUvChanged;
                    break;
                case Kind.Holster:
                    if (beltSlot != null)
                        beltSlot.holstered.AddListener(Count);
                    break;
                case Kind.Unholster:
                    if (beltSlot != null)
                        beltSlot.unholstered.AddListener(Count);
                    break;
                case Kind.RotatePart:
                case Kind.SlidePart:
                    if (movingPart != null)
                    {
                        m_StartRotation = movingPart.localRotation;
                        m_StartPosition = movingPart.localPosition;
                    }
                    break;
                case Kind.LightToggled:
                    m_StartFlag = lamp != null && lamp.enabled;
                    break;
                case Kind.PauseMenuUsed:
                    m_StartFlag = false;
                    GamePause.Paused += OnPaused;
                    GamePause.Resumed += OnResumed;
                    break;
                case Kind.ComfortChanged:
                    ComfortSettings.Changed += OnComfortChanged;
                    break;
                case Kind.Turn:
                    ResetTurnSampling();
                    GamePause.Paused += OnTurnPaused;
                    GamePause.Resumed += OnTurnPaused;
                    break;
                case Kind.Teleport:
                    m_LastOrigin = TrainingPlayer.Origin != null ? TrainingPlayer.Origin.transform.position : Vector3.zero;
                    break;
                case Kind.PistolShot:
                case Kind.TargetHit:
                    HolyPistolShotRelay.ShotFired += OnShot;
                    break;
                case Kind.PistolSlideRacked:
                    if (FindPistol() != null)
                        m_Pistol.OnSlideRackedVfx += Count;
                    break;
                case Kind.PistolMagazineInserted:
                    FindPistol();
                    if (m_Reloader != null)
                        m_Reloader.onMagazineInserted.AddListener(Count);
                    break;
                case Kind.RangeChallengeFinished:
                    if (range != null)
                        range.ChallengeFinished += OnRangeFinished;
                    break;
                case Kind.GhostCaptured:
                    foreach (var ghost in ghosts)
                    {
                        if (ghost != null)
                            ghost.onGhostCaptured.AddListener(Count);
                    }
                    break;
                case Kind.LabScenarioCompleted:
                    if (lab != null)
                        lab.ScenarioCompleted += OnLabCompleted;
                    break;
                case Kind.InvestigationFinished:
                    if (investigation != null)
                        investigation.Finished += OnInvestigationFinished;
                    break;
                case Kind.EquipmentRecalled:
                    TrainingEquipmentStation.Recalled += OnRecalled;
                    break;
            }
        }

        public void Disarm()
        {
            if (!m_Armed)
                return;
            m_Armed = false;
            enabled = false;

            foreach (var grabbable in grabbables)
            {
                if (grabbable == null)
                    continue;
                grabbable.selectEntered.RemoveListener(OnSelectEntered);
                grabbable.selectExited.RemoveListener(OnSelectExited);
            }
            if (flashlight != null)
                flashlight.UvModeChanged -= OnUvChanged;
            if (beltSlot != null)
            {
                beltSlot.holstered.RemoveListener(Count);
                beltSlot.unholstered.RemoveListener(Count);
            }
            GamePause.Paused -= OnPaused;
            GamePause.Resumed -= OnResumed;
            GamePause.Paused -= OnTurnPaused;
            GamePause.Resumed -= OnTurnPaused;
            ComfortSettings.Changed -= OnComfortChanged;
            HolyPistolShotRelay.ShotFired -= OnShot;
            if (m_Pistol != null)
                m_Pistol.OnSlideRackedVfx -= Count;
            if (m_Reloader != null)
                m_Reloader.onMagazineInserted.RemoveListener(Count);
            if (range != null)
                range.ChallengeFinished -= OnRangeFinished;
            foreach (var ghost in ghosts)
            {
                if (ghost != null)
                    ghost.onGhostCaptured.RemoveListener(Count);
            }
            if (lab != null)
                lab.ScenarioCompleted -= OnLabCompleted;
            if (investigation != null)
                investigation.Finished -= OnInvestigationFinished;
            TrainingEquipmentStation.Recalled -= OnRecalled;
        }

        void Update()
        {
            if (!m_Armed)
                return;
            // Nothing the player does while the game is paused (or in the pause menu) counts as progress.
            if (GamePause.IsPaused)
                return;
            switch (kind)
            {
                case Kind.ReachZone:
                    if (TrainingPlayer.HasPlayer && zone.ContainsXZ(TrainingPlayer.HeadPosition))
                        Satisfy();
                    break;
                case Kind.FlashlightOn:
                    if (flashlight != null)
                    {
                        // Must be switched on now: if it already was on, it has to go off first.
                        if (!flashlight.IsOn) m_StartFlag = false;
                        else if (!m_StartFlag) Satisfy();
                    }
                    break;
                case Kind.FlashlightOff:
                    if (flashlight != null)
                    {
                        if (flashlight.IsOn) m_StartFlag = true;
                        else if (m_StartFlag) Satisfy();
                    }
                    break;
                case Kind.RotatePart:
                    if (movingPart != null && Quaternion.Angle(m_StartRotation, movingPart.localRotation) >= threshold)
                        Satisfy();
                    break;
                case Kind.SlidePart:
                    if (movingPart != null && Vector3.Distance(m_StartPosition, movingPart.localPosition) >= threshold)
                        Satisfy();
                    break;
                case Kind.LightToggled:
                    if (lamp != null && lamp.enabled != m_StartFlag)
                        Satisfy();
                    break;
                case Kind.Turn:
                    if (TryGetTurnYaw(out var yaw))
                    {
                        if (m_RebaselineTurn)
                        {
                            m_LastYaw = yaw;
                            m_RebaselineTurn = false;
                            break;
                        }
                        if (AddTurnSample(ref m_UnwrappedYaw, ref m_MinYaw, ref m_MaxYaw, m_LastYaw, yaw))
                            m_Accumulated = m_MaxYaw - m_MinYaw;
                        m_LastYaw = yaw;
                        if (m_Accumulated >= threshold)
                            Satisfy();
                    }
                    else
                    {
                        // Tracking lost: start sampling again from wherever the player is when it comes back.
                        m_RebaselineTurn = true;
                    }
                    break;
                case Kind.Teleport:
                    if (TrainingPlayer.Origin != null)
                    {
                        // A teleport moves the rig in a single frame; walking or stick movement never does.
                        var position = TrainingPlayer.Origin.transform.position;
                        var jump = Vector3.Distance(position, m_LastOrigin);
                        m_LastOrigin = position;
                        if (jump >= Mathf.Max(0.5f, threshold))
                            Count();
                    }
                    break;
                case Kind.GhostIlluminated:
                    foreach (var ghost in ghosts)
                    {
                        if (ghost != null && ghost.isActiveAndEnabled && ghost.IsIlluminated)
                        {
                            m_Accumulated += Time.deltaTime;
                            break;
                        }
                    }
                    if (m_Accumulated >= threshold)
                        Satisfy();
                    break;
            }
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;
            m_WasHeld = true;
            if (kind == Kind.Grab)
            {
                Count();
            }
            else if (kind == Kind.HandSwap)
            {
                var hand = args.interactorObject.handedness;
                if (hand == InteractorHandedness.None)
                    return;
                if (m_FirstHand == InteractorHandedness.None)
                    m_FirstHand = hand;
                else if (hand != m_FirstHand)
                    Satisfy();
            }
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (kind != Kind.Release || !m_WasHeld || args.interactorObject is XRSocketInteractor)
                return;
            Satisfy();
        }

        void OnUvChanged(bool uv)
        {
            if (uv)
                Satisfy();
        }

        void OnPaused()
        {
            // Only a pause the player asked for counts; taking the headset off pauses the game automatically.
            if (GamePause.Source == PauseSource.Player)
                m_StartFlag = true;
        }

        void OnTurnPaused() => m_RebaselineTurn = true;

        void ResetTurnSampling()
        {
            m_UnwrappedYaw = m_MinYaw = m_MaxYaw = 0f;
            m_Accumulated = 0f;
            m_RebaselineTurn = !TryGetTurnYaw(out m_LastYaw);
        }

        bool TryGetTurnYaw(out float yaw)
        {
            yaw = 0f;
            Transform source = null;
            if (turnSource == TurnSource.Rig)
                source = TrainingPlayer.Origin != null ? TrainingPlayer.Origin.transform : null;
            else if (TrainingPlayer.HasPlayer)
                source = TrainingPlayer.Head.transform;
            if (source == null || !source.gameObject.activeInHierarchy)
                return false;
            // A head looking straight up or down has no meaningful yaw.
            var forward = Vector3.ProjectOnPlane(source.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.04f)
                return false;
            yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>
        /// Adds one yaw sample to a signed, wrap-safe running angle and widens the covered range. The covered range
        /// (max - min) only grows by really sweeping round, so looking left and right in a small arc never adds up to a
        /// full turn the way the old summed absolute angle did. Returns false for a jump (tracking loss, recenter).
        /// </summary>
        public static bool AddTurnSample(ref float unwrapped, ref float min, ref float max, float previousYaw, float yaw)
        {
            var step = Mathf.DeltaAngle(previousYaw, yaw);
            if (Mathf.Abs(step) > MaxTurnStep)
                return false;
            unwrapped += step;
            if (unwrapped < min) min = unwrapped;
            if (unwrapped > max) max = unwrapped;
            return true;
        }

        void OnResumed()
        {
            if (m_StartFlag)
                Satisfy();
        }

        void OnComfortChanged(ComfortSettings settings) => Satisfy();

        void OnShot(TrainingShot shot)
        {
            if (kind == Kind.PistolShot || (kind == Kind.TargetHit && shot.accepted))
                Count();
        }

        void OnRangeFinished(RangeResult result) => Satisfy();
        void OnLabCompleted(GhostLabController controller) => Satisfy();

        void OnInvestigationFinished(InvestigationSimulationController controller, bool success)
        {
            if (success)
                Satisfy();
        }

        void OnRecalled(TrainingEquipmentStation station) => Count();

        void Count()
        {
            if (!m_Armed)
                return;
            m_Progress++;
            if (m_Progress >= count)
                Satisfy();
        }

        void Satisfy()
        {
            if (!m_Armed)
                return;
            Disarm();
            Satisfied?.Invoke(this);
        }

        /// <summary>Where the guidance marker should go: the first highlight target, else the zone centre.</summary>
        public bool TryGetHighlight(out Transform target, out Vector3 position)
        {
            target = null;
            position = zone.center;
            for (var index = 0; index < highlightTargets.Length; index++)
            {
                if (highlightTargets[index] != null && highlightTargets[index].gameObject.activeInHierarchy)
                {
                    target = highlightTargets[index];
                    position = target.position;
                    return true;
                }
            }
            return kind == Kind.ReachZone;
        }
    }
}
