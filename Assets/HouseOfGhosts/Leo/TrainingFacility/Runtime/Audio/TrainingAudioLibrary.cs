using System;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum TrainingSound
    {
        ObjectiveComplete,
        ModuleComplete,
        TargetActivate,
        TargetHit,
        TargetMove,
        Countdown,
        ChallengeStart,
        ChallengeComplete,
        PersonalRecord,
        Reset,
        Error,
        GhostEnergy,
        DoorOpen,
        DoorClose,
    }

    /// <summary>
    /// The clips the facility uses. Empty slots are allowed: the sound is skipped, nothing breaks.
    /// Sources and licences are listed in Documentation/AssetLicenses.md.
    /// </summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Training/Audio Library", fileName = "TrainingAudioLibrary")]
    public sealed class TrainingAudioLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public TrainingSound sound;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.7f;
            [Range(0.5f, 2f)] public float pitch = 1f;
        }

        public Entry[] entries = Array.Empty<Entry>();

        public Entry Find(TrainingSound sound)
        {
            for (var index = 0; index < entries.Length; index++)
            {
                if (entries[index] != null && entries[index].sound == sound)
                    return entries[index];
            }
            return null;
        }
    }
}
