using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Moves a target carriage along a simple repeatable path (rail, lift, circle or a drifting ghost path).
    /// Motion is a function of time, so it is smooth, allocation-free and always resettable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetMover : MonoBehaviour
    {
        public enum Path
        {
            Horizontal,
            Vertical,
            Circle,
            Drift,
        }

        public Path path = Path.Horizontal;
        [Tooltip("Half of the travel distance in metres (X for horizontal, Y for vertical, both for circle/drift).")]
        public Vector2 extent = new Vector2(1.5f, 0.5f);
        [Tooltip("Metres per second along the path at speed multiplier 1.")]
        public float speed = 1f;
        [Range(0f, 1f)] public float phase;
        public bool running;

        Vector3 m_Origin;
        float m_Time;
        float m_SpeedMultiplier = 1f;
        bool m_HasOrigin;

        public float SpeedMultiplier
        {
            get => m_SpeedMultiplier;
            set => m_SpeedMultiplier = Mathf.Max(0f, value);
        }

        public Vector3 Origin
        {
            get
            {
                EnsureOrigin();
                return m_Origin;
            }
        }

        void Awake()
        {
            EnsureOrigin();
        }

        void EnsureOrigin()
        {
            if (m_HasOrigin)
                return;
            m_HasOrigin = true;
            m_Origin = transform.localPosition;
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            if (!running)
                return;
            EnsureOrigin();
            m_Time += deltaTime * m_SpeedMultiplier;
            transform.localPosition = m_Origin + Offset(m_Time);
        }

        /// <summary>Stops and returns to the start position.</summary>
        public void ResetMotion()
        {
            EnsureOrigin();
            running = false;
            m_Time = 0f;
            transform.localPosition = m_Origin;
        }

        /// <summary>Moves the rest position (used by the terminal's target-distance setting).</summary>
        public void SetOrigin(Vector3 localPosition)
        {
            m_HasOrigin = true;
            m_Origin = localPosition;
            transform.localPosition = m_Origin + (running ? Offset(m_Time) : Vector3.zero);
        }

        public Vector3 Offset(float time)
        {
            var length = Mathf.Max(0.01f, Mathf.Max(extent.x, extent.y));
            var angle = (time * speed / length + phase * Mathf.PI * 2f);
            switch (path)
            {
                case Path.Vertical:
                    return new Vector3(0f, Mathf.Sin(angle) * extent.y, 0f);
                case Path.Circle:
                    return new Vector3(Mathf.Cos(angle) * extent.x, Mathf.Sin(angle) * extent.y, 0f);
                case Path.Drift:
                    // Slow figure-eight with a second, slower wave: reads as a wandering ghost.
                    return new Vector3(Mathf.Sin(angle) * extent.x, Mathf.Sin(angle * 2f + 0.7f) * extent.y * 0.5f + Mathf.Sin(angle * 0.37f) * extent.y * 0.5f, 0f);
                default:
                    return new Vector3(Mathf.Sin(angle) * extent.x, 0f, 0f);
            }
        }
    }
}
