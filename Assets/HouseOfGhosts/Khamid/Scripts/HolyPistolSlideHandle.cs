using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Dedicated XRSimpleInteractable handle for grabbing and racking the Holy Pistol's Glock 19 slide.
/// Uses XRSimpleInteractable so Leo's PhysicsHand naturally pins the off-hand onto the moving slide.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XRSimpleInteractable))]
public class HolyPistolSlideHandle : MonoBehaviour, IXRSelectFilter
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
            m_Interactable.selectEntered.AddListener(OnSlideGrabbed);
            m_Interactable.selectExited.AddListener(OnSlideReleased);
        }
    }

    private void OnDisable()
    {
        if (m_Interactable != null)
        {
            m_Interactable.selectFilters.Remove(this);
            m_Interactable.selectEntered.RemoveListener(OnSlideGrabbed);
            m_Interactable.selectExited.RemoveListener(OnSlideReleased);
        }

        if (m_ActiveInteractor != null && reloadController != null)
        {
            reloadController.EndSlideGrab(m_ActiveInteractor);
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
            return true;

        return reloadController.CanInteractorGrabSlide(interactor);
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

    private void OnSlideGrabbed(SelectEnterEventArgs args)
    {
        m_ActiveInteractor = args.interactorObject;
        if (reloadController != null)
        {
            reloadController.BeginSlideGrab(m_ActiveInteractor, GetInteractorWorldPosition());
        }
    }

    private void OnSlideReleased(SelectExitEventArgs args)
    {
        if (ReferenceEquals(args.interactorObject, m_ActiveInteractor))
        {
            IXRSelectInteractor released = m_ActiveInteractor;
            m_ActiveInteractor = null;
            if (reloadController != null)
            {
                reloadController.EndSlideGrab(released);
            }
        }
    }
}
