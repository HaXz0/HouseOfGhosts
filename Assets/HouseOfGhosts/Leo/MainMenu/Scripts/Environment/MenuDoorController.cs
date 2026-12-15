using System.Collections;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Opens the bound front door during the loading transition (unlock sound, short pause, creaking swing) and
    /// can rattle the handle for an atmospheric event. Works with any door model: the hinge is either the bound
    /// Door Pivot or computed once from the door's renderer bounds. Everything is optional; without a door the
    /// transition simply fades.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuDoorController : MonoBehaviour
    {
        [SerializeField] MenuEnvironmentBinding binding;
        [SerializeField, Min(0.2f)] float openDuration = 1.6f;
        [SerializeField, Min(0f)] float unlockDelay = 0.45f;

        Transform m_Hinge;
        Quaternion m_ClosedRotation;
        bool m_Prepared;
        bool m_Busy;

        public bool HasDoor => binding != null && binding.door != null;

        public void Initialize(MenuEnvironmentBinding environment)
        {
            binding = environment;
        }

        /// <summary>Unlock + open. Yields frames only, so the scene transition can time-limit it.</summary>
        public IEnumerator OpenForTransition(bool animate)
        {
            if (binding == null)
                yield break;

            var audio = MenuAudio.Instance;
            var soundPosition = binding.TransitionPosition;
            if (audio != null)
                audio.PlayAt(MenuSound.DoorUnlock, soundPosition, 1f, 15f);

            var wait = 0f;
            while (wait < unlockDelay)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!animate || !PrepareHinge())
                yield break;

            if (audio != null)
                audio.PlayAt(MenuSound.DoorOpen, soundPosition, 1f, 15f);

            m_Busy = true;
            var target = m_ClosedRotation * Quaternion.Euler(0f, binding.hingeOnRight ? -binding.doorOpenAngle : binding.doorOpenAngle, 0f);
            var elapsed = 0f;
            while (elapsed < openDuration && m_Hinge != null)
            {
                elapsed += Time.unscaledDeltaTime;
                // Ease-in-out with a slow start, like a heavy door.
                var t = Mathf.Clamp01(elapsed / openDuration);
                t = t * t * (3f - 2f * t);
                m_Hinge.localRotation = Quaternion.Slerp(m_ClosedRotation, target, t);
                // The transition only needs the first part of the swing; it starts fading while the door keeps moving.
                yield return null;
            }
            m_Busy = false;
        }

        /// <summary>Puts the door back in its closed position (a failed load must not leave the house standing open).</summary>
        public void ResetClosed()
        {
            m_Busy = false;
            if (m_Prepared && m_Hinge != null)
                m_Hinge.localRotation = m_ClosedRotation;
        }

        /// <summary>Short handle rattle for a supernatural event. Returns false when there is no handle.</summary>
        public bool RattleHandle()
        {
            if (binding == null || binding.doorHandle == null || m_Busy || !isActiveAndEnabled)
                return false;
            StartCoroutine(Rattle(binding.doorHandle));
            return true;
        }

        IEnumerator Rattle(Transform handle)
        {
            m_Busy = true;
            var rest = handle.localRotation;
            var elapsed = 0f;
            const float k_Duration = 0.7f;
            while (elapsed < k_Duration && handle != null)
            {
                elapsed += Time.unscaledDeltaTime;
                var angle = Mathf.Sin(elapsed * 38f) * 14f * (1f - elapsed / k_Duration);
                handle.localRotation = rest * Quaternion.Euler(0f, 0f, angle);
                yield return null;
            }
            if (handle != null)
                handle.localRotation = rest;
            m_Busy = false;
        }

        bool PrepareHinge()
        {
            if (m_Prepared)
                return m_Hinge != null;
            m_Prepared = true;

            var door = binding.door;
            if (door == null)
                return false;

            if (binding.doorPivot != null)
            {
                // A pivot that is a parent of the door is rotated directly; otherwise the door is parented under a runtime hinge at the pivot.
                if (door.IsChildOf(binding.doorPivot))
                {
                    m_Hinge = binding.doorPivot;
                    m_ClosedRotation = m_Hinge.localRotation;
                    return true;
                }
                m_Hinge = CreateHinge(door, binding.doorPivot.position);
                return true;
            }

            var renderer = door.GetComponentInChildren<Renderer>();
            if (renderer == null)
            {
                Debug.LogWarning("MenuDoorController: the door has no renderer and no Door Pivot; it will not open.", door);
                return false;
            }
            var bounds = renderer.bounds;
            var side = binding.hingeOnRight ? door.right : -door.right;
            var halfWidth = Mathf.Abs(Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(door.right.x), Mathf.Abs(door.right.y), Mathf.Abs(door.right.z))));
            m_Hinge = CreateHinge(door, bounds.center + side * halfWidth);
            return true;
        }

        Transform CreateHinge(Transform door, Vector3 hingePosition)
        {
            var hinge = new GameObject("Door Hinge (runtime)").transform;
            hinge.SetParent(door.parent, false);
            hinge.position = hingePosition;
            hinge.rotation = door.rotation;
            door.SetParent(hinge, true);
            m_ClosedRotation = hinge.localRotation;
            return hinge;
        }
    }
}
