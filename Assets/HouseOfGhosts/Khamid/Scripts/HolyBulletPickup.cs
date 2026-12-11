using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[DisallowMultipleComponent]
[RequireComponent(typeof(XRBaseInteractable))]
public class HolyBulletPickup : MonoBehaviour, IXRSelectFilter
{
    public static readonly List<HolyBulletPickup> ActivePickups = new List<HolyBulletPickup>(8);

    public enum PickupCollectionMode
    {
        InstantGrabOrTouch = 0,     // Legacy Option A: Grab with either hand or touch with pistol -> instant ammo
        PhysicalReloadToPistol = 1  // Active Option B: Pick up magazine at 0 ammo, carry in hand & insert into pistol magwell
    }

    [Header("Pickup Behavior")]
    [Tooltip("PhysicalReloadToPistol lets you grab a 2-bullet magazine only at 0 ammo, carry it in hand, and insert it into the pistol's open magwell.")]
    [SerializeField] private PickupCollectionMode collectionMode = PickupCollectionMode.PhysicalReloadToPistol;

    [Tooltip("Bullets contained in this magazine pickup (2 bullets per Glock 19 magazine).")]
    [Min(1)]
    [SerializeField] private int ammoAmount = 2;

    [Tooltip("Legacy InstantGrabOrTouch only: touching this pickup with the Holy Pistol collider collects it immediately.")]
    [SerializeField] private bool allowDirectPistolTouch = false;

    [Tooltip("If true (PhysicalReloadToPistol), magazines can only be picked up from the floor when the pistol is empty OR the VR belt has an open magazine slot.")]
    [SerializeField] private bool requireEmptyPistolToGrab = true;

    [Tooltip("Snug grab SphereCollider radius (meters) while stored inside a VR belt pouch so adjacent pouches and the flashlight never overlap.")]
    [Range(0.02f, 0.12f)]
    [SerializeField] private float beltStoredGrabRadius = 0.045f;

    [Tooltip("If true, this pickup is the Round 6 crimson Special Final Magazine (can always be picked up in Round 6 and triggers the boss banishment finale).")]
    [SerializeField] private bool isSpecialFinalBullet = false;

    [Header("Ammo Pickup Visual (Easy 1-Slot Prefab Swap)")]
    [Tooltip("Drag Magazine (1).prefab (or any other ammo model prefab) here.")]
    [SerializeField] private GameObject visualModelPrefab;

    [Tooltip("Parent transform where visualModelPrefab is placed. Auto-created as 'VisualHolder' if empty.")]
    [SerializeField] private Transform visualHolder;

    [Tooltip("Optional fine local position offset applied inside VisualHolder after centering.")]
    [SerializeField] private Vector3 visualPositionOffset = Vector3.zero;

    [Tooltip("Rotation offset applied to the spawned mesh (use (0,0,0) for Magazine (1).prefab, (0,90,0) for Bullet (1).prefab).")]
    [SerializeField] private Vector3 visualRotationOffset = new Vector3(0f, 90f, 0f);

    [Tooltip("Scale applied to the spawned mesh (use (1.1,1.1,1.1) for Magazine (1).prefab, (2.2,2.2,2.2) for Bullet (1).prefab).")]
    [SerializeField] private Vector3 visualScale = new Vector3(2.2f, 2.2f, 2.2f);

    [Tooltip("Automatically centers combined renderer bounds inside VisualHolder and lifts taller pickups (like magazines) so they spin cleanly above the floor without clipping.")]
    [SerializeField] private bool autoCenterVisualBounds = true;

    [Tooltip("Removes colliders on the visual mesh so the comfortable VR grab SphereCollider handles pickup cleanly.")]
    [SerializeField] private bool stripVisualColliders = true;

    [Header("Subtle Idle Readability")]
    [Tooltip("Gentle slow hover/spin so small 3cm bullets stay easy to spot on dark horror floors.")]
    [SerializeField] private bool enableIdleHoverAndSpin = true;

    [SerializeField] private float hoverAmplitude = 0.022f;
    [SerializeField] private float hoverFrequency = 2.0f;
    [SerializeField] private float spinDegreesPerSecond = 55.0f;

    [Header("Holy Bullet VFX")]
    [Tooltip("Looping floor halo & subtle golden sparkles placed flush underneath this bullet pickup.")]
    [SerializeField] private GameObject idleGlowVfxPrefab;

    [Tooltip("Detached golden burst spawned in world space right when the bullet is collected.")]
    [SerializeField] private GameObject pickupBurstVfxPrefab;

    [Tooltip("Layers considered solid floors/tables when placing IdleGlow flush on the surface below.")]
    [SerializeField] private LayerMask floorAlignLayers = ~0;

    [Tooltip("Tiny vertical offset above the detected floor/table surface to avoid z-fighting.")]
    [SerializeField] private float idleGlowFloorOffset = 0.02f;

    [Tooltip("Lifetime (seconds) before the detached pickup burst GameObject is destroyed.")]
    [SerializeField] private float pickupBurstLifetime = 2.0f;

    [Header("Haptics & Events (Ready for Future Pickup Sound / VFX)")]
    [Range(0f, 1f)]
    [SerializeField] private float pickupHapticAmplitude = 0.35f;
    [SerializeField] private float pickupHapticDuration = 0.08f;

    public UnityEvent onBulletCollected;

    [SerializeField, HideInInspector] private GameObject spawnedVisualSourcePrefab;

    private XRBaseInteractable m_Interactable;
    private Rigidbody m_Rigidbody;
    private SphereCollider m_GrabSphereCollider;
    private float m_DefaultGrabSphereRadius = 0.115f;
    private IXRSelectInteractor m_HoldingInteractor;
    private IXRSelectInteractor m_LastHoldingInteractor;
    private float m_LastHandReleaseTime = -10f;
    private BeltMagazineSlot m_BeltSlot;
    private float m_BeltReinsertAllowedTime = -10f;
    private HolyBulletSpawner m_OwnerSpawner;
    private HolyBulletSpawnZone m_SourceZone;
    private Vector3 m_VisualRestLocalPos = Vector3.zero;
    private GameObject m_IdleGlowInstance;
    private float m_HoverPhase;
    private bool m_HasBeenPickedUp = false;
    private bool m_IsCollected = false;
    private float m_LastFullNoticeTime = -5f;
    private float m_LastLockedHapticTime = -5f;

    public HolyBulletSpawnZone SourceZone => m_SourceZone;
    public int AmmoAmount => ammoAmount;
    public bool IsSpecialFinalBullet => isSpecialFinalBullet;
    public bool IsCollected => m_IsCollected;
    public bool IsPhysicalMagazinePickup => collectionMode == PickupCollectionMode.PhysicalReloadToPistol;
    public bool IsHeldByHand => m_HoldingInteractor != null;
    public bool IsStoredInBelt => m_BeltSlot != null;
    public BeltMagazineSlot BeltSlot => m_BeltSlot;
    public bool IsInBeltReinsertCooldown => Time.time < m_BeltReinsertAllowedTime;
    public IXRSelectInteractor HoldingInteractor => m_HoldingInteractor;
    public IXRSelectInteractor LastHoldingInteractor => m_LastHoldingInteractor;
    public float LastHandReleaseTime => m_LastHandReleaseTime;
    public Vector3 InsertCheckWorldCenter => transform.TransformPoint(new Vector3(0f, 0.048f, 0f));
    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        m_Interactable = GetComponent<XRBaseInteractable>();
        m_Rigidbody = GetComponent<Rigidbody>();
        m_HoverPhase = Random.Range(0f, Mathf.PI * 2f);

        m_GrabSphereCollider = GetComponent<SphereCollider>();
        if (m_GrabSphereCollider != null)
        {
            m_GrabSphereCollider.isTrigger = true;
            m_DefaultGrabSphereRadius = m_GrabSphereCollider.radius;
        }

        if (m_Rigidbody != null && collectionMode == PickupCollectionMode.PhysicalReloadToPistol)
        {
            // Stay kinematic while hovering on the floor; switches to physics when grabbed.
            m_Rigidbody.isKinematic = true;
            m_Rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }

        EnsureVisualHolderAndModel();
        if (visualHolder != null)
        {
            m_VisualRestLocalPos = visualHolder.localPosition;
        }
    }

    private void Start()
    {
        SpawnIdleGlowVfx();
    }

    private void SpawnIdleGlowVfx()
    {
        if (idleGlowVfxPrefab == null || m_IdleGlowInstance != null)
            return;

        Vector3 rayOrigin = transform.position + Vector3.up * 0.15f;
        Vector3 glowPos = transform.position + new Vector3(0f, -0.04f, 0f);
        Quaternion glowRot = Quaternion.identity;

        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit floorHit, 1.5f, floorAlignLayers, QueryTriggerInteraction.Ignore))
        {
            Vector3 normal = floorHit.normal.sqrMagnitude > 0.001f ? floorHit.normal.normalized : Vector3.up;
            glowPos = floorHit.point + normal * idleGlowFloorOffset;
            glowRot = Quaternion.FromToRotation(Vector3.up, normal);
        }

        m_IdleGlowInstance = Instantiate(idleGlowVfxPrefab, glowPos, glowRot, transform);
        m_IdleGlowInstance.name = "IdleGlow_VFX";
    }

    private void OnEnable()
    {
        if (!ActivePickups.Contains(this))
        {
            ActivePickups.Add(this);
        }

        if (m_Interactable == null)
            m_Interactable = GetComponent<XRBaseInteractable>();

        if (m_Interactable != null)
        {
            m_Interactable.selectFilters.Add(this);
            m_Interactable.selectEntered.AddListener(OnSelectedByHand);
            m_Interactable.selectExited.AddListener(OnReleasedByHand);
        }
    }

    private void OnDisable()
    {
        ActivePickups.Remove(this);

        if (m_Interactable != null)
        {
            m_Interactable.selectFilters.Remove(this);
            m_Interactable.selectEntered.RemoveListener(OnSelectedByHand);
            m_Interactable.selectExited.RemoveListener(OnReleasedByHand);
        }
        m_HoldingInteractor = null;
    }

    private void Update()
    {
        if (m_IsCollected || m_HasBeenPickedUp || !enableIdleHoverAndSpin || visualHolder == null)
            return;

        float bobY = Mathf.Sin(Time.time * hoverFrequency + m_HoverPhase) * hoverAmplitude;
        visualHolder.localPosition = m_VisualRestLocalPos + new Vector3(0f, bobY, 0f);
        visualHolder.Rotate(Vector3.up, spinDegreesPerSecond * Time.deltaTime, Space.Self);
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (m_IsCollected || interactor == null)
            return false;

        if (collectionMode != PickupCollectionMode.PhysicalReloadToPistol)
            return true;

        // Only allow dedicated VR belt magazine sockets; keep blocking Flashlight/Pistol BeltSlots.
        if (interactor is XRSocketInteractor)
        {
            if (interactor is Component socketComp && socketComp.GetComponent<BeltMagazineSlot>() != null)
                return true;

            return false;
        }

        // Round 6 Special Final Magazine can ONLY be picked up once Round 6 begins (after Round 5 completes)!
        if (isSpecialFinalBullet && Round6FinaleManager.Instance != null && !Round6FinaleManager.Instance.IsRound6Active)
            return false;

        // Always allow keeping an already-held magazine or drawing a magazine back out of your VR belt.
        if (ReferenceEquals(m_HoldingInteractor, interactor) || IsStoredInBelt)
            return true;

        if (requireEmptyPistolToGrab && !isSpecialFinalBullet)
        {
            // Allow picking up floor magazines whenever your VR belt still has an open magazine slot!
            if (BeltMagazineSlot.HasAnyEmptySlot())
                return true;

            HolyPistolController pistol = HolyPistolController.Instance != null
                ? HolyPistolController.Instance
                : FindFirstObjectByType<HolyPistolController>();

            if (pistol != null && !pistol.CanPickUpNewMagazine)
            {
                if (Time.time - m_LastLockedHapticTime > 0.55f)
                {
                    m_LastLockedHapticTime = Time.time;
                    SendHaptic(interactor, 0.16f, 0.04f);
                }
                return false;
            }
        }

        return true;
    }

    public void NotifyStoredInBelt(BeltMagazineSlot slot)
    {
        m_BeltSlot = slot;
        m_HasBeenPickedUp = true;

        if (visualHolder != null)
        {
            visualHolder.localPosition = m_VisualRestLocalPos;
            visualHolder.localRotation = Quaternion.identity;
        }

        if (m_IdleGlowInstance != null)
        {
            m_IdleGlowInstance.SetActive(false);
        }

        if (m_GrabSphereCollider != null)
        {
            m_GrabSphereCollider.radius = beltStoredGrabRadius;
        }
    }

    public void NotifyRemovedFromBelt(BeltMagazineSlot slot, float reinsertCooldownSeconds)
    {
        if (m_BeltSlot == slot)
        {
            m_BeltSlot = null;
        }

        if (reinsertCooldownSeconds > 0f)
        {
            m_BeltReinsertAllowedTime = Time.time + reinsertCooldownSeconds;
        }

        if (m_GrabSphereCollider != null)
        {
            m_GrabSphereCollider.radius = m_DefaultGrabSphereRadius;
        }
    }

    public void ReleaseFromBeltIfStored()
    {
        if (m_BeltSlot != null)
        {
            m_BeltSlot.ForceReleaseStoredMagazine();
        }
    }

    public void InitializeFromSpawner(HolyBulletSpawner spawner, HolyBulletSpawnZone zone)
    {
        m_OwnerSpawner = spawner;
        m_SourceZone = zone;
        m_IsCollected = false;
        m_HasBeenPickedUp = false;
    }

    private void OnSelectedByHand(SelectEnterEventArgs args)
    {
        if (m_IsCollected)
            return;

        // Belt sockets handle their own state via BeltMagazineSlot; never mark a belt-stored mag as held by a hand.
        if (args.interactorObject is XRSocketInteractor)
        {
            m_HasBeenPickedUp = true;

            if (visualHolder != null)
            {
                visualHolder.localPosition = m_VisualRestLocalPos;
                visualHolder.localRotation = Quaternion.identity;
            }

            if (m_IdleGlowInstance != null)
            {
                m_IdleGlowInstance.SetActive(false);
            }
            return;
        }

        if (collectionMode == PickupCollectionMode.InstantGrabOrTouch)
        {
            TryCollectForPistol(args.interactorObject, null);
            return;
        }

        m_HoldingInteractor = args.interactorObject;
        m_LastHoldingInteractor = args.interactorObject;
        m_HasBeenPickedUp = true;

        if (visualHolder != null)
        {
            visualHolder.localPosition = m_VisualRestLocalPos;
            visualHolder.localRotation = Quaternion.identity;
        }

        if (m_IdleGlowInstance != null)
        {
            m_IdleGlowInstance.SetActive(false);
        }

        if (m_Rigidbody != null)
        {
            m_Rigidbody.isKinematic = false;
        }

        SendHaptic(args.interactorObject, pickupHapticAmplitude, pickupHapticDuration);
    }

    private void OnReleasedByHand(SelectExitEventArgs args)
    {
        if (ReferenceEquals(args.interactorObject, m_HoldingInteractor))
        {
            m_HoldingInteractor = null;
            m_LastHandReleaseTime = Time.time;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (m_IsCollected || other == null)
            return;

        if (collectionMode != PickupCollectionMode.InstantGrabOrTouch || !allowDirectPistolTouch)
            return;

        HolyPistolController touchedPistol = other.GetComponentInParent<HolyPistolController>();
        if (touchedPistol != null)
        {
            TryCollectForPistol(null, touchedPistol);
        }
    }

    /// <summary>
    /// Called by HolyPistolReloadController when this held magazine is physically inserted into the open magwell.
    /// Releases the holding hand cleanly, plays PickupBurst VFX, notifies HolyBulletSpawner, and destroys the pickup.
    /// </summary>
    public void ConsumeIntoPistol(Vector3 insertWorldPos)
    {
        if (m_IsCollected)
            return;

        m_IsCollected = true;
        ActivePickups.Remove(this);
        ReleaseFromBeltIfStored();

        if (m_HoldingInteractor != null && m_Interactable != null && m_Interactable.interactionManager != null)
        {
            m_Interactable.interactionManager.SelectExit(m_HoldingInteractor, m_Interactable);
        }
        m_HoldingInteractor = null;

        onBulletCollected?.Invoke();

        if (m_OwnerSpawner != null)
        {
            m_OwnerSpawner.NotifyBulletCollected(this, m_SourceZone, insertWorldPos);
        }

        if (pickupBurstVfxPrefab != null)
        {
            GameObject burstInstance = Instantiate(pickupBurstVfxPrefab, insertWorldPos, Quaternion.identity);
            burstInstance.name = "HolyBulletPickupBurst_VFX";
            Destroy(burstInstance, Mathf.Max(0.5f, pickupBurstLifetime));
        }

        Destroy(gameObject);
    }

    private static void SendHaptic(IXRInteractor interactor, float amplitude, float duration)
    {
        if (interactor is Component interactorComp)
        {
            HapticImpulsePlayer haptic = interactorComp.GetComponentInParent<HapticImpulsePlayer>();
            if (haptic != null)
            {
                haptic.SendHapticImpulse(amplitude, duration);
            }
        }
    }

    /// <summary>
    /// Attempts to collect this Holy Bullet into the player's Holy Pistol.
    /// If the pistol is already at max held ammo (3/3), keeps the bullet in the world untouched!
    /// </summary>
    public bool TryCollectForPistol(IXRInteractor grabbingInteractor = null, HolyPistolController explicitPistol = null)
    {
        if (m_IsCollected)
            return false;

        HolyPistolController pistol = explicitPistol != null
            ? explicitPistol
            : (HolyPistolController.Instance != null ? HolyPistolController.Instance : FindFirstObjectByType<HolyPistolController>());

        if (pistol == null)
        {
            Debug.LogWarning("[HolyBulletPickup] Could not find HolyPistolController in scene to receive ammo!", this);
            return false;
        }

        if (!pistol.TryAddAmmo(ammoAmount))
        {
            if (Time.time - m_LastFullNoticeTime > 1.2f)
            {
                m_LastFullNoticeTime = Time.time;
                Debug.Log($"[HolyBulletPickup] Pistol ammo full ({pistol.CurrentAmmo}/{pistol.MaxAmmo}) — bullet left in world.");
            }
            return false;
        }

        m_IsCollected = true;
        ActivePickups.Remove(this);
        ReleaseFromBeltIfStored();

        if (grabbingInteractor is Component interactorComp)
        {
            HapticImpulsePlayer haptic = interactorComp.GetComponentInParent<HapticImpulsePlayer>();
            if (haptic != null)
            {
                haptic.SendHapticImpulse(pickupHapticAmplitude, pickupHapticDuration);
            }
        }

        Vector3 collectedPos = transform.position;
        onBulletCollected?.Invoke();

        if (m_OwnerSpawner != null)
        {
            m_OwnerSpawner.NotifyBulletCollected(this, m_SourceZone, collectedPos);
        }

        if (pickupBurstVfxPrefab != null)
        {
            GameObject burstInstance = Instantiate(pickupBurstVfxPrefab, collectedPos, Quaternion.identity);
            burstInstance.name = "HolyBulletPickupBurst_VFX";
            Destroy(burstInstance, Mathf.Max(0.5f, pickupBurstLifetime));
        }

        Destroy(gameObject);
        return true;
    }

    private void EnsureVisualHolderAndModel()
    {
        if (visualHolder == null)
        {
            Transform existing = transform.Find("VisualHolder");
            if (existing != null)
            {
                visualHolder = existing;
            }
            else
            {
                GameObject holderObj = new GameObject("VisualHolder");
                visualHolder = holderObj.transform;
                visualHolder.SetParent(transform, false);
                visualHolder.localPosition = Vector3.zero;
                visualHolder.localRotation = Quaternion.identity;
                visualHolder.localScale = Vector3.one;
            }
        }

        if (visualModelPrefab != null && (visualHolder.childCount == 0 || spawnedVisualSourcePrefab != visualModelPrefab))
        {
            RebuildVisualModel();
        }
    }

    [ContextMenu("Rebuild Bullet Visual Now")]
    public void RebuildVisualModel()
    {
        if (visualHolder == null)
        {
            Transform existing = transform.Find("VisualHolder");
            if (existing == null)
            {
                GameObject holderObj = new GameObject("VisualHolder");
                visualHolder = holderObj.transform;
                visualHolder.SetParent(transform, false);
            }
            else
            {
                visualHolder = existing;
            }
        }

        for (int i = visualHolder.childCount - 1; i >= 0; i--)
        {
            GameObject child = visualHolder.GetChild(i).gameObject;
            if (Application.isPlaying)
                Destroy(child);
            else
                DestroyImmediate(child);
        }

        spawnedVisualSourcePrefab = visualModelPrefab;
        if (visualModelPrefab == null)
            return;

        GameObject spawned = Instantiate(visualModelPrefab, visualHolder, false);
        spawned.name = visualModelPrefab.name + "_Visual";
        spawned.transform.localPosition = Vector3.zero;
        spawned.transform.localRotation = Quaternion.Euler(visualRotationOffset);
        spawned.transform.localScale = visualScale;

        if (stripVisualColliders)
        {
            Collider[] childCols = spawned.GetComponentsInChildren<Collider>(true);
            for (int i = childCols.Length - 1; i >= 0; i--)
            {
                if (childCols[i] == null)
                    continue;

                if (Application.isPlaying)
                    Destroy(childCols[i]);
                else
                    DestroyImmediate(childCols[i]);
            }
        }

        if (autoCenterVisualBounds)
        {
            Bounds localBounds = ComputeLocalRendererBounds(visualHolder, spawned.transform, out bool hasBounds);
            if (hasBounds)
            {
                // Center X/Z around pivot so spinning never wobbles, and lift tall pickups (like magazines) clear of the floor bob.
                float floorClearanceLift = Mathf.Max(0f, localBounds.extents.y - 0.028f);
                spawned.transform.localPosition = -localBounds.center + new Vector3(0f, floorClearanceLift, 0f) + visualPositionOffset;
            }
            else
            {
                spawned.transform.localPosition = visualPositionOffset;
            }
        }
        else
        {
            spawned.transform.localPosition = visualPositionOffset;
        }
    }

    private static Bounds ComputeLocalRendererBounds(Transform referenceSpace, Transform rootToMeasure, out bool foundAny)
    {
        foundAny = false;
        Bounds localBounds = new Bounds(Vector3.zero, Vector3.zero);
        Renderer[] renderers = rootToMeasure.GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r is ParticleSystemRenderer)
                continue;

            Bounds wb = r.bounds;
            Vector3 c = wb.center;
            Vector3 e = wb.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 worldCorner = new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z);
                        Vector3 localCorner = referenceSpace.InverseTransformPoint(worldCorner);
                        if (!foundAny)
                        {
                            localBounds = new Bounds(localCorner, Vector3.zero);
                            foundAny = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localCorner);
                        }
                    }
                }
            }
        }

        return localBounds;
    }
}
