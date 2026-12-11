using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using HouseOfGhosts.Training.EditorTools;

namespace HouseOfGhosts.Training.Tests
{
    /// <summary>
    /// Checks on the built scene and its data, in edit mode. Behaviour in play mode is checked by
    /// Tools / House of Ghosts / Run Training Facility Play Check (TrainingFacilityPlayCheck).
    /// </summary>
    public sealed class TrainingSceneTests
    {
        [Test]
        public void Scene_PassesTheValidator()
        {
            var report = TrainingFacilityValidator.Validate();
            Assert.IsTrue(report.Ok, report.ToString());
        }

        [Test]
        public void Scene_IsInLeosSceneFolder_AndDataAssetsExist()
        {
            Assert.IsTrue(File.Exists(TrainingFacilityBuilder.ScenePath));
            StringAssert.StartsWith("Assets/HouseOfGhosts/Scenes/LeoScenes/", TrainingFacilityBuilder.ScenePath);
            StringAssert.StartsWith("Assets/HouseOfGhosts/Leo/", Kit.AssetRoot);
            var modules = AssetDatabase.FindAssets("t:TrainingModuleDefinition", new[] { Kit.AssetRoot });
            var challenges = AssetDatabase.FindAssets("t:RangeChallengeDefinition", new[] { Kit.AssetRoot });
            Assert.AreEqual(7, modules.Length);
            Assert.AreEqual(6, challenges.Length);
        }

        [Test]
        public void Scene_EveryModuleTextNamesRealSteps()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:TrainingModuleDefinition", new[] { Kit.AssetRoot }))
            {
                var module = AssetDatabase.LoadAssetAtPath<TrainingModuleDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotEmpty(module.displayName);
                Assert.Greater(module.objectives.Length, 0, module.moduleId);
                var ids = new HashSet<string>();
                foreach (var step in module.objectives)
                {
                    Assert.IsTrue(ids.Add(step.id), $"{module.moduleId}: step id '{step.id}' is used twice");
                    Assert.IsNotEmpty(step.title, $"{module.moduleId}/{step.id}");
                    Assert.IsNotEmpty(step.instruction, $"{module.moduleId}/{step.id}");
                    Assert.IsNotEmpty(step.hint, $"{module.moduleId}/{step.id} needs a hint for players who get stuck");
                }
            }
        }

        [Test]
        public void Ownership_NothingOutsideLeosFoldersIsChanged()
        {
            var root = Path.GetDirectoryName(Application.dataPath);
            if (!Directory.Exists(Path.Combine(root, ".git")))
                Assert.Ignore("Not a git checkout, so there is nothing to compare against.");

            string output;
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo("git", "status --porcelain --untracked-files=all")
                {
                    WorkingDirectory = root,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (var process = System.Diagnostics.Process.Start(info))
                {
                    output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                }
            }
            catch (System.Exception exception)
            {
                Assert.Ignore("git could not be started: " + exception.Message);
                return;
            }

            // Files the Unity editor rewrites by itself when a project is opened. Not part of the Training Facility.
            string[] editorOwned =
            {
                "Assets/XR/Settings/OpenXRPackageSettings.asset",
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset",
            };
            var foreign = new List<string>();
            foreach (var line in output.Split('\n'))
            {
                if (line.Length < 4)
                    continue;
                var path = line.Substring(3).Trim().Trim('"');
                if (path.StartsWith("Assets/HouseOfGhosts/Leo/") || path.StartsWith("Assets/HouseOfGhosts/Leo.meta") || path.StartsWith("Assets/HouseOfGhosts/Scenes/LeoScenes"))
                    continue;
                if (System.Array.IndexOf(editorOwned, path) >= 0)
                {
                    Debug.LogWarning("[TrainingFacility] Changed by the Unity editor itself, review before committing: " + path);
                    continue;
                }
                foreign.Add(line);
            }
            Assert.IsEmpty(foreign, "Changed files outside Leo's folders:\n" + string.Join("\n", foreign));
        }
    }
}
