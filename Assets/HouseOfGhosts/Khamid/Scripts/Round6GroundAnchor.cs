using UnityEngine;

/// <summary>
/// Snaps a child "ground anchor" (floor glow, splash ripples, scorch marks) onto the floor directly
/// beneath a VFX instance that was spawned in mid-air (for example the Veil Tear on an invisible ghost).
/// Works with pooled effects: it raycasts once when enabled, and again only if the effect was moved.
/// </summary>
[DisallowMultipleComponent]
public class Round6GroundAnchor : MonoBehaviour
{
    [Tooltip("Child transform that holds the floor-level effects. It is moved onto the floor below this object.")]
    [SerializeField] private Transform groundAnchor;

    [Tooltip("How far down (meters) to search for a floor.")]
    [SerializeField] private float maxDropDistance = 4f;

    [Tooltip("Layers that count as floor. Leave on Everything unless the floor uses a dedicated layer.")]
    [SerializeField] private LayerMask groundMask = ~0;

    [Tooltip("Small lift above the floor (meters) so the floor effects never z-fight with the surface.")]
    [SerializeField] private float surfaceOffset = 0.012f;

    [Tooltip("Minimum surface 'upness' (normal.y) for a hit to count as floor.")]
    [Range(0f, 1f)]
    [SerializeField] private float minFloorNormalY = 0.6f;

    [Tooltip("Hide the floor effects when no floor is found below.")]
    [SerializeField] private bool hideIfNoGround = true;

    // Shared buffer: avoids allocations; effects snap on spawn only, so sharing is safe.
    private static readonly RaycastHit[] s_Hits = new RaycastHit[8];

    private Vector3 m_LastOrigin;
    private bool m_HasSnapped;

    private void OnEnable()
    {
        SnapToGround();
    }

    private void LateUpdate()
    {
        // Pooled effects can be re-positioned while still active, so re-snap only when the origin really moved.
        if (!m_HasSnapped || (transform.position - m_LastOrigin).sqrMagnitude > 0.0001f)
        {
            SnapToGround();
        }
    }

    /// <summary>Raycasts down and places the ground anchor on the closest static, floor-like surface.</summary>
    public void SnapToGround()
    {
        if (groundAnchor == null)
            return;

        Vector3 origin = transform.position;
        m_LastOrigin = origin;
        m_HasSnapped = true;

        int count = Physics.RaycastNonAlloc(origin + Vector3.up * 0.05f, Vector3.down, s_Hits,
                                            maxDropDistance, groundMask, QueryTriggerInteraction.Ignore);

        bool found = false;
        float bestDistance = float.MaxValue;
        Vector3 bestPoint = Vector3.zero;
        Vector3 bestNormal = Vector3.up;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = s_Hits[i];

            // Skip moving things (ghost, player, grabbable props): the floor is static and has no Rigidbody.
            if (hit.collider == null || hit.collider.attachedRigidbody != null)
                continue;
            if (hit.normal.y < minFloorNormalY)
                continue;

            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                bestPoint = hit.point;
                bestNormal = hit.normal;
                found = true;
            }
        }

        if (found)
        {
            groundAnchor.SetPositionAndRotation(bestPoint + bestNormal * surfaceOffset, Quaternion.identity);
        }

        if (hideIfNoGround && groundAnchor.gameObject.activeSelf != found)
        {
            groundAnchor.gameObject.SetActive(found);
        }
    }
}
