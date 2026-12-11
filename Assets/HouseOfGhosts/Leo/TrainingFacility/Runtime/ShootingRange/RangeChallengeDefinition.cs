using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum RangeMode
    {
        FreePractice,
        Precision,
        Tracking,
        Reaction,
        Paranormal,
        Endurance,
    }

    public enum RangeDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
    }

    /// <summary>
    /// One range challenge as data. Add an asset, drop it into the Range Controller's list and it appears on the
    /// terminal; no code change needed. Timings assume the Holy Pistol's real pace (slide rack + cooldown per shot).
    /// </summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Training/Range Challenge", fileName = "RangeChallenge")]
    public sealed class RangeChallengeDefinition : ScriptableObject
    {
        public string challengeId = "challenge";
        public string displayName = "Challenge";
        [TextArea(2, 4)] public string description;
        public RangeMode mode = RangeMode.Precision;

        [Header("Time")]
        [Tooltip("Selectable run lengths in seconds. Ignored by free practice.")]
        public float[] durations = { 60f, 90f, 120f };
        public int defaultDuration = 1;

        [Header("Targets")]
        [Tooltip("Seconds a hit target stays down before it comes back (precision, tracking).")]
        public float reraiseDelay = 1.2f;
        [Tooltip("Seconds between activations (reaction, paranormal) at Normal difficulty.")]
        public float spawnInterval = 4f;
        [Tooltip("Seconds a reactive target stays up at Normal difficulty.")]
        public float activeWindow = 6f;
        [Tooltip("Targets that may be up at the same time (reaction, paranormal).")]
        public int maxSimultaneous = 2;
        [Tooltip("Mover speed multiplier at Normal difficulty (tracking, endurance).")]
        public float moverSpeed = 1f;

        [Header("Endurance")]
        public int waves = 6;
        public int firstWaveTargets = 2;
        public float multiplierPerWave = 0.25f;
        public int waveClearBonus = 150;

        [Header("Difficulty scaling (Easy, Normal, Hard)")]
        public Vector3 windowScale = new Vector3(1.35f, 1f, 0.75f);
        public Vector3 intervalScale = new Vector3(1.25f, 1f, 0.8f);
        public Vector3 speedScale = new Vector3(0.7f, 1f, 1.4f);

        [Header("Grades at Normal difficulty and the default duration")]
        public RangeGradeThresholds grades = new RangeGradeThresholds(2400, 1700, 1100, 600);

        public float DurationAt(int index)
        {
            if (durations == null || durations.Length == 0)
                return 90f;
            return durations[Mathf.Clamp(index, 0, durations.Length - 1)];
        }

        public static float Pick(Vector3 scale, RangeDifficulty difficulty)
        {
            return difficulty == RangeDifficulty.Easy ? scale.x : difficulty == RangeDifficulty.Hard ? scale.z : scale.y;
        }

        /// <summary>Grade thresholds scale with the chosen run length so a longer run is not an easier S.</summary>
        public RangeGrade GradeFor(int score, int durationIndex)
        {
            var reference = DurationAt(defaultDuration);
            var scale = reference > 0.01f ? DurationAt(durationIndex) / reference : 1f;
            return grades.GradeFor(score, scale);
        }
    }
}
