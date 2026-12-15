using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace HouseOfGhosts.Pointer
{
    /// <summary>
    /// Knows which world-space menus can be used right now, so the pointer can already show when it is aimed at a
    /// menu but not exactly on a button. Without this the pointer flickers on and off while it moves between buttons,
    /// because menu backgrounds are not raycast targets.
    /// </summary>
    public static class LaserPointerCanvases
    {
        struct Entry
        {
            public Canvas canvas;
            public RectTransform rect;
            public TrackedDeviceGraphicRaycaster raycaster;
        }

        static readonly List<Entry> s_Entries = new List<Entry>(8);
        static Selectable[] s_Selectables = new Selectable[64];

        /// <summary>Number of menus the pointer can currently aim at.</summary>
        public static int Count => s_Entries.Count;

        /// <summary>
        /// Collects every world-space canvas that has an XR UI raycaster and at least one control that can be used.
        /// Cheap enough to call a few times per second; does not allocate once the buffers have grown.
        /// </summary>
        public static void Refresh()
        {
            s_Entries.Clear();
            var count = Selectable.allSelectableCount;
            if (s_Selectables.Length < count)
                s_Selectables = new Selectable[Mathf.NextPowerOfTwo(count)];
            count = Selectable.AllSelectablesNoAlloc(s_Selectables);

            for (var index = 0; index < count; index++)
            {
                var selectable = s_Selectables[index];
                s_Selectables[index] = null;
                if (selectable == null || !selectable.IsInteractable())
                    continue;

                var graphic = selectable.targetGraphic;
                var canvas = graphic != null ? graphic.canvas : selectable.GetComponentInParent<Canvas>();
                if (canvas == null)
                    continue;

                canvas = canvas.rootCanvas;
                if (canvas.renderMode != RenderMode.WorldSpace || !canvas.isActiveAndEnabled || Contains(canvas))
                    continue;
                if (!canvas.TryGetComponent(out TrackedDeviceGraphicRaycaster raycaster) || !raycaster.isActiveAndEnabled)
                    continue;

                s_Entries.Add(new Entry { canvas = canvas, rect = (RectTransform)canvas.transform, raycaster = raycaster });
            }
        }

        static bool Contains(Canvas canvas)
        {
            for (var index = 0; index < s_Entries.Count; index++)
            {
                if (s_Entries[index].canvas == canvas)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// True when the ray hits the plane of a usable menu inside its rectangle (plus <paramref name="margin"/> metres)
        /// and nothing solid is in the way. Follows the same occlusion rules as the menu's own raycaster, so the pointer
        /// never shows on a menu it could not click.
        /// </summary>
        public static bool TryAim(Vector3 origin, Vector3 direction, float maxDistance, float margin, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = default;
            var best = float.MaxValue;
            var bestIndex = -1;

            for (var index = 0; index < s_Entries.Count; index++)
            {
                var entry = s_Entries[index];
                if (entry.canvas == null || !entry.canvas.isActiveAndEnabled)
                    continue;

                // UI faces along -forward, so the ray has to travel along +forward to look at the front.
                var forward = entry.rect.forward;
                var facing = Vector3.Dot(forward, direction);
                if (facing < 0.05f)
                    continue;

                var distance = Vector3.Dot(entry.rect.position - origin, forward) / facing;
                if (distance < 0.02f || distance > maxDistance || distance >= best)
                    continue;

                var local = entry.rect.InverseTransformPoint(origin + direction * distance);
                var rect = entry.rect.rect;
                var scale = entry.rect.lossyScale;
                var marginX = margin / Mathf.Max(Mathf.Abs(scale.x), 0.00001f);
                var marginY = margin / Mathf.Max(Mathf.Abs(scale.y), 0.00001f);
                if (local.x < rect.xMin - marginX || local.x > rect.xMax + marginX || local.y < rect.yMin - marginY || local.y > rect.yMax + marginY)
                    continue;

                best = distance;
                bestIndex = index;
            }

            if (bestIndex < 0)
                return false;

            var hit = s_Entries[bestIndex];
            if (hit.raycaster.checkFor3DOcclusion &&
                Physics.Raycast(origin, direction, best - 0.01f, hit.raycaster.blockingMask, hit.raycaster.raycastTriggerInteraction))
                return false;

            point = origin + direction * best;
            normal = -hit.rect.forward;
            return true;
        }
    }
}
