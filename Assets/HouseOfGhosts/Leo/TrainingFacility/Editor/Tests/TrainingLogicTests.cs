using NUnit.Framework;
using UnityEngine;

namespace HouseOfGhosts.Training.Tests
{
    /// <summary>Pure logic: scoring, grades, records and the training record. No scene needed.</summary>
    public sealed class TrainingLogicTests
    {
        [SetUp]
        public void SetUp()
        {
            TrainingPrefs.Scope = "UnitTest.";
        }

        [TearDown]
        public void TearDown()
        {
            TrainingPrefs.ClearScope();
            PlayerPrefs.Save();
        }

        [Test]
        public void Prefs_AlwaysUseTheTrainingNamespace()
        {
            StringAssert.StartsWith("HoG.Training.", TrainingPrefs.Key("Anything"));
            TrainingPrefs.SetInt("Probe", 7);
            Assert.IsTrue(PlayerPrefs.HasKey("HoG.Training.UnitTest.Probe"));
            Assert.IsFalse(PlayerPrefs.HasKey("Probe"));
        }

        [Test]
        public void Session_NoShots_HasNoAccuracy()
        {
            var session = new RangeSession();
            Assert.IsFalse(session.HasAccuracy);
            Assert.AreEqual(0f, session.Accuracy);
            Assert.AreEqual(0, session.Score);
        }

        [Test]
        public void Session_CountsEveryShotOnce()
        {
            var session = new RangeSession();
            Assert.IsTrue(session.RegisterShot(1, false));
            Assert.IsFalse(session.RegisterShot(1, false), "the same shot must not count twice");
            Assert.AreEqual(1, session.Shots);
            Assert.AreEqual(0, session.Hits);
            Assert.AreEqual(0f, session.Accuracy);
        }

        [Test]
        public void Session_HitScoresOnce_EvenWhenReportedTwice()
        {
            var session = new RangeSession();
            Assert.AreEqual(100, session.RegisterHit(5, 100, 1));
            Assert.AreEqual(0, session.RegisterHit(5, 100, 1));
            session.RegisterShot(5, true);
            Assert.AreEqual(100, session.Score);
            Assert.AreEqual(1, session.Shots);
            Assert.AreEqual(1, session.Hits);
            Assert.AreEqual(1f, session.Accuracy);
        }

        [Test]
        public void Session_AccuracyIsHitsOverShots()
        {
            var session = new RangeSession();
            session.RegisterShot(1, true); session.RegisterHit(1, 100, 1);
            session.RegisterShot(2, false);
            session.RegisterShot(3, false);
            session.RegisterShot(4, true); session.RegisterHit(4, 100, 1);
            Assert.AreEqual(4, session.Shots);
            Assert.AreEqual(2, session.Hits);
            Assert.AreEqual(0.5f, session.Accuracy, 0.0001f);
        }

        [Test]
        public void Session_ZoneAndStreakAndMultiplier()
        {
            var session = new RangeSession();
            Assert.AreEqual(300, session.RegisterHit(1, 100, 3), "bullseye is worth three times the base");
            Assert.AreEqual(1, session.Bullseyes);
            Assert.AreEqual(210, session.RegisterHit(2, 100, 2), "second hit in a row adds a 10 point streak bonus");
            session.RegisterShot(3, false);
            Assert.AreEqual(0, session.Streak, "a miss ends the streak");
            Assert.AreEqual(2, session.BestStreak);
            session.Multiplier = 1.5f;
            Assert.AreEqual(150, session.RegisterHit(4, 100, 1));
            Assert.AreEqual(660, session.Score);
        }

        [Test]
        public void Session_StreakBonusIsCapped()
        {
            var session = new RangeSession();
            var last = 0;
            for (var shot = 0; shot < 30; shot++)
                last = session.RegisterHit(shot, 100, 1);
            Assert.AreEqual(100 + RangeSession.MaxStreakBonus, last);
        }

        [Test]
        public void Session_ExpiredTargetEndsStreak_AndResetClearsEverything()
        {
            var session = new RangeSession();
            session.RegisterHit(1, 100, 1);
            session.RegisterTargetActivated(3);
            session.RegisterTargetExpired();
            Assert.AreEqual(0, session.Streak);
            Assert.AreEqual(1, session.TargetsExpired);
            session.Reset();
            Assert.AreEqual(0, session.Score + session.Shots + session.Hits + session.TargetsActivated + session.TargetsExpired + session.BestStreak);
            Assert.AreEqual(1f, session.Multiplier);
        }

        [Test]
        public void Grades_FollowThresholds()
        {
            var grades = new RangeGradeThresholds(2000, 1500, 1000, 500);
            Assert.AreEqual(RangeGrade.D, grades.GradeFor(499));
            Assert.AreEqual(RangeGrade.C, grades.GradeFor(500));
            Assert.AreEqual(RangeGrade.B, grades.GradeFor(1000));
            Assert.AreEqual(RangeGrade.A, grades.GradeFor(1999));
            Assert.AreEqual(RangeGrade.S, grades.GradeFor(2000));
            Assert.AreEqual(RangeGrade.S, grades.GradeFor(1000, 0.5f), "shorter runs scale the thresholds");
        }

        [Test]
        public void Records_KeepOnlyTheBest_PerDifficultyAndAssist()
        {
            Assert.AreEqual(0, RangeRecords.GetBest("unit", 1, false));
            Assert.IsFalse(RangeRecords.Submit("unit", 1, false, 0), "a zero score is never a record");
            Assert.IsTrue(RangeRecords.Submit("unit", 1, false, 800));
            Assert.IsFalse(RangeRecords.Submit("unit", 1, false, 700));
            Assert.IsFalse(RangeRecords.Submit("unit", 1, false, 800));
            Assert.IsTrue(RangeRecords.Submit("unit", 1, false, 900));
            Assert.AreEqual(900, RangeRecords.GetBest("unit", 1, false));
            Assert.AreEqual(0, RangeRecords.GetBest("unit", 2, false), "another difficulty has its own record");
            Assert.AreEqual(0, RangeRecords.GetBest("unit", 1, true), "assisted runs have their own record");
            RangeRecords.Clear("unit");
            Assert.AreEqual(0, RangeRecords.GetBest("unit", 1, false));
        }

        [Test]
        public void Progress_StartsEmpty_AndRecommendsTheFirstModule()
        {
            Assert.AreEqual(7, TrainingProgressService.ModuleIds.Length);
            foreach (var id in TrainingProgressService.ModuleIds)
                Assert.AreEqual(TrainingModuleState.NotStarted, TrainingProgressService.Get(id));
            Assert.AreEqual(TrainingProgressService.Orientation, TrainingProgressService.NextRecommended());
            Assert.IsFalse(TrainingProgressService.IsCertified);
        }

        [Test]
        public void Progress_CompletedIsNeverDowngraded()
        {
            TrainingProgressService.Set(TrainingProgressService.Movement, TrainingModuleState.Completed);
            TrainingProgressService.Set(TrainingProgressService.Movement, TrainingModuleState.InProgress);
            TrainingProgressService.Set(TrainingProgressService.Movement, TrainingModuleState.Skipped);
            Assert.AreEqual(TrainingModuleState.Completed, TrainingProgressService.Get(TrainingProgressService.Movement));
        }

        [Test]
        public void Progress_SkippedModulesDoNotCertify()
        {
            var certified = 0;
            System.Action onCertified = () => certified++;
            TrainingProgressService.Certified += onCertified;
            try
            {
                for (var index = 0; index < TrainingProgressService.ModuleIds.Length - 1; index++)
                    TrainingProgressService.Set(TrainingProgressService.ModuleIds[index], TrainingModuleState.Completed);
                TrainingProgressService.Set(TrainingProgressService.Investigation, TrainingModuleState.Skipped);
                Assert.IsFalse(TrainingProgressService.IsCertified);
                Assert.IsNull(TrainingProgressService.NextRecommended(), "a skipped module is not pushed on the player again");
                Assert.AreEqual(0, certified);
                TrainingProgressService.Set(TrainingProgressService.Investigation, TrainingModuleState.Completed);
                Assert.IsTrue(TrainingProgressService.IsCertified);
                Assert.AreEqual(1, certified);
            }
            finally
            {
                TrainingProgressService.Certified -= onCertified;
            }
        }

        [Test]
        public void Progress_ResetClearsRecord_ButKeepsRangeBests()
        {
            TrainingProgressService.Set(TrainingProgressService.Range, TrainingModuleState.Completed);
            RangeRecords.Submit("unit", 0, false, 1234);
            TrainingProgressService.ResetAll();
            Assert.AreEqual(TrainingModuleState.NotStarted, TrainingProgressService.Get(TrainingProgressService.Range));
            Assert.AreEqual(1234, RangeRecords.GetBest("unit", 0, false));
        }

        [Test]
        public void Zone_ContainsPointsInsideOnly()
        {
            var zone = new TrainingZone(new Vector3(0f, 1f, 0f), new Vector3(4f, 2f, 6f));
            Assert.IsTrue(zone.Contains(new Vector3(1.9f, 1f, -2.9f)));
            Assert.IsFalse(zone.Contains(new Vector3(2.1f, 1f, 0f)));
            Assert.IsFalse(zone.Contains(new Vector3(0f, 2.5f, 0f)));
            Assert.IsTrue(zone.ContainsXZ(new Vector3(0f, 9f, 0f)), "the floor check ignores height");
            Assert.IsTrue(zone.ContainsXZ(new Vector3(2.3f, 0f, 0f), 0.5f));
        }

        [Test]
        public void Target_IgnoresShotsWhileDown_AndTheSameShotTwice()
        {
            var gameObject = new GameObject("Test Target");
            try
            {
                var target = gameObject.AddComponent<TrainingTarget>();
                target.hitCollider = gameObject.AddComponent<BoxCollider>();
                var hits = 0;
                target.Hit += (t, hit) => hits++;
                Assert.IsFalse(target.ReceiveShot(1, Vector3.zero, Vector3.back, 0f), "a folded target cannot be hit");
                target.Activate();
                Assert.IsTrue(target.ReceiveShot(2, Vector3.zero, Vector3.back, 0f));
                Assert.IsFalse(target.ReceiveShot(2, Vector3.zero, Vector3.back, 0f));
                Assert.AreEqual(1, hits);
                Assert.AreEqual(1, target.HitCount);
                target.ResetTarget();
                Assert.IsTrue(target.IsDown);
                Assert.AreEqual(0, target.HitCount);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Target_SpectralNeedsTheBeamFirst()
        {
            var gameObject = new GameObject("Test Spectral Target");
            try
            {
                var target = gameObject.AddComponent<TrainingTarget>();
                target.requiresExposure = true;
                var hits = 0;
                var blocked = 0;
                target.Hit += (t, hit) => hits++;
                target.Blocked += t => blocked++;
                target.Activate();
                Assert.IsFalse(target.ReceiveShot(1, Vector3.zero, Vector3.back, 0f));
                Assert.AreEqual(1, blocked);
                target.ReportExposed();
                Assert.IsTrue(target.ReceiveShot(2, Vector3.zero, Vector3.back, 0f));
                Assert.AreEqual(1, hits);
                target.Tick(5f);
                Assert.IsFalse(target.IsExposed, "exposure fades when the beam leaves");
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Target_ScoringZonesFollowTheRings()
        {
            var gameObject = new GameObject("Test Ring Target");
            try
            {
                var target = gameObject.AddComponent<TrainingTarget>();
                target.ringRadius = 0.2f;
                Assert.AreEqual(3, target.ZoneFor(new Vector3(0.02f, 0f, 0f)));
                Assert.AreEqual(2, target.ZoneFor(new Vector3(0.1f, 0f, 0f)));
                Assert.AreEqual(1, target.ZoneFor(new Vector3(0.19f, 0f, 0f)));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Module_SkippingAStep_IsNotRecordedAsCompleted()
        {
            var gameObject = new GameObject("Test Module");
            var definition = ScriptableObject.CreateInstance<TrainingModuleDefinition>();
            try
            {
                definition.moduleId = TrainingProgressService.Interaction;
                definition.objectives = new[]
                {
                    new TrainingObjectiveDefinition { id = "one", title = "One", instruction = "First" },
                    new TrainingObjectiveDefinition { id = "two", title = "Two", instruction = "Second" },
                    new TrainingObjectiveDefinition { id = "missing", title = "Missing", instruction = "No watcher" },
                };
                var module = gameObject.AddComponent<TutorialModuleController>();
                module.definition = definition;
                module.objectives = new[] { Watcher(gameObject, "one"), Watcher(gameObject, "two") };

                Assert.IsTrue(module.StartModule());
                Assert.AreEqual(TrainingModuleState.InProgress, TrainingProgressService.Get(definition.moduleId));
                Assert.AreEqual(0, module.CurrentIndex);
                module.SkipObjective();
                Assert.AreEqual(1, module.CurrentIndex);
                module.SkipObjective();
                Assert.AreEqual(TutorialModuleController.ModuleRunState.Finished, module.RunState);
                Assert.AreEqual(ObjectiveStatus.Skipped, module.StatusOf(0));
                Assert.AreEqual(ObjectiveStatus.Unavailable, module.StatusOf(2), "a step without scene objects never blocks the module");
                Assert.IsFalse(module.LastRunFullyCompleted);
                Assert.AreEqual(TrainingModuleState.Skipped, TrainingProgressService.Get(definition.moduleId));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void Module_CompletesOnlyThroughRealEvents_AndHintsEscalate()
        {
            var gameObject = new GameObject("Test Module");
            var stationObject = new GameObject("Test Station");
            var definition = ScriptableObject.CreateInstance<TrainingModuleDefinition>();
            try
            {
                definition.moduleId = TrainingProgressService.Equipment;
                definition.objectives = new[] { new TrainingObjectiveDefinition { id = "recall", title = "Recall", instruction = "Press recall" } };
                var module = gameObject.AddComponent<TutorialModuleController>();
                module.definition = definition;
                var watcher = Watcher(gameObject, "recall");
                watcher.kind = TrainingObjective.Kind.EquipmentRecalled;
                module.objectives = new[] { watcher };
                module.hintDelay = 10f;
                module.highlightDelay = 20f;
                var completed = 0;
                module.Completed += m => completed++;

                module.StartModule();
                module.Tick(11f);
                Assert.AreEqual(1, module.HintLevel, "the hint appears after the hint delay");
                module.Tick(10f);
                Assert.AreEqual(2, module.HintLevel, "the highlight follows later");
                Assert.AreEqual(TutorialModuleController.ModuleRunState.Active, module.RunState, "waiting never completes a step");

                stationObject.AddComponent<TrainingEquipmentStation>().Recall();
                Assert.AreEqual(TutorialModuleController.ModuleRunState.Finished, module.RunState);
                Assert.IsTrue(module.LastRunFullyCompleted);
                Assert.AreEqual(1, completed);
                Assert.AreEqual(TrainingModuleState.Completed, TrainingProgressService.Get(definition.moduleId));

                module.StartModule();
                module.SkipModule();
                Assert.AreEqual(TrainingModuleState.Completed, TrainingProgressService.Get(definition.moduleId), "repeating and skipping keeps the earned record");
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(stationObject);
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void Turn_CoverageNeedsARealSweep_AndIgnoresJumps()
        {
            float unwrapped = 0f, min = 0f, max = 0f, previous = 0f;
            // Looking left and right in a small arc for a long time: the old summed angle passed 300 degrees here.
            for (var frame = 0; frame < 400; frame++)
            {
                var yaw = Mathf.Sin(frame * 0.2f) * 30f;
                TrainingObjective.AddTurnSample(ref unwrapped, ref min, ref max, previous, yaw);
                previous = yaw;
            }
            Assert.Less(max - min, 61f, "wiggling never adds up to a full turn");

            unwrapped = min = max = 0f;
            previous = 170f;
            // A sweep across the 180/-180 wrap counts as one continuous turn.
            for (var yaw = 170f; yaw < 170f + 350f; yaw += 10f)
            {
                var wrapped = Mathf.DeltaAngle(0f, yaw);
                Assert.IsTrue(TrainingObjective.AddTurnSample(ref unwrapped, ref min, ref max, previous, wrapped));
                previous = wrapped;
            }
            Assert.GreaterOrEqual(max - min, 330f, "a full sweep across the wrap reaches the threshold");

            unwrapped = min = max = 0f;
            Assert.IsFalse(TrainingObjective.AddTurnSample(ref unwrapped, ref min, ref max, 0f, 170f), "a tracking jump or recenter is ignored");
            Assert.AreEqual(0f, max - min);
            Assert.IsTrue(TrainingObjective.AddTurnSample(ref unwrapped, ref min, ref max, 0f, -45f), "a 45 degree snap turn counts");
            Assert.AreEqual(45f, max - min, 0.01f);
        }

        [Test]
        public void Module_ResumesBySavedStepIds_AndIgnoresStaleIds()
        {
            var gameObject = new GameObject("Test Module");
            var stationObject = new GameObject("Test Station");
            var definition = ScriptableObject.CreateInstance<TrainingModuleDefinition>();
            try
            {
                definition.moduleId = TrainingProgressService.Equipment;
                definition.objectives = new[]
                {
                    new TrainingObjectiveDefinition { id = "first", title = "First", instruction = "Recall" },
                    new TrainingObjectiveDefinition { id = "second", title = "Second", instruction = "Pause" },
                };
                var module = gameObject.AddComponent<TutorialModuleController>();
                module.definition = definition;
                var first = Watcher(gameObject, "first");
                first.kind = TrainingObjective.Kind.EquipmentRecalled;
                module.objectives = new[] { first, Watcher(gameObject, "second") };
                var station = stationObject.AddComponent<TrainingEquipmentStation>();

                module.StartModule();
                station.Recall();
                Assert.AreEqual(1, module.CurrentIndex);
                CollectionAssert.AreEqual(new[] { "first" }, TrainingProgressService.GetFinishedSteps(definition.moduleId));

                // The player leaves the room (or the game) half-way; next time the module continues at step two.
                module.ClearRun();
                Assert.IsTrue(module.StartModule());
                Assert.IsTrue(module.Resumed);
                Assert.AreEqual(ObjectiveStatus.Done, module.StatusOf(0));
                Assert.AreEqual(1, module.CurrentIndex);

                // Restart from the room terminal: from the top, saved steps forgotten.
                module.StartModule(false);
                Assert.AreEqual(0, module.CurrentIndex);
                Assert.IsFalse(module.Resumed);
                Assert.IsEmpty(TrainingProgressService.GetFinishedSteps(definition.moduleId));

                // A saved id that no longer exists (renamed in a later build) is ignored: fresh start.
                module.ClearRun();
                TrainingProgressService.SetFinishedSteps(definition.moduleId, new[] { "renamed-step" });
                module.StartModule();
                Assert.IsFalse(module.Resumed);
                Assert.AreEqual(0, module.CurrentIndex);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(stationObject);
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void ResetTrainingRecord_ReturnsFinishedAndSkippedModulesToIdle()
        {
            var gameObject = new GameObject("Test Facility");
            var definition = ScriptableObject.CreateInstance<TrainingModuleDefinition>();
            try
            {
                definition.moduleId = TrainingProgressService.Movement;
                definition.objectives = new[] { new TrainingObjectiveDefinition { id = "one", title = "One", instruction = "One" } };
                var module = gameObject.AddComponent<TutorialModuleController>();
                module.definition = definition;
                module.objectives = new[] { Watcher(gameObject, "one") };
                var manager = gameObject.AddComponent<TrainingFacilityManager>();
                manager.modules = new[] { module };

                module.StartModule();
                module.SkipModule();
                Assert.AreEqual(TutorialModuleController.ModuleRunState.Finished, module.RunState);
                Assert.AreEqual(TrainingModuleState.Skipped, TrainingProgressService.Get(definition.moduleId));

                manager.ResetTrainingRecord();
                Assert.AreEqual(TutorialModuleController.ModuleRunState.Idle, module.RunState, "a skipped run no longer lingers after the reset");
                Assert.AreEqual(ObjectiveStatus.Pending, module.StatusOf(0));
                Assert.AreEqual(TrainingModuleState.NotStarted, TrainingProgressService.Get(definition.moduleId));
                Assert.IsFalse(module.objectives[0].IsArmed);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void PauseObjective_IsNotEarnedByAnAutomaticPause()
        {
            var gameObject = new GameObject("Test Module");
            var definition = ScriptableObject.CreateInstance<TrainingModuleDefinition>();
            try
            {
                definition.moduleId = TrainingProgressService.Orientation;
                definition.objectives = new[] { new TrainingObjectiveDefinition { id = "pause", title = "Pause", instruction = "Open the pause menu" } };
                var module = gameObject.AddComponent<TutorialModuleController>();
                module.definition = definition;
                module.objectives = new[] { Watcher(gameObject, "pause") };
                module.StartModule();

                // Headset taken off and put back on.
                HouseOfGhosts.Menu.GamePause.Pause(HouseOfGhosts.Menu.PauseSource.Automatic);
                HouseOfGhosts.Menu.GamePause.ForceResume();
                Assert.AreEqual(TutorialModuleController.ModuleRunState.Active, module.RunState);

                HouseOfGhosts.Menu.GamePause.Pause(HouseOfGhosts.Menu.PauseSource.Player);
                HouseOfGhosts.Menu.GamePause.ForceResume();
                Assert.AreEqual(TutorialModuleController.ModuleRunState.Finished, module.RunState);
                Assert.IsTrue(module.LastRunFullyCompleted);
            }
            finally
            {
                HouseOfGhosts.Menu.GamePause.ForceResume();
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(definition);
            }
        }

        static TrainingObjective Watcher(GameObject host, string id)
        {
            var watcher = host.AddComponent<TrainingObjective>();
            watcher.objectiveId = id;
            watcher.kind = TrainingObjective.Kind.PauseMenuUsed;
            return watcher;
        }
    }
}
