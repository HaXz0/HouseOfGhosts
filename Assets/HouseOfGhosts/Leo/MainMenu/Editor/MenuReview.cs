using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Tools / House of Ghosts / Menu / Review Menus (play mode, no headset).
    /// Opens Leo's scenes in play mode, measures every menu page as the player would meet it (distance, angular size,
    /// text that overflows or was shrunk, controls outside the panel, colliders between the eye and a button, ray reach)
    /// at standing and seated eye height, with normal and large text, and renders pictures from the player's eye.
    /// Writes only outside Assets: the report and pictures go to the folder in the HOG_REVIEW_OUT environment variable,
    /// or Library/MenuReview. PlayerPrefs it changes are restored when it finishes.
    /// This is a desktop measurement. It cannot show comfort in a headset.
    /// </summary>
    [InitializeOnLoad]
    public static class MenuReview
    {
        const string k_Running = "HoG.MenuReview.Running";
        const string k_Queue = "HoG.MenuReview.Queue";
        const string k_Backup = "HoG.MenuReview.Backup";
        public const float StandingEye = 1.65f;
        public const float SeatedEye = 1.15f;
        const float k_RayReach = 5f;

        static readonly string[] k_Scenes =
        {
            "Assets/HouseOfGhosts/Scenes/LeoScenes/MainMenu.unity",
            "Assets/HouseOfGhosts/Scenes/LeoScenes/TrainingFacility.unity",
        };

        // Keys the review may change; backed up and restored.
        static readonly string[] k_Keys =
        {
            "HouseOfGhosts.Settings.LargeText", "HouseOfGhosts.Onboarding.Completed", "HouseOfGhosts.Settings.ReduceMenuMotion",
            "HouseOfGhosts.Onboarding.Version",
        };

        static readonly Stack<IEnumerator> s_Stack = new Stack<IEnumerator>();
        static readonly StringBuilder s_Report = new StringBuilder();
        static bool s_Started;
        static string s_Scene;
        static Camera s_ShotCamera;
        static RenderTexture s_ShotTexture;
        static Texture2D s_ShotReadback;
        public static int Problems { get; private set; }

        public static string Folder
        {
            get
            {
                var custom = Environment.GetEnvironmentVariable("HOG_REVIEW_OUT");
                return string.IsNullOrEmpty(custom) ? Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "MenuReview") : custom;
            }
        }

        static string ReportPath => Path.Combine(Folder, "Review.txt");

        static MenuReview()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (SessionState.GetBool(k_Running, false))
                EditorApplication.update += Update;
        }

        [MenuItem("Tools/House of Ghosts/Menu/Review Menus (play mode)", priority = 12)]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Begin();
        }

        /// <summary>Batch entry: -executeMethod HouseOfGhosts.Menu.EditorTools.MenuReview.RunBatch (without -quit).</summary>
        public static void RunBatch() => Begin();

        static void Begin()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(ReportPath, $"Menu review, Unity {Application.unityVersion}, {DateTime.Now:yyyy-MM-dd HH:mm}, editor play mode without a headset\n");
            var backup = new StringBuilder();
            foreach (var key in k_Keys)
                backup.Append(key).Append('=').Append(PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key).ToString() : "-").Append('\n');
            SessionState.SetString(k_Backup, backup.ToString());
            SessionState.SetString(k_Queue, string.Join("\n", k_Scenes));
            SessionState.SetInt("HoG.MenuReview.Problems", 0);
            Next();
        }

        static void Next()
        {
            var queue = SessionState.GetString(k_Queue, string.Empty);
            if (string.IsNullOrEmpty(queue))
            {
                Finish();
                return;
            }
            var split = queue.IndexOf('\n');
            var scene = split < 0 ? queue : queue.Substring(0, split);
            SessionState.SetString(k_Queue, split < 0 ? string.Empty : queue.Substring(split + 1));
            if (!File.Exists(scene))
            {
                Next();
                return;
            }
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            SessionState.SetBool(k_Running, true);
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(k_Running, false))
            {
                SessionState.SetBool(k_Running, false);
                EditorApplication.delayCall += Next;
            }
        }

        static void Finish()
        {
            foreach (var line in SessionState.GetString(k_Backup, string.Empty).Split('\n'))
            {
                var eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;
                var key = line.Substring(0, eq);
                var value = line.Substring(eq + 1);
                if (value == "-") PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetInt(key, int.Parse(value));
            }
            PlayerPrefs.Save();
            var problems = SessionState.GetInt("HoG.MenuReview.Problems", 0);
            File.AppendAllText(ReportPath, $"\nReview finished: {problems} problem(s) flagged.\n");
            Debug.Log("[MenuReview] " + File.ReadAllText(ReportPath));
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        static void Update()
        {
            if (!EditorApplication.isPlaying)
                return;
            if (!s_Started)
            {
                s_Started = true;
                s_Report.Clear();
                s_Stack.Clear();
                Problems = SessionState.GetInt("HoG.MenuReview.Problems", 0);
                s_Scene = SceneManager.GetActiveScene().name;
                s_Report.AppendLine().AppendLine("==== Scene " + s_Scene);
                s_Stack.Push(s_Scene == "MainMenu" ? MainMenuScenario() : PauseScenario());
            }

            var more = false;
            try
            {
                more = Step();
            }
            catch (Exception exception)
            {
                Flag("runner exception: " + exception);
            }
            if (more)
                return;

            EditorApplication.update -= Update;
            s_Started = false;
            ReleaseCamera();
            File.AppendAllText(ReportPath, s_Report.ToString());
            SessionState.SetInt("HoG.MenuReview.Problems", Problems);
            EditorApplication.ExitPlaymode();
        }

        static bool Step()
        {
            while (s_Stack.Count > 0)
            {
                var top = s_Stack.Peek();
                if (!top.MoveNext())
                {
                    s_Stack.Pop();
                    continue;
                }
                if (top.Current is IEnumerator nested)
                {
                    s_Stack.Push(nested);
                    continue;
                }
                return true;
            }
            return false;
        }

        static IEnumerator Wait(float seconds)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
                yield return null;
        }

        static void Line(string text) => s_Report.AppendLine(text);

        static void Flag(string text)
        {
            Problems++;
            s_Report.AppendLine("  PROBLEM  " + text);
        }

        // ---------- Scenarios ----------

        static IEnumerator MainMenuScenario()
        {
            PlayerPrefs.SetInt("HouseOfGhosts.Settings.ReduceMenuMotion", 1);
            yield return Wait(2.2f);
            var origin = Object.FindFirstObjectByType<XROrigin>();
            var menu = Object.FindFirstObjectByType<HauntedMainMenu>();
            if (origin == null || menu == null || menu.Navigator == null)
            {
                Flag("main menu or XR Origin missing");
                yield break;
            }

            var floor = origin.transform.position;
            var head = origin.Camera.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            Line($"Rig floor {Fmt(floor)}, runtime camera {Fmt(head.position)} (eye {head.position.y - floor.y:0.00} m above rig floor), facing {Fmt(forward)}");
            var canvas = menu.Navigator.GetComponent<Canvas>();
            var sign = Object.FindFirstObjectByType<MenuSignPlacement>();
            foreach (var eye in new[] { StandingEye, SeatedEye })
            {
                var eyePos = new Vector3(head.position.x, floor.y + eye, head.position.z);
                Line($"-- Eye height {eye:0.00} m ({(eye > 1.4f ? "standing" : "seated")})");
                // The sign adapts to the eye height once per arrival; do what the headset would report.
                head.position = eyePos;
                if (sign != null)
                {
                    sign.PlaceNow();
                    Line($"  sign board centre {sign.LastCentre:0.00} m above the ground for eye height {sign.LastEyeHeight:0.00} m");
                }
                yield return null;
                MeasureCanvas(canvas, eyePos);
                yield return Shot($"entrance_{(eye > 1.4f ? "standing" : "seated")}", eyePos, eyePos + forward, 96f);
                // What the player sees looking at the sign (about 15 degrees down), at headset field of view.
                yield return Shot($"entrance_{(eye > 1.4f ? "standing" : "seated")}_sign", eyePos, canvas.transform.position, 90f);
            }
            head.position = new Vector3(head.position.x, floor.y + StandingEye, head.position.z);
            if (sign != null)
                sign.PlaceNow();
            yield return null;

            var standingEye = new Vector3(head.position.x, floor.y + StandingEye, head.position.z);
            yield return ReviewPages(menu.Navigator, standingEye, "normal");

            // Large text: toggled the same way the settings page does it.
            MenuSettings.LargeText = true;
            var rebuild = typeof(HauntedMainMenu).GetMethod("Rebuild", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            rebuild?.Invoke(menu, new object[] { "main" });
            yield return Wait(0.5f);
            yield return ReviewPages(menu.Navigator, standingEye, "large");
            MenuSettings.LargeText = false;
        }

        static IEnumerator PauseScenario()
        {
            PlayerPrefs.SetInt("HouseOfGhosts.Settings.ReduceMenuMotion", 1);
            yield return Wait(2.5f);
            var origin = Object.FindFirstObjectByType<XROrigin>();
            var pause = Object.FindFirstObjectByType<PauseMenuController>(FindObjectsInactive.Include);
            if (origin == null || pause == null)
            {
                Flag("pause menu or XR Origin missing in " + s_Scene);
                yield break;
            }
            var head = origin.Camera.transform;
            yield return Shot("arrival", head.position, head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up), 96f);
            pause.Open();
            yield return Wait(0.6f);
            var navigator = pause.GetComponentInChildren<MenuNavigator>(true);
            if (navigator == null)
            {
                Flag("pause navigator missing");
                yield break;
            }
            Line($"  pause placed {pause.LastPlacementDistance:0.00} m away (moved for obstacles: {pause.LastPlacementBlocked}); input scope: {pause.InputScope.InteractorCount} controllers, {pause.InputScope.BlockedPanelCount} other panels blocked");
            yield return ReviewPages(navigator, head.position, "pause-normal");

            // Large Text: rebuilt the same way the settings toggle does it, page and history kept.
            MenuSettings.LargeText = true;
            var rebuild = typeof(PauseMenuController).GetMethod("Rebuild", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            rebuild?.Invoke(pause, new object[] { PauseMenuController.RootId });
            yield return Wait(0.5f);
            navigator = pause.GetComponentInChildren<MenuNavigator>(true);
            yield return ReviewPages(navigator, head.position, "pause-large");
            MenuSettings.LargeText = false;
            rebuild?.Invoke(pause, new object[] { PauseMenuController.RootId });
            yield return Wait(0.3f);
            pause.Close();
            yield return Wait(0.3f);
            if (GamePause.IsPaused || Mathf.Approximately(Time.timeScale, 0f))
                Flag("game still paused after Close()");
            if (pause.InputScope.Active || PauseInputScope.UiOnly)
                Flag("pause input scope still active after Close()");

            // Near a wall: walk the head up to the closest wall ahead and open the pause menu there.
            var flatForward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            GameObject testWall = null;
            if (!Physics.Raycast(head.position, flatForward, out var wall, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // Nothing with a collider ahead: put a temporary test wall 1.2 m in front of the eyes.
                testWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                testWall.name = "Review test wall";
                testWall.transform.position = head.position + flatForward * 1.2f;
                testWall.transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
                testWall.transform.localScale = new Vector3(4f, 3f, 0.1f);
                Physics.SyncTransforms();
                Physics.Raycast(head.position, flatForward, out wall, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            if (wall.collider != null)
            {
                head.position = wall.point - flatForward * 0.45f;
                Line($"-- Pause opened 0.45 m in front of '{wall.collider.name}'");
                pause.Open();
                yield return Wait(0.5f);
                var panel = pause.GetComponentInChildren<Canvas>(true);
                var gap = panel != null ? Vector3.Dot(panel.transform.position - head.position, flatForward) : -1f;
                Line($"  placed {pause.LastPlacementDistance:0.00} m away, moved for obstacles: {pause.LastPlacementBlocked}, panel {gap:0.00} m ahead of the eyes");
                if (panel != null && Physics.Linecast(head.position, panel.transform.position, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    Flag("pause panel placed behind a wall");
                yield return Shot("pause-near-wall", head.position, panel != null ? panel.transform.position : head.position + flatForward, 90f);
                pause.Close();
                yield return Wait(0.3f);
            }
            else
            {
                Flag("near-wall pause test could not run (no wall found and the test wall did not register)");
            }
            if (testWall != null)
                Object.DestroyImmediate(testWall);

            // 20 pause/resume cycles: time scale, audio and controllers must come back every time.
            for (var i = 0; i < 20; i++)
            {
                pause.Open();
                yield return null;
                pause.Close();
                yield return null;
            }
            yield return Wait(0.5f);
            if (GamePause.IsPaused || !Mathf.Approximately(Time.timeScale, 1f) || AudioListener.pause || PlayerComfortRig.LocomotionSuppressed && s_Scene != "MainMenu")
                Flag($"after 20 pause/resume cycles: paused={GamePause.IsPaused} timeScale={Time.timeScale} audioPaused={AudioListener.pause} locomotionLocked={PlayerComfortRig.LocomotionSuppressed}");
            else
                Line("  20 pause/resume cycles: clean (time, audio, movement and controllers restored)");
        }

        static IEnumerator ReviewPages(MenuNavigator navigator, Vector3 eye, string label)
        {
            var canvas = navigator.GetComponent<Canvas>();
            var pages = new List<MenuPage>(navigator.GetComponentsInChildren<MenuPage>(true));
            var start = navigator.Current != null ? navigator.Current.Id : null;
            foreach (var page in pages)
            {
                navigator.Show(page.Id);
                yield return Wait(0.35f);
                Line($"-- Page '{page.Id}' ({label})");
                AuditPage(canvas, page, eye);
                var center = canvas.transform.position;
                yield return Shot($"{label}_{page.Id}", eye, center, 70f);
            }
            if (start != null)
                navigator.ShowRoot(start);
        }

        // ---------- Measurements ----------

        static void MeasureCanvas(Canvas canvas, Vector3 eye)
        {
            var rect = (RectTransform)canvas.transform;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var center = (corners[0] + corners[2]) * 0.5f;
            var distance = Vector3.Distance(eye, center);
            var width = Vector3.Distance(corners[0], corners[3]);
            var horizontal = Vector3.Angle(Flat(corners[0] - eye), Flat(corners[3] - eye));
            var top = Elevation(eye, (corners[1] + corners[2]) * 0.5f);
            var bottom = Elevation(eye, (corners[0] + corners[3]) * 0.5f);
            Line($"  canvas '{canvas.name}': centre {Fmt(center)}, {width:0.00} m wide, {distance:0.00} m from the eye, {horizontal:0.0}° wide, top {top:+0;-0}° / bottom {bottom:+0;-0}° from eye level");
            Line($"  world corners BL {Fmt(corners[0])} TL {Fmt(corners[1])} TR {Fmt(corners[2])} BR {Fmt(corners[3])}");
            if (top > 25f) Flag($"top edge {top:0}° above eye level (neck strain)");
            if (bottom < -40f) Flag($"bottom edge {bottom:0}° below eye level");
        }

        static void AuditPage(Canvas canvas, MenuPage page, Vector3 eye)
        {
            var panelRect = (RectTransform)canvas.transform;
            var panelCorners = new Vector3[4];
            panelRect.GetWorldCorners(panelCorners);
            var texts = page.GetComponentsInChildren<TMP_Text>(false);
            var shrunk = 0;
            var smallest = float.MaxValue;
            foreach (var text in texts)
            {
                if (!text.isActiveAndEnabled || string.IsNullOrEmpty(text.text))
                    continue;
                text.ForceMeshUpdate();
                smallest = Mathf.Min(smallest, text.fontSize);
                if (text.isTextOverflowing || text.isTextTruncated)
                    Flag($"text overflows: '{Short(text.text)}' in {NodePath(text.transform)} ({text.fontSize:0.#} units)");
                else if (text.enableAutoSizing && text.fontSize < text.fontSizeMax - 0.5f)
                {
                    shrunk++;
                    Line($"  note: shrunk to {text.fontSize / text.fontSizeMax:P0}: '{Short(text.text)}'");
                }
            }

            var corners = new Vector3[4];
            var controls = page.GetComponentsInChildren<Selectable>(false);
            var interactable = 0;
            foreach (var control in controls)
            {
                if (!control.isActiveAndEnabled)
                    continue;
                var rect = (RectTransform)control.transform;
                rect.GetWorldCorners(corners);
                if (!Inside(panelRect, corners))
                {
                    // On a page that scrolls this is expected: the control is further down the list.
                    var scroll = control.GetComponentInParent<ScrollRect>();
                    if (scroll != null && scroll.enabled && scroll.vertical)
                        Line($"  note: below the fold (reached by scrolling): {NodePath(control.transform)}");
                    else
                        Flag($"control outside the panel: {NodePath(control.transform)}");
                }
                if (!control.IsInteractable())
                    continue;
                interactable++;
                var target = (corners[0] + corners[2]) * 0.5f;
                foreach (var hand in new[] { -0.22f, 0.22f })
                {
                    var origin = eye + Vector3.down * 0.38f + Flat(panelRect.right).normalized * hand + Flat(panelRect.forward).normalized * 0.25f;
                    var toTarget = target - origin;
                    if (toTarget.magnitude > k_RayReach)
                        Flag($"{(hand < 0 ? "left" : "right")} ray too short for {NodePath(control.transform)} ({toTarget.magnitude:0.0} m)");
                    if (Physics.Raycast(origin, toTarget.normalized, out var hit, toTarget.magnitude - 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        Flag($"{(hand < 0 ? "left" : "right")} ray to {NodePath(control.transform)} blocked by '{hit.collider.name}' at {hit.distance:0.00} m");
                }
            }

            // The smallest text's angular height: TMP font size is roughly the em height in canvas units.
            var unit = panelRect.lossyScale.x;
            var distance = Vector3.Distance(eye, panelRect.position);
            var angle = smallest < float.MaxValue ? Mathf.Atan2(smallest * unit, distance) * Mathf.Rad2Deg * 60f : 0f;
            Line($"  {interactable} usable controls, {texts.Length} texts, {shrunk} shrunk, smallest text {smallest:0.#} units = {angle:0} arc-minutes at {distance:0.00} m");
        }

        static bool Inside(RectTransform panel, Vector3[] worldCorners)
        {
            var rect = panel.rect;
            foreach (var corner in worldCorners)
            {
                var local = panel.InverseTransformPoint(corner);
                if (local.x < rect.xMin - 1f || local.x > rect.xMax + 1f || local.y < rect.yMin - 1f || local.y > rect.yMax + 1f)
                    return false;
            }
            return true;
        }

        static float Elevation(Vector3 eye, Vector3 point)
        {
            var to = point - eye;
            return Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static string Fmt(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";
        static string Short(string text) => text.Length > 40 ? text.Substring(0, 40).Replace('\n', ' ') + "…" : text.Replace('\n', ' ');

        static string NodePath(Transform transform)
        {
            var name = transform.name;
            var parent = transform.parent;
            for (var depth = 0; depth < 2 && parent != null; depth++, parent = parent.parent)
                name = parent.name + "/" + name;
            return name;
        }

        // ---------- Pictures ----------

        static IEnumerator Shot(string name, Vector3 position, Vector3 lookAt, float verticalFov)
        {
            if (s_ShotCamera == null)
            {
                var cameraObject = new GameObject("Menu Review Camera") { hideFlags = HideFlags.HideAndDontSave };
                s_ShotCamera = cameraObject.AddComponent<Camera>();
                s_ShotCamera.enabled = false;
                s_ShotCamera.nearClipPlane = 0.03f;
                s_ShotCamera.farClipPlane = 120f;
                var main = Camera.main;
                if (main != null)
                {
                    s_ShotCamera.clearFlags = main.clearFlags;
                    s_ShotCamera.backgroundColor = main.backgroundColor;
                }
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
                s_ShotTexture = new RenderTexture(1400, 1200, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                s_ShotReadback = new Texture2D(s_ShotTexture.width, s_ShotTexture.height, TextureFormat.RGB24, false);
            }
            s_ShotCamera.fieldOfView = verticalFov;
            s_ShotCamera.transform.position = position;
            s_ShotCamera.transform.LookAt(lookAt);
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
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(System.IO.Path.Combine(Folder, $"{s_Scene}_{name}.png"), s_ShotReadback.EncodeToPNG());
        }

        static void ReleaseCamera()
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
