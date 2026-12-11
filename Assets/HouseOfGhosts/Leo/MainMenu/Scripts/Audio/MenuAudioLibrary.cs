using System;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    public enum AudioCategory
    {
        Interface,
        Music,
        Ambience,
        Effects,
    }

    public enum MenuSound
    {
        Hover,
        Select,
        Back,
        Error,
        Confirm,
        Toggle,
        SliderStep,
        DoorUnlock,
        DoorOpen,
        DoorClose,
        WoodCreak,
        DistantKnock,
        DistantThunder,
        LeavesGust,
    }

    /// <summary>
    /// Every clip the menus use, in one asset (Resources/HouseOfGhostsMenu/MenuAudioLibrary).
    /// Empty slots are allowed: the sound is skipped, nothing breaks. Licences are listed in Documentation/AudioLicenses.md.
    /// </summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Menu/Menu Audio Library", fileName = "MenuAudioLibrary")]
    public sealed class MenuAudioLibrary : ScriptableObject
    {
        public const string ResourcePath = "HouseOfGhostsMenu/MenuAudioLibrary";

        [Serializable]
        public sealed class SoundSlot
        {
            public MenuSound sound;
            [Tooltip("One clip is picked at random (never the same twice in a row when there are several).")]
            public AudioClip[] clips = Array.Empty<AudioClip>();
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("Random pitch range, e.g. 0.95-1.05. Keep it narrow for UI sounds.")]
            public Vector2 pitch = Vector2.one;
            [Tooltip("The same sound cannot start again within this many seconds (prevents hover spam).")]
            [Min(0f)] public float minimumInterval = 0.05f;

            [NonSerialized] public int lastIndex = -1;
            [NonSerialized] public float lastPlayTime = -999f;

            public bool HasClips
            {
                get
                {
                    if (clips == null)
                        return false;
                    foreach (var clip in clips)
                    {
                        if (clip != null)
                            return true;
                    }
                    return false;
                }
            }

            public AudioClip PickClip()
            {
                if (clips == null || clips.Length == 0)
                    return null;
                var index = UnityEngine.Random.Range(0, clips.Length);
                if (clips.Length > 1 && index == lastIndex)
                    index = (index + 1) % clips.Length;
                lastIndex = index;
                return clips[index];
            }
        }

        [Serializable]
        public sealed class LoopSlot
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.5f;
        }

        [Header("Loops")]
        [Tooltip("Non-spatial music or drone under the main menu.")]
        public LoopSlot music = new LoopSlot();
        [Tooltip("Non-spatial night ambience bed (room tone / distant wind).")]
        public LoopSlot ambienceBed = new LoopSlot();
        [Tooltip("Spatial wind loop played from the environment wind emitters.")]
        public LoopSlot windLoop = new LoopSlot();
        [Tooltip("Spatial quiet electrical hum at the porch light.")]
        public LoopSlot lampHum = new LoopSlot();

        [Header("Sounds")]
        public SoundSlot[] sounds = Array.Empty<SoundSlot>();

        public SoundSlot Find(MenuSound sound)
        {
            if (sounds == null)
                return null;
            foreach (var slot in sounds)
            {
                if (slot != null && slot.sound == sound)
                    return slot;
            }
            return null;
        }

        public static AudioCategory CategoryOf(MenuSound sound)
        {
            switch (sound)
            {
                case MenuSound.Hover:
                case MenuSound.Select:
                case MenuSound.Back:
                case MenuSound.Error:
                case MenuSound.Confirm:
                case MenuSound.Toggle:
                case MenuSound.SliderStep:
                    return AudioCategory.Interface;
                default:
                    return AudioCategory.Effects;
            }
        }
    }
}
