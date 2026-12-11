using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Controls tactile VR manual Glock 19 reloading on the Holy Pistol:
/// 1) Quick eject: Press B (pistol in right hand) or Y (pistol in left hand) anytime to drop the magazine.
/// 2) Manual grab: Bring your free off-hand within Mag Grab Range and hold index-finger Trigger (L1/R1)
///    to pull the magazine out into your hand, and release it whenever you want.
/// 3) Easy insert: Bring a held magazine within Mag Insert Range of the open magwell to smoothly snap it in.
/// 4) Manual slide rack: Bring your free off-hand within Slide Grab Range, hold index-finger Trigger (L1/R1),
///    and pull EmptySlide back and forward (or pull back and release) to chamber round #1!
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(HolyPistolController))]
public class HolyPistolReloadController : MonoBehaviour, IXRSelectFilter
{
    private enum SlideAnimState
    {
        Idle = 0,
        BlowbackOut = 1,
        BlowbackReturn = 2,
        Grabbed = 3,
        SpringForward = 4
    }

    [Header("VR Proximity Ranges (Inspector Tunable)")]
    [Tooltip("How close your off-hand must be to the magazine/magwell (meters) to grab the seated magazine with Trigger (L1/R1) — no direct touch needed.")]
    [Range(0.05f, 0.50f)]
    [SerializeField] private float magGrabRange = 0.18f;

    [Tooltip("How close a held magazine must be to the open magwell (meters) to smoothly snap and insert into the pistol.")]
    [FormerlySerializedAs("magwellInsertSnapRadius")]
    [Range(0.05f, 0.50f)]
    [SerializeField] private float magInsertRange = 0.18f;

    [Tooltip("How close your off-hand must be to EmptySlide (meters) to grab and manually pull it back and forward with Trigger (L1/R1).")]
    [Range(0.05f, 0.50f)]
    [SerializeField] private float slideGrabRange = 0.16f;

    [Tooltip("Draws color-coded wireframe range spheres in the Scene view when HolyPistol is selected (Cyan = Mag Grab, Green = Mag Insert, Yellow = Slide Grab).")]
    [SerializeField] private bool drawRangeGizmos = true;

    [Header("Reload Handles & Magwell Anchor")]
    [Tooltip("Dedicated XRSimpleInteractable handle on top of the slide (also supports optional Grip grab fallback).")]
    [SerializeField] private HolyPistolSlideHandle slideHandle;

    [Tooltip("Dedicated XRSimpleInteractable handle at the bottom baseplate of the seated magazine (optional Grip fallback).")]
    [SerializeField] private HolyPistolMagHandle seatedMagHandle;

    [Tooltip("Anchor transform positioned right below the open magwell opening.")]
    [SerializeField] private Transform magwellInsertZone;

    [Tooltip("Magazine visual prefab spawned when ejecting or holding a detached magazine (Magazine (1).prefab).")]
    [SerializeField] private GameObject emptyMagazineDropPrefab;

    [Header("Slide Mechanics (Glock 19 EmptySlide)")]
    [Tooltip("Slide lock-back travel (meters) when the pistol runs empty.")]
    [Range(0.02f, 0.06f)]
    [SerializeField] private float slideLockedBackDistance = 0.036f;

    [Tooltip("Maximum rearward slide travel (meters) when pulled back by hand.")]
    [Range(0.03f, 0.07f)]
    [SerializeField] private float slideMaxPullDistance = 0.046f;

    [Tooltip("Rearward pull distance (meters) required from locked-back position to unlock the slide stop and chamber.")]
    [Range(0.002f, 0.02f)]
    [SerializeField] private float lockedSlideExtraPullRequired = 0.004f;

    [Tooltip("Rearward pull distance (meters) required when racking a closed slide.")]
    [Range(0.012f, 0.05f)]
    [SerializeField] private float closedSlideRackThreshold = 0.024f;

    [Tooltip("Auto-releases slide grab if the off-hand drifts further than this (meters) from the slide.")]
    [SerializeField] private float slideMaxHandDrift = 0.28f;

    [Tooltip("Speed (m/s) of the slide snapping forward into battery when released.")]
    [SerializeField] private float slideSpringReturnSpeed = 0.65f;

    [Tooltip("Speed (m/s) of the brief blowback kick when firing a shot.")]
    [SerializeField] private float slideBlowbackSpeed = 0.95f;

    [Header("Magazine Removal, Handheld Attach & Insertion")]
    [Tooltip("If false (default), you can remove the magazine at any time via B/Y or off-hand Trigger (L1/R1). If true, removal is locked until 0 ammo.")]
    [SerializeField] private bool onlyEjectWhenEmpty = false;

    [Tooltip("Allows pressing B (right hand) or Y (left hand) on the pistol hand to drop the magazine quickly.")]
    [SerializeField] private bool allowSecondaryButtonEject = true;

    [Tooltip("Allows grabbing the seated magazine and EmptySlide using the off-hand index-finger Trigger (L1/R1) within range.")]
    [SerializeField] private bool allowOffHandTriggerGrab = true;

    [Tooltip("Downward pull distance (meters) when using the legacy Grip fallback on SeatedMagHandle.")]
    [Range(0.015f, 0.10f)]
    [SerializeField] private float magPullDetachDistance = 0.025f;

    [Tooltip("Minimum distance (meters) from MagwellInsertZone at which pistol-vs-held-magazine collisions are disabled so insertion never bounces.")]
    [SerializeField] private float magwellApproachIgnoreRadius = 0.26f;

    [Tooltip("Maximum angle (degrees) between the magazine's up axis and the grip's up axis to accept insertion (180 = accept any comfortable wrist angle).")]
    [Range(30f, 180f)]
    [SerializeField] private float magwellMaxInsertAngle = 180f;

    [Tooltip("Seconds before a dropped empty magazine auto-destroys to keep Quest 3 floors clean.")]
    [SerializeField] private float emptyMagDestroyDelay = 8.0f;

    [Header("Handheld Detached Magazine Palm Offset")]
    [Tooltip("Local offset from the off-hand controller transform while holding a magazine pulled out with Trigger (L1/R1).")]
    [SerializeField] private Vector3 heldMagPalmOffset = new Vector3(0f, 0.004f, 0.002f);

    [Tooltip("Local Euler rotation relative to the off-hand controller while holding a pulled-out magazine (matches HolyBulletPickup's natural grip angle).")]
    [SerializeField] private Vector3 heldMagPalmEuler = new Vector3(28f, 0f, 0f);

    [Header("PC Editor Keyboard Testing")]
    [Tooltip("Allows E (Eject Mag), G (Insert Fresh Mag at 0 ammo), and R (Rack Slide) on keyboard in Play Mode.")]
    [SerializeField] private bool enableKeyboardReloadShortcuts = true;

    [Header("Reload Events (Ready for Future Metallic Reload Audio)")]
    public UnityEvent onMagazineEjected;
    public UnityEvent onMagazineInserted;
    public UnityEvent onSlideLockedBack;
    public UnityEvent onSlideRacked;

    // Auto-bound Glock 19 visual sub-parts inside ModelHolder/Glock19_Visual
    private HolyPistolController m_Pistol;
    private XRGrabInteractable m_PistolGrab;
    private Transform m_VisualRoot;
    private Transform m_EmptySlideTransform;
    private Transform m_SeatedMagTransform;
    private GameObject m_SeatedMagTopBullet;
    private GameObject m_ChamberedBullet;

    private Vector3 m_EmptySlideRestLocalPos;
    private Vector3 m_SlideHandleRestLocalPos;
    private Vector3 m_SeatedMagRestLocalPos;
    private Vector3 m_MagHandleRestLocalPos;

    // Slide & Magazine local movement axes inside Glock19_Visual space (rot = (0, 90, 0)):
    // +X in Glock19_Visual = -Z (backward) in HolyPistol space.
    private static readonly Vector3 k_VisualSlideBackAxis = Vector3.right;
    // Magazine slides straight down-and-back along the ~22° Glock grip angle.
    private static readonly Vector3 k_VisualMagEjectAxis = new Vector3(0.32f, -0.947f, 0f).normalized;
    private static readonly Vector3 k_PistolMagEjectAxis = new Vector3(0f, -0.947f, -0.32f).normalized;

    // Cached Left & Right hand NearFarInteractors (found once, zero per-frame scene searches)
    private NearFarInteractor m_LeftHandInteractor;
    private NearFarInteractor m_RightHandInteractor;

    // Runtime Slide State (supports BOTH Trigger L1/R1 proximity grab AND SlideGrabHandle Grip fallback)
    private SlideAnimState m_SlideAnimState = SlideAnimState.Idle;
    private float m_SlideTravel = 0f;
    private Vector3 m_SlideLastHandLocalPos;
    private bool m_SlideCrossedRackThreshold = false;
    private bool m_SlideLockedOpen = false;
    private bool m_LockBackAfterBlowback = false;
    private bool m_TriggerSlideGrabActive = false;
    private NearFarInteractor m_TriggerSlideHand;

    // Runtime Magazine State (legacy Grip pull + new Trigger L1/R1 handheld attach!)
    private bool m_MagPullActive = false;
    private Vector3 m_MagPullStartHandPos;
    private float m_MagPullOffset = 0f;
    private float m_MagSeatAnimProgress = 1f;
    private float m_MagReinsertCooldownEnd = 0f;

    // Currently held magazine pulled out of the pistol with off-hand Trigger (L1/R1)
    private GameObject m_HeldDetachedMag;
    private BoxCollider m_HeldDetachedMagCollider;
    private Rigidbody m_HeldDetachedMagRb;
    private NearFarInteractor m_HeldDetachedMagHand;
    private int m_HeldDetachedMagBullets = 0;
    private bool m_HeldDetachedMagIsSpecial = false;
    private bool m_HeldMagClearedMagwell = false;
    private Vector3 m_HeldMagPrevWorldPos;
    private Vector3 m_HeldMagSmoothedVelocity;

    // Trigger edge detection hysteresis per hand (0.55 press / 0.35 release)
    private bool m_LeftTriggerWasDown = false;
    private bool m_RightTriggerWasDown = false;

    // Direct OpenXR Input Actions (B/Y eject + fallback Left/Right index-finger Trigger)
    private InputAction m_LeftSecondaryButton;
    private InputAction m_RightSecondaryButton;
    private InputAction m_LeftTriggerAxis;
    private InputAction m_RightTriggerAxis;

    // Colliders currently collision-ignored against pistol during magwell approach
    private Collider[] m_PistolSolidColliders;
    private readonly List<HolyBulletPickup> m_IgnoredApproachMags = new List<HolyBulletPickup>(4);

    public bool canProcess => isActiveAndEnabled;
    public bool IsSlideLockedOpen => m_SlideLockedOpen;
    public float SlideTravelNormalized => slideMaxPullDistance > 0.001f ? Mathf.Clamp01(m_SlideTravel / slideMaxPullDistance) : 0f;
    public float MagGrabRange => magGrabRange;
    public float MagInsertRange => magInsertRange;
    public float SlideGrabRange => slideGrabRange;

    private void Awake()
    {
        m_Pistol = GetComponent<HolyPistolController>();
        m_PistolGrab = GetComponent<XRGrabInteractable>();

        if (slideHandle == null)
            slideHandle = GetComponentInChildren<HolyPistolSlideHandle>(true);
        if (seatedMagHandle == null)
            seatedMagHandle = GetComponentInChildren<HolyPistolMagHandle>(true);
        if (magwellInsertZone == null)
            magwellInsertZone = FindChildRecursive(transform, "MagwellInsertZone");

        if (slideHandle != null)
        {
            slideHandle.BindController(this);
            m_SlideHandleRestLocalPos = slideHandle.transform.localPosition;
        }
        if (seatedMagHandle != null)
        {
            seatedMagHandle.BindController(this);
            m_MagHandleRestLocalPos = seatedMagHandle.transform.localPosition;
        }

        BindVisualModelParts();
        CachePistolSolidColliders();
    }

    private void OnEnable()
    {
        if (m_Pistol != null)
        {
            m_Pistol.OnShotFiredVisual += HandleShotFiredVisual;
            m_Pistol.OnVisualModelRebuilt += HandleVisualModelRebuilt;
        }

        if (m_PistolGrab != null)
        {
            m_PistolGrab.selectFilters.Add(this);
        }

        CreateControllerInputActions();
    }

    private void Start()
    {
        CacheHandInteractors();
        BindVisualModelParts();
        CachePistolSolidColliders();
        SyncAllVisualPartsImmediate();
    }

    private void OnDisable()
    {
        if (m_Pistol != null)
        {
            m_Pistol.OnShotFiredVisual -= HandleShotFiredVisual;
            m_Pistol.OnVisualModelRebuilt -= HandleVisualModelRebuilt;
        }

        if (m_PistolGrab != null)
        {
            m_PistolGrab.selectFilters.Remove(this);
        }

        if (m_HeldDetachedMag != null)
        {
            ReleaseHeldDetachedMagazine();
        }

        m_TriggerSlideGrabActive = false;
        m_TriggerSlideHand = null;

        DisposeControllerInputActions();
        RestoreAllApproachMagCollisions();
    }

    /// <summary>
    /// IXRSelectFilter on HolyPistol's XRGrabInteractable:
    /// Prevents the off-hand from accidentally stealing the pistol while actively grabbing the slide or holding a pulled-out mag.
    /// Normal pistol hand-swapping still works whenever you aren't mid-reload.
    /// </summary>
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (interactor == null || m_PistolGrab == null)
            return true;

        if (GetPistolHandInteractor() == null || IsInteractorHoldingPistol(interactor))
            return true;

        if (m_TriggerSlideGrabActive && ReferenceEquals(m_TriggerSlideHand, interactor))
            return false;

        if (m_HeldDetachedMag != null && ReferenceEquals(m_HeldDetachedMagHand, interactor))
            return false;

        return true;
    }

    private void Update()
    {
        if (m_Pistol == null || !m_Pistol.RequireManualReload)
            return;

        UpdateSecondaryButtonEject();
        UpdateOffHandTriggerReload();
        UpdateHeldDetachedMagazine();
        UpdateKeyboardShortcuts();
        UpdateSlideMotion();
        UpdateMagazinePullAndSeat();
        UpdateMagwellInsertionCheck();
    }

    public void BindVisualModelParts()
    {
        Transform holder = transform.Find("ModelHolder");
        m_VisualRoot = holder != null && holder.childCount > 0 ? holder.GetChild(0) : null;

        if (m_VisualRoot == null)
        {
            m_EmptySlideTransform = null;
            m_SeatedMagTransform = null;
            m_SeatedMagTopBullet = null;
            m_ChamberedBullet = null;
            return;
        }

        m_EmptySlideTransform = FindChildRecursive(m_VisualRoot, "EmptySlide");
        if (m_EmptySlideTransform != null)
        {
            m_EmptySlideRestLocalPos = m_EmptySlideTransform.localPosition;
        }

        m_SeatedMagTransform = FindChildRecursive(m_VisualRoot, "Magazine");
        if (m_SeatedMagTransform != null)
        {
            m_SeatedMagRestLocalPos = m_SeatedMagTransform.localPosition;
            Transform topBullet = m_SeatedMagTransform.Find("Bullet");
            m_SeatedMagTopBullet = topBullet != null ? topBullet.gameObject : null;
        }

        Transform chamberBullet = m_VisualRoot.Find("Bullet (1)");
        m_ChamberedBullet = chamberBullet != null ? chamberBullet.gameObject : null;
    }

    private void HandleVisualModelRebuilt()
    {
        BindVisualModelParts();
        CachePistolSolidColliders();
        SyncAllVisualPartsImmediate();
    }

    private void CachePistolSolidColliders()
    {
        Collider[] all = GetComponentsInChildren<Collider>(true);
        List<Collider> solid = new List<Collider>(all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && !all[i].isTrigger)
            {
                solid.Add(all[i]);
            }
        }
        m_PistolSolidColliders = solid.ToArray();
    }

    private void CacheHandInteractors()
    {
        if (m_LeftHandInteractor != null && m_RightHandInteractor != null)
            return;

        NearFarInteractor[] allHands = FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allHands.Length; i++)
        {
            NearFarInteractor nf = allHands[i];
            if (nf == null)
                continue;

            if (nf.handedness == InteractorHandedness.Left)
                m_LeftHandInteractor = nf;
            else if (nf.handedness == InteractorHandedness.Right)
                m_RightHandInteractor = nf;
        }
    }

    private void HandleShotFiredVisual(bool wasLastBullet)
    {
        if (m_SlideAnimState == SlideAnimState.Grabbed)
        {
            if (m_TriggerSlideGrabActive)
            {
                m_TriggerSlideGrabActive = false;
                m_TriggerSlideHand = null;
            }
            if (slideHandle != null && slideHandle.IsGrabbed)
            {
                slideHandle.ForceRelease();
            }
        }

        m_LockBackAfterBlowback = wasLastBullet;
        m_SlideLockedOpen = wasLastBullet;
        m_SlideAnimState = SlideAnimState.BlowbackOut;
        SyncBulletVisibility();
    }

    // =========================================================================
    // OFF-HAND INDEX TRIGGER (L1/R1) PROXIMITY GRAB FOR MAGAZINE & SLIDE
    // =========================================================================
    private void UpdateOffHandTriggerReload()
    {
        if (!allowOffHandTriggerGrab)
            return;

        if (m_LeftHandInteractor == null || m_RightHandInteractor == null)
        {
            CacheHandInteractors();
        }

        // Update trigger edge states for both hands even when pistol isn't held so releases never get missed.
        bool leftDown = ReadHandTriggerDown(InteractorHandedness.Left, m_LeftHandInteractor, m_LeftTriggerWasDown);
        bool rightDown = ReadHandTriggerDown(InteractorHandedness.Right, m_RightHandInteractor, m_RightTriggerWasDown);

        bool leftJustPressed = leftDown && !m_LeftTriggerWasDown;
        bool rightJustPressed = rightDown && !m_RightTriggerWasDown;
        bool leftJustReleased = !leftDown && m_LeftTriggerWasDown;
        bool rightJustReleased = !rightDown && m_RightTriggerWasDown;

        m_LeftTriggerWasDown = leftDown;
        m_RightTriggerWasDown = rightDown;

        // 1) Release held detached magazine whenever its holding hand releases Trigger (L1/R1).
        if (m_HeldDetachedMag != null && m_HeldDetachedMagHand != null)
        {
            bool heldHandReleased = (m_HeldDetachedMagHand.handedness == InteractorHandedness.Left && (leftJustReleased || !leftDown))
                || (m_HeldDetachedMagHand.handedness == InteractorHandedness.Right && (rightJustReleased || !rightDown));

            if (heldHandReleased)
            {
                ReleaseHeldDetachedMagazine();
            }
        }

        // 2) Release Trigger-grabbed EmptySlide whenever its grabbing hand releases Trigger (or pistol is dropped/holstered).
        if (m_TriggerSlideGrabActive)
        {
            bool pistolDropped = GetPistolHandInteractor() == null;
            bool slideHandReleased = m_TriggerSlideHand == null
                || (m_TriggerSlideHand.handedness == InteractorHandedness.Left && (leftJustReleased || !leftDown))
                || (m_TriggerSlideHand.handedness == InteractorHandedness.Right && (rightJustReleased || !rightDown));

            if (pistolDropped || slideHandReleased)
            {
                NearFarInteractor releasedHand = m_TriggerSlideHand;
                m_TriggerSlideGrabActive = false;
                m_TriggerSlideHand = null;
                EndSlideGrab(releasedHand);
            }
        }

        // 3) Check for new off-hand Trigger (L1/R1) proximity grab on magazine or slide while a hand is actually holding the pistol (not while holstered in belt!).
        if (GetPistolHandInteractor() == null)
            return;

        if (m_HeldDetachedMag != null || m_TriggerSlideGrabActive || (slideHandle != null && slideHandle.IsGrabbed))
            return;

        NearFarInteractor offHand = GetOffHandInteractor();
        if (offHand == null || offHand.hasSelection)
            return;

        bool offHandPressed = (offHand.handedness == InteractorHandedness.Left && leftJustPressed)
            || (offHand.handedness == InteractorHandedness.Right && rightJustPressed);

        if (!offHandPressed)
            return;

        Vector3 offHandPos = GetHandWorldPosition(offHand);

        bool canGrabMag = CanEjectMagazineNow() && magwellInsertZone != null;
        float distMag = canGrabMag ? Vector3.Distance(offHandPos, magwellInsertZone.position) : float.MaxValue;
        bool magInRange = canGrabMag && distMag <= magGrabRange;

        Vector3 slideAnchorPos = GetSlideWorldAnchorPosition();
        float distSlide = Vector3.Distance(offHandPos, slideAnchorPos);
        bool slideInRange = distSlide <= slideGrabRange;

        if (!magInRange && !slideInRange)
            return;

        // Pick whichever target is closer; if a fresh mag was just loaded and slide needs racking, bias slightly toward the slide.
        bool pickSlide;
        if (magInRange && slideInRange)
        {
            float slideScore = m_Pistol.NeedsSlideRack ? (distSlide - 0.03f) : distSlide;
            pickSlide = slideScore < distMag;
        }
        else
        {
            pickSlide = slideInRange;
        }

        if (pickSlide)
        {
            m_TriggerSlideGrabActive = true;
            m_TriggerSlideHand = offHand;
            BeginSlideGrab(offHand, offHandPos);
        }
        else
        {
            GrabSeatedMagazineIntoOffHand(offHand);
        }
    }

    private void GrabSeatedMagazineIntoOffHand(NearFarInteractor offHand)
    {
        if (offHand == null || !CanEjectMagazineNow())
            return;

        int removedBullets = m_Pistol.EjectSeatedMagazineAndReturnMagBullets(out bool wasSpecial);
        m_MagPullOffset = 0f;
        m_MagReinsertCooldownEnd = Time.time + 0.25f;

        if (m_SeatedMagTransform != null)
        {
            m_SeatedMagTransform.gameObject.SetActive(false);
        }
        if (seatedMagHandle != null)
        {
            seatedMagHandle.transform.localPosition = m_MagHandleRestLocalPos;
            seatedMagHandle.gameObject.SetActive(false);
        }

        SpawnAndAttachDetachedMagazineToHand(offHand, removedBullets, wasSpecial);
        SyncBulletVisibility();

        SendHapticToPistolHand(0.42f, 0.06f);
        SendHaptic(offHand, 0.36f, 0.06f);
        onMagazineEjected?.Invoke();
    }

    private void SpawnAndAttachDetachedMagazineToHand(NearFarInteractor offHand, int bulletsInMag, bool isSpecialFinalMag = false)
    {
        if (m_HeldDetachedMag != null)
        {
            ReleaseHeldDetachedMagazine();
        }

        if (emptyMagazineDropPrefab == null || offHand == null)
            return;

        Transform handParent = GetHandAttachTransform(offHand);

        GameObject magRoot = new GameObject("HeldGlockMagazine");
        magRoot.transform.SetParent(handParent, false);
        magRoot.transform.localPosition = heldMagPalmOffset;
        magRoot.transform.localRotation = Quaternion.Euler(heldMagPalmEuler);
        magRoot.transform.localScale = Vector3.one;

        GameObject visual = Instantiate(emptyMagazineDropPrefab, magRoot.transform, false);
        visual.name = "MagazineVisual";
        // Center Magazine (1).prefab around magRoot pivot with bullets pointing +Z forward & mag top +Y up.
        visual.transform.localPosition = new Vector3(0f, -0.0100f, -0.0055f);
        visual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        visual.transform.localScale = Vector3.one;

        // Strip any colliders from the nested visual; root BoxCollider handles drop physics on release.
        Collider[] visualCols = visual.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < visualCols.Length; i++)
        {
            if (visualCols[i] != null)
            {
                Destroy(visualCols[i]);
            }
        }

        Transform topBullet = visual.transform.Find("Bullet");
        if (topBullet != null)
        {
            topBullet.gameObject.SetActive(bulletsInMag > 0);
        }

        BoxCollider box = magRoot.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.026f, 0.118f, 0.072f);
        box.enabled = false; // Disabled while attached to hand so it never collides with hands or pistol!

        Rigidbody rb = magRoot.AddComponent<Rigidbody>();
        rb.mass = 0.12f;
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        m_HeldDetachedMag = magRoot;
        m_HeldDetachedMagCollider = box;
        m_HeldDetachedMagRb = rb;
        m_HeldDetachedMagHand = offHand;
        m_HeldDetachedMagBullets = bulletsInMag;
        m_HeldDetachedMagIsSpecial = isSpecialFinalMag;
        m_HeldMagClearedMagwell = false;
        m_HeldMagPrevWorldPos = magRoot.transform.position;
        m_HeldMagSmoothedVelocity = Vector3.zero;
    }

    private void UpdateHeldDetachedMagazine()
    {
        if (m_HeldDetachedMag == null)
            return;

        float dt = Time.deltaTime;
        Vector3 currentPos = m_HeldDetachedMag.transform.position;
        if (dt > 0.0001f)
        {
            Vector3 frameVel = (currentPos - m_HeldMagPrevWorldPos) / dt;
            m_HeldMagSmoothedVelocity = Vector3.Lerp(m_HeldMagSmoothedVelocity, frameVel, Mathf.Clamp01(dt * 18f));
        }
        m_HeldMagPrevWorldPos = currentPos;

        // Allow cleanly re-inserting this held magazine back into the pistol once it has moved clear of the grip first!
        if (magwellInsertZone == null || m_Pistol == null || m_Pistol.HasMagazineInserted)
            return;

        float distToMagwell = Vector3.Distance(currentPos, magwellInsertZone.position);
        if (!m_HeldMagClearedMagwell)
        {
            if (distToMagwell > Mathf.Max(magInsertRange * 1.15f, magGrabRange * 0.85f))
            {
                m_HeldMagClearedMagwell = true;
            }
            return;
        }

        if (Time.time >= m_MagReinsertCooldownEnd && distToMagwell <= magInsertRange)
        {
            ReinsertHeldDetachedMagazine();
        }
    }

    private void ReinsertHeldDetachedMagazine()
    {
        if (m_HeldDetachedMag == null || m_Pistol == null || m_Pistol.HasMagazineInserted)
            return;

        int bulletsToLoad = m_HeldDetachedMagBullets;
        bool isSpecial = m_HeldDetachedMagIsSpecial;
        NearFarInteractor insertingHand = m_HeldDetachedMagHand;

        Destroy(m_HeldDetachedMag);
        m_HeldDetachedMag = null;
        m_HeldDetachedMagCollider = null;
        m_HeldDetachedMagRb = null;
        m_HeldDetachedMagHand = null;
        m_HeldDetachedMagBullets = 0;
        m_HeldDetachedMagIsSpecial = false;
        m_HeldMagClearedMagwell = false;

        SeatMagazineInPistol(bulletsToLoad, insertingHand, isSpecial);
    }

    private void ReleaseHeldDetachedMagazine()
    {
        if (m_HeldDetachedMag == null)
            return;

        GameObject releasedMag = m_HeldDetachedMag;
        BoxCollider box = m_HeldDetachedMagCollider;
        Rigidbody rb = m_HeldDetachedMagRb;
        int bulletsLeft = m_HeldDetachedMagBullets;
        bool droppedWasSpecial = m_HeldDetachedMagIsSpecial;
        Vector3 releaseVelocity = m_HeldMagSmoothedVelocity;

        m_HeldDetachedMag = null;
        m_HeldDetachedMagCollider = null;
        m_HeldDetachedMagRb = null;
        m_HeldDetachedMagHand = null;
        m_HeldDetachedMagBullets = 0;
        m_HeldDetachedMagIsSpecial = false;
        m_HeldMagClearedMagwell = false;

        if (droppedWasSpecial && Round6FinaleManager.Instance != null)
        {
            Round6FinaleManager.Instance.NotifySpecialBulletMissed();
        }

        releasedMag.transform.SetParent(null, true);
        releasedMag.name = bulletsLeft > 0 ? "DroppedGlockMagazine" : "EmptyGlockMagazine_Dropped";

        if (box != null)
        {
            box.enabled = true;
            if (m_PistolSolidColliders != null)
            {
                for (int i = 0; i < m_PistolSolidColliders.Length; i++)
                {
                    if (m_PistolSolidColliders[i] != null)
                    {
                        Physics.IgnoreCollision(box, m_PistolSolidColliders[i], true);
                    }
                }
            }
        }

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.ClampMagnitude(releaseVelocity, 8.0f);
        }

        float lifetime = bulletsLeft > 0 ? Mathf.Max(15.0f, emptyMagDestroyDelay) : Mathf.Max(1.0f, emptyMagDestroyDelay);
        Destroy(releasedMag, lifetime);
    }

    // =========================================================================
    // SLIDE GRAB & MANUAL BACK-AND-FORWARD RACK
    // =========================================================================
    public bool CanInteractorGrabSlide(IXRSelectInteractor interactor)
    {
        if (interactor == null || m_Pistol == null || !m_Pistol.RequireManualReload)
            return false;

        // Require one hand to actually be holding the pistol (prevents grabbing slide while pistol sits holstered in VR belt).
        if (GetPistolHandInteractor() == null || IsInteractorHoldingPistol(interactor))
            return false;

        return true;
    }

    public void BeginSlideGrab(IXRSelectInteractor interactor, Vector3 handWorldPos)
    {
        m_SlideAnimState = SlideAnimState.Grabbed;
        m_SlideLastHandLocalPos = transform.InverseTransformPoint(handWorldPos);
        m_SlideCrossedRackThreshold = false;
        SendHaptic(interactor, 0.22f, 0.04f);
    }

    public void EndSlideGrab(IXRSelectInteractor interactor)
    {
        if (m_SlideAnimState != SlideAnimState.Grabbed)
            return;

        bool canChamber = m_Pistol != null && m_Pistol.HasMagazineInserted && m_Pistol.CurrentAmmo > 0 && !m_Pistol.IsChambered;
        if (m_SlideCrossedRackThreshold && canChamber)
        {
            CompleteSlideChamber(interactor, snapImmediate: false);
        }
        else
        {
            // Return smoothly to either locked-open (if empty mag still seated) or closed rest.
            bool shouldStayLockedOpen = m_SlideLockedOpen && m_Pistol != null && m_Pistol.CurrentAmmo <= 0;
            m_SlideLockedOpen = shouldStayLockedOpen;
            m_SlideAnimState = SlideAnimState.SpringForward;
        }

        m_SlideCrossedRackThreshold = false;
    }

    private void CompleteSlideChamber(IXRSelectInteractor slideHand, bool snapImmediate)
    {
        m_SlideLockedOpen = false;
        m_SlideCrossedRackThreshold = false;

        if (snapImmediate)
        {
            m_SlideTravel = 0f;
            m_SlideAnimState = SlideAnimState.Idle;
            ApplySlideVisualPosition();
        }
        else
        {
            m_SlideAnimState = SlideAnimState.SpringForward;
        }

        if (m_TriggerSlideGrabActive)
        {
            m_TriggerSlideGrabActive = false;
            m_TriggerSlideHand = null;
        }
        if (slideHandle != null && slideHandle.IsGrabbed)
        {
            slideHandle.ForceRelease();
        }

        m_Pistol.ChamberRoundFromSlideRack();
        SyncBulletVisibility();

        SendHapticToPistolHand(0.65f, 0.09f);
        SendHaptic(slideHand, 0.42f, 0.06f);
        onSlideRacked?.Invoke();
    }

    private void UpdateSlideMotion()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        switch (m_SlideAnimState)
        {
            case SlideAnimState.BlowbackOut:
                float targetPeak = m_LockBackAfterBlowback ? slideLockedBackDistance : (slideLockedBackDistance * 0.92f);
                m_SlideTravel = Mathf.MoveTowards(m_SlideTravel, targetPeak, slideBlowbackSpeed * dt);
                if (m_SlideTravel >= targetPeak - 0.0005f)
                {
                    if (m_LockBackAfterBlowback)
                    {
                        m_SlideTravel = slideLockedBackDistance;
                        m_SlideAnimState = SlideAnimState.Idle;
                        onSlideLockedBack?.Invoke();
                    }
                    else
                    {
                        m_SlideAnimState = SlideAnimState.BlowbackReturn;
                    }
                }
                ApplySlideVisualPosition();
                break;

            case SlideAnimState.BlowbackReturn:
                m_SlideTravel = Mathf.MoveTowards(m_SlideTravel, 0f, slideSpringReturnSpeed * dt);
                if (m_SlideTravel <= 0.0005f)
                {
                    m_SlideTravel = 0f;
                    m_SlideAnimState = SlideAnimState.Idle;
                }
                ApplySlideVisualPosition();
                break;

            case SlideAnimState.Grabbed:
                bool usingTrigger = m_TriggerSlideGrabActive && m_TriggerSlideHand != null;
                bool usingHandle = !usingTrigger && slideHandle != null && slideHandle.IsGrabbed;

                if (!usingTrigger && !usingHandle)
                {
                    m_SlideAnimState = SlideAnimState.SpringForward;
                    break;
                }

                IXRSelectInteractor activeHand = usingTrigger ? (IXRSelectInteractor)m_TriggerSlideHand : slideHandle.ActiveInteractor;
                Vector3 handPos = usingTrigger ? GetHandWorldPosition(m_TriggerSlideHand) : slideHandle.GetInteractorWorldPosition();
                Vector3 slideAnchorPos = GetSlideWorldAnchorPosition();

                if (Vector3.Distance(handPos, slideAnchorPos) > Mathf.Max(slideMaxHandDrift, slideGrabRange + 0.14f))
                {
                    if (usingTrigger)
                    {
                        NearFarInteractor driftedHand = m_TriggerSlideHand;
                        m_TriggerSlideGrabActive = false;
                        m_TriggerSlideHand = null;
                        EndSlideGrab(driftedHand);
                    }
                    else
                    {
                        slideHandle.ForceRelease();
                    }
                    break;
                }

                // Track incremental hand motion in pistol local space (-Z = rearward) so walking/rotating never drifts the slide and reversing forward responds instantly!
                Vector3 handLocalPos = transform.InverseTransformPoint(handPos);
                float deltaRear = -(handLocalPos.z - m_SlideLastHandLocalPos.z);
                m_SlideLastHandLocalPos = handLocalPos;

                // Once pulled back past the rack threshold, unlock full forward travel (0f) so you can manually push EmptySlide forward!
                float minTravel = (m_SlideLockedOpen && !m_SlideCrossedRackThreshold) ? slideLockedBackDistance : 0f;
                m_SlideTravel = Mathf.Clamp(m_SlideTravel + deltaRear, minTravel, slideMaxPullDistance);

                float requiredTravel = m_SlideLockedOpen
                    ? Mathf.Min(slideMaxPullDistance - 0.001f, slideLockedBackDistance + lockedSlideExtraPullRequired)
                    : closedSlideRackThreshold;

                if (!m_SlideCrossedRackThreshold && m_SlideTravel >= requiredTravel)
                {
                    m_SlideCrossedRackThreshold = true;
                    SendHaptic(activeHand, 0.42f, 0.05f);
                    SendHapticToPistolHand(0.32f, 0.05f);
                }

                ApplySlideVisualPosition();

                // Manual back-and-forward completion: after pulling back past the threshold, pushing the slide forward closes & chambers immediately!
                if (m_SlideCrossedRackThreshold && m_SlideTravel <= 0.012f)
                {
                    bool canChamber = m_Pistol != null && m_Pistol.HasMagazineInserted && m_Pistol.CurrentAmmo > 0 && !m_Pistol.IsChambered;
                    if (canChamber)
                    {
                        CompleteSlideChamber(activeHand, snapImmediate: true);
                    }
                    else
                    {
                        // Even when already chambered/empty, pushing forward cleanly closes the slide.
                        m_SlideLockedOpen = false;
                        m_SlideTravel = 0f;
                        ApplySlideVisualPosition();
                    }
                }
                break;

            case SlideAnimState.SpringForward:
                float restTarget = m_SlideLockedOpen ? slideLockedBackDistance : 0f;
                m_SlideTravel = Mathf.MoveTowards(m_SlideTravel, restTarget, slideSpringReturnSpeed * dt);
                if (Mathf.Abs(m_SlideTravel - restTarget) <= 0.0005f)
                {
                    m_SlideTravel = restTarget;
                    m_SlideAnimState = SlideAnimState.Idle;
                }
                ApplySlideVisualPosition();
                break;
        }
    }

    private void ApplySlideVisualPosition()
    {
        if (m_EmptySlideTransform != null)
        {
            m_EmptySlideTransform.localPosition = m_EmptySlideRestLocalPos + k_VisualSlideBackAxis * m_SlideTravel;
        }

        if (slideHandle != null)
        {
            slideHandle.transform.localPosition = m_SlideHandleRestLocalPos + new Vector3(0f, 0f, -m_SlideTravel);
        }
    }

    // =========================================================================
    // MAGAZINE EJECT (B/Y + OPTIONAL GRIP FALLBACK) & GENEROUS PROXIMITY INSERT
    // =========================================================================
    public bool CanEjectMagazineNow()
    {
        if (m_Pistol == null || !m_Pistol.RequireManualReload || !m_Pistol.HasMagazineInserted)
            return false;

        if (onlyEjectWhenEmpty && m_Pistol.CurrentAmmo > 0)
            return false;

        return true;
    }

    public bool CanInteractorPullMagazine(IXRSelectInteractor interactor)
    {
        if (interactor == null || !CanEjectMagazineNow())
            return false;

        // Require one hand to actually be holding the pistol (prevents pulling magazine while pistol sits holstered in VR belt).
        if (GetPistolHandInteractor() == null || IsInteractorHoldingPistol(interactor))
            return false;

        return true;
    }

    public void BeginMagPullGrab(IXRSelectInteractor interactor, Vector3 handWorldPos)
    {
        if (!CanEjectMagazineNow())
        {
            if (seatedMagHandle != null)
                seatedMagHandle.ForceRelease();
            return;
        }

        m_MagPullActive = true;
        m_MagPullStartHandPos = handWorldPos;
        m_MagPullOffset = 0f;
        SendHaptic(interactor, 0.20f, 0.04f);
    }

    public void EndMagPullGrab(IXRSelectInteractor interactor)
    {
        if (!m_MagPullActive)
            return;

        m_MagPullActive = false;
        if (m_MagPullOffset >= magPullDetachDistance * 0.65f && CanEjectMagazineNow())
        {
            CompleteMagazineEject(interactor, pullImpulse: 0.6f);
        }
        else
        {
            m_MagPullOffset = 0f;
            ApplySeatedMagazineOffset(0f);
        }
    }

    private void UpdateMagazinePullAndSeat()
    {
        if (m_MagPullActive && seatedMagHandle != null && seatedMagHandle.IsGrabbed)
        {
            Vector3 handPos = seatedMagHandle.GetInteractorWorldPosition();
            Vector3 ejectWorldDir = transform.TransformDirection(k_PistolMagEjectAxis);
            float pull = Vector3.Dot(handPos - m_MagPullStartHandPos, ejectWorldDir);
            m_MagPullOffset = Mathf.Clamp(pull, 0f, magPullDetachDistance * 1.15f);
            ApplySeatedMagazineOffset(m_MagPullOffset);

            if (m_MagPullOffset >= magPullDetachDistance)
            {
                IXRSelectInteractor pullingHand = seatedMagHandle.ActiveInteractor;
                m_MagPullActive = false;
                seatedMagHandle.ForceRelease();
                CompleteMagazineEject(pullingHand, pullImpulse: 0.75f);
            }
            return;
        }

        if (m_MagSeatAnimProgress < 1f)
        {
            m_MagSeatAnimProgress = Mathf.MoveTowards(m_MagSeatAnimProgress, 1f, Time.deltaTime * 11.0f);
            float remainingOffset = (1f - m_MagSeatAnimProgress) * 0.055f;
            ApplySeatedMagazineOffset(remainingOffset);
        }
    }

    public bool TryEjectEmptyMagazine(IXRSelectInteractor triggeringInteractor = null, float ejectSpeed = 1.1f)
    {
        if (!CanEjectMagazineNow())
            return false;

        if (m_MagPullActive && seatedMagHandle != null)
        {
            m_MagPullActive = false;
            seatedMagHandle.ForceRelease();
        }

        CompleteMagazineEject(triggeringInteractor, ejectSpeed);
        return true;
    }

    private void CompleteMagazineEject(IXRSelectInteractor offHandInteractor, float pullImpulse)
    {
        Vector3 spawnPos = m_SeatedMagTransform != null
            ? m_SeatedMagTransform.position
            : (magwellInsertZone != null ? magwellInsertZone.position : transform.position);
        Quaternion spawnRot = m_SeatedMagTransform != null ? m_SeatedMagTransform.rotation : transform.rotation;

        int removedBullets = m_Pistol.EjectSeatedMagazineAndReturnMagBullets(out bool droppedWasSpecial);
        if (droppedWasSpecial && Round6FinaleManager.Instance != null)
        {
            Round6FinaleManager.Instance.NotifySpecialBulletMissed();
        }
        m_MagPullOffset = 0f;
        m_MagReinsertCooldownEnd = Time.time + 0.20f;

        if (m_SeatedMagTransform != null)
        {
            m_SeatedMagTransform.gameObject.SetActive(false);
        }
        if (seatedMagHandle != null)
        {
            seatedMagHandle.transform.localPosition = m_MagHandleRestLocalPos;
            seatedMagHandle.gameObject.SetActive(false);
        }

        SpawnDroppedMagazine(spawnPos, spawnRot, pullImpulse, removedBullets);
        SyncBulletVisibility();

        SendHapticToPistolHand(0.45f, 0.07f);
        SendHaptic(offHandInteractor, 0.35f, 0.06f);
        onMagazineEjected?.Invoke();
    }

    private void SpawnDroppedMagazine(Vector3 worldPos, Quaternion worldRot, float ejectSpeed, int bulletsInMag)
    {
        if (emptyMagazineDropPrefab == null)
            return;

        Vector3 ejectDir = transform.TransformDirection(k_PistolMagEjectAxis);
        GameObject dropped = Instantiate(emptyMagazineDropPrefab, worldPos + ejectDir * 0.03f, worldRot);
        dropped.name = bulletsInMag > 0 ? "DroppedGlockMagazine" : "EmptyGlockMagazine_Dropped";

        Transform topBullet = dropped.transform.Find("Bullet");
        if (topBullet != null)
        {
            topBullet.gameObject.SetActive(bulletsInMag > 0);
        }

        BoxCollider box = dropped.GetComponent<BoxCollider>();
        if (box == null)
        {
            box = dropped.AddComponent<BoxCollider>();
            box.center = new Vector3(-0.0055f, 0.010f, 0f);
            box.size = new Vector3(0.070f, 0.115f, 0.024f);
        }

        Rigidbody rb = dropped.GetComponent<Rigidbody>();
        if (rb == null)
            rb = dropped.AddComponent<Rigidbody>();
        rb.mass = 0.12f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = ejectDir * Mathf.Max(0.25f, ejectSpeed);

        if (m_PistolSolidColliders != null)
        {
            for (int i = 0; i < m_PistolSolidColliders.Length; i++)
            {
                if (m_PistolSolidColliders[i] != null)
                {
                    Physics.IgnoreCollision(box, m_PistolSolidColliders[i], true);
                }
            }
        }

        Destroy(dropped, Mathf.Max(1.0f, emptyMagDestroyDelay));
    }

    private void UpdateMagwellInsertionCheck()
    {
        if (magwellInsertZone == null)
            return;

        // Only accept insertion when the magwell is empty and cooldown elapsed.
        if (m_Pistol.HasMagazineInserted || Time.time < m_MagReinsertCooldownEnd)
        {
            if (m_IgnoredApproachMags.Count > 0)
            {
                RestoreAllApproachMagCollisions();
            }
            return;
        }

        Vector3 magwellPos = magwellInsertZone.position;
        Vector3 gripUpWorld = transform.TransformDirection(-k_PistolMagEjectAxis);
        float approachRadius = Mathf.Max(magwellApproachIgnoreRadius, magInsertRange + 0.08f);
        var activePickups = HolyBulletPickup.ActivePickups;

        // Check active magazines directly (zero physics OverlapSphere buffer overflow from finger capsules).
        for (int i = activePickups.Count - 1; i >= 0; i--)
        {
            HolyBulletPickup magPickup = activePickups[i];
            if (magPickup == null || magPickup.IsCollected || !magPickup.IsPhysicalMagazinePickup)
                continue;

            float distRoot = Vector3.Distance(magPickup.transform.position, magwellPos);
            float distTop = Vector3.Distance(magPickup.InsertCheckWorldCenter, magwellPos);
            float bestDist = Mathf.Min(distRoot, distTop);

            if (bestDist <= approachRadius)
            {
                EnsureApproachCollisionIgnored(magPickup);

                if (!magPickup.IsHeldByHand)
                    continue;

                if (bestDist > magInsertRange)
                    continue;

                if (magwellMaxInsertAngle < 179.5f)
                {
                    float alignmentAngle = Vector3.Angle(magPickup.transform.up, gripUpWorld);
                    if (alignmentAngle > magwellMaxInsertAngle)
                        continue;
                }

                InsertFreshMagazinePickup(magPickup);
                return;
            }
        }

        // Restore collisions for any magazine that moved back out of approach range.
        for (int i = m_IgnoredApproachMags.Count - 1; i >= 0; i--)
        {
            HolyBulletPickup tracked = m_IgnoredApproachMags[i];
            if (tracked == null || tracked.IsCollected)
            {
                m_IgnoredApproachMags.RemoveAt(i);
                continue;
            }

            float dist = Mathf.Min(
                Vector3.Distance(tracked.transform.position, magwellPos),
                Vector3.Distance(tracked.InsertCheckWorldCenter, magwellPos));
            if (dist > approachRadius * 1.35f)
            {
                RestoreApproachCollision(tracked);
                m_IgnoredApproachMags.RemoveAt(i);
            }
        }
    }

    private void InsertFreshMagazinePickup(HolyBulletPickup magPickup)
    {
        IXRSelectInteractor magHand = magPickup.HoldingInteractor;
        int bulletsLoaded = magPickup.AmmoAmount;
        bool isSpecial = magPickup.IsSpecialFinalBullet;
        Vector3 insertPos = magwellInsertZone != null ? magwellInsertZone.position : transform.position;

        RestoreAllApproachMagCollisions();
        magPickup.ConsumeIntoPistol(insertPos);

        SeatMagazineInPistol(bulletsLoaded, magHand, isSpecial);
    }

    private void SeatMagazineInPistol(int bulletsLoaded, IXRInteractor magHand, bool isSpecialFinalMagazine = false)
    {
        m_Pistol.LoadFreshMagazineIntoMagwell(bulletsLoaded, isSpecialFinalMagazine);

        if (m_SeatedMagTransform != null)
        {
            m_SeatedMagTransform.gameObject.SetActive(true);
        }
        if (seatedMagHandle != null)
        {
            seatedMagHandle.gameObject.SetActive(true);
            seatedMagHandle.transform.localPosition = m_MagHandleRestLocalPos;
        }

        // Smooth 0.09s slide-up seating animation into the grip.
        m_MagSeatAnimProgress = 0f;
        ApplySeatedMagazineOffset(0.055f);
        SyncBulletVisibility();

        SendHapticToPistolHand(0.58f, 0.09f);
        SendHaptic(magHand, 0.50f, 0.08f);
        onMagazineInserted?.Invoke();
    }

    private void ApplySeatedMagazineOffset(float metersOut)
    {
        if (m_SeatedMagTransform != null)
        {
            m_SeatedMagTransform.localPosition = m_SeatedMagRestLocalPos + k_VisualMagEjectAxis * metersOut;
        }

        if (seatedMagHandle != null)
        {
            seatedMagHandle.transform.localPosition = m_MagHandleRestLocalPos + k_PistolMagEjectAxis * metersOut;
        }
    }

    public void SyncAllVisualPartsImmediate()
    {
        if (m_Pistol == null)
            return;

        bool hasMag = m_Pistol.HasMagazineInserted;
        if (m_SeatedMagTransform != null)
        {
            m_SeatedMagTransform.gameObject.SetActive(hasMag);
            m_SeatedMagTransform.localPosition = m_SeatedMagRestLocalPos;
        }

        if (seatedMagHandle != null)
        {
            seatedMagHandle.gameObject.SetActive(hasMag);
            seatedMagHandle.transform.localPosition = m_MagHandleRestLocalPos;
        }

        m_SlideLockedOpen = m_Pistol.RequireManualReload && !m_Pistol.IsChambered && (m_Pistol.CurrentAmmo <= 0 || m_SlideLockedOpen);
        m_SlideTravel = m_SlideLockedOpen ? slideLockedBackDistance : 0f;
        m_SlideAnimState = SlideAnimState.Idle;
        ApplySlideVisualPosition();
        SyncBulletVisibility();
    }

    private void SyncBulletVisibility()
    {
        if (m_Pistol == null)
            return;

        if (m_ChamberedBullet != null)
        {
            m_ChamberedBullet.SetActive(m_Pistol.IsChambered && m_Pistol.CurrentAmmo > 0);
        }

        if (m_SeatedMagTopBullet != null)
        {
            int bulletsInMag = m_Pistol.IsChambered ? Mathf.Max(0, m_Pistol.CurrentAmmo - 1) : m_Pistol.CurrentAmmo;
            m_SeatedMagTopBullet.SetActive(m_Pistol.HasMagazineInserted && bulletsInMag > 0);
        }
    }

    // =========================================================================
    // CONTROLLER INPUTS (B/Y EJECT, L1/R1 INDEX TRIGGER) & KEYBOARD SHORTCUTS
    // =========================================================================
    private void CreateControllerInputActions()
    {
        if (m_LeftSecondaryButton == null)
        {
            m_LeftSecondaryButton = new InputAction("PistolLeftMagEject", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
            m_LeftSecondaryButton.Enable();
        }
        if (m_RightSecondaryButton == null)
        {
            m_RightSecondaryButton = new InputAction("PistolRightMagEject", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
            m_RightSecondaryButton.Enable();
        }
        if (m_LeftTriggerAxis == null)
        {
            m_LeftTriggerAxis = new InputAction("PistolLeftIndexTrigger", InputActionType.Value, "<XRController>{LeftHand}/trigger");
            m_LeftTriggerAxis.Enable();
        }
        if (m_RightTriggerAxis == null)
        {
            m_RightTriggerAxis = new InputAction("PistolRightIndexTrigger", InputActionType.Value, "<XRController>{RightHand}/trigger");
            m_RightTriggerAxis.Enable();
        }
    }

    private void DisposeControllerInputActions()
    {
        DisposeAction(ref m_LeftSecondaryButton);
        DisposeAction(ref m_RightSecondaryButton);
        DisposeAction(ref m_LeftTriggerAxis);
        DisposeAction(ref m_RightTriggerAxis);
    }

    private static void DisposeAction(ref InputAction action)
    {
        if (action != null)
        {
            action.Disable();
            action.Dispose();
            action = null;
        }
    }

    private bool ReadHandTriggerDown(InteractorHandedness side, NearFarInteractor handInteractor, bool wasDown)
    {
        float threshold = wasDown ? 0.35f : 0.55f;

        if (handInteractor != null && handInteractor.activateInput != null)
        {
            if (handInteractor.activateInput.ReadIsPerformed())
                return true;

            if (handInteractor.activateInput.ReadValue() >= threshold)
                return true;
        }

        InputAction directAxis = side == InteractorHandedness.Left ? m_LeftTriggerAxis : m_RightTriggerAxis;
        if (directAxis != null && directAxis.ReadValue<float>() >= threshold)
            return true;

        return false;
    }

    private void UpdateSecondaryButtonEject()
    {
        if (!allowSecondaryButtonEject || !CanEjectMagazineNow() || m_PistolGrab == null || !m_PistolGrab.isSelected)
            return;

        IXRSelectInteractor holder = GetPistolHandInteractor();
        if (holder == null)
            return;

        bool pressed = false;
        if (holder.handedness == InteractorHandedness.Left)
        {
            pressed = m_LeftSecondaryButton != null && m_LeftSecondaryButton.WasPressedThisFrame();
        }
        else if (holder.handedness == InteractorHandedness.Right)
        {
            pressed = m_RightSecondaryButton != null && m_RightSecondaryButton.WasPressedThisFrame();
        }
        else
        {
            string lowerName = holder.transform.name.ToLowerInvariant();
            if (lowerName.Contains("left"))
                pressed = m_LeftSecondaryButton != null && m_LeftSecondaryButton.WasPressedThisFrame();
            else if (lowerName.Contains("right"))
                pressed = m_RightSecondaryButton != null && m_RightSecondaryButton.WasPressedThisFrame();
        }

        if (pressed)
        {
            TryEjectEmptyMagazine(holder, 1.25f);
        }
    }

    private void UpdateKeyboardShortcuts()
    {
        if (!enableKeyboardReloadShortcuts || Keyboard.current == null)
            return;

        // E = Eject magazine
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            TryEjectEmptyMagazine(null, 1.15f);
        }

        // G = Simulate inserting a fresh 2-bullet magazine (only when 0 ammo & magwell open)
        if (Keyboard.current.gKey.wasPressedThisFrame)
        {
            if (!m_Pistol.HasMagazineInserted && m_Pistol.CanPickUpNewMagazine)
            {
                HolyBulletPickup worldMag = FindFirstObjectByType<HolyBulletPickup>();
                if (worldMag != null && !worldMag.IsCollected)
                {
                    InsertFreshMagazinePickup(worldMag);
                }
                else
                {
                    SeatMagazineInPistol(2, null);
                }
            }
        }

        // R = Rack the empty slide to chamber bullet #1
        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            if (m_Pistol.HasMagazineInserted && m_Pistol.CurrentAmmo > 0 && !m_Pistol.IsChambered)
            {
                m_SlideLockedOpen = false;
                m_SlideTravel = slideMaxPullDistance;
                m_SlideAnimState = SlideAnimState.SpringForward;
                m_Pistol.ChamberRoundFromSlideRack();
                SyncBulletVisibility();
                onSlideRacked?.Invoke();
            }
        }
    }

    // =========================================================================
    // COLLISION & INTERACTOR HELPERS
    // =========================================================================
    private void EnsureApproachCollisionIgnored(HolyBulletPickup magPickup)
    {
        if (magPickup == null || m_IgnoredApproachMags.Contains(magPickup))
            return;

        SetCollisionIgnoredWithMagazine(magPickup, true);
        m_IgnoredApproachMags.Add(magPickup);
    }

    private void RestoreApproachCollision(HolyBulletPickup magPickup)
    {
        if (magPickup == null)
            return;

        SetCollisionIgnoredWithMagazine(magPickup, false);
    }

    private void RestoreAllApproachMagCollisions()
    {
        for (int i = 0; i < m_IgnoredApproachMags.Count; i++)
        {
            RestoreApproachCollision(m_IgnoredApproachMags[i]);
        }
        m_IgnoredApproachMags.Clear();
    }

    private void SetCollisionIgnoredWithMagazine(HolyBulletPickup magPickup, bool ignored)
    {
        if (magPickup == null || m_PistolSolidColliders == null)
            return;

        Collider[] magCols = magPickup.GetComponentsInChildren<Collider>(true);
        for (int m = 0; m < magCols.Length; m++)
        {
            if (magCols[m] == null || magCols[m].isTrigger)
                continue;

            for (int p = 0; p < m_PistolSolidColliders.Length; p++)
            {
                if (m_PistolSolidColliders[p] != null)
                {
                    Physics.IgnoreCollision(magCols[m], m_PistolSolidColliders[p], ignored);
                }
            }
        }
    }

    private IXRSelectInteractor GetPistolHandInteractor()
    {
        if (m_PistolGrab == null || m_PistolGrab.interactorsSelecting.Count == 0)
            return null;

        for (int i = 0; i < m_PistolGrab.interactorsSelecting.Count; i++)
        {
            if (!(m_PistolGrab.interactorsSelecting[i] is XRSocketInteractor))
                return m_PistolGrab.interactorsSelecting[i];
        }

        return null;
    }

    private NearFarInteractor GetOffHandInteractor()
    {
        IXRSelectInteractor pistolHand = GetPistolHandInteractor();
        if (pistolHand == null)
            return null;

        if (pistolHand.handedness == InteractorHandedness.Right)
            return m_LeftHandInteractor;
        if (pistolHand.handedness == InteractorHandedness.Left)
            return m_RightHandInteractor;

        string lower = pistolHand.transform.name.ToLowerInvariant();
        if (lower.Contains("right"))
            return m_LeftHandInteractor;
        if (lower.Contains("left"))
            return m_RightHandInteractor;

        return null;
    }

    private static Transform GetHandAttachTransform(NearFarInteractor hand)
    {
        if (hand == null)
            return null;

        if (hand.attachTransform != null)
            return hand.attachTransform;

        return hand.transform.parent != null ? hand.transform.parent : hand.transform;
    }

    private static Vector3 GetHandWorldPosition(NearFarInteractor hand)
    {
        Transform t = GetHandAttachTransform(hand);
        return t != null ? t.position : Vector3.zero;
    }

    private Vector3 GetSlideWorldAnchorPosition()
    {
        if (slideHandle != null)
            return slideHandle.transform.position;

        if (m_EmptySlideTransform != null)
            return m_EmptySlideTransform.position;

        return transform.position + transform.up * 0.05f;
    }

    private bool IsInteractorHoldingPistol(IXRSelectInteractor interactor)
    {
        if (m_PistolGrab == null || interactor == null)
            return false;

        for (int i = 0; i < m_PistolGrab.interactorsSelecting.Count; i++)
        {
            if (ReferenceEquals(m_PistolGrab.interactorsSelecting[i], interactor))
                return true;
        }

        return false;
    }

    private void SendHapticToPistolHand(float amplitude, float duration)
    {
        SendHaptic(GetPistolHandInteractor(), amplitude, duration);
    }

    private static void SendHaptic(IXRInteractor interactor, float amplitude, float duration)
    {
        Component comp = interactor as Component;
        if (comp == null)
            return;

        HapticImpulsePlayer haptic = comp.GetComponentInParent<HapticImpulsePlayer>();
        if (haptic != null)
        {
            haptic.SendHapticImpulse(amplitude, duration);
        }
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null)
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == targetName)
                return children[i];
        }
        return null;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!drawRangeGizmos)
            return;

        Transform magAnchor = magwellInsertZone != null ? magwellInsertZone : FindChildRecursive(transform, "MagwellInsertZone");
        if (magAnchor != null)
        {
            Gizmos.color = new Color(0.15f, 0.85f, 1.0f, 0.55f);
            Gizmos.DrawWireSphere(magAnchor.position, magGrabRange);

            Gizmos.color = new Color(0.20f, 1.0f, 0.45f, 0.55f);
            Gizmos.DrawWireSphere(magAnchor.position, magInsertRange);
        }

        Vector3 slidePos = slideHandle != null
            ? slideHandle.transform.position
            : (transform.position + transform.up * 0.054f - transform.forward * 0.022f);

        Gizmos.color = new Color(1.0f, 0.85f, 0.20f, 0.55f);
        Gizmos.DrawWireSphere(slidePos, slideGrabRange);
    }
#endif
}
