using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace HouseOfGhosts.Pointer.EditorTools
{
    /// <summary>
    /// Tools / House of Ghosts / Laser Pointer / Check In This Scene.
    /// Enters play mode in the Editor (no headset needed), moves the right controller by script so that its pointer
    /// aims at every button of every open menu, and reports buttons the pointer does not reach. It also checks that
    /// XRI's default ray is gone, that the pointer dims next to a button and hides away from the menu, and that a
    /// trigger press through the pointer clicks a button. The report goes to Library/LaserPointer/Check.txt and
    /// pictures to Library/LaserPointer/Shots (never into Assets).
    /// This is a scripted desktop check. It does not show how the pointer looks or feels in a headset.
    /// </summary>
    [InitializeOnLoad]
    public static class LaserPointerCheck
    {
        const string k_Running = "HoG.LaserPointer.Check.Running";
        const string k_Finished = "HoG.LaserPointer.Check.Finished";
        const string k_Queue = "HoG.LaserPointer.Check.Queue";
        const string k_Failed = "HoG.LaserPointer.Check.Failed";
        const string k_Passed = "HoG.LaserPointer.Check.Passed";
        const int k_MaxTargets = 80;
        const int k_MaxPictureSets = 4;

        static readonly string[] k_BatchScenes =
        {
            "Assets/HouseOfGhosts/Scenes/LeoScenes/MainMenu.unity",
            "Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity",
            "Assets/HouseOfGhosts/Scenes/LeoScenes/PlayerTestScene.unity",
        };

        // Where the scripted hand is put for a button: metres in front of the menu, to the right, and up.
        static readonly Vector3[] k_HandOffsets =
        {
            new Vector3(1.0f, 0.18f, -0.22f),
            new Vector3(0.6f, 0.05f, -0.10f),
            new Vector3(1.5f, -0.20f, 0.10f),
        };

        public static string Folder => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "LaserPointer");
        public static string ReportPath => Path.Combine(Folder, "Check.txt");
        public static string ShotsFolder => Path.Combine(Folder, "Shots");

        sealed class CheckFailed : Exception
        {
            public CheckFailed(string message) : base(message) { }
        }

        sealed class Rig
        {
            public XROrigin origin;
            public Camera head;
            public LaserPointer pointer;
            public LaserPointerHand hand;
            public NearFarInteractor interactor;
            public Transform controller;
        }

        struct Target
        {
            public Selectable selectable;
            public Canvas canvas;
            public Vector3 point;
        }

        static readonly List<string> s_Lines = new List<string>();
        static readonly List<string> s_Notes = new List<string>();
        static readonly Stack<IEnumerator> s_Stack = new Stack<IEnumerator>();
        static bool s_Started;
        static int s_Passed;
        static int s_Failed;
        static Rig s_Rig;
        static string s_Scene;
        static Camera s_ShotCamera;
        static RenderTexture s_ShotTexture;
        static Texture2D s_ShotReadback;

        static LaserPointerCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (SessionState.GetBool(k_Running, false))
                EditorApplication.update += Update;
        }

        // ---------- Entry points ----------

        [MenuItem("Tools/House of Ghosts/Laser Pointer/Check In This Scene", priority = 61)]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[LaserPointer] Leave play mode before starting the check.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Begin(new List<string> { SceneManager.GetActiveScene().path }, false);
        }

        /// <summary>
        /// Batch entry point: -executeMethod HouseOfGhosts.Pointer.EditorTools.LaserPointerCheck.RunBatch (without -quit).
        /// Checks the shaders and then Leo's three scenes one after the other. Exits with 0 when everything passed.
        /// </summary>
        public static void RunBatch()
        {
            var scenes = new List<string>();
            foreach (var scene in k_BatchScenes)
            {
                if (File.Exists(scene))
                    scenes.Add(scene);
            }
            Begin(scenes, true);
        }

        static void Begin(List<string> scenes, bool withShaders)
        {
            Directory.CreateDirectory(Folder);
            var header = new StringBuilder();
            header.AppendLine("Laser pointer check");
            header.AppendLine($"Unity {Application.unityVersion}, {DateTime.Now:yyyy-MM-dd HH:mm}, editor play mode without a headset" + (Application.isBatchMode ? ", batch mode" : string.Empty));
            File.WriteAllText(ReportPath, header.ToString());
            if (Directory.Exists(ShotsFolder))
            {
                foreach (var file in Directory.GetFiles(ShotsFolder, "*.png"))
                    File.Delete(file);
            }

            s_Passed = s_Failed = 0;
            LaserPointerAssets.EnsureStyle();
            if (withShaders)
            {
                s_Lines.Clear();
                CheckShaders();
                AppendReport("Shaders");
            }

            SessionState.SetInt(k_Passed, s_Passed);
            SessionState.SetInt(k_Failed, s_Failed);
            SessionState.SetString(k_Queue, string.Join("\n", scenes));
            StartNextScene();
        }

        static void StartNextScene()
        {
            var queue = SessionState.GetString(k_Queue, string.Empty);
            if (string.IsNullOrEmpty(queue))
            {
                Conclude();
                return;
            }

            var split = queue.IndexOf('\n');
            var scene = split < 0 ? queue : queue.Substring(0, split);
            SessionState.SetString(k_Queue, split < 0 ? string.Empty : queue.Substring(split + 1));
            if (SceneManager.GetActiveScene().path != scene)
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            SessionState.SetBool(k_Running, true);
            SessionState.SetBool(k_Finished, false);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(k_Running, false))
                return;

            SessionState.SetBool(k_Running, false);
            if (!SessionState.GetBool(k_Finished, false))
            {
                // Play mode was left by hand or by an error before the scene was done.
                SessionState.SetInt(k_Failed, SessionState.GetInt(k_Failed, 0) + 1);
                File.AppendAllText(ReportPath, "\nFAIL  Play mode ended before the check of this scene was finished.\n");
            }
            EditorApplication.delayCall += StartNextScene;
        }

        static void Conclude()
        {
            var passed = SessionState.GetInt(k_Passed, 0);
            var failed = SessionState.GetInt(k_Failed, 0);
            File.AppendAllText(ReportPath, $"\nResult: {passed} passed, {failed} failed\n");
            var text = File.ReadAllText(ReportPath);
            if (failed == 0) Debug.Log("[LaserPointer] " + text);
            else Debug.LogError("[LaserPointer] " + text);
            if (Application.isBatchMode)
                EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        // ---------- Runner ----------

        static void Update()
        {
            if (!EditorApplication.isPlaying)
                return;

            if (!s_Started)
            {
                s_Started = true;
                s_Lines.Clear();
                s_Stack.Clear();
                s_Rig = null;
                s_Passed = SessionState.GetInt(k_Passed, 0);
                s_Failed = SessionState.GetInt(k_Failed, 0);
                s_Scene = SceneManager.GetActiveScene().name;
                s_Stack.Push(RunScene());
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

            if (more)
                return;

            EditorApplication.update -= Update;
            s_Started = false;
            ReleaseShotCamera();
            AppendReport("Scene: " + s_Scene);
            SessionState.SetInt(k_Passed, s_Passed);
            SessionState.SetInt(k_Failed, s_Failed);
            SessionState.SetBool(k_Finished, true);
            EditorApplication.ExitPlaymode();
        }

        static void AppendReport(string title)
        {
            var text = new StringBuilder();
            text.AppendLine();
            text.AppendLine(title);
            foreach (var line in s_Lines)
                text.AppendLine(line);
            File.AppendAllText(ReportPath, text.ToString());
            s_Lines.Clear();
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

        static IEnumerator RunCheck(string title, IEnumerator body)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            s_Notes.Clear();
            string failure = null;
            while (failure == null)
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
                    failure = exception.ToString();
                    break;
                }
                if (!more)
                    break;
                yield return null;
            }

            if (failure == null)
            {
                s_Passed++;
                s_Lines.Add("PASS  " + title);
            }
            else
            {
                s_Failed++;
                s_Lines.Add("FAIL  " + title);
                s_Lines.Add("      " + failure);
            }
            foreach (var note in s_Notes)
                s_Lines.Add("      " + note);
            s_Notes.Clear();
        }

        static IEnumerator Wait(float seconds)
        {
            var end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
                yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout, string what)
        {
            var end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                    throw new CheckFailed($"Timed out after {timeout:0} s waiting for {what}.");
                yield return null;
            }
        }

        static void Expect(bool condition, string message)
        {
            if (!condition)
                throw new CheckFailed(message);
        }

        // ---------- Shaders (edit mode) ----------

        static void CheckShaders()
        {
            var problems = new List<string>();
            var variants = 0;
            foreach (var shaderName in new[] { LaserPointerStyle.BeamShaderName, LaserPointerStyle.CursorShaderName })
            {
                var shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    problems.Add($"shader '{shaderName}' not found");
                    continue;
                }
                if (ShaderUtil.ShaderHasError(shader))
                    problems.Add($"shader '{shaderName}' has import errors");

                var pass = ShaderUtil.GetShaderData(shader).GetSubshader(0).GetPass(0);
                // Quest renders both eyes in one pass. The second and third lines are the variants it uses.
                var cases = new[]
                {
                    (ShaderCompilerPlatform.Vulkan, new string[0]),
                    (ShaderCompilerPlatform.Vulkan, new[] { "STEREO_INSTANCING_ON" }),
                    (ShaderCompilerPlatform.Vulkan, new[] { "STEREO_MULTIVIEW_ON" }),
                    (ShaderCompilerPlatform.GLES3x, new[] { "STEREO_MULTIVIEW_ON" }),
                };
                foreach (var (platform, keywords) in cases)
                {
                    foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                    {
                        var result = pass.CompileVariant(stage, keywords, platform, BuildTarget.Android);
                        variants++;
                        if (result.Success)
                            continue;

                        var message = result.Messages != null && result.Messages.Length > 0 ? result.Messages[0].message : "no message";
                        problems.Add($"{shaderName}, {stage}, {platform} [{string.Join(" ", keywords)}]: {message}");
                    }
                }
            }

            if (problems.Count == 0)
            {
                s_Passed++;
                s_Lines.Add($"PASS  Both pointer shaders compile for Android (Vulkan and GLES3), including the single-pass stereo variants ({variants} variants)");
            }
            else
            {
                s_Failed++;
                s_Lines.Add("FAIL  Pointer shaders compile for Android");
                foreach (var problem in problems)
                    s_Lines.Add("      " + problem);
            }
        }

        // ---------- Checks (play mode) ----------

        static IEnumerator RunScene()
        {
            yield return RunCheck("The new pointer is on the rig for both hands and XRI's default ray is gone", CheckInstalled());
            if (s_Rig == null)
                yield break;

            yield return RunCheck("Every button of the open menus can be reached and is shown as clickable", CheckReach());
            yield return RunCheck("The pointer dims next to a menu's buttons and hides away from the menu", CheckAimAndHide());
            yield return RunCheck("A trigger press through the pointer clicks a button exactly once", CheckPress());
        }

        static IEnumerator CheckInstalled()
        {
            LaserPointer pointer = null;
            yield return WaitUntil(() =>
            {
                pointer = Object.FindFirstObjectByType<LaserPointer>();
                return pointer != null && pointer.HandCount > 0;
            }, 15f, "a LaserPointer with at least one hand (is there an ArmsVR rig in this scene?)");
            // Removing the old ray is finished at the end of the frame it was asked in.
            yield return Wait(0.3f);

            var interactors = Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var defaultRays = 0;
            foreach (var interactor in interactors)
                defaultRays += interactor.GetComponentsInChildren<CurveVisualController>(true).Length;
            Expect(defaultRays == 0, $"{defaultRays} XRI default ray(s) are still on the rig.");
            var leftovers = 0;
            foreach (var interactor in interactors)
            {
                leftovers += interactor.GetComponentsInChildren<LineRenderer>(true).Length;
                foreach (var child in interactor.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "LineVisual")
                        leftovers++;
                }
            }
            Expect(leftovers == 0, $"{leftovers} leftover part(s) of the old ray (a LineRenderer or an empty 'LineVisual' object) are still on the rig.");
            Expect(pointer.HandCount == interactors.Length, $"The pointer has {pointer.HandCount} hand(s) for {interactors.Length} near-far interactor(s).");

            var style = Resources.Load<LaserPointerStyle>(LaserPointerStyle.ResourcePath);
            Expect(style != null, "The LaserPointerStyle asset is missing from Resources; the shaders would not be in a build.");
            Expect(pointer.Style.BeamShader != null && pointer.Style.BeamShader.name == LaserPointerStyle.BeamShaderName, "The beam does not use the pointer beam shader.");
            Expect(pointer.Style.CursorShader != null && pointer.Style.CursorShader.name == LaserPointerStyle.CursorShaderName, "The cursor does not use the pointer cursor shader.");

            var rig = new Rig { pointer = pointer, origin = pointer.GetComponent<XROrigin>() };
            Expect(rig.origin != null, "The LaserPointer is not on an XR Origin.");
            rig.head = rig.origin.Camera != null ? rig.origin.Camera : Camera.main;
            Expect(rig.head != null, "The rig has no camera.");
            for (var index = 0; index < pointer.HandCount; index++)
            {
                var hand = pointer.GetHand(index);
                if (rig.hand == null || hand.Interactor.handedness == InteractorHandedness.Right)
                    rig.hand = hand;
            }
            rig.interactor = rig.hand.Interactor;

            // The controller is the object below the camera offset that the headset would move.
            var floor = rig.origin.CameraFloorOffsetObject != null ? rig.origin.CameraFloorOffsetObject.transform : rig.origin.transform;
            rig.controller = rig.interactor.transform;
            while (rig.controller.parent != null && rig.controller.parent != floor && rig.controller.parent != rig.origin.transform)
                rig.controller = rig.controller.parent;

            // From here on this check moves the controller and the head itself.
            foreach (var driver in rig.controller.GetComponents<TrackedPoseDriver>())
                driver.enabled = false;
            foreach (var driver in rig.head.GetComponents<TrackedPoseDriver>())
                driver.enabled = false;
            if (!rig.controller.gameObject.activeSelf)
            {
                rig.controller.gameObject.SetActive(true);
                s_Notes.Add("The controller object was switched off without a headset; switched on for the check.");
            }

            s_Rig = rig;
            s_Notes.Add($"{pointer.HandCount} hands, checked with the {rig.interactor.handedness} hand ('{rig.controller.name}').");
            yield return Wait(0.2f);
        }

        static IEnumerator CheckReach()
        {
            // Give menus that build themselves at start time to appear.
            yield return Wait(1.0f);
            var targets = CollectTargets(out var onPlayer, out var total);
            if (targets.Count == 0)
            {
                s_Notes.Add(onPlayer > 0
                    ? $"No menu with buttons is open in the level at start ({onPlayer} controls on menus attached to the player were not tried)."
                    : "No menu with buttons is open in this scene at start, so there was nothing to reach.");
                yield break;
            }

            var reached = 0;
            var pictures = 0;
            var misses = new List<string>();
            Canvas lastPictureCanvas = null;
            foreach (var target in targets)
            {
                if (target.selectable == null || !target.selectable.isActiveAndEnabled)
                    continue;

                string why = null;
                var ok = false;
                foreach (var offset in k_HandOffsets)
                {
                    yield return Aim(HandPosition(target, offset), target.point);
                    if (Reached(target, out why))
                    {
                        ok = true;
                        break;
                    }
                }

                if (!ok)
                {
                    misses.Add($"'{Describe(target.selectable)}' on '{target.canvas.name}': {why}");
                    continue;
                }

                reached++;
                if (pictures < k_MaxPictureSets && target.canvas != lastPictureCanvas)
                {
                    lastPictureCanvas = target.canvas;
                    pictures++;
                    yield return TakePictures(target, pictures);
                }
            }

            var tried = reached + misses.Count;
            s_Notes.Add($"{reached} of {tried} buttons reached on {CountCanvases(targets)} menu(s)."
                + (total > tried ? $" {total - tried} more were not tried (limit {k_MaxTargets})." : string.Empty)
                + (onPlayer > 0 ? $" {onPlayer} controls on menus attached to the player were not tried." : string.Empty));
            for (var index = 0; index < misses.Count && index < 15; index++)
                s_Notes.Add("NOT REACHED  " + misses[index]);
            if (misses.Count > 15)
                s_Notes.Add($"... and {misses.Count - 15} more.");
            Expect(reached > 0, "No button could be reached with the pointer.");
            Expect(misses.Count == 0, $"{misses.Count} button(s) could not be reached; see the list below.");
        }

        static IEnumerator CheckAimAndHide()
        {
            var targets = CollectTargets(out _, out _);
            if (targets.Count == 0)
            {
                s_Notes.Add("No menu is open in this scene at start, so only hiding was checked.");
            }
            else
            {
                // A point on the menu's plane just outside its edge: nothing there receives the pointer.
                var target = targets[0];
                var rect = (RectTransform)target.canvas.transform;
                var style = s_Rig.pointer.Style;
                var edge = rect.TransformPoint(new Vector3(rect.rect.xMax, rect.rect.center.y, 0f)) + rect.right * (style.aimMargin * 0.5f);
                var aimTarget = new Target { canvas = target.canvas, point = edge };
                yield return Aim(HandPosition(aimTarget, k_HandOffsets[0]), edge);
                yield return Wait(0.3f);
                var hand = s_Rig.hand;
                Expect(hand.State == LaserPointerState.Aiming, $"Next to the menu the pointer state is {hand.State}, expected Aiming." + Blocker(edge));
                Expect(Mathf.Abs(hand.Opacity - style.aimOpacity) < 0.05f, $"Next to the menu the opacity is {hand.Opacity:0.00}, expected {style.aimOpacity:0.00}.");
                Expect(!hand.IsOverClickable, "Next to the menu the pointer claims it is on something clickable.");
                Expect(Vector3.Distance(hand.CursorPosition, edge) < 0.03f, $"Next to the menu the cursor is {Vector3.Distance(hand.CursorPosition, edge) * 100f:0.0} cm from where the hand aims.");
                yield return Shot("aim_next_to_menu", s_Rig.head.transform.position, edge, 60f);
            }

            // Straight up: no menu there.
            var position = s_Rig.controller.position;
            yield return Aim(position, position + Vector3.up * 3f);
            yield return Wait(0.5f);
            Expect(s_Rig.hand.State == LaserPointerState.Hidden, $"Aimed at the ceiling the pointer state is {s_Rig.hand.State}, expected Hidden.");
            Expect(!s_Rig.hand.IsVisible && !s_Rig.hand.Beam.enabled && !s_Rig.hand.Cursor.enabled, "Aimed at the ceiling the pointer is still drawn.");
        }

        static IEnumerator CheckPress()
        {
            var eventSystem = EventSystem.current;
            Expect(eventSystem != null && eventSystem.GetComponent<XRUIInputModule>() != null, "The scene has no EventSystem with an XR UI Input Module.");

            // A plain menu of its own, high above the level, so nothing of the game is pressed.
            var root = new GameObject("Laser Pointer Check Menu", typeof(RectTransform), typeof(Canvas), typeof(TrackedDeviceGraphicRaycaster));
            root.layer = LayerMask.NameToLayer("UI");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = s_Rig.head;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(600f, 400f);
            rect.localScale = Vector3.one * 0.002f;
            rect.position = s_Rig.origin.transform.position + new Vector3(0f, 40f, 0f);

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(rect, false);
            ((RectTransform)panel.transform).sizeDelta = rect.sizeDelta;
            var panelImage = panel.GetComponent<Image>();
            panelImage.color = new Color(0.07f, 0.086f, 0.098f, 0.96f);
            panelImage.raycastTarget = false;

            var buttonObject = new GameObject("Check Button", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(rect, false);
            ((RectTransform)buttonObject.transform).sizeDelta = new Vector2(320f, 130f);
            buttonObject.GetComponent<Image>().color = new Color(0.16f, 0.176f, 0.172f, 1f);
            var clicks = 0;
            buttonObject.GetComponent<Button>().onClick.AddListener(() => clicks++);

            var reader = s_Rig.interactor.uiPressInput;
            var mode = reader.inputSourceMode;
            try
            {
                var target = new Target { selectable = buttonObject.GetComponent<Button>(), canvas = canvas, point = buttonObject.transform.position };
                yield return Wait(0.5f);
                yield return Aim(HandPosition(target, k_HandOffsets[0]), target.point);
                Expect(Reached(target, out var why), "The check's own button was not reached: " + why);
                yield return Shot("hover_plain_button", s_Rig.head.transform.position, target.point, 60f);
                yield return Shot("hover_plain_button_close", ClosePosition(target), target.point, 30f);

                // XRI's manual input mode feeds the same press path as the real trigger.
                reader.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                reader.QueueManualState(true, 1f);
                yield return Wait(0.12f);
                yield return Shot("press_plain_button_close", ClosePosition(target), target.point, 30f);
                yield return Wait(0.2f);
                Expect(s_Rig.hand.PressAmount > 0.8f, $"While the trigger is held the cursor's press amount is {s_Rig.hand.PressAmount:0.00}.");
                Expect(clicks == 0, "The button was clicked before the trigger was released.");
                reader.QueueManualState(false, 0f);
                yield return Wait(0.3f);
                Expect(clicks == 1, $"The button received {clicks} clicks, expected 1.");
                Expect(s_Rig.hand.PressAmount < 0.2f, $"After releasing the trigger the press amount is still {s_Rig.hand.PressAmount:0.00}.");
            }
            finally
            {
                reader.QueueManualState(false, 0f);
                reader.inputSourceMode = mode;
                Object.Destroy(root);
            }
        }

        // ---------- Helpers ----------

        static List<Target> CollectTargets(out int onPlayer, out int total)
        {
            onPlayer = 0;
            total = 0;
            var targets = new List<Target>();
            foreach (var selectable in Selectable.allSelectablesArray)
            {
                if (selectable == null || !selectable.IsInteractable())
                    continue;

                var canvas = selectable.GetComponentInParent<Canvas>();
                if (canvas == null)
                    continue;

                canvas = canvas.rootCanvas;
                if (canvas.renderMode != RenderMode.WorldSpace || canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                    continue;

                // Menus on the wrist or the belt move with the player and are not aimed at from a metre away.
                if (canvas.transform.IsChildOf(s_Rig.origin.transform))
                {
                    onPlayer++;
                    continue;
                }

                total++;
                var rect = (RectTransform)selectable.transform;
                targets.Add(new Target { selectable = selectable, canvas = canvas, point = rect.TransformPoint(rect.rect.center) });
            }

            targets.Sort((a, b) =>
            {
                var byCanvas = string.CompareOrdinal(a.canvas.name, b.canvas.name);
                if (byCanvas != 0)
                    return byCanvas;
                var byHeight = b.point.y.CompareTo(a.point.y);
                return byHeight != 0 ? byHeight : a.point.x.CompareTo(b.point.x);
            });
            if (targets.Count > k_MaxTargets)
                targets.RemoveRange(k_MaxTargets, targets.Count - k_MaxTargets);
            return targets;
        }

        static int CountCanvases(List<Target> targets)
        {
            var canvases = new HashSet<Canvas>();
            foreach (var target in targets)
                canvases.Add(target.canvas);
            return canvases.Count;
        }

        static string Describe(Selectable selectable)
        {
            var name = selectable.name;
            var parent = selectable.transform.parent;
            return parent != null ? parent.name + "/" + name : name;
        }

        static Vector3 HandPosition(Target target, Vector3 offset)
        {
            var canvas = target.canvas.transform;
            return target.point - canvas.forward * offset.x + canvas.right * offset.y + canvas.up * offset.z;
        }

        static Vector3 ClosePosition(Target target)
        {
            var canvas = target.canvas.transform;
            return target.point - canvas.forward * 0.5f - canvas.right * 0.16f + canvas.up * 0.07f;
        }

        // Moves the controller so that the interactor's own ray origin points at the target, and puts the head where
        // a player holding that hand would roughly have it.
        static IEnumerator Aim(Vector3 handPosition, Vector3 target)
        {
            var rig = s_Rig;
            var forward = (target - handPosition).normalized;
            var up = Mathf.Abs(forward.y) > 0.99f ? Vector3.forward : Vector3.up;
            rig.controller.SetPositionAndRotation(handPosition, Quaternion.LookRotation(forward, up));

            var right = Vector3.Cross(up, forward).normalized;
            rig.head.transform.position = handPosition - forward * 0.4f + up * 0.33f - right * 0.22f;
            rig.head.transform.rotation = Quaternion.LookRotation((target - rig.head.transform.position).normalized, up);

            // The ray origin follows the controller through XRI's stabiliser, so let it settle and correct what is left.
            for (var pass = 0; pass < 3; pass++)
            {
                yield return Wait(0.2f);
                var caster = rig.interactor.farInteractionCaster;
                var origin = caster != null ? caster.effectiveCastOrigin : null;
                if (origin == null)
                    break;

                var wanted = (target - origin.position).normalized;
                if (Vector3.Angle(origin.forward, wanted) < 0.05f)
                    break;
                rig.controller.rotation = Quaternion.FromToRotation(origin.forward, wanted) * rig.controller.rotation;
            }
            yield return Wait(0.2f);
        }

        static bool Reached(Target target, out string why)
        {
            var hand = s_Rig.hand;
            if (hand.State != LaserPointerState.OnUI)
            {
                why = $"pointer state is {hand.State}." + Blocker(target.point);
                return false;
            }
            if (!s_Rig.interactor.TryGetCurrentUIRaycastResult(out var result) || result.gameObject == null)
            {
                why = "XRI reports no UI hit.";
                return false;
            }

            var handler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(result.gameObject);
            if (handler == null)
                handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(result.gameObject);
            if (!result.gameObject.transform.IsChildOf(target.selectable.transform) && handler != target.selectable.gameObject)
            {
                why = $"covered by '{result.gameObject.name}'.";
                return false;
            }
            if (!hand.IsOverClickable)
            {
                why = "the pointer does not show it as clickable.";
                return false;
            }
            if (!hand.Beam.enabled || !hand.Cursor.enabled || hand.Opacity < 0.95f)
            {
                why = $"the pointer is not fully drawn (beam {hand.Beam.enabled}, cursor {hand.Cursor.enabled}, opacity {hand.Opacity:0.00}).";
                return false;
            }
            if (Vector3.Distance(hand.CursorPosition, target.point) > 0.05f)
            {
                why = $"the cursor is {Vector3.Distance(hand.CursorPosition, target.point) * 100f:0.0} cm from the middle of the button.";
                return false;
            }

            why = null;
            return true;
        }

        static string Blocker(Vector3 target)
        {
            var caster = s_Rig.interactor.farInteractionCaster;
            var origin = caster != null ? caster.effectiveCastOrigin : null;
            if (origin == null)
                return string.Empty;

            var direction = target - origin.position;
            return Physics.Raycast(origin.position, direction.normalized, out var hit, direction.magnitude - 0.01f, ~0, QueryTriggerInteraction.Ignore)
                ? $" First solid object on the way: '{hit.collider.name}' at {hit.distance:0.00} m."
                : string.Empty;
        }

        // ---------- Pictures ----------

        static IEnumerator TakePictures(Target target, int number)
        {
            var prefix = $"{number}_{Sanitize(target.canvas.name)}";
            yield return Shot(prefix + "_view", s_Rig.head.transform.position, target.point, 60f);
            yield return Shot(prefix + "_close", ClosePosition(target), target.point, 30f);
        }

        static string Sanitize(string name)
        {
            var text = new StringBuilder();
            foreach (var character in name)
                text.Append(char.IsLetterOrDigit(character) ? character : '_');
            return text.ToString();
        }

        static IEnumerator Shot(string name, Vector3 position, Vector3 lookAt, float fieldOfView)
        {
            if (s_ShotCamera == null)
            {
                var cameraObject = new GameObject("Laser Pointer Check Camera") { hideFlags = HideFlags.HideAndDontSave };
                s_ShotCamera = cameraObject.AddComponent<Camera>();
                s_ShotCamera.enabled = false;
                s_ShotCamera.nearClipPlane = 0.03f;
                s_ShotCamera.farClipPlane = 80f;
                s_ShotCamera.clearFlags = CameraClearFlags.SolidColor;
                s_ShotCamera.backgroundColor = Color.black;
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
                s_ShotTexture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                s_ShotReadback = new Texture2D(s_ShotTexture.width, s_ShotTexture.height, TextureFormat.RGB24, false);
            }

            s_ShotCamera.fieldOfView = fieldOfView;
            s_ShotCamera.transform.position = position;
            s_ShotCamera.transform.LookAt(lookAt);
            // One frame, so everything that follows the hand has been drawn at its new place.
            yield return null;

            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = s_ShotTexture };
            if (RenderPipeline.SupportsRenderRequest(s_ShotCamera, request))
                RenderPipeline.SubmitRenderRequest(s_ShotCamera, request);
            else
            {
                s_ShotCamera.targetTexture = s_ShotTexture;
                s_ShotCamera.Render();
                s_ShotCamera.targetTexture = null;
            }

            var previous = RenderTexture.active;
            RenderTexture.active = s_ShotTexture;
            s_ShotReadback.ReadPixels(new Rect(0, 0, s_ShotTexture.width, s_ShotTexture.height), 0, 0);
            s_ShotReadback.Apply();
            RenderTexture.active = previous;
            Directory.CreateDirectory(ShotsFolder);
            File.WriteAllBytes(Path.Combine(ShotsFolder, $"{s_Scene}_{name}.png"), s_ShotReadback.EncodeToPNG());
        }

        static void ReleaseShotCamera()
        {
            if (s_ShotCamera == null)
                return;

            Object.DestroyImmediate(s_ShotReadback);
            s_ShotTexture.Release();
            Object.DestroyImmediate(s_ShotTexture);
            Object.DestroyImmediate(s_ShotCamera.gameObject);
            s_ShotCamera = null;
        }
    }
}
