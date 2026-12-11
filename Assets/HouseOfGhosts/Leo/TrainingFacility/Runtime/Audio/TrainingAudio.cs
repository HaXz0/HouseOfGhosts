using HouseOfGhosts.Menu;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Plays the facility's one-shot sounds through a small pool of 3D voices (no AudioSource is created per sound)
    /// and keeps the room ambience loops at the player's Ambience volume. Volumes follow the existing menu audio
    /// settings (Effects / Ambience / Master), so the pause menu sliders also work here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingAudio : MonoBehaviour
    {
        [SerializeField] TrainingAudioLibrary library;
        [SerializeField, Range(2, 12)] int voices = 6;
        [Tooltip("Looping room ambience sources placed by the facility builder.")]
        [SerializeField] AudioSource[] ambienceLoops = new AudioSource[0];

        static TrainingAudio s_Instance;
        AudioSource[] m_Voices;
        float[] m_AmbienceBase;
        int m_NextVoice;
        float m_LastAmbienceVolume = -1f;

        /// <summary>Range terminal toggle: mutes target and score sounds only.</summary>
        public static bool RangeFeedbackEnabled = true;

        public static TrainingAudio Instance => s_Instance;

        void Awake()
        {
            s_Instance = this;
            m_Voices = new AudioSource[Mathf.Max(2, voices)];
            for (var index = 0; index < m_Voices.Length; index++)
            {
                var voiceObject = new GameObject("Training Voice " + index);
                voiceObject.transform.SetParent(transform, false);
                var source = voiceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 1.5f;
                source.maxDistance = 22f;
                source.dopplerLevel = 0f;
                m_Voices[index] = source;
            }

            m_AmbienceBase = new float[ambienceLoops.Length];
            for (var index = 0; index < ambienceLoops.Length; index++)
                m_AmbienceBase[index] = ambienceLoops[index] != null ? ambienceLoops[index].volume : 0f;
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        void Update()
        {
            // Cheap: one multiply per loop, only when the setting changed.
            var volume = MenuAudio.CategoryVolume(AudioCategory.Ambience);
            if (Mathf.Approximately(volume, m_LastAmbienceVolume))
                return;
            m_LastAmbienceVolume = volume;
            for (var index = 0; index < ambienceLoops.Length; index++)
            {
                if (ambienceLoops[index] != null)
                    ambienceLoops[index].volume = m_AmbienceBase[index] * volume;
            }
        }

        public static void Play(TrainingSound sound, Vector3 position, float volumeScale = 1f, float pitchOffset = 0f)
        {
            if (s_Instance != null)
                s_Instance.PlayInternal(sound, position, volumeScale, pitchOffset);
        }

        void PlayInternal(TrainingSound sound, Vector3 position, float volumeScale, float pitchOffset)
        {
            if (library == null || m_Voices == null)
                return;
            var entry = library.Find(sound);
            if (entry == null || entry.clip == null)
                return;

            var source = m_Voices[m_NextVoice];
            m_NextVoice = (m_NextVoice + 1) % m_Voices.Length;
            source.transform.position = position;
            source.clip = entry.clip;
            source.pitch = Mathf.Clamp(entry.pitch + pitchOffset, 0.5f, 2f);
            source.volume = Mathf.Clamp01(entry.volume * volumeScale * MenuAudio.CategoryVolume(AudioCategory.Effects));
            source.Play();
        }
    }
}
