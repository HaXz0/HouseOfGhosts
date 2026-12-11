using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseOfGhosts.Training.EditorTools
{
    /// <summary>
    /// Tools / House of Ghosts / Run Training Facility Play Check.
    /// Enters play mode in the editor (no headset needed), drives the real scene through its public methods, fires the
    /// real Holy Pistol, and writes what passed and failed to Library/TrainingFacility/PlayCheck.txt.
    /// It uses its own PlayerPrefs scope, so the player's training record and personal bests are not touched.
    /// This is a scripted check on a desktop. It does not replace playing the level on a Quest.
    /// </summary>
    [InitializeOnLoad]
    public static class TrainingFacilityPlayCheck
    {
        const string k_RunFlag = "HoG.Training.PlayCheck.Running";
        const string k_DoneFlag = "HoG.Training.PlayCheck.Done";
        const string k_FailedCount = "HoG.Training.PlayCheck.Failed";
        const string k_Scope = "PlayCheck.";

        public static string ReportPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "TrainingFacility", "PlayCheck.txt");

        sealed class CheckFailed : Exception
        {
            public CheckFailed(string message) : base(message) { }
        }

        static readonly List<string> s_Lines = new List<string>();
        static readonly Stack<IEnumerator> s_Stack = new Stack<IEnumerator>();
        static bool s_Started;
        static int s_Failed;
        static int s_Passed;

        static TrainingFacilityPlayCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (SessionState.GetBool(k_RunFlag, false))
                EditorApplication.update += Update;
        }

        [MenuItem("Tools/House of Ghosts/Run Training Facility Play Check", priority = 43)]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TrainingFacility] Leave play mode before starting the play check.");
                return;
            }
            if (SceneManager.GetActiveScene().path != TrainingFacilityBuilder.ScenePath && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Run();
        }

        /// <summary>Batch entry point: -executeMethod ...TrainingFacilityPlayCheck.Run (without -quit).</summary>
        [TrainingBridgeCommand("play-check")]
        public static void Run()
        {
            if (!File.Exists(TrainingFacilityBuilder.ScenePath))
            {
                Debug.LogError("[TrainingFacility] Build the Training Facility scene first.");
                return;
            }
            if (SceneManager.GetActiveScene().path != TrainingFacilityBuilder.ScenePath)
                EditorSceneManager.OpenScene(TrainingFacilityBuilder.ScenePath, OpenSceneMode.Single);
            PlayerPrefs.SetString(TrainingPrefs.TestScopeKey, k_Scope);
            PlayerPrefs.Save();
            SessionState.SetBool(k_RunFlag, true);
            SessionState.SetBool(k_DoneFlag, false);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode)
                return;
            // Whatever happened, never leave the test scope behind.
            if (PlayerPrefs.HasKey(TrainingPrefs.TestScopeKey))
            {
                PlayerPrefs.DeleteKey(TrainingPrefs.TestScopeKey);
                PlayerPrefs.Save();
            }
            TrainingPrefs.Scope = string.Empty;
            SessionState.SetBool(k_RunFlag, false);
            if (!SessionState.GetBool(k_DoneFlag, false))
                return;
            SessionState.SetBool(k_DoneFlag, false);
            var failed = SessionState.GetInt(k_FailedCount, 0);
            if (Application.isBatchMode)
                EditorApplication.delayCall += () => EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        static void Update()
        {
            if (!EditorApplication.isPlaying)
                return;
            if (!s_Started)
            {
                s_Started = true;
                s_Lines.Clear();
                s_Stack.Clear();
                s_Passed = s_Failed = 0;
                TrainingPrefs.Scope = k_Scope;
                s_Stack.Push(RunAll());
            }

            bool more;
            try
            {
                more = Step(s_Stack);
            }
            catch (Exception exception)
            {
                s_Failed++;
                s_Lines.Add("FAIL  (runner) " + exception);
                more = false;
            }
            if (!more)
                Finish();
        }

        /// <summary>Advances a routine by one tick, running nested routines in place. False when everything finished.</summary>
        static bool Step(Stack<IEnumerator> stack)
        {
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext())
                {
                    stack.Pop();
                    continue;
                }
                if (top.Current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }
                return true;
            }
            return false;
        }

        static void Finish()
        {
            EditorApplication.update -= Update;
            s_Started = false;

            var text = new StringBuilder();
            text.AppendLine("Training Facility play check");
            text.AppendLine($"Unity {Application.unityVersion}, {DateTime.Now:yyyy-MM-dd HH:mm}, editor play mode without a headset" + (Application.isBatchMode ? ", batch mode" : string.Empty));
            text.AppendLine($"Result: {s_Passed} passed, {s_Failed} failed");
            text.AppendLine();
            foreach (var line in s_Lines)
                text.AppendLine(line);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
                File.WriteAllText(ReportPath, text.ToString());
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[TrainingFacility] Could not write the play check report: " + exception.Message);
            }
            if (s_Failed == 0) Debug.Log("[TrainingFacility] " + text);
            else Debug.LogError("[TrainingFacility] " + text);

            try
            {
                TrainingPrefs.Scope = k_Scope;
                TrainingPrefs.ClearScope();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[TrainingFacility] Play check clean-up: " + exception.Message);
            }
            PlayerPrefs.DeleteKey(TrainingPrefs.TestScopeKey);
            PlayerPrefs.Save();

            SessionState.SetBool(k_RunFlag, false);
            SessionState.SetBool(k_DoneFlag, true);
            SessionState.SetInt(k_FailedCount, s_Failed);
            EditorApplication.ExitPlaymode();
        }

        // ---------- Runner ----------

        static IEnumerator RunAll()
        {
            yield return Wait(1.5f);
            yield return RunCheck("Scene boots with one of everything; modes switch without a reload", CheckBoot());
            yield return RunCheck("A real Holy Pistol shot scores on the target it strikes; a miss counts as a miss", CheckRealShot());
            yield return RunCheck("Every range challenge starts and stops; Precision runs from start to result", CheckChallenges());
            yield return RunCheck("Spectral target needs the flashlight beam before a shot counts", CheckSpectral());
            yield return RunCheck("Laboratory: the pistol banishes the training ghost; emergency reset recovers", CheckLaboratory());
            yield return RunCheck("Laboratory: the flashlight beam is detected on the training ghost", CheckBeam());
            yield return RunCheck("Investigation: starts randomised, resets cleanly, same seed gives the same run", CheckInvestigation());
            yield return RunCheck("Equipment: recall and room resets run without errors", CheckResets());
        }

        static IEnumerator RunCheck(string name, IEnumerator body)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            string failure = null;
            while (true)
            {
                bool more;
                try
                {
                    more = Step(stack);
                }
                catch (CheckFailed failed)
                {
                    failure = failed.Message;
                    break;
                }
                catch (Exception exception)
                {
                    failure = exception.GetType().Name + ": " + exception.Message + "\n" + exception.StackTrace;
                    break;
                }
                if (!more)
                    break;
                yield return null;
            }

            if (failure == null)
            {
                s_Passed++;
                s_Lines.Add("PASS  " + name);
            }
            else
            {
                s_Failed++;
                s_Lines.Add("FAIL  " + name + "\n      " + failure.Replace("\n", "\n      "));
            }
            s_Lines.AddRange(s_Notes);
            s_Notes.Clear();

            // Leave the facility in a neutral state for the next check.
            try
            {
                var manager = TrainingFacilityManager.Instance;
                if (manager != null)
                {
                    manager.StopEverything();
                    manager.SetFreePractice();
                }
            }
            catch (Exception exception)
            {
                s_Lines.Add("      (clean-up after this check threw: " + exception.Message + ")");
            }
            yield return Wait(0.3f);
        }

        /// <summary>Waits game time, not frames: a batch run renders far more than 72 frames per second.</summary>
        static IEnumerator Wait(float seconds)
        {
            var until = Time.time + seconds;
            var frame = Time.frameCount + 2;
            while (Time.time < until || Time.frameCount < frame)
                yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            var until = Time.time + timeout;
            while (!condition() && Time.time < until)
                yield return null;
        }

        static void Expect(bool condition, string what)
        {
            if (!condition)
                throw new CheckFailed(what);
        }

        static void ExpectEqual<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new CheckFailed($"{what}: expected {expected}, got {actual}");
        }

        static readonly List<string> s_Notes = new List<string>();

        static void Note(string text) => s_Notes.Add("      " + text);

        static void MovePlayerTo(Vector3 feet)
        {
            var origin = TrainingPlayer.Origin;
            Expect(origin != null, "XR Origin exists");
            origin.transform.position = feet;
            Physics.SyncTransforms();
        }

        static TrainingShot s_LastShot;
        static string s_LastShotSurface;

        static void OnShot(TrainingShot shot)
        {
            s_LastShot = shot;
            s_LastShotSurface = "nothing";
            if (Physics.Raycast(shot.origin, shot.direction, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                s_LastShotSurface = $"'{hit.collider.name}' at {hit.distance:0.00} m";
        }

        static string LastShot()
        {
            var target = s_LastShot.target != null ? s_LastShot.target.targetId : "no target";
            return $" [last shot #{s_LastShot.shotId}: first surface {s_LastShotSurface}, matched {target}, accepted {s_LastShot.accepted}]";
        }

        /// <summary>Fires the real Holy Pistol at a world point through its own public fire method.</summary>
        static bool FireRealPistolAt(Vector3 point, float fromDistance, Vector3 fromDirection)
        {
            HolyPistolShotRelay.ShotFired -= OnShot;
            HolyPistolShotRelay.ShotFired += OnShot;
            var pistol = UnityEngine.Object.FindFirstObjectByType<HolyPistolController>(FindObjectsInactive.Include);
            Expect(pistol != null, "Holy Pistol exists");
            pistol.RefillAmmoToMax();
            var muzzle = pistol.MuzzlePoint;
            var origin = point + fromDirection.normalized * fromDistance;
            var direction = (point - origin).normalized;
            pistol.transform.rotation = Quaternion.FromToRotation(muzzle.forward, direction) * pistol.transform.rotation;
            pistol.transform.position += origin - muzzle.position;
            Physics.SyncTransforms();
            return pistol.TryFireShot();
        }

        static TrainingTarget FindUp(RangeController range, TrainingTargetKind kind)
        {
            foreach (var candidate in range.targets)
            {
                if (candidate != null && candidate.kind == kind && candidate.CurrentState == TrainingTarget.State.Up)
                    return candidate;
            }
            return null;
        }

        static Vector3 Floor(TrainingZone zone) => new Vector3(zone.center.x, 0f, zone.center.z);

        // ---------- Checks ----------

        static IEnumerator CheckBoot()
        {
            ExpectEqual(TrainingFacilityBuilder.ScenePath, SceneManager.GetActiveScene().path, "active scene");
            ExpectEqual(1, UnityEngine.Object.FindObjectsByType<TrainingFacilityManager>(FindObjectsSortMode.None).Length, "managers");
            ExpectEqual(1, UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length, "EventSystems");
            ExpectEqual(1, UnityEngine.Object.FindObjectsByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsSortMode.None).Length, "XR Origins");
            var manager = TrainingFacilityManager.Instance;
            Expect(manager != null, "TrainingFacilityManager.Instance is set");
            ExpectEqual(7, manager.modules.Length, "modules");
            Expect(HolyPistolShotRelay.Instance != null, "shot relay exists");
            ExpectEqual(1, HolyPistolShotRelay.Instance.PistolCount, "Holy Pistols found by the relay");
            Expect(string.IsNullOrEmpty(manager.LastError), "manager reports no error: " + manager.LastError);
            Expect(UnityEngine.Object.FindFirstObjectByType<HouseOfGhosts.Menu.PauseMenuController>(FindObjectsInactive.Include) != null, "pause menu was added for this scene (SceneCatalog entry)");

            manager.SetFreePractice();
            yield return Wait(0.1f);
            foreach (var module in manager.modules)
                Expect(module.RunState != TutorialModuleController.ModuleRunState.Active, "free practice runs no tutorial");

            var sceneBefore = SceneManager.GetActiveScene().handle;
            manager.ResetTrainingRecord();
            manager.SetGuided();
            MovePlayerTo(TrainingFacilityBuilder.SpawnPosition);
            yield return Wait(1.0f);
            var orientation = manager.FindModule(TrainingProgressService.Orientation);
            Expect(orientation != null, "orientation module exists");
            ExpectEqual(TutorialModuleController.ModuleRunState.Active, orientation.RunState, "guided mode starts the module of the room you stand in");
            ExpectEqual(sceneBefore, SceneManager.GetActiveScene().handle, "scene handle (no reload)");

            // Waiting must never finish a step.
            orientation.Tick(600f);
            ExpectEqual(0, orientation.CurrentIndex, "step after ten minutes of doing nothing");
            ExpectEqual(TrainingModuleState.InProgress, TrainingProgressService.Get(TrainingProgressService.Orientation), "record while in progress");

            // Walking into another room hands guidance over to that room's module.
            var movement = manager.FindModule(TrainingProgressService.Movement);
            MovePlayerTo(Floor(movement.roomZone));
            yield return Wait(1.0f);
            ExpectEqual(TutorialModuleController.ModuleRunState.Active, movement.RunState, "movement module after walking into its room");
            Expect(orientation.RunState != TutorialModuleController.ModuleRunState.Active, "only one module guides at a time");

            // The first movement step is a real position check: standing on marker A completes it.
            var first = movement.objectives[0];
            foreach (var objective in movement.objectives)
            {
                if (objective.objectiveId == movement.definition.objectives[0].id)
                    first = objective;
            }
            ExpectEqual(TrainingObjective.Kind.ReachZone, first.kind, "first movement step kind");
            MovePlayerTo(new Vector3(first.zone.center.x, 0f, first.zone.center.z));
            yield return Wait(1.0f);
            Expect(movement.CurrentIndex >= 1, "standing on marker A completes the first movement step (index " + movement.CurrentIndex + ")");
            ExpectEqual(ObjectiveStatus.Done, movement.StatusOf(0), "marker A status");
        }

        static IEnumerator CheckRealShot()
        {
            var range = UnityEngine.Object.FindFirstObjectByType<RangeController>();
            Expect(range != null, "range exists");
            MovePlayerTo(Floor(range.rangeZone));
            range.ResetRange();
            range.SelectChallenge(0);
            range.SetFreeConfig(RangeController.ConfigStationary);
            yield return Wait(1.5f);

            var target = FindUp(range, TrainingTargetKind.Stationary);
            Expect(target != null, "a stationary target is raised in free practice");
            ExpectEqual(0, range.Session.Shots, "shots before firing");
            Expect(!range.Session.HasAccuracy, "no accuracy is shown before the first shot");

            var face = target.faceCenter != null ? target.faceCenter : target.transform;
            Expect(FireRealPistolAt(face.position, 3f, Vector3.left), "the pistol fired");
            yield return Wait(0.05f);
            ExpectEqual(1, range.Session.Shots, "shots after one shot" + LastShot());
            ExpectEqual(1, range.Session.Hits, "hits after a shot at the target centre" + LastShot());
            Expect(range.Session.Score > 0, "score rose");
            ExpectEqual(1, target.HitCount, "the struck target registered the hit");
            Note($"Centre hit on '{target.targetId}' scored {range.Session.Score} points.");

            Expect(FireRealPistolAt(Floor(range.rangeZone), 1f, Vector3.up), "the pistol fired again");
            yield return Wait(0.05f);
            ExpectEqual(2, range.Session.Shots, "shots after a second shot");
            ExpectEqual(1, range.Session.Hits, "hits after a shot into the floor");
            Expect(Mathf.Abs(range.Session.Accuracy - 0.5f) < 0.001f, "accuracy is 50 %, got " + range.Session.Accuracy);
        }

        static IEnumerator CheckChallenges()
        {
            var range = UnityEngine.Object.FindFirstObjectByType<RangeController>();
            MovePlayerTo(Floor(range.rangeZone));
            range.ResetRange();
            yield return Wait(0.1f);

            ExpectEqual(RangeState.Ready, range.State, "state after reset");
            range.SelectChallenge(0);
            Expect(!range.StartChallenge(), "free practice has nothing to start");
            var countdown = range.countdownSeconds;
            range.countdownSeconds = 0f;
            for (var index = 1; index < range.challenges.Length; index++)
            {
                var name = range.challenges[index].displayName;
                Expect(range.SelectChallenge(index), "select " + name);
                Expect(range.StartChallenge(), "start " + name + ": " + range.StatusMessage);
                ExpectEqual(RangeState.Active, range.State, name + " state");
                Expect(!range.SelectChallenge(0), "settings are locked while " + name + " runs");
                yield return Wait(1.5f);
                Expect(range.Session.TargetsActivated > 0 || FindAnyUp(range), name + " raised targets");
                range.StopChallenge();
                Expect(!range.IsRunning, name + " stopped");
                yield return WaitUntil(() => range.CanConfigure, 5f);
                Expect(range.CanConfigure, "the range is ready again after stopping " + name + " (state " + range.State + ")");
            }

            // Precision from start to result, with one real pistol hit.
            range.ResetRange();
            yield return WaitUntil(() => range.CanConfigure, 5f);
            Expect(range.SelectChallenge(1), "select precision");
            RangeResult finished = default;
            var finishedCount = 0;
            Action<RangeResult> onFinished = result => { finished = result; finishedCount++; };
            range.ChallengeFinished += onFinished;
            try
            {
                Expect(range.StartChallenge(), "start precision");
                yield return Wait(1.5f);
                var up = FindUp(range, TrainingTargetKind.Stationary);
                Expect(up != null, "precision raises stationary targets");
                var face = up.faceCenter != null ? up.faceCenter : up.transform;
                Expect(FireRealPistolAt(face.position, 3f, Vector3.left), "the pistol fired");
                yield return Wait(0.05f);
                var score = range.Session.Score;
                Expect(score > 0, "precision hit scored" + LastShot());

                range.Tick(range.TimeRemaining + 0.5f);
                ExpectEqual(RangeState.Completed, range.State, "state when the timer ran out");
                ExpectEqual(1, finishedCount, "ChallengeFinished events");
                Expect(range.HasLastResult, "a result is available");
                ExpectEqual(score, finished.score, "result score");
                ExpectEqual(1, finished.shots, "result shots");
                ExpectEqual(1, finished.hits, "result hits");
                Expect(finished.hasAccuracy, "result has accuracy");
                Expect(finished.newRecord, "first score in an empty record is a personal best");
                ExpectEqual(score, range.PersonalBest, "personal best");
                Note($"Precision result: {finished.score} points, grade {finished.grade}.");
            }
            finally
            {
                range.ChallengeFinished -= onFinished;
                range.countdownSeconds = countdown;
            }

            range.ReturnToFreePractice();
            ExpectEqual(RangeState.Ready, range.State, "state after returning to free practice");
            Expect(range.IsFreePractice, "free practice selected");
        }

        static bool FindAnyUp(RangeController range)
        {
            foreach (var target in range.targets)
            {
                if (target != null && target.IsUp)
                    return true;
            }
            return false;
        }

        static IEnumerator CheckSpectral()
        {
            var range = UnityEngine.Object.FindFirstObjectByType<RangeController>();
            MovePlayerTo(Floor(range.rangeZone));
            range.ResetRange();
            range.SelectChallenge(0);
            range.SetFreeConfig(RangeController.ConfigAll);
            yield return Wait(2.0f);

            TrainingTarget spectral = null;
            foreach (var candidate in range.targets)
            {
                // A hologram that stands still keeps the check repeatable.
                if (spectral == null && candidate != null && candidate.kind == TrainingTargetKind.Paranormal && candidate.IsUp && candidate.Mover == null)
                    spectral = candidate;
            }
            Expect(spectral != null, "a spectral target is up in free practice with all targets");
            Expect(spectral.requiresExposure, "spectral targets require the beam");

            // Wait for a moment in which the hologram is visible (it flickers).
            yield return WaitUntil(() => spectral.IsFlickerVisible, 10f);
            Expect(spectral.hitCollider != null && spectral.hitCollider.enabled, "the hologram can be hit while it is visible");
            var hitsBefore = range.Session.Hits;
            var blocked = 0;
            Action<TrainingTarget> onBlocked = t => blocked++;
            spectral.Blocked += onBlocked;
            Expect(FireRealPistolAt(spectral.hitCollider.bounds.center, 2f, Vector3.left), "the pistol fired");
            spectral.Blocked -= onBlocked;
            ExpectEqual(1, blocked, "the unlit spectral target reported the shot as blocked" + LastShot());
            yield return Wait(0.05f);
            ExpectEqual(hitsBefore, range.Session.Hits, "hits after shooting an unlit spectral target");
            ExpectEqual(0, spectral.HitCount, "unlit spectral target hit count");

            yield return WaitUntil(() => spectral.IsFlickerVisible, 10f);
            spectral.ReportExposed();
            Expect(FireRealPistolAt(spectral.hitCollider.bounds.center, 2f, Vector3.left), "the pistol fired");
            ExpectEqual(1, spectral.HitCount, "lit spectral target hit count" + LastShot());
            yield return Wait(0.05f);
            ExpectEqual(hitsBefore + 1, range.Session.Hits, "hits after shooting a lit spectral target");
            Note("The beam itself was simulated by the target's public ReportExposed call; the pistol shot was real.");
        }

        static IEnumerator CheckLaboratory()
        {
            var lab = UnityEngine.Object.FindFirstObjectByType<GhostLabController>();
            Expect(lab != null && lab.IsSupported, "laboratory is wired");
            MovePlayerTo(Floor(lab.roomZone));

            var completed = 0;
            Action<GhostLabController> onCompleted = l => completed++;
            lab.ScenarioCompleted += onCompleted;
            try
            {
                Expect(lab.StartScenario(GhostLabScenario.PistolCapture), "scenario starts");
                ExpectEqual(GhostLabState.Running, lab.State, "state while running");
                yield return Wait(1.0f);
                Expect(lab.ghost.IsTestDummy, "the laboratory ghost is a training dummy");
                Expect(!lab.ghost.IsCaptured, "ghost is free at the start");
                Expect(lab.roomZone.Contains(lab.ghost.TargetCenter, 0.2f), "the ghost is inside the laboratory");

                // Let her wander for a while: she must stay inside the room.
                yield return Wait(4.0f);
                Expect(lab.roomZone.Contains(lab.ghost.TargetCenter, 0.2f), "the ghost stays inside the laboratory while wandering");

                Expect(FireRealPistolAt(lab.ghost.TargetCenter, 1.2f, Vector3.up * 0.15f + (Floor(lab.roomZone) - lab.ghost.TargetCenter).normalized), "the pistol fired");
                for (var wait = 0; wait < 400 && lab.State != GhostLabState.Completed; wait++)
                    yield return null;
                ExpectEqual(GhostLabState.Completed, lab.State, "state after the shot (" + lab.StatusMessage + ")" + LastShot());
                ExpectEqual(1, completed, "ScenarioCompleted events");
                ExpectEqual(1, lab.Captures, "captures");
            }
            finally
            {
                lab.ScenarioCompleted -= onCompleted;
            }

            lab.EmergencyReset();
            yield return Wait(1.0f);
            ExpectEqual(GhostLabState.Idle, lab.State, "state after emergency reset");
            Expect(!lab.ghost.IsCaptured, "the ghost is back after an emergency reset");

            for (var round = 0; round < 3; round++)
            {
                Expect(lab.StartScenario(GhostLabScenario.FullCapture), "full capture starts, round " + round);
                yield return Wait(0.15f);
                lab.EmergencyReset();
                ExpectEqual(GhostLabState.Idle, lab.State, "state after emergency reset in mid-scenario");
            }
            ExpectEqual(1, UnityEngine.Object.FindObjectsByType<GhostLabController>(FindObjectsSortMode.None).Length, "laboratory controllers");
            ExpectEqual(0, lab.Lighting, "room light back to bright after emergency reset");
        }

        static IEnumerator CheckBeam()
        {
            var lab = UnityEngine.Object.FindFirstObjectByType<GhostLabController>();
            MovePlayerTo(Floor(lab.roomZone));
            var completed = 0;
            Action<GhostLabController> onCompleted = l => completed++;
            lab.ScenarioCompleted += onCompleted;
            try
            {
                Expect(lab.StartScenario(GhostLabScenario.DetectStationary), "detect scenario starts");
                yield return Wait(0.6f);
                Expect(lab.GoalProgress < 0.01f, "no progress without a beam");

                var flashlight = UnityEngine.Object.FindFirstObjectByType<FlashlightController>(FindObjectsInactive.Include);
                Expect(flashlight != null, "flashlight exists");
                var detector = flashlight.GetComponentInChildren<FlashlightCaptureDetector>(true);
                Expect(detector != null, "the flashlight in this scene carries the ghost capture detector");

                // Take the flashlight out of its holster the way a hand would: the belt stops pulling it back while
                // this check holds it. Then switch the real beam on and keep it on the ghost for a few seconds.
                var grab = flashlight.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                BeltSlot holster = null;
                foreach (var slot in UnityEngine.Object.FindObjectsByType<BeltSlot>(FindObjectsSortMode.None))
                {
                    if (slot.Item == grab)
                        holster = slot;
                }
                var body = flashlight.GetComponent<Rigidbody>();
                var wasKinematic = body != null && body.isKinematic;
                if (holster != null)
                    holster.enabled = false;
                if (grab != null && grab.isSelected && grab.interactionManager != null)
                    grab.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)grab);
                yield return Wait(0.1f);
                if (body != null)
                    body.isKinematic = true;
                try
                {
                    flashlight.SetUvMode(false);
                    flashlight.SetBeamEnabled(true);
                    Expect(flashlight.IsOn, "flashlight is on");
                    var beam = detector.GetComponentInChildren<Light>(true);
                    if (beam == null)
                        beam = flashlight.GetComponentInChildren<Light>(true);
                    Expect(beam != null, "flashlight has a beam light");
                    var until = Time.time + 4f;
                    while (Time.time < until && lab.State != GhostLabState.Completed)
                    {
                        var target = lab.ghost.TargetCenter;
                        var from = target + (Floor(lab.roomZone) + Vector3.up * 1.4f - target).normalized * 1.5f;
                        flashlight.transform.rotation = Quaternion.FromToRotation(beam.transform.forward, (target - from).normalized) * flashlight.transform.rotation;
                        flashlight.transform.position += from - beam.transform.position;
                        Physics.SyncTransforms();
                        yield return null;
                    }
                    Note($"Beam held on the ghost: lit {lab.ghost.IsRecentlyIlluminated}, capture progress {lab.ghost.CurrentProgressNormalized:0.00}.");
                }
                finally
                {
                    flashlight.SetBeamEnabled(false);
                    if (body != null)
                        body.isKinematic = wasKinematic;
                    if (holster != null)
                        holster.enabled = true;
                }
                ExpectEqual(GhostLabState.Completed, lab.State, "detect scenario after 4 s of real beam (progress " + lab.GoalProgress.ToString("0.00") + ")");
                ExpectEqual(1, completed, "ScenarioCompleted events");
            }
            finally
            {
                lab.ScenarioCompleted -= onCompleted;
                lab.EmergencyReset();
            }
        }

        static IEnumerator CheckInvestigation()
        {
            var simulation = UnityEngine.Object.FindFirstObjectByType<InvestigationSimulationController>();
            Expect(simulation != null && simulation.IsSupported, "investigation is wired");

            var seen = new HashSet<int>();
            for (var seed = 0; seed < 12; seed++)
            {
                simulation.SetSeed(seed);
                Expect(simulation.StartExercise(), "exercise starts");
                Expect(simulation.IsRunning, "exercise is running");
                Expect(simulation.LastSpawnIndex >= 0 && simulation.LastSpawnIndex < simulation.ghostSpawns.Length, "spawn index in range");
                Expect(simulation.houseZone.Contains(simulation.ghost.transform.position, 0.5f), "the ghost spawns inside the practice house");
                seen.Add(simulation.LastSpawnIndex);
                yield return Wait(0.1f);
                simulation.ResetExercise();
                ExpectEqual(InvestigationStep.Idle, simulation.Step, "step after reset");
            }
            Expect(seen.Count > 1, "the spawn room changes between runs");

            simulation.SetSeed(3);
            simulation.StartExercise();
            var first = simulation.LastSpawnIndex;
            simulation.ResetExercise();
            simulation.SetSeed(3);
            simulation.StartExercise();
            ExpectEqual(first, simulation.LastSpawnIndex, "spawn with the same seed");
            ExpectEqual(InvestigationStep.Equip, simulation.Step, "first step");
            Expect(!simulation.HasResult, "no result without a capture");

            // With both tools on the belt the equipment step is satisfied; standing outside the house does the rest
            // no good: the exercise waits at "enter the house" however long you wait.
            Expect(simulation.HasEquipment(), "tools on the belt count as equipped");
            MovePlayerTo(TrainingFacilityBuilder.SpawnPosition);
            simulation.Tick(1f);
            simulation.Tick(120f);
            ExpectEqual(InvestigationStep.Enter, simulation.Step, "step after two minutes of standing in the reception");
            Expect(!simulation.HasResult, "still no result");
            simulation.ResetExercise();
            yield return Wait(0.1f);
        }

        static IEnumerator CheckResets()
        {
            var manager = TrainingFacilityManager.Instance;
            for (var round = 0; round < 5; round++)
            {
                manager.ResetAllEquipment();
                manager.ResetLaboratory();
                foreach (var module in manager.modules)
                    module.ResetModule();
                yield return Wait(0.15f);
            }
            ExpectEqual(1, UnityEngine.Object.FindObjectsByType<HolyPistolController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "Holy Pistols after repeated resets");
            ExpectEqual(1, UnityEngine.Object.FindObjectsByType<FlashlightController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "flashlights after repeated resets");
            foreach (var station in manager.stations)
            {
                if (station != null && station.IsConsumable)
                    Expect(station.AliveCount <= station.capacity, $"'{station.equipmentName}' holds at most {station.capacity} items, has {station.AliveCount}");
            }
            Expect(string.IsNullOrEmpty(manager.LastError), "manager reports no error: " + manager.LastError);
        }
    }
}
