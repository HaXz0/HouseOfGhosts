using System;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>One step of a module. The matching <see cref="TrainingObjective"/> in the scene decides when it is done.</summary>
    [Serializable]
    public sealed class TrainingObjectiveDefinition
    {
        [Tooltip("Must match the Objective Id of a Training Objective component in the scene.")]
        public string id;
        [Tooltip("Short line for the objective list, e.g. 'Turn the flashlight on'.")]
        public string title;
        [TextArea(1, 3)] public string instruction;
        [Tooltip("Shown only when the player has not managed the step after a while.")]
        [TextArea(1, 3)] public string hint;
        [Tooltip("The real controller input for this step, e.g. 'Trigger while holding'. Leave empty when no button is involved.")]
        public string inputHint;
    }

    /// <summary>
    /// A tutorial module as data: texts, objectives in order, prerequisites and feedback.
    /// Completion is never decided here; the scene's <see cref="TrainingObjective"/> components report real gameplay results.
    /// </summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Training/Module", fileName = "TrainingModule")]
    public sealed class TrainingModuleDefinition : ScriptableObject
    {
        [Tooltip("One of the ids in TrainingProgressService.ModuleIds.")]
        public string moduleId = "module";
        public string displayName = "Module";
        [TextArea(2, 4)] public string description;
        [Tooltip("Recommended earlier modules. Only a recommendation: nothing is locked.")]
        public string[] prerequisites = Array.Empty<string>();
        public TrainingObjectiveDefinition[] objectives = Array.Empty<TrainingObjectiveDefinition>();
        [TextArea(1, 3)] public string completionMessage = "Module complete.";

        public int IndexOf(string objectiveId)
        {
            for (var index = 0; index < objectives.Length; index++)
            {
                if (objectives[index] != null && objectives[index].id == objectiveId)
                    return index;
            }
            return -1;
        }
    }
}
