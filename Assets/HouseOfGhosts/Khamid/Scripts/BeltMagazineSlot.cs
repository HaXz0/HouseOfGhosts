using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Dynamic storage slot on PlayerBelt's MagazineHolder (capacity 1 magazine per slot, 2 slots total).
/// Accepts any physical HolyBulletPickup magazine from the floor or player's hand, aligns it onto
/// Ferron's Magazine1Slot / Magazine2Slot pivot, coordinates with sibling pouch slots so there is
/// never double-hover or neighbor-slot stealing, and lets the player draw the magazine back out anytime.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XRSocketInteractor))]
[RequireComponent(typeof(SphereCollider))]
public sealed class BeltMagazineSlot : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    private static readonly List<BeltMagazineSlot> s_ActiveSlots = new List<BeltMagazineSlot>(4);

    [Header("Slot References")]
    [Tooltip("Attach transform aligned to Ferron's magazine slot pivot (auto-finds child 'Attach' if unassigned).")]
    [SerializeField] private Transform attachPoint;

    [Tooltip("Player body CharacterController so stored magazines never push or block the player (auto-found in parents if unassigned).")]
    [SerializeField] private CharacterController playerBody;

    [Header("VR Feel & Pouch Coordination")]
    [Tooltip("Shows a subtle XRI snap preview mesh when holding a magazine near this open pouch slot.")]
    [SerializeField] private bool showHoverPreview = true;

    [Tooltip("Delay (seconds) before this same slot accepts a magazine that was just pulled out.")]
    [Range(0.1f, 1.5f)]
    [SerializeField] private float recycleDelaySeconds = 0.45f;

    [Tooltip("Brief cooldown (seconds) after pulling a magazine out of a slot before a neighboring pouch slot can snap it.")]
    [Range(0.05f, 1.0f)]
    [SerializeField] private float crossSlotDrawCooldown = 0.35f;

    [Tooltip("Maximum distance (meters) from a sibling slot to treat it as competing for the same held magazine.")]
    [Range(0.08f, 0.35f)]
    [SerializeField] private float siblingCompetitionRadius = 0.18f;

    [Header("Haptics & Events (Ready for Future Pouch Click Audio)")]
    [Range(0f, 1f)]
    [SerializeField] private float storeHapticAmplitude = 0.30f;

    [SerializeField] private float storeHapticDuration = 0.05f;

    public UnityEvent onMagazineStored = new UnityEvent();
    public UnityEvent onMagazineRemoved = new UnityEvent();

    private XRSocketInteractor m_Socket;
    private SphereCollider m_TriggerCollider;
    private HolyBulletPickup m_StoredMagazine;
    private readonly List<Collider> m_StoredMagSolidColliders = new List<Collider>(2);

    public static IReadOnlyList<BeltMagazineSlot> ActiveSlots => s_ActiveSlots;
    public bool canProcess => isActiveAndEnabled;
    public bool HasStoredMagazine => m_StoredMagazine != null;
    public HolyBulletPickup StoredMagazine => m_StoredMagazine;
    public XRSocketInteractor SocketInteractor => m_Socket;

    public static int EmptySlotCount
    {
        get
        {
            int empty = 0;
            for (int i = 0; i < s_ActiveSlots.Count; i++)
            {
                BeltMagazineSlot slot = s_ActiveSlots[i];
                if (slot != null && slot.isActiveAndEnabled && !slot.HasStoredMagazine)
                {
                    empty++;
                }
            }
            return empty;
        }
    }

    public static int StoredMagazineCount
    {
        get
        {
            int stored = 0;
            for (int i = 0; i < s_ActiveSlots.Count; i++)
            {
                BeltMagazineSlot slot = s_ActiveSlots[i];
                if (slot != null && slot.isActiveAndEnabled && slot.HasStoredMagazine)
                {
                    stored++;
                }
            }
            return stored;
        }
    }

    public static bool HasAnyEmptySlot()
    {
        for (int i = 0; i < s_ActiveSlots.Count; i++)
        {
            BeltMagazineSlot slot = s_ActiveSlots[i];
            if (slot != null && slot.isActiveAndEnabled && !slot.HasStoredMagazine)
            {
                return true;
            }
        }
        return false;
    }

    private void Awake()
    {
        m_Socket = GetComponent<XRSocketInteractor>();
        m_TriggerCollider = GetComponent<SphereCollider>();

        if (m_TriggerCollider != null)
        {
            m_TriggerCollider.isTrigger = true;
        }

        if (attachPoint == null)
        {
            Transform foundAttach = transform.Find("Attach");
            if (foundAttach != null)
            {
                attachPoint = foundAttach;
            }
        }

        if (playerBody == null)
        {
            playerBody = GetComponentInParent<CharacterController>();
        }

        if (m_Socket != null)
        {
            if (attachPoint != null)
            {
                m_Socket.attachTransform = attachPoint;
            }

            m_Socket.showInteractableHoverMeshes = showHoverPreview;
            m_Socket.hoverSocketSnapping = false;
            m_Socket.keepSelectedTargetValid = true;
            m_Socket.recycleDelayTime = recycleDelaySeconds;
            m_Socket.socketActive = true;
        }
    }

    private void OnEnable()
    {
        if (!s_ActiveSlots.Contains(this))
        {
            s_ActiveSlots.Add(this);
        }

        if (m_Socket == null)
        {
            m_Socket = GetComponent<XRSocketInteractor>();
        }

        if (m_Socket != null)
        {
            m_Socket.hoverFilters.Add(this);
            m_Socket.selectFilters.Add(this);
            m_Socket.selectEntered.AddListener(OnSocketSelectEntered);
            m_Socket.selectExited.AddListener(OnSocketSelectExited);
        }
    }

    private void OnDisable()
    {
        s_ActiveSlots.Remove(this);

        if (m_Socket != null)
        {
            m_Socket.hoverFilters.Remove(this);
            m_Socket.selectFilters.Remove(this);
            m_Socket.selectEntered.RemoveListener(OnSocketSelectEntered);
            m_Socket.selectExited.RemoveListener(OnSocketSelectExited);
        }

        if (m_StoredMagazine != null)
        {
            HolyBulletPickup mag = m_StoredMagazine;
            RestoreSiblingMagazineCollisions();
            m_StoredMagazine = null;
            m_StoredMagSolidColliders.Clear();
            mag.NotifyRemovedFromBelt(this, 0f);
        }
    }

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        return CanAcceptInteractable(interactable);
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        return CanAcceptInteractable(interactable);
    }

    /// <summary>
    /// Cleanly releases the currently stored magazine from this socket (e.g., before Round 6 clears normal pickups).
    /// </summary>
    public void ForceReleaseStoredMagazine()
    {
        if (m_StoredMagazine == null || m_Socket == null)
            return;

        XRBaseInteractable interactable = m_StoredMagazine.GetComponent<XRBaseInteractable>();
        if (interactable != null && m_Socket.interactionManager != null && m_Socket.IsSelecting(interactable))
        {
            m_Socket.interactionManager.SelectExit((IXRSelectInteractor)m_Socket, (IXRSelectInteractable)interactable);
        }
        else
        {
            HolyBulletPickup mag = m_StoredMagazine;
            RestoreSiblingMagazineCollisions();
            m_StoredMagazine = null;
            m_StoredMagSolidColliders.Clear();
            mag.NotifyRemovedFromBelt(this, 0f);
        }
    }

    private bool CanAcceptInteractable(IXRInteractable interactable)
    {
        if (!isActiveAndEnabled || m_Socket == null || interactable == null)
            return false;

        Component comp = interactable as Component;
        if (comp == null)
            return false;

        HolyBulletPickup mag = comp.GetComponent<HolyBulletPickup>();
        if (mag == null || mag.IsCollected || !mag.IsPhysicalMagazinePickup)
            return false;

        // Always keep the magazine currently stored in THIS slot valid!
        if (m_StoredMagazine == mag)
            return true;

        // Reject if this slot already holds another magazine.
        if (m_StoredMagazine != null)
            return false;

        // Never hover or steal a magazine that is already stored in a sibling belt slot.
        if (mag.IsStoredInBelt && mag.BeltSlot != this)
            return false;

        // Brief cooldown right after pulling a magazine out of a belt slot so it doesn't snap into the neighbor slot.
        if (mag.IsInBeltReinsertCooldown)
            return false;

        // Coordinate with sibling empty pouch slots on the same belt so only the single closest open slot claims it.
        Vector3 magPos = mag.transform.position;
        float myDistSq = (magPos - GetSlotAnchorWorldPosition()).sqrMagnitude;
        float maxCompeteSq = siblingCompetitionRadius * siblingCompetitionRadius;

        for (int i = 0; i < s_ActiveSlots.Count; i++)
        {
            BeltMagazineSlot other = s_ActiveSlots[i];
            if (other == null || other == this || !other.isActiveAndEnabled || other.HasStoredMagazine)
                continue;

            if (other.transform.root != transform.root)
                continue;

            float otherDistSq = (magPos - other.GetSlotAnchorWorldPosition()).sqrMagnitude;
            if (otherDistSq > maxCompeteSq)
                continue;

            if (otherDistSq < myDistSq - 0.00002f)
                return false;

            if (Mathf.Abs(otherDistSq - myDistSq) <= 0.00002f && other.GetInstanceID() < GetInstanceID())
                return false;
        }

        return true;
    }

    private Vector3 GetSlotAnchorWorldPosition()
    {
        if (attachPoint != null)
            return attachPoint.position;

        return transform.position;
    }

    private void OnSocketSelectEntered(SelectEnterEventArgs args)
    {
        Component comp = args.interactableObject as Component;
        if (comp == null)
            return;

        HolyBulletPickup mag = comp.GetComponent<HolyBulletPickup>();
        if (mag == null)
            return;

        m_StoredMagazine = mag;
        CacheSolidColliders(mag);
        IgnorePlayerCollisions();
        SetSiblingMagazineCollisionsIgnored(true);

        mag.NotifyStoredInBelt(this);

        // Give a crisp haptic click on the hand that just dropped this magazine into the pouch.
        if (mag.LastHoldingInteractor != null && Time.time - mag.LastHandReleaseTime <= 0.30f)
        {
            SendHaptic(mag.LastHoldingInteractor, storeHapticAmplitude, storeHapticDuration);
        }

        onMagazineStored?.Invoke();
    }

    private void OnSocketSelectExited(SelectExitEventArgs args)
    {
        Component comp = args.interactableObject as Component;
        HolyBulletPickup mag = comp != null ? comp.GetComponent<HolyBulletPickup>() : null;

        if (mag != null && mag == m_StoredMagazine)
        {
            RestoreSiblingMagazineCollisions();
            m_StoredMagazine = null;
            m_StoredMagSolidColliders.Clear();
            mag.NotifyRemovedFromBelt(this, crossSlotDrawCooldown);
            onMagazineRemoved?.Invoke();
        }
    }

    private void CacheSolidColliders(HolyBulletPickup mag)
    {
        m_StoredMagSolidColliders.Clear();
        if (mag == null)
            return;

        Collider[] cols = mag.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null && !cols[i].isTrigger)
            {
                m_StoredMagSolidColliders.Add(cols[i]);
            }
        }
    }

    private void IgnorePlayerCollisions()
    {
        if (playerBody == null)
        {
            playerBody = GetComponentInParent<CharacterController>();
        }

        if (playerBody == null)
            return;

        for (int i = 0; i < m_StoredMagSolidColliders.Count; i++)
        {
            Collider col = m_StoredMagSolidColliders[i];
            if (col != null)
            {
                Physics.IgnoreCollision(col, playerBody, true);
            }
        }
    }

    private void SetSiblingMagazineCollisionsIgnored(bool ignore)
    {
        for (int s = 0; s < s_ActiveSlots.Count; s++)
        {
            BeltMagazineSlot other = s_ActiveSlots[s];
            if (other == null || other == this || !other.HasStoredMagazine)
                continue;

            for (int a = 0; a < m_StoredMagSolidColliders.Count; a++)
            {
                Collider colA = m_StoredMagSolidColliders[a];
                if (colA == null)
                    continue;

                for (int b = 0; b < other.m_StoredMagSolidColliders.Count; b++)
                {
                    Collider colB = other.m_StoredMagSolidColliders[b];
                    if (colB != null)
                    {
                        Physics.IgnoreCollision(colA, colB, ignore);
                    }
                }
            }
        }
    }

    private void RestoreSiblingMagazineCollisions()
    {
        SetSiblingMagazineCollisionsIgnored(false);
    }

    private static void SendHaptic(IXRInteractor interactor, float amplitude, float duration)
    {
        if (amplitude <= 0f || duration <= 0f)
            return;

        if (interactor is Component interactorComp)
        {
            HapticImpulsePlayer haptic = interactorComp.GetComponentInParent<HapticImpulsePlayer>();
            if (haptic != null)
            {
                haptic.SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
