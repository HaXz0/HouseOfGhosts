using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Target-side integration with Khamid's Holy Pistol. It never changes the weapon: it listens to the pistol's own
    /// public <c>OnShotFiredVfx</c> event (raised once per real shot with muzzle, direction and impact point) and works
    /// out which <see cref="TrainingTarget"/> that shot struck. Every shot gets a unique id, so shots and hits are
    /// genuinely counted and one shot can never score twice.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HolyPistolShotRelay : MonoBehaviour
    {
        [Tooltip("Keeps the magazine topped up after every shot (pistol's public TryAddAmmo). Slide rack and cooldown stay real.")]
        public bool unlimitedAmmo;
        [Tooltip("Training assist: refills, chambers and clears the cooldown after every shot (pistol's public RefillAmmoToMax).")]
        public bool rapidFireAssist;
        [Tooltip("The ammo assists only work while the player stands in this area (the range), so the reload lesson elsewhere stays real. Zero size = everywhere.")]
        public TrainingZone assistZone;

        /// <summary>True when the ammo assists may act: inside the assist area, or anywhere when no area is set.</summary>
        public bool AssistAllowedHere()
        {
            return assistZone.size.sqrMagnitude < 0.01f || !TrainingPlayer.HasPlayer || assistZone.ContainsXZ(TrainingPlayer.HeadPosition, 0.3f);
        }

        /// <summary>Every real shot, after target resolution.</summary>
        public static event Action<TrainingShot> ShotFired;

        public static HolyPistolShotRelay Instance { get; private set; }
        public int PistolCount => m_Pistols.Count;
        public int ShotsThisSession => m_NextShotId;
        public HolyPistolController FirstPistol => m_Pistols.Count > 0 ? m_Pistols[0] : null;

        readonly List<HolyPistolController> m_Pistols = new List<HolyPistolController>();
        readonly List<Action<HolyPistolController.ShotVfxData>> m_Handlers = new List<Action<HolyPistolController.ShotVfxData>>();
        readonly RaycastHit[] m_Hits = new RaycastHit[24];
        int m_NextShotId;
        bool m_RefillPending;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            RefreshPistols();
        }

        void OnDestroy()
        {
            Unsubscribe();
            if (Instance == this)
                Instance = null;
        }

        /// <summary>Finds the pistols in the scene again (call after equipment was spawned or destroyed).</summary>
        public void RefreshPistols()
        {
            Unsubscribe();
            var pistols = FindObjectsByType<HolyPistolController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var pistol in pistols)
            {
                var captured = pistol;
                Action<HolyPistolController.ShotVfxData> handler = data => OnShot(captured, data);
                pistol.OnShotFiredVfx += handler;
                m_Pistols.Add(pistol);
                m_Handlers.Add(handler);
            }
        }

        void Unsubscribe()
        {
            for (var index = 0; index < m_Pistols.Count; index++)
            {
                if (m_Pistols[index] != null)
                    m_Pistols[index].OnShotFiredVfx -= m_Handlers[index];
            }
            m_Pistols.Clear();
            m_Handlers.Clear();
        }

        void OnShot(HolyPistolController pistol, HolyPistolController.ShotVfxData data)
        {
            var shot = new TrainingShot
            {
                shotId = ++m_NextShotId,
                origin = data.MuzzlePosition,
                direction = data.MuzzleDirection,
                hitPoint = data.HitPoint,
                hitNormal = data.HitNormal,
                time = Time.time,
            };

            // The pistol reports a surface impact for anything that is not a ghost; only then can a target be involved.
            if (data.Outcome == HolyPistolController.ShotHitOutcome.WallOrSurface)
            {
                shot.target = ResolveTarget(data.MuzzlePosition, data.MuzzleDirection, data.HitPoint);
                if (shot.target != null)
                    shot.accepted = shot.target.ReceiveShot(shot.shotId, data.HitPoint, data.HitNormal, shot.time);
            }

            if (shot.accepted)
                PulseHoldingHand(pistol, 0.45f, 0.06f);

            m_RefillPending = (unlimitedAmmo || rapidFireAssist) && AssistAllowedHere();
            ShotFired?.Invoke(shot);
        }

        /// <summary>
        /// The collider the pistol's own ray stopped on. The pistol reports the nearest solid surface along its muzzle ray,
        /// so the same ray is cast again and the collider at that distance is taken.
        /// </summary>
        TrainingTarget ResolveTarget(Vector3 origin, Vector3 direction, Vector3 hitPoint)
        {
            var distance = Vector3.Distance(origin, hitPoint);
            var count = Physics.RaycastNonAlloc(origin, direction, m_Hits, distance + 0.05f, ~0, QueryTriggerInteraction.Ignore);
            TrainingTarget best = null;
            var bestError = 0.06f;
            for (var index = 0; index < count; index++)
            {
                var error = Mathf.Abs(m_Hits[index].distance - distance);
                if (error > bestError)
                    continue;
                var target = m_Hits[index].collider.GetComponentInParent<TrainingTarget>();
                if (target == null)
                    continue;
                best = target;
                bestError = error;
            }
            return best;
        }

        void LateUpdate()
        {
            if (!m_RefillPending)
                return;
            m_RefillPending = false;
            // Applied after the pistol finished its own shot handling, never in the middle of it.
            for (var index = 0; index < m_Pistols.Count; index++)
            {
                var pistol = m_Pistols[index];
                if (pistol == null)
                    continue;
                if (rapidFireAssist)
                    pistol.RefillAmmoToMax();
                else if (unlimitedAmmo && pistol.CurrentAmmo < pistol.MaxAmmo)
                    pistol.TryAddAmmo(pistol.MaxAmmo - pistol.CurrentAmmo);
            }
        }

        /// <summary>Short haptic pulse on the hand that holds the pistol, scaled by the player's haptics setting.</summary>
        public static void PulseHoldingHand(Component equipment, float amplitude, float duration)
        {
            if (equipment == null || !HouseOfGhosts.Menu.MenuSettings.HapticsEnabled)
                return;
            var grab = equipment.GetComponent<XRGrabInteractable>();
            if (grab == null)
                return;
            var interactors = grab.interactorsSelecting;
            for (var index = 0; index < interactors.Count; index++)
            {
                if (interactors[index] is XRSocketInteractor)
                    continue;
                var component = interactors[index] as Component;
                if (component == null)
                    continue;
                var player = component.GetComponentInParent<HapticImpulsePlayer>();
                if (player != null)
                    player.SendHapticImpulse(Mathf.Clamp01(amplitude * HouseOfGhosts.Menu.MenuSettings.HapticStrength / 0.6f), duration);
                return;
            }
        }
    }
}
