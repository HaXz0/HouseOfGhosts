using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Audio service for the menus: interface sounds (also while the game is paused), music and ambience loops with fades,
    /// pooled spatial one-shots and looping spatial emitters. Volumes come from <see cref="MenuSettings"/>;
    /// the master volume is the existing AudioListener volume.
    /// One instance survives scene loads so menu sounds never cut off during a transition. Bounded pools: it never
    /// creates sources while running except for emitters a scene asks for.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class MenuAudio : MonoBehaviour
    {
        const int k_InterfaceVoices = 3;
        const int k_SpatialVoices = 4;

        static MenuAudio s_Instance;

        readonly AudioSource[] m_InterfaceVoices = new AudioSource[k_InterfaceVoices];
        readonly AudioSource[] m_SpatialVoices = new AudioSource[k_SpatialVoices];
        readonly AudioCategory[] m_SpatialCategories = new AudioCategory[k_SpatialVoices];
        readonly List<Emitter> m_Emitters = new List<Emitter>();
        readonly Dictionary<AudioSource, Coroutine> m_Fades = new Dictionary<AudioSource, Coroutine>();

        MenuAudioLibrary m_Library;
        AudioSource m_Music;
        AudioSource m_AmbienceBed;
        int m_NextInterfaceVoice;
        int m_NextSpatialVoice;
        float m_LoopDuck = 1f;

        struct Emitter
        {
            public AudioSource source;
            public AudioCategory category;
            public float baseVolume;
        }

        public static MenuAudio Instance
        {
            get
            {
                if (s_Instance == null && Application.isPlaying)
                {
                    var audioObject = new GameObject("[Menu Audio]");
                    DontDestroyOnLoad(audioObject);
                    s_Instance = audioObject.AddComponent<MenuAudio>();
                }
                return s_Instance;
            }
        }

        public MenuAudioLibrary Library => m_Library;

        void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            m_Library = Resources.Load<MenuAudioLibrary>(MenuAudioLibrary.ResourcePath);
            if (m_Library == null)
                Debug.LogWarning("MenuAudio: no MenuAudioLibrary found in Resources/" + MenuAudioLibrary.ResourcePath + "; menus will be silent.");

            for (var i = 0; i < k_InterfaceVoices; i++)
                m_InterfaceVoices[i] = CreateSource("Interface Voice " + i, false, true);
            for (var i = 0; i < k_SpatialVoices; i++)
                m_SpatialVoices[i] = CreateSource("Spatial Voice " + i, true, false);

            m_Music = CreateSource("Music", false, false);
            m_Music.loop = true;
            m_AmbienceBed = CreateSource("Ambience Bed", false, false);
            m_AmbienceBed.loop = true;

            MenuSettings.Changed += OnSettingsChanged;
        }

        void OnDestroy()
        {
            MenuSettings.Changed -= OnSettingsChanged;
            if (s_Instance == this)
                s_Instance = null;
        }

        public static float CategoryVolume(AudioCategory category)
        {
            switch (category)
            {
                case AudioCategory.Music: return MenuSettings.MusicVolume;
                case AudioCategory.Ambience: return MenuSettings.AmbienceVolume;
                case AudioCategory.Effects: return MenuSettings.EffectsVolume;
                default: return MenuSettings.InterfaceVolume;
            }
        }

        /// <summary>Plays a non-spatial interface sound. Works while the game is paused.</summary>
        public bool PlayInterface(MenuSound sound, float volumeScale = 1f, float pitchOffset = 0f)
        {
            var slot = ReadySlot(sound);
            if (slot == null)
                return false;

            var clip = slot.PickClip();
            if (clip == null)
                return false;

            var voice = m_InterfaceVoices[m_NextInterfaceVoice];
            m_NextInterfaceVoice = (m_NextInterfaceVoice + 1) % k_InterfaceVoices;
            voice.pitch = Random.Range(slot.pitch.x, slot.pitch.y) + pitchOffset;
            voice.PlayOneShot(clip, Mathf.Clamp01(slot.volume * volumeScale * CategoryVolume(MenuAudioLibrary.CategoryOf(sound))));
            return true;
        }

        /// <summary>Plays a spatial one-shot at a world position (door, house, distant events). Voice count is capped.</summary>
        public bool PlayAt(MenuSound sound, Vector3 position, float volumeScale = 1f, float maxDistance = 30f)
        {
            var slot = ReadySlot(sound);
            if (slot == null)
                return false;

            var clip = slot.PickClip();
            if (clip == null)
                return false;

            var index = m_NextSpatialVoice;
            m_NextSpatialVoice = (m_NextSpatialVoice + 1) % k_SpatialVoices;
            var voice = m_SpatialVoices[index];
            m_SpatialCategories[index] = MenuAudioLibrary.CategoryOf(sound);
            voice.transform.position = position;
            voice.maxDistance = maxDistance;
            voice.pitch = Random.Range(slot.pitch.x, slot.pitch.y);
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(slot.volume * volumeScale * CategoryVolume(m_SpatialCategories[index]));
            voice.Play();
            return true;
        }

        public bool HasSound(MenuSound sound)
        {
            var slot = m_Library != null ? m_Library.Find(sound) : null;
            return slot != null && slot.HasClips;
        }

        /// <summary>Starts (fades in) the menu music and ambience bed. Safe to call repeatedly.</summary>
        public void StartMenuLoops(float fadeTime)
        {
            if (m_Library == null)
                return;
            m_LoopDuck = 1f;
            StartLoop(m_Music, m_Library.music, AudioCategory.Music, fadeTime);
            StartLoop(m_AmbienceBed, m_Library.ambienceBed, AudioCategory.Ambience, fadeTime);
        }

        /// <summary>Fades out the menu loops (e.g. when entering the house). They stop when silent.</summary>
        public void StopMenuLoops(float fadeTime)
        {
            Fade(m_Music, 0f, fadeTime, true);
            Fade(m_AmbienceBed, 0f, fadeTime, true);
        }

        /// <summary>Temporarily lowers the loops (0-1), e.g. while a confirmation dialog is open or during the transition.</summary>
        public void DuckMenuLoops(float amount, float fadeTime)
        {
            m_LoopDuck = Mathf.Clamp01(amount);
            if (m_Library == null)
                return;
            if (m_Music.isPlaying)
                Fade(m_Music, LoopTarget(m_Library.music, AudioCategory.Music), fadeTime, false);
            if (m_AmbienceBed.isPlaying)
                Fade(m_AmbienceBed, LoopTarget(m_Library.ambienceBed, AudioCategory.Ambience), fadeTime, false);
        }

        /// <summary>
        /// Adds a looping spatial source under <paramref name="parent"/> (wind, lamp hum). It is destroyed with its scene.
        /// Returns null when the slot has no clip.
        /// </summary>
        public AudioSource CreateLoopEmitter(MenuAudioLibrary.LoopSlot slot, Transform parent, AudioCategory category, float minDistance = 1f, float maxDistance = 20f)
        {
            if (slot == null || slot.clip == null || parent == null)
                return null;

            var emitterObject = new GameObject(slot.clip.name + " Emitter");
            emitterObject.transform.SetParent(parent, false);
            var source = emitterObject.AddComponent<AudioSource>();
            source.clip = slot.clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            // Different start points so several emitters with the same loop do not phase.
            source.time = Random.Range(0f, Mathf.Max(0f, slot.clip.length - 0.1f));
            source.Play();
            m_Emitters.Add(new Emitter { source = source, category = category, baseVolume = slot.volume });
            Fade(source, slot.volume * CategoryVolume(category), 2.5f, false);
            return source;
        }

        /// <summary>Fades out and removes every emitter created by the current menu scene.</summary>
        public void FadeOutEmitters(float fadeTime)
        {
            foreach (var emitter in m_Emitters)
            {
                if (emitter.source != null)
                    Fade(emitter.source, 0f, fadeTime, true);
            }
        }

        /// <summary>Brings the wind and other emitters back after a failed scene load faded them out.</summary>
        public void RestoreEmitters(float fadeTime)
        {
            foreach (var emitter in m_Emitters)
            {
                if (emitter.source == null)
                    continue;
                if (!emitter.source.isPlaying)
                    emitter.source.Play();
                Fade(emitter.source, emitter.baseVolume * CategoryVolume(emitter.category), fadeTime, false);
            }
            enabled = true;
        }

        void LateUpdate()
        {
            // Emitters belong to scenes; forget the destroyed ones (cheap, list is tiny).
            for (var i = m_Emitters.Count - 1; i >= 0; i--)
            {
                if (m_Emitters[i].source == null)
                    m_Emitters.RemoveAt(i);
            }
            if (m_Emitters.Count == 0 && m_Fades.Count == 0)
                enabled = false;
        }

        void OnSettingsChanged(SettingsArea area)
        {
            if ((area & SettingsArea.Audio) == 0 || m_Library == null)
                return;

            if (m_Music.isPlaying && !m_Fades.ContainsKey(m_Music))
                m_Music.volume = LoopTarget(m_Library.music, AudioCategory.Music);
            if (m_AmbienceBed.isPlaying && !m_Fades.ContainsKey(m_AmbienceBed))
                m_AmbienceBed.volume = LoopTarget(m_Library.ambienceBed, AudioCategory.Ambience);
            foreach (var emitter in m_Emitters)
            {
                if (emitter.source != null && !m_Fades.ContainsKey(emitter.source))
                    emitter.source.volume = emitter.baseVolume * CategoryVolume(emitter.category);
            }
        }

        MenuAudioLibrary.SoundSlot ReadySlot(MenuSound sound)
        {
            if (m_Library == null)
                return null;
            var slot = m_Library.Find(sound);
            if (slot == null || !slot.HasClips)
                return null;
            var now = Time.unscaledTime;
            if (now - slot.lastPlayTime < slot.minimumInterval)
                return null;
            slot.lastPlayTime = now;
            return slot;
        }

        float LoopTarget(MenuAudioLibrary.LoopSlot slot, AudioCategory category)
        {
            return slot == null ? 0f : slot.volume * CategoryVolume(category) * m_LoopDuck;
        }

        void StartLoop(AudioSource source, MenuAudioLibrary.LoopSlot slot, AudioCategory category, float fadeTime)
        {
            if (slot == null || slot.clip == null)
                return;
            if (source.clip != slot.clip)
            {
                source.Stop();
                source.clip = slot.clip;
                source.volume = 0f;
            }
            if (!source.isPlaying)
            {
                source.volume = 0f;
                source.Play();
            }
            Fade(source, LoopTarget(slot, category), fadeTime, false);
        }

        void Fade(AudioSource source, float target, float duration, bool stopWhenDone)
        {
            if (source == null)
                return;
            if (m_Fades.TryGetValue(source, out var running) && running != null)
                StopCoroutine(running);
            enabled = true;
            if (!gameObject.activeInHierarchy)
                return;
            m_Fades[source] = StartCoroutine(FadeRoutine(source, target, duration, stopWhenDone));
        }

        IEnumerator FadeRoutine(AudioSource source, float target, float duration, bool stopWhenDone)
        {
            var start = source.volume;
            var elapsed = 0f;
            while (elapsed < duration && source != null)
            {
                elapsed += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            if (source != null)
            {
                source.volume = target;
                if (stopWhenDone && target <= 0.0001f)
                    source.Stop();
                m_Fades.Remove(source);
            }
            else
            {
                // The source was destroyed with its scene; drop every finished entry.
                var dead = new List<AudioSource>();
                foreach (var pair in m_Fades)
                {
                    if (pair.Key == null)
                        dead.Add(pair.Key);
                }
                foreach (var key in dead)
                    m_Fades.Remove(key);
            }
        }

        AudioSource CreateSource(string sourceName, bool spatial, bool ignorePause)
        {
            var sourceObject = new GameObject(sourceName);
            sourceObject.transform.SetParent(transform, false);
            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.ignoreListenerPause = ignorePause;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            if (spatial)
            {
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 1.5f;
                source.maxDistance = 30f;
            }
            return source;
        }
    }
}
