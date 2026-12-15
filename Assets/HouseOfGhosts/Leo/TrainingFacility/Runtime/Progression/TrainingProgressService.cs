using System;
using System.Collections.Generic;

namespace HouseOfGhosts.Training
{
    public enum TrainingModuleState
    {
        NotStarted = 0,
        InProgress = 1,
        Completed = 2,
        Skipped = 3,
    }

    /// <summary>
    /// The optional, cosmetic training record. One PlayerPrefs entry per module
    /// ("HoG.Training.Module.&lt;id&gt;"). Nothing in the game is locked behind it.
    /// </summary>
    public static class TrainingProgressService
    {
        /// <summary>The seven modules of the facility, in the recommended order.</summary>
        public static readonly string[] ModuleIds =
        {
            Orientation, Movement, Interaction, Equipment, Range, Laboratory, Investigation,
        };

        public const string Orientation = "orientation";
        public const string Movement = "movement";
        public const string Interaction = "interaction";
        public const string Equipment = "equipment";
        public const string Range = "range";
        public const string Laboratory = "laboratory";
        public const string Investigation = "investigation";

        const string k_ModulePrefix = "Module.";
        const string k_CertifiedSeen = "CertifiedSeen";
        const string k_StepsPrefix = "Steps.";

        public static event Action<string, TrainingModuleState> ModuleChanged;
        public static event Action Certified;
        /// <summary>The whole record was cleared (Reset training record): hide the certificate, stop every run.</summary>
        public static event Action RecordReset;

        /// <summary>
        /// Ids of the steps the player finished in a module that is still in progress, so a module picks up where the
        /// player left off. Ids, not positions: a step that was removed or renamed in a later build is simply ignored.
        /// </summary>
        public static string[] GetFinishedSteps(string moduleId)
        {
            if (string.IsNullOrEmpty(moduleId))
                return Array.Empty<string>();
            var saved = TrainingPrefs.GetString(k_StepsPrefix + moduleId);
            return string.IsNullOrEmpty(saved) ? Array.Empty<string>() : saved.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static void SetFinishedSteps(string moduleId, IList<string> stepIds)
        {
            if (string.IsNullOrEmpty(moduleId))
                return;
            if (stepIds == null || stepIds.Count == 0)
                TrainingPrefs.Delete(k_StepsPrefix + moduleId);
            else
                TrainingPrefs.SetString(k_StepsPrefix + moduleId, string.Join("|", stepIds));
            TrainingPrefs.Save();
        }

        public static void ClearFinishedSteps(string moduleId) => SetFinishedSteps(moduleId, null);

        public static TrainingModuleState Get(string moduleId)
        {
            var value = TrainingPrefs.GetInt(k_ModulePrefix + moduleId, 0);
            return value >= 0 && value <= 3 ? (TrainingModuleState)value : TrainingModuleState.NotStarted;
        }

        /// <summary>
        /// Stores a state. A completed module stays completed when it is repeated, restarted or skipped later,
        /// so repeating an exercise never takes the player's record away.
        /// </summary>
        public static void Set(string moduleId, TrainingModuleState state)
        {
            if (string.IsNullOrEmpty(moduleId))
                return;
            var current = Get(moduleId);
            if (current == TrainingModuleState.Completed && state != TrainingModuleState.Completed)
                return;
            if (current == state)
                return;

            var wasCertified = IsCertified;
            TrainingPrefs.SetInt(k_ModulePrefix + moduleId, (int)state);
            TrainingPrefs.Save();
            ModuleChanged?.Invoke(moduleId, state);
            if (!wasCertified && IsCertified)
                Certified?.Invoke();
        }

        public static int CompletedCount
        {
            get
            {
                var count = 0;
                foreach (var id in ModuleIds)
                    if (Get(id) == TrainingModuleState.Completed)
                        count++;
                return count;
            }
        }

        /// <summary>True when every module is completed (skipped modules do not count).</summary>
        public static bool IsCertified => CompletedCount == ModuleIds.Length;

        public static bool CertificateSeen
        {
            get => TrainingPrefs.GetBool(k_CertifiedSeen);
            set { TrainingPrefs.SetBool(k_CertifiedSeen, value); TrainingPrefs.Save(); }
        }

        /// <summary>The first module in the recommended order that is not completed or skipped, or null.</summary>
        public static string NextRecommended()
        {
            foreach (var id in ModuleIds)
            {
                var state = Get(id);
                if (state == TrainingModuleState.NotStarted || state == TrainingModuleState.InProgress)
                    return id;
            }
            return null;
        }

        /// <summary>Clears the training record only. Range personal bests are kept; see RangeRecords.</summary>
        public static void ResetAll()
        {
            foreach (var id in ModuleIds)
            {
                TrainingPrefs.Delete(k_ModulePrefix + id);
                TrainingPrefs.Delete(k_StepsPrefix + id);
            }
            TrainingPrefs.Delete(k_CertifiedSeen);
            TrainingPrefs.Save();
            RecordReset?.Invoke();
            foreach (var id in ModuleIds)
                ModuleChanged?.Invoke(id, TrainingModuleState.NotStarted);
        }

        public static string Label(TrainingModuleState state)
        {
            switch (state)
            {
                case TrainingModuleState.InProgress: return "IN PROGRESS";
                case TrainingModuleState.Completed: return "COMPLETED";
                case TrainingModuleState.Skipped: return "SKIPPED";
                default: return "NOT STARTED";
            }
        }
    }
}
