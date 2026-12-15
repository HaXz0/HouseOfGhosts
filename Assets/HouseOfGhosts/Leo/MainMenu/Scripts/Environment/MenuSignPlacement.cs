using System.Collections;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Sets the height and tilt of the entrance sign for the player's own eye height, once the headset reports it.
    /// Standing players get the sign a little below their eyes (no neck strain, the door stays visible above it);
    /// seated players get it lower. It is placed once per arrival (and again after a recenter or height change when
    /// <see cref="PlaceNow"/> is called); it never follows the head.
    /// The sign itself (posts, board, brass edge and the Menu Anchor) is built by
    /// Tools > House of Ghosts > Menu > Build Entrance; this component only moves the board up or down its posts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuSignPlacement : MonoBehaviour
    {
        [Tooltip("The moving part of the sign: the board with the Menu Anchor (the menu canvas) under it.")]
        public Transform board;
        [Tooltip("Posts that are stretched from the ground up to the board.")]
        public Transform[] posts = new Transform[0];
        [Tooltip("Height of the ground under the sign (world Y).")]
        public float groundY = 0.5f;
        [Tooltip("Board centre this far below the eyes.")]
        [Min(0f)] public float belowEyes = 0.5f;
        [Tooltip("Lowest and highest board centre above the ground, in metres.")]
        public Vector2 centreRange = new Vector2(0.9f, 1.3f);
        [Tooltip("Board centre above the ground before the headset reports a height (and in the Editor without a headset).")]
        public float defaultCentre = 1.15f;
        [Tooltip("Height of the board in metres (used to stretch the posts to its lower edge).")]
        public float boardHeight = 1.0f;
        [Tooltip("Seconds to wait for tracking before placing with the default height.")]
        [Min(0f)] public float trackingWait = 1.5f;

        /// <summary>Last measured eye height above the ground (for the review tool and tests).</summary>
        public float LastEyeHeight { get; private set; }
        public float LastCentre { get; private set; }

        IEnumerator Start()
        {
            Apply(defaultCentre, null);
            var camera = Camera.main;
            if (camera == null)
                yield break;
            var start = camera.transform.localPosition;
            var waited = 0f;
            while (waited < trackingWait && camera.transform.localPosition == start)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            // Let the spawn point finish placing the player.
            yield return null;
            yield return null;
            PlaceNow();
        }

        /// <summary>Places the board for the current eye height. Call after a recenter or height change; never per frame.</summary>
        public void PlaceNow()
        {
            var camera = Camera.main;
            if (camera == null || board == null)
                return;
            var eye = camera.transform.position.y - groundY;
            // Implausible values (no headset in the Editor, tracking lost): keep the default.
            if (eye < 0.6f || eye > 2.3f)
            {
                Apply(defaultCentre, null);
                return;
            }
            LastEyeHeight = eye;
            var centre = Mathf.Clamp(eye - belowEyes, centreRange.x, centreRange.y);
            Apply(centre, camera.transform.position);
        }

        void Apply(float centre, Vector3? eyePosition)
        {
            if (board == null)
                return;
            LastCentre = centre;
            var position = board.position;
            position.y = groundY + centre;
            var pitch = 10f;
            if (eyePosition.HasValue)
            {
                var flat = Vector3.ProjectOnPlane(position - eyePosition.Value, Vector3.up).magnitude;
                var drop = eyePosition.Value.y - position.y;
                // Tilt the face towards the eyes so the text is not foreshortened (0-20 degrees).
                pitch = Mathf.Clamp(Mathf.Atan2(drop, Mathf.Max(0.3f, flat)) * Mathf.Rad2Deg, 0f, 20f);
            }
            var yaw = board.eulerAngles.y;
            board.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));

            var bottom = groundY + centre - boardHeight * 0.5f * Mathf.Cos(pitch * Mathf.Deg2Rad);
            foreach (var post in posts)
            {
                if (post == null)
                    continue;
                var length = Mathf.Max(0.1f, bottom - groundY + 0.15f);
                var scale = post.localScale;
                scale.y = length * 0.5f; // Unity cylinder: 2 m tall at scale 1.
                post.localScale = scale;
                var p = post.position;
                p.y = groundY + length * 0.5f;
                post.position = p;
            }
        }
    }
}
