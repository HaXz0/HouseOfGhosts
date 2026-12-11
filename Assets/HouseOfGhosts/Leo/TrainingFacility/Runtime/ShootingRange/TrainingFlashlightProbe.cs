using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Answers "is this point inside the real flashlight's beam right now?" using Leo's FlashlightController and its
    /// spot light. Normal mode only: like in the game, UV light does not expose or capture.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingFlashlightProbe : MonoBehaviour
    {
        [SerializeField] FlashlightController flashlight;
        [SerializeField] LayerMask blockers = ~0;

        public static TrainingFlashlightProbe Instance { get; private set; }
        public FlashlightController Flashlight => flashlight;

        Light m_Beam;
        readonly RaycastHit[] m_Hits = new RaycastHit[8];

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            if (flashlight == null)
                flashlight = FindFirstObjectByType<FlashlightController>(FindObjectsInactive.Include);
            if (flashlight != null)
                m_Beam = flashlight.GetComponentInChildren<Light>(true);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public bool BeamOn => flashlight != null && flashlight.IsOn && !flashlight.IsUvMode;

        /// <summary>True when the beam is on (normal mode), the point is inside the cone and range, and nothing solid is in between except <paramref name="owner"/>.</summary>
        public bool Illuminates(Vector3 point, Transform owner = null)
        {
            if (!BeamOn || m_Beam == null)
                return false;
            var origin = m_Beam.transform.position;
            var toPoint = point - origin;
            var distance = toPoint.magnitude;
            if (distance > m_Beam.range || distance < 0.01f)
                return false;
            if (Vector3.Angle(m_Beam.transform.forward, toPoint) > m_Beam.spotAngle * 0.5f)
                return false;

            var count = Physics.RaycastNonAlloc(origin, toPoint / distance, m_Hits, distance - 0.05f, blockers, QueryTriggerInteraction.Ignore);
            for (var index = 0; index < count; index++)
            {
                var hitTransform = m_Hits[index].collider.transform;
                if (owner != null && hitTransform.IsChildOf(owner))
                    continue;
                if (hitTransform.IsChildOf(flashlight.transform) || m_Hits[index].collider.gameObject.layer == 2)
                    continue;
                if (m_Hits[index].collider.GetComponentInParent<CharacterController>() != null)
                    continue;
                return false;
            }
            return true;
        }
    }
}
