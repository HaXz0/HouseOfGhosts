using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Connects an interactive cupboard or drawer to GhostAI's hiding spot system without modifying
/// Leo's XRHingedHandle.cs or XRSlider.cs. Tracks how far open the furniture is, manages subtle
/// pre-open clues (cold seam mist + UV handprint), plays the interior eyes/mist reveal and burst-out
/// VFX, and computes a VR-comfortable emerge point in front of the furniture.
/// </summary>
[DisallowMultipleComponent]
public class GhostFurnitureContainer : MonoBehaviour
{
    public enum ContainerType
    {
        HingedDoor = 0,
        SlidingDrawer = 1
    }

    public enum RevealStyle
    {
        MistBurstOut = 0,
        DirectBodyInside = 1
    }

    [Header("Container Configuration")]
    [Tooltip("HingedDoor reads rotation angle on hingeTransform; SlidingDrawer reads XRSlider.Value or slide distance.")]
    [SerializeField] private ContainerType containerType = ContainerType.HingedDoor;

    [Tooltip("MistBurstOut: condensed mist + glowing eyes inside, erupts into real ghost model in front (works for drawers & shelved cupboards). DirectBodyInside: for future tall shelf-free wardrobes.")]
    [SerializeField] private RevealStyle revealStyle = RevealStyle.MistBurstOut;

    [Tooltip("Normalized openness (0..1) at which opening the door/drawer triggers the ghost reveal.")]
    [Range(0.05f, 0.85f)]
    [SerializeField] private float openTriggerRatio = 0.22f;

    [Tooltip("Maximum openness (0..1) allowed for the ghost to choose this container as a hiding spot (skips open drawers/cupboards).")]
    [Range(0.02f, 0.5f)]
    [SerializeField] private float maxClosedRatioToHide = 0.15f;

    [Header("Door / Drawer Motion References (Read-Only)")]
    [Tooltip("For HingedDoor: the hinge pivot Transform (e.g. Cupboard Hinge).")]
    [SerializeField] private Transform hingeTransform;

    [Tooltip("For HingedDoor: full open angle in degrees (matches XRHingedHandle maxAngle, default 105).")]
    [SerializeField] private float fullOpenAngle = 105f;

    [Tooltip("For SlidingDrawer: reference to XRSlider on Grab Handle (optional — falls back to Closed/Open position refs).")]
    [SerializeField] private XRSlider drawerSlider;

    [Tooltip("For SlidingDrawer fallback: moving drawer Transform (e.g. Sliding Drawer).")]
    [SerializeField] private Transform slidingDrawerTransform;

    [Tooltip("For SlidingDrawer fallback: closed position reference Transform.")]
    [SerializeField] private Transform closedPositionRef;

    [Tooltip("For SlidingDrawer fallback: open position reference Transform.")]
    [SerializeField] private Transform openPositionRef;

    [Header("Anchors & Clues")]
    [Tooltip("Point inside the dark compartment where mist & glowing eyes sit. On drawers, parent this under Sliding Drawer so it pulls out with the drawer!")]
    [SerializeField] private Transform interiorAnchor;

    [Tooltip("Floor-height or body-center point in front of the furniture where the full ghost body coalesces.")]
    [SerializeField] private Transform emergePoint;

    [Tooltip("Door/drawer seam point where faint cold mist leaks out while the ghost is hiding inside.")]
    [SerializeField] private Transform crackLeakPoint;

    [Tooltip("Optional GhostTrace (Handprint) on the door/drawer front that glows purple under UV while the ghost is inside.")]
    [SerializeField] private GhostTrace uvClueTrace;

    [Tooltip("Collider of the door or drawer front hosting the UV clue (ignored as self-blocker by FlashlightCaptureDetector).")]
    [SerializeField] private Collider uvClueSurfaceCollider;

    [Tooltip("Purple UV glow color for the container handprint clue while the ghost hides inside.")]
    [SerializeField] private Color uvClueColor = new Color(0.62f, 0.22f, 1.0f, 1.0f);

    [Header("Quest-3 VFX Prefabs (Instantiated Once & Reused)")]
    [Tooltip("Looping subtle cold mist wisps seeping out of the closed crack while occupied.")]
    [SerializeField] private GameObject crackLeakVfxPrefab;

    [Tooltip("Coiled dark mist + eerie glowing ghost eyes inside the open compartment right before burst-out.")]
    [SerializeField] private GameObject interiorEssenceVfxPrefab;

    [Tooltip("Explosive spectral mist & ribbon surge erupting from interiorAnchor toward emergePoint.")]
    [SerializeField] private GameObject burstEmergeVfxPrefab;

    [Tooltip("Inward swirling mist vortex pulled into crackLeakPoint when the fleeing ghost hides inside.")]
    [SerializeField] private GameObject suckInVfxPrefab;

    [Header("VR Comfort Settings")]
    [Tooltip("Minimum horizontal distance (meters) from playerHead when emerging so the ghost never spawns inside the player's camera.")]
    [Range(0.55f, 1.6f)]
    [SerializeField] private float minPlayerEmergeClearance = 0.85f;

    [Header("Future Audio / Interaction Events")]
    public UnityEvent onGhostEnteredContainer;
    public UnityEvent onContainerOpenedWithGhost;
    public UnityEvent onGhostEmergedFromContainer;
    public UnityEvent onSearchHintPulse;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private bool isOccupied = false;
    [SerializeField] private bool isReservedForTestDummy = false;
    [SerializeField] private float currentOpenRatio = 0f;

    private Quaternion m_ClosedHingeLocalRotation;
    private bool m_HasCachedClosedRotation = false;

    private GameObject m_CrackLeakInstance;
    private ParticleSystem[] m_CrackLeakSystems;
    private GameObject m_InteriorEssenceInstance;
    private ParticleSystem[] m_InteriorEssenceSystems;
    private GameObject m_BurstEmergeInstance;
    private ParticleSystem[] m_BurstEmergeSystems;
    private GameObject m_SuckInInstance;
    private ParticleSystem[] m_SuckInSystems;

    public ContainerType Type => containerType;
    public RevealStyle Style => revealStyle;
    public bool IsOccupied => isOccupied;
    public bool IsReservedForTestDummy => isReservedForTestDummy;
    public float OpenRatio => ComputeOpenRatio();
    public bool IsOpenPastRevealThreshold => ComputeOpenRatio() >= openTriggerRatio;
    public bool CanAcceptGhost => !isReservedForTestDummy && !isOccupied && ComputeOpenRatio() <= maxClosedRatioToHide;

    public void SetReservedForTestDummy(bool reserved)
    {
        isReservedForTestDummy = reserved;
    }

    public Vector3 InteriorPosition => interiorAnchor != null ? interiorAnchor.position : transform.position + Vector3.up * 0.85f;
    public Vector3 EmergePosition => emergePoint != null ? emergePoint.position : transform.position - transform.forward * 0.95f + Vector3.up * 1.0f;
    public Vector3 CrackLeakPosition => crackLeakPoint != null ? crackLeakPoint.position : InteriorPosition;

    private void Awake()
    {
        AutoDiscoverReferencesIfMissing();

        if (hingeTransform != null)
        {
            m_ClosedHingeLocalRotation = hingeTransform.localRotation;
            m_HasCachedClosedRotation = true;
        }

        if (uvClueTrace != null)
        {
            uvClueTrace.gameObject.SetActive(false);
        }

        EnsureVfxInstancesCreated();
        StopAllParticleSystems(m_CrackLeakSystems, clearImmediately: true);
        StopAllParticleSystems(m_InteriorEssenceSystems, clearImmediately: true);
        StopAllParticleSystems(m_BurstEmergeSystems, clearImmediately: true);
        StopAllParticleSystems(m_SuckInSystems, clearImmediately: true);
    }

    private void Update()
    {
        currentOpenRatio = ComputeOpenRatio();
    }

    private void AutoDiscoverReferencesIfMissing()
    {
        if (containerType == ContainerType.HingedDoor && hingeTransform == null)
        {
            Transform foundHinge = transform.Find("Cupboard Hinge");
            if (foundHinge != null) hingeTransform = foundHinge;
        }

        if (containerType == ContainerType.SlidingDrawer)
        {
            if (drawerSlider == null) drawerSlider = GetComponentInChildren<XRSlider>(true);
            if (slidingDrawerTransform == null) slidingDrawerTransform = transform.Find("Sliding Drawer");
            if (closedPositionRef == null) closedPositionRef = transform.Find("Closed Position");
            if (openPositionRef == null) openPositionRef = transform.Find("Open Position");
        }
    }

    private float ComputeOpenRatio()
    {
        if (containerType == ContainerType.HingedDoor)
        {
            if (hingeTransform == null)
                return 0f;

            if (!m_HasCachedClosedRotation)
            {
                m_ClosedHingeLocalRotation = hingeTransform.localRotation;
                m_HasCachedClosedRotation = true;
            }

            float angle = Quaternion.Angle(m_ClosedHingeLocalRotation, hingeTransform.localRotation);
            return Mathf.Clamp01(angle / Mathf.Max(10f, fullOpenAngle));
        }

        if (drawerSlider != null)
        {
            return Mathf.Clamp01(drawerSlider.Value);
        }

        if (slidingDrawerTransform != null && closedPositionRef != null && openPositionRef != null)
        {
            Vector3 track = openPositionRef.position - closedPositionRef.position;
            float len = track.magnitude;
            if (len > 0.001f)
            {
                float proj = Vector3.Dot(slidingDrawerTransform.position - closedPositionRef.position, track / len);
                return Mathf.Clamp01(proj / len);
            }
        }

        return 0f;
    }

    /// <summary>
    /// Marks this furniture as occupied or empty, toggling the subtle seam mist leak and UV handprint clue.
    /// </summary>
    public void SetOccupied(bool occupied)
    {
        isOccupied = occupied;
        EnsureVfxInstancesCreated();

        if (occupied)
        {
            PlayCrackLeakVfx();
            ActivateUVClue();
            onGhostEnteredContainer?.Invoke();
        }
        else
        {
            StopAllParticleSystems(m_CrackLeakSystems, clearImmediately: false);
            StopAllParticleSystems(m_InteriorEssenceSystems, clearImmediately: false);
            DeactivateUVClue();
        }
    }

    /// <summary>
    /// Plays the directional mist vortex sucked into the furniture crack as the fleeing ghost hides inside.
    /// </summary>
    public void PlaySuckInVfx(Vector3 fromWorldPos)
    {
        EnsureVfxInstancesCreated();
        if (m_SuckInInstance == null)
            return;

        Vector3 targetPos = CrackLeakPosition;
        Vector3 dir = targetPos - fromWorldPos;
        dir.y *= 0.35f;
        Quaternion rot = dir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(dir.normalized, Vector3.up)
            : Quaternion.LookRotation(transform.forward, Vector3.up);

        m_SuckInInstance.transform.SetPositionAndRotation(targetPos, rot);
        m_SuckInInstance.SetActive(true);
        RestartParticleSystems(m_SuckInSystems);
    }

    /// <summary>
    /// Plays the eerie glowing eyes + coiled dark mist inside the newly opened drawer/cupboard compartment.
    /// </summary>
    public void PlayInteriorRevealVfx()
    {
        EnsureVfxInstancesCreated();
        StopAllParticleSystems(m_CrackLeakSystems, clearImmediately: false);

        if (m_InteriorEssenceInstance != null)
        {
            Transform anchor = interiorAnchor != null ? interiorAnchor : transform;
            m_InteriorEssenceInstance.transform.SetParent(anchor, false);
            m_InteriorEssenceInstance.transform.localPosition = Vector3.zero;
            m_InteriorEssenceInstance.transform.localRotation = Quaternion.identity;
            m_InteriorEssenceInstance.SetActive(true);
            RestartParticleSystems(m_InteriorEssenceSystems);
        }

        onContainerOpenedWithGhost?.Invoke();
    }

    /// <summary>
    /// Plays the explosive spectral mist & ribbon surge erupting from inside the furniture toward the emerge point.
    /// </summary>
    public void PlayBurstEmergeVfx(Vector3 toWorldPos)
    {
        EnsureVfxInstancesCreated();
        StopAllParticleSystems(m_InteriorEssenceSystems, clearImmediately: false);

        if (m_BurstEmergeInstance != null)
        {
            Vector3 startPos = InteriorPosition;
            Vector3 dir = toWorldPos - startPos;
            Quaternion rot = dir.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(dir.normalized, Vector3.up)
                : Quaternion.LookRotation(-transform.forward, Vector3.up);

            m_BurstEmergeInstance.transform.SetPositionAndRotation(startPos, rot);
            m_BurstEmergeInstance.SetActive(true);
            RestartParticleSystems(m_BurstEmergeSystems);
        }

        onGhostEmergedFromContainer?.Invoke();
    }

    /// <summary>
    /// Fires an extra cold mist pulse out of the seam and refreshes the UV clue when the 60s Search Hint triggers.
    /// </summary>
    public void PulseSearchHintVfx()
    {
        if (!isOccupied)
            return;

        EnsureVfxInstancesCreated();
        ActivateUVClue();

        if (m_CrackLeakSystems != null)
        {
            for (int i = 0; i < m_CrackLeakSystems.Length; i++)
            {
                if (m_CrackLeakSystems[i] != null)
                {
                    m_CrackLeakSystems[i].Emit(6);
                }
            }
        }

        onSearchHintPulse?.Invoke();
    }

    /// <summary>
    /// Computes a VR-comfortable world position in front of the furniture where the ghost body materializes,
    /// shifting gently aside if the player is standing right on top of the default emerge point.
    /// </summary>
    public Vector3 GetSafeEmergePosition(Transform playerHead)
    {
        Vector3 basePos = EmergePosition;
        if (playerHead == null)
            return basePos;

        Vector3 flatToBase = new Vector3(basePos.x - playerHead.position.x, 0f, basePos.z - playerHead.position.z);
        float dist = flatToBase.magnitude;
        if (dist >= minPlayerEmergeClearance)
            return basePos;

        // Player is standing very close to the furniture front: offset slightly to the side (never inside the player's face!)
        Vector3 frontOut = (basePos - InteriorPosition);
        frontOut.y = 0f;
        frontOut = frontOut.sqrMagnitude > 0.001f ? frontOut.normalized : -transform.forward;
        Vector3 sideAxis = Vector3.Cross(Vector3.up, frontOut).normalized;

        Vector3 playerOffset = playerHead.position - InteriorPosition;
        float sideSign = Vector3.Dot(playerOffset, sideAxis) >= 0f ? -1f : 1f;

        Vector3 shifted = basePos + sideAxis * (sideSign * 0.72f) + frontOut * 0.18f;
        Vector3 flatCheck = new Vector3(shifted.x - playerHead.position.x, 0f, shifted.z - playerHead.position.z);
        if (flatCheck.magnitude < minPlayerEmergeClearance && flatCheck.sqrMagnitude > 0.0001f)
        {
            Vector3 pushed = playerHead.position + flatCheck.normalized * minPlayerEmergeClearance;
            shifted.x = pushed.x;
            shifted.z = pushed.z;
        }

        return shifted;
    }

    private void ActivateUVClue()
    {
        if (uvClueTrace == null)
            return;

        Transform t = uvClueTrace.transform;
        Vector3 outwardNormal = -t.forward;
        Vector3 scale = t.localScale;
        if (scale.x < 0.05f || scale.y < 0.05f)
        {
            scale = new Vector3(0.18f, 0.22f, 1.0f);
        }

        uvClueTrace.ActivateTrace(
            t.position,
            t.rotation,
            outwardNormal,
            scale,
            999f,
            GhostTrace.TraceVisualType.Handprint,
            uvClueColor,
            randomSeed: 1.4f,
            customSilhouette: null,
            surfaceCollider: uvClueSurfaceCollider
        );
    }

    private void DeactivateUVClue()
    {
        if (uvClueTrace != null)
        {
            uvClueTrace.gameObject.SetActive(false);
        }
    }

    private void PlayCrackLeakVfx()
    {
        if (m_CrackLeakInstance == null)
            return;

        Transform anchor = crackLeakPoint != null ? crackLeakPoint : transform;
        m_CrackLeakInstance.transform.SetParent(anchor, false);
        m_CrackLeakInstance.transform.localPosition = Vector3.zero;
        m_CrackLeakInstance.transform.localRotation = Quaternion.identity;
        m_CrackLeakInstance.SetActive(true);
        RestartParticleSystems(m_CrackLeakSystems);
    }

    private void EnsureVfxInstancesCreated()
    {
        if (m_CrackLeakInstance == null && crackLeakVfxPrefab != null)
        {
            Transform parent = crackLeakPoint != null ? crackLeakPoint : transform;
            m_CrackLeakInstance = Instantiate(crackLeakVfxPrefab, parent, false);
            m_CrackLeakInstance.name = "Runtime_CrackLeakVfx";
            m_CrackLeakSystems = m_CrackLeakInstance.GetComponentsInChildren<ParticleSystem>(true);
            m_CrackLeakInstance.SetActive(false);
        }

        if (m_InteriorEssenceInstance == null && interiorEssenceVfxPrefab != null)
        {
            Transform parent = interiorAnchor != null ? interiorAnchor : transform;
            m_InteriorEssenceInstance = Instantiate(interiorEssenceVfxPrefab, parent, false);
            m_InteriorEssenceInstance.name = "Runtime_InteriorEssenceVfx";
            m_InteriorEssenceSystems = m_InteriorEssenceInstance.GetComponentsInChildren<ParticleSystem>(true);
            m_InteriorEssenceInstance.SetActive(false);
        }

        if (m_BurstEmergeInstance == null && burstEmergeVfxPrefab != null)
        {
            m_BurstEmergeInstance = Instantiate(burstEmergeVfxPrefab, transform, false);
            m_BurstEmergeInstance.name = "Runtime_BurstEmergeVfx";
            m_BurstEmergeSystems = m_BurstEmergeInstance.GetComponentsInChildren<ParticleSystem>(true);
            m_BurstEmergeInstance.SetActive(false);
        }

        if (m_SuckInInstance == null && suckInVfxPrefab != null)
        {
            m_SuckInInstance = Instantiate(suckInVfxPrefab, transform, false);
            m_SuckInInstance.name = "Runtime_SuckInVfx";
            m_SuckInSystems = m_SuckInInstance.GetComponentsInChildren<ParticleSystem>(true);
            m_SuckInInstance.SetActive(false);
        }
    }

    private static void RestartParticleSystems(ParticleSystem[] systems)
    {
        if (systems == null)
            return;

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] == null)
                continue;

            systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            systems[i].Play(false);
        }
    }

    private static void StopAllParticleSystems(ParticleSystem[] systems, bool clearImmediately)
    {
        if (systems == null)
            return;

        ParticleSystemStopBehavior behavior = clearImmediately
            ? ParticleSystemStopBehavior.StopEmittingAndClear
            : ParticleSystemStopBehavior.StopEmitting;

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null)
            {
                systems[i].Stop(false, behavior);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 interior = InteriorPosition;
        Vector3 emerge = EmergePosition;
        Vector3 leak = CrackLeakPosition;

        Gizmos.color = new Color(0.58f, 0.22f, 1.0f, 0.9f);
        Gizmos.DrawWireSphere(interior, 0.14f);

        Gizmos.color = new Color(0.16f, 0.72f, 1.0f, 0.9f);
        Gizmos.DrawLine(interior, emerge);
        Gizmos.DrawWireSphere(emerge, 0.24f);

        Gizmos.color = new Color(0.5f, 0.95f, 1.0f, 0.9f);
        Gizmos.DrawWireCube(leak, Vector3.one * 0.08f);
    }
}
