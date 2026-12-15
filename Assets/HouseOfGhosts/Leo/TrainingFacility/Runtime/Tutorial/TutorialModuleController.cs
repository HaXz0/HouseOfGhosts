using System;
using UnityEngine;
using UnityEngine.Events;

namespace HouseOfGhosts.Training
{
    public enum ObjectiveStatus
    {
        Pending,
        Current,
        Done,
        Skipped,
        Unavailable,
    }

    /// <summary>
    /// Runs one tutorial module: arms its objectives one after another, escalates guidance only when the player
    /// seems stuck, and records the result. Each step can be skipped, the room can be reset, and the whole module can
    /// be stopped or skipped at any time. One feedback sound per completed step, never repeated.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialModuleController : MonoBehaviour
    {
        public enum ModuleRunState
        {
            Idle,
            Active,
            Finished,
        }

        public TrainingModuleDefinition definition;
        [Tooltip("Scene watchers for this module's objectives (matched by objective id).")]
        public TrainingObjective[] objectives = Array.Empty<TrainingObjective>();
        [Tooltip("Everything below this object that implements ITrainingResettable is reset by RESET ROOM.")]
        public GameObject resetRoot;
        public UnityEvent onReset = new UnityEvent();
        [Tooltip("The room this module belongs to. Guided mode starts the module when the player walks in.")]
        public TrainingZone roomZone;
        public bool autoStartInGuidedMode = true;
        public TrainingHighlighter highlighter;
        public Transform soundOrigin;

        [Header("Adaptive guidance")]
        [Tooltip("Seconds on one step (while the player is in the room) before the extra hint appears.")]
        public float hintDelay = 25f;
        [Tooltip("Seconds on one step before the relevant object is highlighted.")]
        public float highlightDelay = 50f;

        public event Action Changed;
        public event Action<TutorialModuleController> Completed;

        public ModuleRunState RunState => m_RunState;
        public int CurrentIndex => m_Current;
        /// <summary>0 = instruction only, 1 = extra hint, 2 = hint + highlight.</summary>
        public int HintLevel => m_HintLevel;
        public bool LastRunFullyCompleted => m_FullyCompleted;
        /// <summary>True when the current run picked up saved steps from an earlier, unfinished run.</summary>
        public bool Resumed => m_Resumed;
        public string ModuleId => definition != null ? definition.moduleId : string.Empty;
        public int ObjectiveCount => definition != null ? definition.objectives.Length : 0;
        public TrainingObjectiveDefinition CurrentDefinition => m_RunState == ModuleRunState.Active && m_Current >= 0 && m_Current < ObjectiveCount ? definition.objectives[m_Current] : null;

        ModuleRunState m_RunState = ModuleRunState.Idle;
        ObjectiveStatus[] m_Status = Array.Empty<ObjectiveStatus>();
        TrainingObjective m_Armed;
        int m_Current = -1;
        int m_HintLevel;
        float m_StepTime;
        bool m_FullyCompleted;
        bool m_Resumed;

        void OnEnable() => TrainingProgressService.RecordReset += ClearRun;
        void OnDisable() => TrainingProgressService.RecordReset -= ClearRun;

        public ObjectiveStatus StatusOf(int index)
        {
            return index >= 0 && index < m_Status.Length ? m_Status[index] : ObjectiveStatus.Pending;
        }

        void Update()
        {
            // Hints and highlights wait while the game is paused (scaled time stops too; this also covers menus
            // that pause without touching the time scale).
            if (HouseOfGhosts.Menu.GamePause.IsPaused)
                return;
            Tick(Time.deltaTime);
        }

        void OnDestroy()
        {
            DisarmCurrent();
        }

        /// <summary>
        /// Starts the module. When the record says it is still in progress, the steps the player already did (saved
        /// by id) count as done and the run continues at the first one left; otherwise it starts at the first step.
        /// </summary>
        public bool StartModule() => StartModule(true);

        /// <summary>Starts the module; <paramref name="resume"/> false always begins again at the first step.</summary>
        public bool StartModule(bool resume)
        {
            if (definition == null || definition.objectives.Length == 0)
                return false;
            DisarmCurrent();
            HideHighlight();
            m_Status = new ObjectiveStatus[definition.objectives.Length];
            m_RunState = ModuleRunState.Active;
            m_FullyCompleted = false;
            m_Resumed = false;
            m_Current = -1;

            var record = TrainingProgressService.Get(definition.moduleId);
            if (resume && record == TrainingModuleState.InProgress)
            {
                var saved = TrainingProgressService.GetFinishedSteps(definition.moduleId);
                // Mark every saved step that still exists as done; Advance then arms the first step that is not.
                // Unknown (stale) ids are ignored; if none match, this is simply a fresh start (the fallback checkpoint).
                for (var index = 0; index < definition.objectives.Length; index++)
                {
                    if (System.Array.IndexOf(saved, definition.objectives[index].id) < 0)
                        continue;
                    m_Status[index] = ObjectiveStatus.Done;
                    m_Resumed = true;
                }
            }
            else
            {
                TrainingProgressService.ClearFinishedSteps(definition.moduleId);
            }

            TrainingProgressService.Set(definition.moduleId, TrainingModuleState.InProgress);
            Advance();
            return true;
        }

        /// <summary>Drops the run whatever its state (Active, Finished or Idle) and clears watchers and highlights.</summary>
        public void ClearRun()
        {
            DisarmCurrent();
            HideHighlight();
            m_RunState = ModuleRunState.Idle;
            m_Current = -1;
            m_HintLevel = 0;
            m_StepTime = 0f;
            m_FullyCompleted = false;
            m_Resumed = false;
            m_Status = definition != null ? new ObjectiveStatus[definition.objectives.Length] : Array.Empty<ObjectiveStatus>();
            Changed?.Invoke();
        }

        /// <summary>
        /// Stops guidance without judging the module (used when the player switches to free practice). Finished and
        /// skipped runs go back to Idle too, so their result does not linger on the room panel.
        /// </summary>
        public void StopModule()
        {
            if (m_RunState == ModuleRunState.Idle)
                return;
            DisarmCurrent();
            m_RunState = ModuleRunState.Idle;
            m_Current = -1;
            HideHighlight();
            Changed?.Invoke();
        }

        /// <summary>Skips the current step only.</summary>
        public void SkipObjective()
        {
            if (m_RunState != ModuleRunState.Active || m_Current < 0)
                return;
            DisarmCurrent();
            m_Status[m_Current] = ObjectiveStatus.Skipped;
            Advance();
        }

        /// <summary>Skips the rest of the module and records it as skipped (a completed record is kept).</summary>
        public void SkipModule()
        {
            if (definition == null)
                return;
            DisarmCurrent();
            for (var index = 0; index < m_Status.Length; index++)
            {
                if (m_Status[index] == ObjectiveStatus.Pending || m_Status[index] == ObjectiveStatus.Current)
                    m_Status[index] = ObjectiveStatus.Skipped;
            }
            m_RunState = ModuleRunState.Finished;
            m_Current = -1;
            m_FullyCompleted = false;
            HideHighlight();
            TrainingProgressService.Set(definition.moduleId, TrainingModuleState.Skipped);
            Changed?.Invoke();
        }

        /// <summary>Puts the room's objects back and, when a run is active, starts the module again.</summary>
        public void ResetModule()
        {
            TrainingUtil.ResetAllIn(resetRoot);
            onReset.Invoke();
            TrainingAudio.Play(TrainingSound.Reset, SoundPosition);
            if (m_RunState == ModuleRunState.Active)
                StartModule(false);
            else
                Changed?.Invoke();
        }

        /// <summary>The player asked for help: show the hint and the highlight now.</summary>
        public void ShowHelpNow()
        {
            if (m_RunState != ModuleRunState.Active)
                return;
            SetHintLevel(2);
        }

        /// <summary>Advances the guidance timer. Time only counts while the player is in the module's room.</summary>
        public void Tick(float deltaTime)
        {
            if (m_RunState != ModuleRunState.Active || m_HintLevel >= 2 || deltaTime <= 0f)
                return;
            if (TrainingPlayer.HasPlayer && roomZone.size.sqrMagnitude > 0.01f && !roomZone.ContainsXZ(TrainingPlayer.HeadPosition, 0.5f))
                return;
            m_StepTime += deltaTime;
            if (m_StepTime >= highlightDelay)
                SetHintLevel(2);
            else if (m_StepTime >= hintDelay && m_HintLevel < 1)
                SetHintLevel(1);
        }

        void SetHintLevel(int level)
        {
            if (level == m_HintLevel)
                return;
            m_HintLevel = level;
            if (level >= 2)
                ShowHighlight();
            Changed?.Invoke();
        }

        void Advance()
        {
            HideHighlight();
            m_HintLevel = 0;
            m_StepTime = 0f;

            for (var index = m_Current + 1; index < definition.objectives.Length; index++)
            {
                // Already done in an earlier, resumed run.
                if (m_Status[index] == ObjectiveStatus.Done)
                    continue;
                var watcher = FindWatcher(definition.objectives[index].id);
                if (watcher == null || !watcher.IsAvailable)
                {
                    // A missing optional dependency never blocks the module.
                    m_Status[index] = ObjectiveStatus.Unavailable;
                    continue;
                }
                m_Current = index;
                m_Status[index] = ObjectiveStatus.Current;
                m_Armed = watcher;
                watcher.Satisfied += OnSatisfied;
                watcher.Arm();
                Changed?.Invoke();
                return;
            }

            Finish();
        }

        void OnSatisfied(TrainingObjective watcher)
        {
            if (watcher != m_Armed || m_RunState != ModuleRunState.Active)
                return;
            watcher.Satisfied -= OnSatisfied;
            m_Armed = null;
            m_Status[m_Current] = ObjectiveStatus.Done;
            SaveFinishedSteps();
            TrainingAudio.Play(TrainingSound.ObjectiveComplete, SoundPosition);
            Advance();
        }

        void Finish()
        {
            m_RunState = ModuleRunState.Finished;
            m_Current = -1;
            var done = 0;
            var skipped = 0;
            for (var index = 0; index < m_Status.Length; index++)
            {
                if (m_Status[index] == ObjectiveStatus.Done) done++;
                else if (m_Status[index] == ObjectiveStatus.Skipped) skipped++;
            }

            // Completed only when the player really did every available step.
            m_FullyCompleted = done > 0 && skipped == 0;
            TrainingProgressService.ClearFinishedSteps(definition.moduleId);
            TrainingProgressService.Set(definition.moduleId, m_FullyCompleted ? TrainingModuleState.Completed : TrainingModuleState.Skipped);
            if (m_FullyCompleted)
                TrainingAudio.Play(TrainingSound.ModuleComplete, SoundPosition);
            Changed?.Invoke();
            if (m_FullyCompleted)
                Completed?.Invoke(this);
        }

        void SaveFinishedSteps()
        {
            var ids = new System.Collections.Generic.List<string>();
            for (var index = 0; index < m_Status.Length; index++)
            {
                if (m_Status[index] == ObjectiveStatus.Done)
                    ids.Add(definition.objectives[index].id);
            }
            TrainingProgressService.SetFinishedSteps(definition.moduleId, ids);
        }

        void DisarmCurrent()
        {
            if (m_Armed == null)
                return;
            m_Armed.Satisfied -= OnSatisfied;
            m_Armed.Disarm();
            m_Armed = null;
        }

        TrainingObjective FindWatcher(string objectiveId)
        {
            for (var index = 0; index < objectives.Length; index++)
            {
                if (objectives[index] != null && objectives[index].objectiveId == objectiveId)
                    return objectives[index];
            }
            return null;
        }

        void ShowHighlight()
        {
            if (highlighter == null || m_Armed == null)
                return;
            if (m_Armed.TryGetHighlight(out var target, out var position))
                highlighter.Show(target, position);
        }

        void HideHighlight()
        {
            if (highlighter != null)
                highlighter.Hide(this);
        }

        Vector3 SoundPosition => soundOrigin != null ? soundOrigin.position : TrainingPlayer.HasPlayer ? TrainingPlayer.HeadPosition : transform.position;
    }
}
