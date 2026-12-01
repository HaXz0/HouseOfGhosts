using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Dedicated XRSimpleInteractable handle at the base of the pistol grip for grabbing and pulling out
/// the empty seated Glock 19 magazine with the off-hand.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XRSimpleInteractable))]
public class HolyPistolMagHandle : MonoBehaviour, IXRSelectFilter
{
    [SerializeField] private HolyPistolReloadController reloadController;

    private XRSimpleInteractable m_Interactable;
    private IXRSelectInteractor m_ActiveInteractor;

    public bool canProcess => isActiveAndEnabled;
    public bool IsGrabbed => m_ActiveInteractor != null;
    public IXRSelectInteractor ActiveInteractor => m_ActiveInteractor;

    private void Awake()
    {
        m_Interactable = GetComponent<XRSimpleInteractable>();
        if (reloadController == null)
        {
            reloadController = GetComponentInParent<HolyPistolReloadController>();
        }
    }

    private void OnEnable()
    {
        if (m_Interactable == null)
            m_Interactable = GetComponent<XRSimpleInteractable>();

        if (m_Interactable != null)
        {
            m_Interactable.selectFilters.Add(this);
            m_Interactable.selectEntered.AddListener(OnMagHandleGrabbed);
            m_Interactable.selectExited.AddListener(OnMagHandleReleased);
        }
    }

    private void OnDisable()
    {
        if (m_Interactable != null)
        {
            m_Interactable.selectFilters.Remove(this);
            m_Interactable.selectEntered.RemoveListener(OnMagHandleGrabbed);
            m_Interactable.selectExited.RemoveListener(OnMagHandleReleased);
        }

        if (m_ActiveInteractor != null && reloadController != null)
        {
            reloadController.EndMagPullGrab(m_ActiveInteractor);
        }
        m_ActiveInteractor = null;
    }

    public void BindController(HolyPistolReloadController controller)
    {
        reloadController = controller;
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (interactor == null || interactor is XRSocketInteractor)
            return false;

        if (reloadController == null)
            return false;

        return reloadController.CanInteractorPullMagazine(interactor);
    }

    public Vector3 GetInteractorWorldPosition()
    {
        if (m_ActiveInteractor == null || m_Interactable == null)
            return transform.position;

        Transform attach = m_ActiveInteractor.GetAttachTransform(m_Interactable);
        return attach != null ? attach.position : m_ActiveInteractor.transform.position;
    }

    public void ForceRelease()
    {
        if (m_ActiveInteractor == null || m_Interactable == null)
            return;

        if (m_Interactable.interactionManager != null)
        {
            m_Interactable.interactionManager.SelectExit(m_ActiveInteractor, m_Interactable);
        }
    }

    private void OnMagHandleGrabbed(SelectEnterEventArgs args)
    {
        m_ActiveInteractor = args.interactorObject;
        if (reloadController != null)
        {
            reloadController.BeginMagPullGrab(m_ActiveInteractor, GetInteractorWorldPosition());
        }
    }

    private void OnMagHandleReleased(SelectExitEventArgs args)
    {
        if (ReferenceEquals(args.interactorObject, m_ActiveInteractor))
        {
            IXRSelectInteractor released = m_ActiveInteractor;
            m_ActiveInteractor = null;
            if (reloadController != null)
            {
                reloadController.EndMagPullGrab(released);
            }
        }
    }
}
