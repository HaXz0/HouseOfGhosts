using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Remembers where a loose training prop started and puts it back on request, or by itself when it fell out of the
    /// playable area. The same object is moved back; nothing is ever duplicated.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingObjectReset : MonoBehaviour, ITrainingResettable
    {
        [Tooltip("The prop is returned when it drops below this height (fell through or off the floor).")]
        public float minimumHeight = -1.5f;
        [Tooltip("Optional: the prop is returned when it leaves this box and nobody holds it. Zero size = no limit.")]
        public TrainingZone allowedArea;
        public float checkInterval = 1f;

        Vector3 m_StartPosition;
        Quaternion m_StartRotation;
        Rigidbody m_Body;
        XRGrabInteractable m_Grab;
        float m_NextCheck;
        bool m_Captured;

        void Awake()
        {
            Capture();
        }

        void Capture()
        {
            if (m_Captured)
                return;
            m_Captured = true;
            m_StartPosition = transform.position;
            m_StartRotation = transform.rotation;
            m_Body = GetComponent<Rigidbody>();
            m_Grab = GetComponent<XRGrabInteractable>();
        }

        void Update()
        {
            if (Time.time < m_NextCheck)
                return;
            m_NextCheck = Time.time + Mathf.Max(0.2f, checkInterval);
            if (NeedsRecovery())
                ResetToStart();
        }

        /// <summary>True when the prop is lost: below the floor, or outside its area while nobody holds it.</summary>
        public bool NeedsRecovery()
        {
            Capture();
            if (transform.position.y < minimumHeight)
                return true;
            if (allowedArea.size.sqrMagnitude < 0.01f)
                return false;
            if (m_Grab != null && m_Grab.isSelected)
                return false;
            return !allowedArea.Contains(transform.position);
        }

        public void ResetToStart()
        {
            Capture();
            if (m_Grab != null && m_Grab.isSelected && m_Grab.interactionManager != null)
                m_Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)m_Grab);
            if (m_Body != null && !m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(m_StartPosition, m_StartRotation);
            if (m_Body != null)
                m_Body.position = m_StartPosition;
        }
    }
}
