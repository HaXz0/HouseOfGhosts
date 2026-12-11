using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// The only link between the menu systems and the (temporary) house. Every reference is optional and
    /// assigned in the Inspector, never found by name. When the final Blender house arrives, re-assign these
    /// fields (see Documentation/HouseIntegration.md); no menu code has to change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuEnvironmentBinding : MonoBehaviour
    {
        [Header("Player & menu")]
        [Tooltip("Where the player stands when the menu opens. Informational; the XR Origin / PlayerSpawnPoint still place the player.")]
        public Transform playerSpawn;
        [Tooltip("Centre of the main menu canvas. Its blue +Z axis must point away from the player (into the door); the text is read from the -Z side.")]
        public Transform menuAnchor;
        [Tooltip("Menu width in metres at the anchor.")]
        [Min(0.3f)] public float menuWorldWidth = 2.4f;

        [Header("Front door")]
        [Tooltip("The door leaf that swings open during the loading transition.")]
        public Transform door;
        [Tooltip("Optional hinge. When empty the hinge is placed on the door's left edge (from its renderer bounds).")]
        public Transform doorPivot;
        [Tooltip("Optional handle that can rattle during an atmospheric event.")]
        public Transform doorHandle;
        [Tooltip("Degrees the door opens (positive opens inwards for a door whose +Z faces into the house).")]
        public float doorOpenAngle = -80f;
        [Tooltip("Hinge on the right edge instead of the left.")]
        public bool hingeOnRight;

        [Header("Lights")]
        [Tooltip("Optional existing porch light. When empty a small point light is created at Porch Light Anchor.")]
        public Light porchLight;
        public Transform porchLightAnchor;
        [Tooltip("Optional moonlight (directional) to tint cold blue at runtime. The scene file is not changed.")]
        public Light moonLight;

        [Header("Atmosphere")]
        [Tooltip("Window positions for future window effects (silhouettes, flicker). Unused until the final house exists.")]
        public List<Transform> windows = new List<Transform>();
        [Tooltip("Places a brief supernatural silhouette could appear. Leave empty for the prototype.")]
        public List<Transform> silhouettePoints = new List<Transform>();
        [Tooltip("Spatial wind / leaves emitters around the player.")]
        public List<Transform> windEmitters = new List<Transform>();
        [Tooltip("Points inside the house where creaks and knocks are played.")]
        public List<Transform> houseSoundPoints = new List<Transform>();

        [Header("Onboarding & practice")]
        public Transform practiceArea;
        public Transform onboardingAnchor;
        [Tooltip("Teleport areas of the menu environment (informational for the validator).")]
        public List<Collider> teleportAreas = new List<Collider>();

        [Header("Transition")]
        [Tooltip("Optional point the loading transition sounds come from. Defaults to the door.")]
        public Transform transitionAnchor;

        /// <summary>World position of the front door (or the menu when there is no door).</summary>
        public Vector3 DoorPosition => door != null ? door.position : menuAnchor != null ? menuAnchor.position : transform.position;

        public Vector3 TransitionPosition => transitionAnchor != null ? transitionAnchor.position : DoorPosition;

        /// <summary>A random house sound point, or the door when none are assigned.</summary>
        public Vector3 RandomHousePoint()
        {
            var valid = 0;
            foreach (var point in houseSoundPoints)
            {
                if (point != null)
                    valid++;
            }
            if (valid == 0)
                return DoorPosition + (door != null ? door.forward * 3f : Vector3.forward * 3f);

            var pick = Random.Range(0, valid);
            foreach (var point in houseSoundPoints)
            {
                if (point == null)
                    continue;
                if (pick-- == 0)
                    return point.position;
            }
            return DoorPosition;
        }

        /// <summary>Human-readable list of missing optional references (for the validator and a one-time log).</summary>
        public List<string> DescribeMissing()
        {
            var missing = new List<string>();
            if (menuAnchor == null) missing.Add("Menu Anchor (required: the menu falls back to a spot in front of the player)");
            if (door == null) missing.Add("Door (optional: loading uses a fade instead of opening the door)");
            if (porchLight == null && porchLightAnchor == null) missing.Add("Porch Light / Porch Light Anchor (optional)");
            if (windEmitters.Count == 0) missing.Add("Wind Emitters (optional: wind plays from the menu anchor)");
            if (houseSoundPoints.Count == 0) missing.Add("House Sound Points (optional: creaks come from behind the door)");
            if (doorHandle == null) missing.Add("Door Handle (optional: handle-rattle event disabled)");
            return missing;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.77f, 0.65f, 0.46f, 0.9f);
            if (menuAnchor != null)
                Gizmos.DrawWireCube(menuAnchor.position, new Vector3(menuWorldWidth, menuWorldWidth * 0.82f, 0.02f));
            if (doorPivot != null)
                Gizmos.DrawLine(doorPivot.position, doorPivot.position + Vector3.up * 2f);
            Gizmos.color = new Color(0.6f, 0.75f, 1f, 0.8f);
            foreach (var point in houseSoundPoints)
            {
                if (point != null)
                    Gizmos.DrawWireSphere(point.position, 0.2f);
            }
            foreach (var point in windEmitters)
            {
                if (point != null)
                    Gizmos.DrawWireSphere(point.position, 0.3f);
            }
        }
    }
}
