using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;

namespace HouseOfGhosts.Training.EditorTools
{
    /// <summary>
    /// Tools / House of Ghosts / Validate Training Facility. Checks the built scene for the things that break silently:
    /// duplicates, missing references, missing scripts, modules without watchers. Read-only.
    /// </summary>
    public static class TrainingFacilityValidator
    {
        public sealed class Report
        {
            public readonly List<string> problems = new List<string>();
            public readonly List<string> facts = new List<string>();
            public bool Ok => problems.Count == 0;

            public override string ToString()
            {
                var text = new StringBuilder();
                text.AppendLine(Ok ? "Training Facility validation: OK" : $"Training Facility validation: {problems.Count} problem(s)");
                foreach (var problem in problems) text.AppendLine("  PROBLEM  " + problem);
                foreach (var fact in facts) text.AppendLine("  " + fact);
                return text.ToString();
            }
        }

        [MenuItem("Tools/House of Ghosts/Validate Training Facility", priority = 42)]
        public static void ValidateFromMenu()
        {
            if (SceneManager.GetActiveScene().path != TrainingFacilityBuilder.ScenePath && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            ValidateCommand();
        }

        [TrainingBridgeCommand("validate")]
        public static void ValidateCommand()
        {
            var report = Validate();
            if (report.Ok) Debug.Log("[TrainingFacility] " + report);
            else Debug.LogWarning("[TrainingFacility] " + report);
        }

        public static Report Validate()
        {
            var report = new Report();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != TrainingFacilityBuilder.ScenePath)
            {
                if (!System.IO.File.Exists(TrainingFacilityBuilder.ScenePath))
                {
                    report.problems.Add("The scene has not been built yet: " + TrainingFacilityBuilder.ScenePath);
                    return report;
                }
                scene = EditorSceneManager.OpenScene(TrainingFacilityBuilder.ScenePath, OpenSceneMode.Single);
            }

            var generatedRoots = 0;
            GameObject generated = null;
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                if (rootObject.name == TrainingFacilityBuilder.RootName)
                {
                    generatedRoots++;
                    generated = rootObject;
                }
            }
            Expect(report, generatedRoots == 1, $"Expected exactly one '{TrainingFacilityBuilder.RootName}' root, found {generatedRoots}.");

            ExpectCount<EventSystem>(report, 1, "EventSystem");
            ExpectCount<XROrigin>(report, 1, "XR Origin");
            ExpectCount<HolyPistolController>(report, 1, "Holy Pistol");
            ExpectCount<FlashlightController>(report, 1, "flashlight");
            ExpectCount<TrainingFacilityManager>(report, 1, "TrainingFacilityManager");
            ExpectCount<RangeController>(report, 1, "RangeController");
            ExpectCount<GhostLabController>(report, 1, "GhostLabController");
            ExpectCount<InvestigationSimulationController>(report, 1, "InvestigationSimulationController");
            ExpectCount<HolyPistolShotRelay>(report, 1, "HolyPistolShotRelay");
            ExpectCount<TrainingAudio>(report, 1, "TrainingAudio");
            ExpectCount<FlashlightCaptureDetector>(report, 1, "FlashlightCaptureDetector");

            // Modules: every data step needs a watcher in the scene.
            var modules = Object.FindObjectsByType<TutorialModuleController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Expect(report, modules.Length == TrainingProgressService.ModuleIds.Length, $"Expected {TrainingProgressService.ModuleIds.Length} tutorial modules, found {modules.Length}.");
            var seen = new HashSet<string>();
            foreach (var module in modules)
            {
                if (module.definition == null)
                {
                    report.problems.Add($"Module '{module.name}' has no definition asset.");
                    continue;
                }
                Expect(report, seen.Add(module.definition.moduleId), $"Module id '{module.definition.moduleId}' is used twice.");
                Expect(report, System.Array.IndexOf(TrainingProgressService.ModuleIds, module.definition.moduleId) >= 0, $"Module id '{module.definition.moduleId}' is not a known module.");
                foreach (var step in module.definition.objectives)
                {
                    var found = false;
                    foreach (var objective in module.objectives)
                        found |= objective != null && objective.objectiveId == step.id;
                    Expect(report, found, $"Module '{module.definition.moduleId}': step '{step.id}' has no objective in the scene.");
                    Expect(report, !string.IsNullOrWhiteSpace(step.instruction), $"Module '{module.definition.moduleId}': step '{step.id}' has no instruction text.");
                }
                foreach (var objective in module.objectives)
                    Expect(report, objective != null && objective.IsAvailable, $"Module '{module.definition.moduleId}': objective '{(objective != null ? objective.objectiveId : "null")}' is missing the scene objects it watches (it would be skipped at runtime).");
            }

            // Range.
            var range = Object.FindFirstObjectByType<RangeController>(FindObjectsInactive.Include);
            if (range != null)
            {
                var kinds = new HashSet<TrainingTargetKind>();
                var ids = new HashSet<string>();
                foreach (var target in range.targets)
                {
                    if (target == null) { report.problems.Add("Range has an empty target slot."); continue; }
                    kinds.Add(target.kind);
                    Expect(report, ids.Add(target.targetId), $"Range target id '{target.targetId}' is used twice.");
                    Expect(report, target.hitCollider != null && !target.hitCollider.isTrigger, $"Range target '{target.targetId}' needs a solid hit collider.");
                }
                Expect(report, kinds.Contains(TrainingTargetKind.Stationary) && kinds.Contains(TrainingTargetKind.Moving) && kinds.Contains(TrainingTargetKind.Reactive) && kinds.Contains(TrainingTargetKind.Paranormal),
                    "Range needs stationary, moving, reactive and paranormal targets.");
                Expect(report, range.challenges.Length >= 6, $"Range needs 6 challenge definitions, found {range.challenges.Length}.");
                for (var index = 0; index < range.challenges.Length; index++)
                    Expect(report, range.challenges[index] != null, $"Range challenge slot {index} is empty.");
                Expect(report, range.challenges.Length > 0 && range.challenges[0] != null && range.challenges[0].mode == RangeMode.FreePractice, "Range challenge 0 must be free practice.");
                Expect(report, range.relay != null && range.effects != null && range.stationaryRack != null, "Range controller is missing its relay, effects or rack.");
                report.facts.Add($"Range: {range.targets.Length} targets of {kinds.Count} kinds, {range.challenges.Length} challenge definitions.");
            }

            var lab = Object.FindFirstObjectByType<GhostLabController>(FindObjectsInactive.Include);
            if (lab != null)
                Expect(report, lab.IsSupported && lab.ghostHome != null && lab.roomLights.Length > 0, "Ghost lab is missing its ghost, motor, home point or lights.");
            var simulation = Object.FindFirstObjectByType<InvestigationSimulationController>(FindObjectsInactive.Include);
            if (simulation != null)
                Expect(report, simulation.IsSupported && simulation.ghostSpawns.Length == simulation.spawnRooms.Length, "Investigation is missing its ghost or its spawn rooms.");

            foreach (var station in Object.FindObjectsByType<TrainingEquipmentStation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Expect(report, station.item != null || (station.pickupPrefab != null && station.spawnPoints.Length > 0), $"Equipment station '{station.equipmentName}' has nothing to hand out.");

            foreach (var panel in Object.FindObjectsByType<TrainingActionPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var action in panel.actions)
                {
                    var count = action.onClick.GetPersistentEventCount();
                    Expect(report, count > 0, $"Panel '{panel.title}': button '{action.label}' does nothing.");
                    for (var index = 0; index < count; index++)
                        Expect(report, action.onClick.GetPersistentTarget(index) != null, $"Panel '{panel.title}': button '{action.label}' points at a missing object.");
                }
            }

            if (generated != null)
            {
                var missing = 0;
                var transforms = generated.GetComponentsInChildren<Transform>(true);
                foreach (var transform in transforms)
                    missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject);
                Expect(report, missing == 0, $"{missing} missing script(s) under the generated root.");
                var lights = generated.GetComponentsInChildren<Light>(true);
                var realtime = 0;
                foreach (var light in lights)
                    realtime += light.lightmapBakeType == LightmapBakeType.Realtime ? 1 : 0;
                report.facts.Add($"Generated objects: {transforms.Length}. Lights: {lights.Length} ({realtime} real-time, {lights.Length - realtime} baked). Renderers: {generated.GetComponentsInChildren<Renderer>(true).Length}.");
                report.facts.Add($"Lightmaps in scene: {LightmapSettings.lightmaps.Length}.");
            }
            return report;
        }

        static void Expect(Report report, bool condition, string problem)
        {
            if (!condition)
                report.problems.Add(problem);
        }

        static void ExpectCount<T>(Report report, int expected, string label) where T : Object
        {
            var count = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Expect(report, count == expected, $"Expected {expected} {label}, found {count}.");
        }
    }
}
