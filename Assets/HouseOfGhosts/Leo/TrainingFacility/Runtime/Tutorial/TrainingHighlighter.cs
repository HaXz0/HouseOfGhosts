using HouseOfGhosts.Menu;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// One shared guidance marker (a glowing ring with a pointer above it). It appears only when a module decides the
    /// player needs help, follows the object it points at and keeps still when "reduce motion" is on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingHighlighter : MonoBehaviour
    {
        [SerializeField] Transform ring;
        [SerializeField] Transform pointer;
        [SerializeField] float pointerHeight = 0.45f;
        [SerializeField] float bobAmount = 0.06f;

        Transform m_Target;
        Vector3 m_Position;
        bool m_Visible;

        void Awake()
        {
            SetVisible(false);
        }

        public void Show(Transform target, Vector3 fallbackPosition)
        {
            m_Target = target;
            m_Position = fallbackPosition;
            SetVisible(true);
            Place();
        }

        public void Hide(Object owner = null)
        {
            m_Target = null;
            SetVisible(false);
        }

        void SetVisible(bool visible)
        {
            m_Visible = visible;
            if (ring != null)
                ring.gameObject.SetActive(visible);
            if (pointer != null)
                pointer.gameObject.SetActive(visible);
        }

        void LateUpdate()
        {
            if (m_Visible)
                Place();
        }

        void Place()
        {
            var position = m_Target != null ? m_Target.position : m_Position;
            var still = MenuSettings.ReduceMotion;
            var wave = still ? 0f : Mathf.Sin(Time.unscaledTime * 3f);
            if (ring != null)
            {
                // The ring lies on the floor under floor targets and around the base of objects.
                ring.position = new Vector3(position.x, m_Target != null ? position.y : position.y + 0.02f, position.z);
                ring.localScale = Vector3.one * (1f + 0.08f * wave);
            }
            if (pointer != null)
            {
                pointer.position = position + Vector3.up * (pointerHeight + bobAmount * wave);
                if (!still)
                    pointer.Rotate(0f, 90f * Time.unscaledDeltaTime, 0f, Space.World);
            }
        }
    }
}
