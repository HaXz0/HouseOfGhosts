using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[DisallowMultipleComponent]
[RequireComponent(typeof(SphereCollider))]
[RequireComponent(typeof(XRSimpleInteractable))]
public class HolyBulletPickup : MonoBehaviour
{
    public enum PickupCollectionMode
    {
        InstantGrabOrTouch = 0,     // Option A (Active now): Grab with either hand or touch with pistol -> +1 ammo immediately
        PhysicalReloadToPistol = 1  // Option B (Future pass): Carry bullet in hand and touch it to pistol to load
    }

    [Header("Pickup Behavior")]
    [Tooltip("Option A (InstantGrabOrTouch) adds +1 ammo when grabbed or touched by the pistol. Ready to expand to Option B later.")]
    [SerializeField] private PickupCollectionMode collectionMode = PickupCollectionMode.InstantGrabOrTouch;

    [Tooltip("Ammo granted when collected.")]
    [Min(1)]
    [SerializeField] private int ammoAmount = 1;

    [Tooltip("If true, touching this bullet directly with the Holy Pistol collider also collects it.")]
    [SerializeField] private bool allowDirectPistolTouch = true;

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

    private XRSimpleInteractable m_Interactable;
    private HolyBulletSpawner m_OwnerSpawner;
    private HolyBulletSpawnZone m_SourceZone;
    private Vector3 m_VisualRestLocalPos = Vector3.zero;
    private GameObject m_IdleGlowInstance;
    private float m_HoverPhase;
    private bool m_IsCollected = false;
    private float m_LastFullNoticeTime = -5f;

    public HolyBulletSpawnZone SourceZone => m_SourceZone;
    public bool IsCollected => m_IsCollected;

    private void Awake()
    {
        m_Interactable = GetComponent<XRSimpleInteractable>();
        m_HoverPhase = Random.Range(0f, Mathf.PI * 2f);

        SphereCollider triggerCol = GetComponent<SphereCollider>();
        if (triggerCol != null)
        {
            triggerCol.isTrigger = true;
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
        if (m_Interactable != null)
        {
            m_Interactable.selectEntered.AddListener(OnSelectedByHand);
        }
    }

    private void OnDisable()
    {
        if (m_Interactable != null)
        {
            m_Interactable.selectEntered.RemoveListener(OnSelectedByHand);
        }
    }

    private void Update()
    {
        if (m_IsCollected || !enableIdleHoverAndSpin || visualHolder == null)
            return;

        float bobY = Mathf.Sin(Time.time * hoverFrequency + m_HoverPhase) * hoverAmplitude;
        visualHolder.localPosition = m_VisualRestLocalPos + new Vector3(0f, bobY, 0f);
        visualHolder.Rotate(Vector3.up, spinDegreesPerSecond * Time.deltaTime, Space.Self);
    }

    public void InitializeFromSpawner(HolyBulletSpawner spawner, HolyBulletSpawnZone zone)
    {
        m_OwnerSpawner = spawner;
        m_SourceZone = zone;
        m_IsCollected = false;
    }

    private void OnSelectedByHand(SelectEnterEventArgs args)
    {
        if (m_IsCollected || collectionMode != PickupCollectionMode.InstantGrabOrTouch)
            return;

        TryCollectForPistol(args.interactorObject, null);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (m_IsCollected || other == null)
            return;

        if (!allowDirectPistolTouch && collectionMode == PickupCollectionMode.InstantGrabOrTouch)
            return;

        HolyPistolController touchedPistol = other.GetComponentInParent<HolyPistolController>();
        if (touchedPistol != null)
        {
            TryCollectForPistol(null, touchedPistol);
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
