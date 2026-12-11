using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Rare, quiet atmospheric events around the menu house: a distant knock, a wood creak, far thunder, a gust in the leaves,
    /// a brief porch-light dip, the door handle rattling. Long randomised cooldowns, never the same event twice in a row,
    /// never while the player is actively using the menu or during a transition, no loud spikes, no flashing when
    /// Reduce Flashing is on, and nothing at all when "Menu supernatural events" is off.
    /// Events without the needed sound or object are skipped (prototype-friendly). Visual events that need the
    /// final house (window silhouettes) are deliberately not implemented yet; the binding has their attachment points.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SupernaturalEventDirector : MonoBehaviour
    {
        public enum EventType
        {
            DistantKnock,
            WoodCreak,
            DistantThunder,
            LeavesGust,
            PorchLightDip,
            HandleRattle,
        }

        [SerializeField] MenuEnvironmentBinding binding;
        [SerializeField] MenuAtmosphere atmosphere;
        [SerializeField] MenuDoorController door;
        [SerializeField] Vector2 firstEventDelay = new Vector2(25f, 45f);
        [SerializeField] Vector2 cooldown = new Vector2(45f, 110f);
        [SerializeField, Min(0f)] float quietAfterInteraction = 3f;
        [SerializeField, Range(0f, 1f)] float eventVolume = 0.65f;

        readonly List<EventType> m_Candidates = new List<EventType>();
        float m_NextEventTime;
        EventType? m_LastEvent;

        /// <summary>Set by the menu while a scene transition or calibration runs.</summary>
        public bool Suspended { get; set; }

        /// <summary>Raised when an event plays (useful for tests and debugging).</summary>
        public event Action<EventType> EventPlayed;

        public static float LastMenuInteractionTime { get; set; } = -999f;

        public void Initialize(MenuEnvironmentBinding environment, MenuAtmosphere menuAtmosphere, MenuDoorController doorController)
        {
            binding = environment;
            atmosphere = menuAtmosphere;
            door = doorController;
        }

        void OnEnable()
        {
            m_NextEventTime = Time.unscaledTime + UnityEngine.Random.Range(firstEventDelay.x, firstEventDelay.y);
        }

        void Update()
        {
            var now = Time.unscaledTime;
            if (now < m_NextEventTime)
                return;

            if (!MenuSettings.SupernaturalEvents || Suspended)
            {
                m_NextEventTime = now + 10f;
                return;
            }
            if (now - LastMenuInteractionTime < quietAfterInteraction)
            {
                m_NextEventTime = now + quietAfterInteraction;
                return;
            }

            TryPlayRandom();
            m_NextEventTime = now + UnityEngine.Random.Range(cooldown.x, cooldown.y);
        }

        /// <summary>Plays one random available event now. Returns false when none is available.</summary>
        public bool TryPlayRandom()
        {
            m_Candidates.Clear();
            foreach (EventType type in Enum.GetValues(typeof(EventType)))
            {
                if (type != m_LastEvent && IsAvailable(type))
                    m_Candidates.Add(type);
            }
            if (m_Candidates.Count == 0 && m_LastEvent.HasValue && IsAvailable(m_LastEvent.Value))
                m_Candidates.Add(m_LastEvent.Value);
            if (m_Candidates.Count == 0)
                return false;

            var chosen = m_Candidates[UnityEngine.Random.Range(0, m_Candidates.Count)];
            if (!Play(chosen))
                return false;
            m_LastEvent = chosen;
            EventPlayed?.Invoke(chosen);
            return true;
        }

        public bool IsAvailable(EventType type)
        {
            var audio = MenuAudio.Instance;
            switch (type)
            {
                case EventType.DistantKnock: return audio != null && audio.HasSound(MenuSound.DistantKnock);
                case EventType.WoodCreak: return audio != null && audio.HasSound(MenuSound.WoodCreak);
                case EventType.DistantThunder: return audio != null && audio.HasSound(MenuSound.DistantThunder);
                case EventType.LeavesGust: return audio != null && audio.HasSound(MenuSound.LeavesGust);
                case EventType.PorchLightDip: return atmosphere != null && !MenuSettings.ReduceFlashing;
                case EventType.HandleRattle: return door != null && binding != null && binding.doorHandle != null;
                default: return false;
            }
        }

        bool Play(EventType type)
        {
            var audio = MenuAudio.Instance;
            switch (type)
            {
                case EventType.DistantKnock:
                    return audio.PlayAt(MenuSound.DistantKnock, HousePoint(), eventVolume, 35f);
                case EventType.WoodCreak:
                    return audio.PlayAt(MenuSound.WoodCreak, HousePoint(), eventVolume, 30f);
                case EventType.DistantThunder:
                    return audio.PlayAt(MenuSound.DistantThunder, FarPoint(), eventVolume * 0.8f, 200f);
                case EventType.LeavesGust:
                    return audio.PlayAt(MenuSound.LeavesGust, WindPoint(), eventVolume, 40f);
                case EventType.PorchLightDip:
                    var dipped = atmosphere.DipPorchLight();
                    if (dipped && audio != null)
                        audio.PlayAt(MenuSound.WoodCreak, HousePoint(), eventVolume * 0.5f, 30f);
                    return dipped;
                case EventType.HandleRattle:
                    return door.RattleHandle();
                default:
                    return false;
            }
        }

        Vector3 HousePoint() => binding != null ? binding.RandomHousePoint() : transform.position;

        Vector3 FarPoint()
        {
            var origin = binding != null ? binding.DoorPosition : transform.position;
            var direction = Quaternion.Euler(0f, UnityEngine.Random.Range(-120f, 120f), 0f) * Vector3.forward;
            return origin + direction * 60f + Vector3.up * 20f;
        }

        Vector3 WindPoint()
        {
            if (binding != null)
            {
                foreach (var point in binding.windEmitters)
                {
                    if (point != null && UnityEngine.Random.value < 0.5f)
                        return point.position;
                }
                if (binding.playerSpawn != null)
                    return binding.playerSpawn.position + new Vector3(UnityEngine.Random.Range(-6f, 6f), 2f, UnityEngine.Random.Range(-4f, 4f));
            }
            return transform.position;
        }
    }
}
