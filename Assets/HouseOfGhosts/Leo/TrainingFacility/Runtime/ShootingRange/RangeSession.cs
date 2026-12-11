using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum RangeGrade
    {
        None = 0,
        D = 1,
        C = 2,
        B = 3,
        A = 4,
        S = 5,
    }

    /// <summary>Score thresholds for one challenge. A score at or above a value earns that grade.</summary>
    [Serializable]
    public struct RangeGradeThresholds
    {
        public int s;
        public int a;
        public int b;
        public int c;

        public RangeGradeThresholds(int s, int a, int b, int c)
        {
            this.s = s;
            this.a = a;
            this.b = b;
            this.c = c;
        }

        public RangeGrade GradeFor(int score, float scale = 1f)
        {
            if (score >= Mathf.RoundToInt(s * scale)) return RangeGrade.S;
            if (score >= Mathf.RoundToInt(a * scale)) return RangeGrade.A;
            if (score >= Mathf.RoundToInt(b * scale)) return RangeGrade.B;
            if (score >= Mathf.RoundToInt(c * scale)) return RangeGrade.C;
            return RangeGrade.D;
        }
    }

    /// <summary>
    /// The numbers of one range run. Plain C#, no Unity objects: every statistic shown on the scoreboard comes from here.
    /// Shots and hits are keyed by the real shot id, so a duplicate report of the same shot changes nothing.
    /// </summary>
    public sealed class RangeSession
    {
        public const int StreakBonusStep = 10;
        public const int MaxStreakBonus = 100;

        readonly HashSet<int> m_Shots = new HashSet<int>();
        readonly HashSet<int> m_HitShots = new HashSet<int>();

        public int Score { get; private set; }
        public int Shots => m_Shots.Count;
        public int Hits => m_HitShots.Count;
        public int Streak { get; private set; }
        public int BestStreak { get; private set; }
        public int TargetsActivated { get; private set; }
        public int TargetsExpired { get; private set; }
        public int Bullseyes { get; private set; }
        public int Wave { get; set; }
        /// <summary>Endurance multiplier, 1 in every other mode.</summary>
        public float Multiplier { get; set; } = 1f;

        /// <summary>True once at least one real shot was counted, so a hit percentage means something.</summary>
        public bool HasAccuracy => m_Shots.Count > 0;
        public float Accuracy => m_Shots.Count > 0 ? (float)m_HitShots.Count / m_Shots.Count : 0f;

        public void Reset()
        {
            m_Shots.Clear();
            m_HitShots.Clear();
            Score = 0;
            Streak = 0;
            BestStreak = 0;
            TargetsActivated = 0;
            TargetsExpired = 0;
            Bullseyes = 0;
            Wave = 0;
            Multiplier = 1f;
        }

        public void RegisterTargetActivated(int count = 1) => TargetsActivated += Mathf.Max(0, count);

        /// <summary>A target's time ran out. Ends the streak.</summary>
        public void RegisterTargetExpired()
        {
            TargetsExpired++;
            Streak = 0;
        }

        /// <summary>Counts a fired shot once. A shot that hit nothing ends the streak. Returns false for a duplicate.</summary>
        public bool RegisterShot(int shotId, bool hitTarget)
        {
            if (!m_Shots.Add(shotId))
                return false;
            if (!hitTarget)
                Streak = 0;
            return true;
        }

        /// <summary>
        /// Scores an accepted hit. Returns the points awarded, or 0 when this shot already scored.
        /// Points = base x zone x multiplier + streak bonus.
        /// </summary>
        public int RegisterHit(int shotId, int basePoints, int zone)
        {
            if (!m_HitShots.Add(shotId))
                return 0;
            m_Shots.Add(shotId);
            Streak++;
            if (Streak > BestStreak)
                BestStreak = Streak;
            if (zone >= 3)
                Bullseyes++;
            var streakBonus = Mathf.Min(MaxStreakBonus, (Streak - 1) * StreakBonusStep);
            var points = Mathf.RoundToInt(basePoints * Mathf.Max(1, zone) * Mathf.Max(1f, Multiplier)) + streakBonus;
            Score += points;
            return points;
        }

        public void AddBonus(int points) => Score += Mathf.Max(0, points);
    }

    /// <summary>Local personal bests. Keys: "HoG.Training.Range.Best.&lt;challenge&gt;.&lt;difficulty&gt;.&lt;assist&gt;".</summary>
    public static class RangeRecords
    {
        static string KeyFor(string challengeId, int difficulty, bool assisted) => $"Range.Best.{challengeId}.{difficulty}.{(assisted ? 1 : 0)}";

        public static int GetBest(string challengeId, int difficulty, bool assisted)
        {
            return TrainingPrefs.GetInt(KeyFor(challengeId, difficulty, assisted), 0);
        }

        /// <summary>Stores the score when it beats the old best. Returns true for a new personal record.</summary>
        public static bool Submit(string challengeId, int difficulty, bool assisted, int score)
        {
            if (score <= 0 || score <= GetBest(challengeId, difficulty, assisted))
                return false;
            TrainingPrefs.SetInt(KeyFor(challengeId, difficulty, assisted), score);
            TrainingPrefs.Save();
            return true;
        }

        public static void Clear(string challengeId)
        {
            for (var difficulty = 0; difficulty < 3; difficulty++)
            {
                TrainingPrefs.Delete(KeyFor(challengeId, difficulty, false));
                TrainingPrefs.Delete(KeyFor(challengeId, difficulty, true));
            }
            TrainingPrefs.Save();
        }
    }
}
