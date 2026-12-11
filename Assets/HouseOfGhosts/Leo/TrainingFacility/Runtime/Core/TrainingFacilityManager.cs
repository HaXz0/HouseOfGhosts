using System;
using HouseOfGhosts.Menu;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum TrainingMode
    {
        Guided = 0,
        FreePractice = 1,
    }

    /// <summary>
    /// The facility's coordinator: guided / free-practice mode, starting the module of the room the player walks into
    /// (guided mode only), facility-wide resets, the optional-effects switch and the way back to the main menu.
    /// It polls twice a second; it never searches the scene at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingFacilityManager : MonoBehaviour
    {
        public TutorialModuleController[] modules = Array.Empty<TutorialModuleController>();
        public RangeController range;
        public GhostLabController lab;
        public InvestigationSimulationController investigation;
        public TrainingEquipmentStation[] stations = Array.Empty<TrainingEquipmentStation>();
        [Tooltip("Roots whose ITrainingResettable children are reset by 'Reset all equipment'.")]
        public GameObject[] resetRoots = Array.Empty<GameObject>();
        public PhysicsTestReset[] legacyResets = Array.Empty<PhysicsTestReset>();

        public static TrainingFacilityManager Instance { get; private set; }
        public static event Action ModeChanged;
        public static event Action EffectsChanged;

        const string k_ModeKey = "Mode";
        const string k_EffectsKey = "OptionalEffects";

        public TrainingMode Mode => m_Mode;
        public string LastError { get; private set; }

        /// <summary>Developer controls are shown in the Editor and in development builds only.</summary>
        public static bool DeveloperTools => Application.isEditor || Debug.isDebugBuild;

        /// <summary>
        /// Optional horror effects (lamp dips, ghost energy sounds). Off when the player switched them off here or
        /// switched supernatural events off in the game's settings.
        /// </summary>
        public static bool OptionalEffects => TrainingPrefs.GetBool(k_EffectsKey, true) && MenuSettings.SupernaturalEvents;

        TrainingMode m_Mode;
        float m_NextPoll;

        void Awake()
        {
            Instance = this;
            TrainingPlayer.Forget();
            m_Mode = (TrainingMode)Mathf.Clamp(TrainingPrefs.GetInt(k_ModeKey, 0), 0, 1);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (Time.unscaledTime < m_NextPoll)
                return;
            m_NextPoll = Time.unscaledTime + 0.5f;
            if (m_Mode == TrainingMode.Guided)
                UpdateGuided();
        }

        /// <summary>Guided mode: the module of the room the player is in starts by itself, one module at a time.</summary>
        public void UpdateGuided()
        {
            if (!TrainingPlayer.HasPlayer)
                return;
            var head = TrainingPlayer.HeadPosition;
            for (var index = 0; index < modules.Length; index++)
            {
                var module = modules[index];
                if (module == null || !module.autoStartInGuidedMode || module.RunState != TutorialModuleController.ModuleRunState.Idle)
                    continue;
                var record = TrainingProgressService.Get(module.ModuleId);
                if (record == TrainingModuleState.Completed || record == TrainingModuleState.Skipped)
                    continue;
                if (!module.roomZone.ContainsXZ(head))
                    continue;

                for (var other = 0; other < modules.Length; other++)
                {
                    if (other != index && modules[other] != null)
                        modules[other].StopModule();
                }
                module.StartModule();
                return;
            }
        }

        /// <summary>Switches between guided training and free practice without reloading anything.</summary>
        public void SetMode(TrainingMode mode)
        {
            if (m_Mode == mode)
                return;
            m_Mode = mode;
            TrainingPrefs.SetInt(k_ModeKey, (int)mode);
            TrainingPrefs.Save();
            if (mode == TrainingMode.FreePractice)
            {
                for (var index = 0; index < modules.Length; index++)
                {
                    if (modules[index] != null)
                        modules[index].StopModule();
                }
            }
            ModeChanged?.Invoke();
        }

        public void SetGuided() => SetMode(TrainingMode.Guided);
        public void SetFreePractice() => SetMode(TrainingMode.FreePractice);

        public void SetOptionalEffects(bool enabled)
        {
            TrainingPrefs.SetBool(k_EffectsKey, enabled);
            TrainingPrefs.Save();
            EffectsChanged?.Invoke();
        }

        public void ToggleOptionalEffects() => SetOptionalEffects(!TrainingPrefs.GetBool(k_EffectsKey, true));

        public TutorialModuleController FindModule(string moduleId)
        {
            for (var index = 0; index < modules.Length; index++)
            {
                if (modules[index] != null && modules[index].ModuleId == moduleId)
                    return modules[index];
            }
            return null;
        }

        /// <summary>Returns every tool and prop of the facility to its place. Nothing is duplicated.</summary>
        public void ResetAllEquipment()
        {
            for (var index = 0; index < stations.Length; index++)
            {
                if (stations[index] != null)
                    stations[index].Recall();
            }
            for (var index = 0; index < resetRoots.Length; index++)
                TrainingUtil.ResetAllIn(resetRoots[index]);
            for (var index = 0; index < legacyResets.Length; index++)
            {
                if (legacyResets[index] != null)
                    legacyResets[index].ResetAll();
            }
        }

        /// <summary>Clears the training record (not the range personal bests) and stops running modules.</summary>
        public void ResetTrainingRecord()
        {
            for (var index = 0; index < modules.Length; index++)
            {
                if (modules[index] != null)
                    modules[index].StopModule();
            }
            TrainingProgressService.ResetAll();
        }

        public void ResetLaboratory()
        {
            if (lab != null)
                lab.EmergencyReset();
        }

        /// <summary>Stops every running exercise in the facility. Used before leaving and by the developer panel.</summary>
        public void StopEverything()
        {
            if (range != null && range.IsRunning)
                range.StopChallenge();
            if (lab != null)
                lab.EmergencyReset();
            if (investigation != null && investigation.IsRunning)
                investigation.ResetExercise();
        }

        /// <summary>Opens the game's own pause menu (settings live there). Does nothing when the scene has none.</summary>
        public void OpenSettings()
        {
            var pause = FindFirstObjectByType<PauseMenuController>(FindObjectsInactive.Include);
            if (pause != null)
                pause.Open();
            else
                LastError = "The pause menu is not available in this scene. Press the left controller's menu button in a registered scene.";
        }

        /// <summary>Leaves through the existing scene-transition service (fade, error handling).</summary>
        public void ReturnToMainMenu()
        {
            StopEverything();
            var catalog = SceneCatalog.Load();
            var scene = catalog != null && !string.IsNullOrEmpty(catalog.mainMenuScene) ? catalog.mainMenuScene : "MainMenu";
            var service = SceneTransitionService.Instance;
            if (service == null || !service.TryLoad(scene, null, message => LastError = message, "LEAVING"))
            {
                if (string.IsNullOrEmpty(LastError))
                    LastError = $"'{scene}' could not be loaded.";
                MenuFeedback.Sound(MenuSound.Error);
            }
        }
    }
}
