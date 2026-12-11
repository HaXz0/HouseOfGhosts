using UnityEngine;

[DisallowMultipleComponent]
public class GhostHidingSpot : MonoBehaviour
{
    [SerializeField] private string spotName = "Hiding Spot";

    [Tooltip("Optional manual corner/doorway point where the ghost peeks out when Lurking from this spot. Leave empty for automatic wall-edge detection!")]
    [SerializeField] private Transform customPeekPoint;

    [Tooltip("Optional cupboard or drawer container linked to this hiding spot. Auto-detected from parent when placed inside a furniture prefab.")]
    [SerializeField] private GhostFurnitureContainer furnitureContainer;

    public string SpotName => spotName;
    public Vector3 Position => transform.position;
    public Vector3 ApproachPosition => furnitureContainer != null ? furnitureContainer.EmergePosition : transform.position;
    public Transform CustomPeekPoint => customPeekPoint;
    public GhostFurnitureContainer FurnitureContainer => furnitureContainer;
    public bool IsFurnitureSpot => furnitureContainer != null;

    private void OnValidate()
    {
        if (furnitureContainer == null)
        {
            furnitureContainer = GetComponentInParent<GhostFurnitureContainer>();
        }
    }

    private void Awake()
    {
        if (furnitureContainer == null)
        {
            furnitureContainer = GetComponentInParent<GhostFurnitureContainer>();
        }
    }

    private void OnDrawGizmos()
    {
        // Visual indicator in Scene view: purple sphere for furniture spots, yellow for open-room spots
        Gizmos.color = furnitureContainer != null ? new Color(0.62f, 0.22f, 1.0f, 0.9f) : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 0.35f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.5f);

        if (furnitureContainer != null)
        {
            Gizmos.color = new Color(0.16f, 0.72f, 1.0f, 0.9f);
            Gizmos.DrawLine(furnitureContainer.InteriorPosition, furnitureContainer.EmergePosition);
            Gizmos.DrawWireSphere(furnitureContainer.EmergePosition, 0.22f);
        }

        if (customPeekPoint != null)
        {
            Gizmos.color = new Color(0.16f, 0.72f, 1.0f, 0.9f);
            Gizmos.DrawLine(transform.position, customPeekPoint.position);
            Gizmos.DrawWireSphere(customPeekPoint.position, 0.25f);
        }
    }
}