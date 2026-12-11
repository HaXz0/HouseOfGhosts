using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum TrainingGhostBehaviour
    {
        Passive,
        Wander,
        Evasive,
    }

    public enum TrainingGhostVisibility
    {
        Solid,
        Flicker,
        Intermittent,
    }

    /// <summary>
    /// Moves a training ghost (one of Khamid's <c>GhostTarget</c> test dummies) inside a fixed box. This is NOT the
    /// game's GhostAI: it is a simple, harmless mover for practice. The parts that matter for learning are the real
    /// ones: the dummy is slowed by the real flashlight slow value, hidden with the real "hidden" state, and captured
    /// by the real flashlight and Holy Pistol code. It never approaches or harms the player.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingGhostMotor : MonoBehaviour
    {
        public GhostTarget ghost;
        public TrainingZone area;
        public TrainingGhostBehaviour behaviour = TrainingGhostBehaviour.Passive;
        public TrainingGhostVisibility visibility = TrainingGhostVisibility.Solid;
        [Tooltip("Metres per second while wandering.")]
        public float speed = 0.9f;
        [Tooltip("Distance at which an evasive ghost starts to back away.")]
        public float fleeDistance = 3.2f;
        public float hoverHeight = 0f;

        public bool IsHiddenNow => m_Hidden;

        Vector3 m_Destination;
        float m_PauseTimer;
        float m_VisibilityTimer;
        bool m_Hidden;
        System.Random m_Random = new System.Random();

        public void SetSeed(int seed) => m_Random = new System.Random(seed);

        void OnEnable()
        {
            m_Destination = transform.position;
            m_PauseTimer = 0.5f;
            m_VisibilityTimer = 0f;
            SetHidden(false);
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Puts the ghost somewhere in its area (not right next to the player) and makes it visible.</summary>
        public void Teleport(Vector3 position)
        {
            transform.position = Clamp(position);
            m_Destination = transform.position;
            m_PauseTimer = 0.8f;
            m_VisibilityTimer = 0f;
            SetHidden(false);
        }

        public Vector3 RandomPoint()
        {
            var half = area.size * 0.5f;
            var x = (float)(m_Random.NextDouble() * 2.0 - 1.0) * Mathf.Max(0f, half.x - 0.4f);
            var z = (float)(m_Random.NextDouble() * 2.0 - 1.0) * Mathf.Max(0f, half.z - 0.4f);
            return new Vector3(area.center.x + x, transform.position.y, area.center.z + z);
        }

        public void Tick(float deltaTime)
        {
            if (ghost == null || ghost.IsCaptured || deltaTime <= 0f)
                return;

            UpdateVisibility(deltaTime);

            if (behaviour == TrainingGhostBehaviour.Passive)
            {
                FacePlayer(deltaTime);
                return;
            }

            // The real flashlight slow: a lit ghost moves at a fraction of her speed.
            var slow = 1f - 0.8f * ghost.CurrentBeamSlowNormalized;
            var currentSpeed = speed * slow;

            if (behaviour == TrainingGhostBehaviour.Evasive && TrainingPlayer.HasPlayer)
            {
                var toPlayer = TrainingPlayer.HeadPosition - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.magnitude < fleeDistance || ghost.IsRecentlyIlluminated)
                {
                    // Pick the best of a few random points: far from the player. She keeps her distance, she never attacks.
                    if (m_PauseTimer <= 0f || Vector3.Distance(m_Destination, transform.position) < 0.2f)
                    {
                        var best = m_Destination;
                        var bestScore = -1f;
                        for (var attempt = 0; attempt < 5; attempt++)
                        {
                            var candidate = RandomPoint();
                            var score = Vector3.Distance(candidate, TrainingPlayer.HeadPosition);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                best = candidate;
                            }
                        }
                        m_Destination = best;
                        m_PauseTimer = 1.2f;
                    }
                    currentSpeed *= 1.7f;
                }
            }

            var flat = m_Destination - transform.position;
            flat.y = 0f;
            if (flat.magnitude < 0.08f)
            {
                m_PauseTimer -= deltaTime;
                if (m_PauseTimer <= 0f)
                {
                    m_Destination = RandomPoint();
                    m_PauseTimer = 0.6f + (float)m_Random.NextDouble() * 1.6f;
                }
                FacePlayer(deltaTime);
                return;
            }

            if (behaviour == TrainingGhostBehaviour.Evasive)
                m_PauseTimer -= deltaTime;
            var step = Vector3.ClampMagnitude(flat, currentSpeed * deltaTime);
            transform.position = Clamp(transform.position + step);
            if (step.sqrMagnitude > 0.000001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized), 4f * deltaTime);
        }

        void UpdateVisibility(float deltaTime)
        {
            if (visibility == TrainingGhostVisibility.Solid)
            {
                if (m_Hidden)
                    SetHidden(false);
                return;
            }

            m_VisibilityTimer += deltaTime;
            // Flicker: short gaps. Intermittent: long gaps, so she has to be found again each time.
            var visibleFor = visibility == TrainingGhostVisibility.Flicker ? 2.6f : 4.5f;
            var hiddenFor = visibility == TrainingGhostVisibility.Flicker ? 0.45f : 3f;
            // Never vanish in the middle of a capture attempt that is already well under way.
            if (!m_Hidden && m_VisibilityTimer >= visibleFor && ghost.CurrentProgressNormalized < 0.5f)
            {
                m_VisibilityTimer = 0f;
                SetHidden(true);
            }
            else if (m_Hidden && m_VisibilityTimer >= hiddenFor)
            {
                m_VisibilityTimer = 0f;
                if (visibility == TrainingGhostVisibility.Intermittent && behaviour != TrainingGhostBehaviour.Passive)
                {
                    transform.position = Clamp(RandomPoint());
                    m_Destination = transform.position;
                }
                SetHidden(false);
            }
        }

        void SetHidden(bool hidden)
        {
            m_Hidden = hidden;
            if (ghost != null && ghost.isActiveAndEnabled && !ghost.IsCaptured)
                ghost.SetContainerHidden(hidden);
        }

        void FacePlayer(float deltaTime)
        {
            if (!TrainingPlayer.HasPlayer)
                return;
            var look = TrainingPlayer.HeadPosition - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), 2f * deltaTime);
        }

        Vector3 Clamp(Vector3 position)
        {
            var half = area.size * 0.5f;
            position.x = Mathf.Clamp(position.x, area.center.x - half.x + 0.3f, area.center.x + half.x - 0.3f);
            position.z = Mathf.Clamp(position.z, area.center.z - half.z + 0.3f, area.center.z + half.z - 0.3f);
            return position;
        }
    }
}
