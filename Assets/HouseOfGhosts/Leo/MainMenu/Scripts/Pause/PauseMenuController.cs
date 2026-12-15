using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Optional extra information for the pause menu, offered by the scene the player is in (e.g. training shows the
    /// current module and objective). Set <see cref="PauseMenuController.Context"/> while the scene is running.
    /// </summary>
    public interface IPauseContext
    {
        /// <summary>Short heading, e.g. "Training paused". Null keeps "Paused".</summary>
        string PauseTitle { get; }
        /// <summary>One or two lines about where the player is, e.g. the module and objective. Null hides the line.</summary>
        string PauseDetail { get; }
        /// <summary>Label of the main button, e.g. "Resume training". Null keeps "Resume".</summary>
        string ResumeLabel { get; }
    }

    /// <summary>
    /// Reusable VR pause menu for gameplay scenes, in the same style as the main menu.
    /// <list type="bullet">
    /// <item>Left controller menu button (Escape in the Editor): pressing it opens the menu straight away. While open, a
    /// short press closes it (on release, so the same press can never open and close it) and holding it for
    /// <see cref="holdToRecenter"/> seconds brings the menu back in front of you.</item>
    /// <item>Opens by itself when the headset is taken off; it never resumes by itself.</item>
    /// <item>It is placed in free space in front of the player (it backs off from walls and furniture) and then stays put
    /// in the world; it does not chase the head.</item>
    /// <item>While open, only the pause menu takes controller input (see <see cref="PauseInputScope"/>): either hand
    /// can click, also while holding an object, and nothing behind the menu reacts.</item>
    /// </list>
    /// Pausing goes through <see cref="GamePause"/>; settings are the same pages and data as the main menu.
    /// Added at runtime by <see cref="PauseMenuBootstrap"/> only to scenes whose catalog entry asks for it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenuController : MonoBehaviour
    {
        public const string RootId = "main";
        public const string LeaveId = "leave";

        [SerializeField] Vector2 designSize = new Vector2(960f, 820f);
        [Tooltip("Menu width in metres.")]
        [SerializeField, Min(0.3f)] float worldWidth = 0.9f;
        [Tooltip("Preferred distance from the eyes in metres. The menu comes closer when something is in the way.")]
        [SerializeField, Min(0.4f)] float distance = 1.0f;
        [Tooltip("Closest the menu may come when the player stands right in front of a wall.")]
        [SerializeField, Min(0.3f)] float minimumDistance = 0.55f;
        [Tooltip("Menu centre relative to eye height, in metres (negative = slightly below the eyes, more comfortable).")]
        [SerializeField] float heightOffset = -0.12f;
        [Tooltip("Hold the menu button this long (seconds) to bring an open menu back in front of you.")]
        [SerializeField, Min(0.2f)] float holdToRecenter = 0.6f;
        [Tooltip("Extra bindings besides the left controller menu button.")]
        [SerializeField] string[] extraBindings = { "<Keyboard>/escape" };
        [SerializeField] bool pauseWhenHeadsetRemoved = true;

        /// <summary>Scene-specific information shown on the pause page (set by training, cleared on scene change).</summary>
        public static IPauseContext Context { get; set; }

        /// <summary>The pause menu of the current scene, if it has one.</summary>
        public static PauseMenuController Instance { get; private set; }

        static readonly Collider[] s_Overlaps = new Collider[16];

        readonly PauseInputScope m_InputScope = new PauseInputScope();
        MenuContext m_Context;
        SettingsPages m_Settings;
        Canvas m_Canvas;
        InputAction m_PauseAction;
        bool m_Open;
        bool m_Leaving;
        Camera m_Camera;
        TMP_Text m_Title;
        TMP_Text m_Detail;
        MenuButton m_ResumeButton;
        float m_PressStart = -1f;
        bool m_PressOpenedMenu;
        bool m_PressRecentered;
        float m_NextScopeRefresh;

        public bool IsOpen => m_Open;

        /// <summary>Where the menu was last placed and how far it had to back off (for tests and the review tool).</summary>
        public float LastPlacementDistance { get; private set; }
        public bool LastPlacementBlocked { get; private set; }

        void Awake()
        {
            Instance = this;
            m_PauseAction = new InputAction("House of Ghosts Pause", InputActionType.Button);
            m_PauseAction.AddBinding("<XRController>{LeftHand}/menuButton");
            if (extraBindings != null)
            {
                foreach (var binding in extraBindings)
                {
                    if (!string.IsNullOrWhiteSpace(binding))
                        m_PauseAction.AddBinding(binding);
                }
            }
            m_PauseAction.started += OnPauseDown;
            m_PauseAction.canceled += OnPauseUp;
        }

        void OnEnable() => m_PauseAction?.Enable();

        void OnDisable()
        {
            m_PauseAction?.Disable();
            m_PressStart = -1f;
        }

        IEnumerator Start()
        {
            m_Camera = Camera.main;
            var rig = PlayerComfortRig.FindInScene();
            var comfort = rig.LoadSettings();
            MenuSettings.BindComfort(comfort);
            m_Context = new MenuContext
            {
                Host = this,
                Rig = rig,
                Arms = FindFirstObjectByType<ArmsVRController>(),
                InGame = true,
                RequestRebuild = Rebuild,
            };
            BuildMenu();

            // Scenes without the wrist menu have no comfort vignette yet; add one so the comfort settings work there too.
            yield return null;
            if (FindFirstObjectByType<TunnelingVignetteController>() == null)
            {
                var config = MenuRuntimeConfig.Load();
                if (config != null && config.vignettePrefab != null && m_Camera != null)
                    rig.CreateVignette(config.vignettePrefab, m_Camera.transform, comfort);
            }
        }

        void Update()
        {
            GamePause.Tick();
            if (!m_Open)
                return;

            // Hold while open: bring the menu back in front of you (once per press).
            if (m_PressStart >= 0f && !m_PressOpenedMenu && !m_PressRecentered && Time.unscaledTime - m_PressStart >= holdToRecenter)
            {
                m_PressRecentered = true;
                Recenter();
                MenuFeedback.Sound(MenuSound.Hover);
            }

            // A controller that was switched off or reconnected while paused still gets the UI-only setup.
            if (Time.unscaledTime >= m_NextScopeRefresh)
            {
                m_NextScopeRefresh = Time.unscaledTime + 1f;
                m_InputScope.Refresh();
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (m_PauseAction != null)
            {
                m_PauseAction.started -= OnPauseDown;
                m_PauseAction.canceled -= OnPauseUp;
                m_PauseAction.Dispose();
                m_PauseAction = null;
            }
            m_Settings?.Dispose();
            m_InputScope.End();
            if (m_Open && !m_Leaving)
            {
                m_Context?.Rig?.RestoreLocomotion(this);
                GamePause.ForceResume();
            }
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && pauseWhenHeadsetRemoved)
                AutoPause();
            // A press that was going on when focus left never gets its release; forget it.
            m_PressStart = -1f;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (pauseWhenHeadsetRemoved)
                    AutoPause();
                MenuSettings.SaveNow();
            }
            m_PressStart = -1f;
        }

        /// <summary>Headset off / focus lost. Opens the menu if needed; never resumes, never stacks.</summary>
        public void AutoPause()
        {
            if (m_Open || m_Context == null || m_Leaving || TransitionBusy)
                return;
            Open(RootId, PauseSource.Automatic);
        }

        static bool TransitionBusy => SceneTransitionService.Busy;

        void OnPauseDown(InputAction.CallbackContext context)
        {
            if (m_Context == null || m_Leaving)
                return;
            m_PressStart = Time.unscaledTime;
            m_PressRecentered = false;
            m_PressOpenedMenu = false;
            if (!m_Open && !TransitionBusy)
            {
                Open();
                m_PressOpenedMenu = true;
            }
        }

        void OnPauseUp(InputAction.CallbackContext context)
        {
            var pressed = m_PressStart >= 0f;
            m_PressStart = -1f;
            if (!pressed || !m_Open || m_Leaving || m_PressOpenedMenu || m_PressRecentered)
                return;

            // Short press while open: close a dialog first, then the menu.
            if (m_Context.Dialog != null && m_Context.Dialog.IsOpen)
                m_Context.Dialog.Close();
            else
                Close();
        }

        // ---------- Open / close ----------

        public void Open() => Open(RootId, PauseSource.Player);

        /// <summary>Opens the pause menu straight on the settings, with Back leading to the pause page.</summary>
        public void OpenSettings() => Open(SettingsPages.HubId, PauseSource.Player);

        /// <summary>
        /// Opens the menu on <paramref name="pageId"/> (with the pause page as Back history). When it is already open it
        /// just shows that page.
        /// </summary>
        public void Open(string pageId, PauseSource source)
        {
            if (m_Context == null || m_Leaving)
                return;
            if (m_Open)
            {
                if (pageId != RootId)
                    ShowFromRoot(pageId);
                return;
            }

            m_Open = true;
            GamePause.Pause(source);
            // After GamePause.Pause so the wrist menu has already closed and released its own lock.
            m_Context.Rig?.SuppressLocomotion(this);
            m_Canvas.gameObject.SetActive(true);
            Recenter();
            m_InputScope.Begin(m_Canvas.transform);
            m_NextScopeRefresh = Time.unscaledTime + 1f;
            RefreshRootPage();
            ShowFromRoot(pageId);
            m_Settings.RefreshAll();
            MenuButton.BlockInput(0.3f);
            MenuFeedback.Sound(MenuSound.Select);
        }

        void ShowFromRoot(string pageId)
        {
            m_Context.Navigator.ShowRoot(RootId);
            if (!string.IsNullOrEmpty(pageId) && pageId != RootId)
                m_Context.Navigator.Show(pageId);
        }

        public void Close()
        {
            if (!m_Open)
                return;
            m_Settings?.CancelCalibration();
            if (m_Context.Dialog != null)
                m_Context.Dialog.Close();
            m_Context.Navigator.HideAll();
            m_Canvas.gameObject.SetActive(false);
            m_InputScope.End();
            m_Context.Rig?.RestoreLocomotion(this);
            m_Open = false;
            MenuFeedback.Sound(MenuSound.Back);
            GamePause.Resume();
            if (MenuSettings.HasPendingSave)
                MenuSettings.SaveNow();
        }

        /// <summary>
        /// Places the menu in front of the player's current view, level and upright, in free space: it tries the
        /// preferred distance first, then a little to either side, then closer, and never puts the panel inside or
        /// behind a wall. When there is no free space at all it uses the closest distance straight ahead.
        /// </summary>
        public void Recenter()
        {
            if (m_Camera == null)
                m_Camera = Camera.main;
            if (m_Camera == null || m_Canvas == null)
                return;
            var head = m_Camera.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();

            var ignoreRoot = head.root;
            var halfSize = PanelHalfExtents(1f);
            var eye = head.position;
            float[] yaws = { 0f, -20f, 20f, -40f, 40f };
            var placed = false;
            for (var step = 0; step < 6 && !placed; step++)
            {
                var d = Mathf.Lerp(distance, minimumDistance, step / 5f);
                foreach (var yaw in yaws)
                {
                    var direction = Quaternion.AngleAxis(yaw, Vector3.up) * forward;
                    var center = eye + direction * d + Vector3.up * heightOffset;
                    if (!IsFree(eye, center, direction, halfSize, ignoreRoot))
                        continue;
                    Place(center, direction, 1f);
                    LastPlacementDistance = d;
                    LastPlacementBlocked = step > 0 || yaw != 0f;
                    placed = true;
                    break;
                }
            }
            if (!placed)
            {
                // Pressed up against a wall: bring the menu in front of the wall, closer than usual, and make it
                // smaller by the same factor so it looks the same size and stays readable (never inside the wall).
                var room = minimumDistance;
                if (TryNearestObstacle(eye, forward, minimumDistance + 0.1f, ignoreRoot, out var wallDistance))
                    room = Mathf.Clamp(wallDistance - 0.08f, k_ClosestDistance, minimumDistance);
                var scale = room / distance;
                Place(eye + forward * room + Vector3.up * heightOffset * scale, forward, scale);
                LastPlacementDistance = room;
                LastPlacementBlocked = true;
            }
        }

        const float k_ClosestDistance = 0.3f;

        static bool TryNearestObstacle(Vector3 eye, Vector3 forward, float maxDistance, Transform ignoreRoot, out float nearest)
        {
            nearest = float.MaxValue;
            var count = Physics.RaycastNonAlloc(eye, forward, s_Hits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (IsPlayer(s_Hits[i].collider, ignoreRoot))
                    continue;
                nearest = Mathf.Min(nearest, s_Hits[i].distance);
            }
            return nearest < float.MaxValue;
        }

        void Place(Vector3 center, Vector3 direction, float scale)
        {
            m_Canvas.transform.SetPositionAndRotation(center, Quaternion.LookRotation(direction, Vector3.up));
            m_Canvas.transform.localScale = Vector3.one * (worldWidth / designSize.x * scale);
        }

        Vector3 PanelHalfExtents(float scale)
        {
            var width = worldWidth * scale;
            var height = width * designSize.y / designSize.x;
            // A few centimetres of margin so the panel does not touch the wall it is close to.
            return new Vector3(width * 0.5f + 0.04f, height * 0.5f + 0.04f, 0.06f);
        }

        static bool IsFree(Vector3 eye, Vector3 center, Vector3 direction, Vector3 halfSize, Transform ignoreRoot)
        {
            var rotation = Quaternion.LookRotation(direction, Vector3.up);
            var count = Physics.OverlapBoxNonAlloc(center, halfSize, s_Overlaps, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!IsPlayer(s_Overlaps[i], ignoreRoot))
                    return false;
            }
            // Nothing solid between the eyes and the panel (centre and both edges).
            var right = rotation * Vector3.right * (halfSize.x - 0.05f);
            if (Blocked(eye, center, ignoreRoot) || Blocked(eye, center - right, ignoreRoot) || Blocked(eye, center + right, ignoreRoot))
                return false;
            return true;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[8];

        static bool Blocked(Vector3 from, Vector3 to, Transform ignoreRoot)
        {
            var delta = to - from;
            var count = Physics.RaycastNonAlloc(from, delta.normalized, s_Hits, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!IsPlayer(s_Hits[i].collider, ignoreRoot))
                    return true;
            }
            return false;
        }

        static bool IsPlayer(Collider collider, Transform playerRoot)
        {
            if (collider == null)
                return true;
            if (playerRoot != null && collider.transform.IsChildOf(playerRoot))
                return true;
            // Objects the player holds move with the hands; they never block the menu.
            var interactable = collider.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>();
            return interactable != null && interactable.isSelected;
        }

        // ---------- Construction ----------

        void BuildMenu()
        {
            var theme = MenuTheme.Current;
            var builder = new MenuBuilder(theme, MenuSettings.TextScale);
            m_Canvas = builder.CreateWorldCanvas("Pause Menu Canvas", transform, designSize, worldWidth, m_Camera, 30);
            var root = (RectTransform)m_Canvas.transform;
            var panel = builder.Panel(root, "Panel", designSize);
            MenuBuilder.Stretch(panel, 0f);
            var pages = MenuBuilder.Rect("Pages", panel);
            MenuBuilder.Stretch(pages, 0f);

            var navigator = root.gameObject.AddComponent<MenuNavigator>();
            navigator.Initialize(theme);
            m_Context.Builder = builder;
            m_Context.Navigator = navigator;
            m_Context.PagesRoot = pages;

            var footer = builder.Text(panel, "Footer Hint", "", theme.captionSize, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Center);
            footer.enableWordWrapping = true;
            MenuBuilder.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(designSize.x - 120f, 64f));
            m_Context.Footer = footer;
            m_Context.SetDefaultFooter("Menu button: resume.  Hold it: bring this menu in front of you.");
            m_Context.Dialog = MenuDialog.Create(builder, root, navigator);

            BuildRootPage();
            BuildLeavePage();
            m_Settings = new SettingsPages(m_Context);
            m_Settings.Build();
            InfoPages.BuildHowToPlay(m_Context, Back);
            m_Context.WireHints(root);
            m_Canvas.gameObject.SetActive(false);
        }

        /// <summary>Large Text changed: rebuild every page and come back to exactly the same page and Back history.</summary>
        void Rebuild(string pageId)
        {
            var wasOpen = m_Open;
            var path = wasOpen && m_Context.Navigator != null ? m_Context.Navigator.CurrentPath() : null;
            m_Settings?.Dispose();
            var position = m_Canvas != null ? m_Canvas.transform.position : Vector3.zero;
            var rotation = m_Canvas != null ? m_Canvas.transform.rotation : Quaternion.identity;
            if (m_Canvas != null)
            {
                m_InputScope.End();
                Destroy(m_Canvas.gameObject);
            }
            BuildMenu();
            if (!wasOpen)
                return;
            m_Canvas.gameObject.SetActive(true);
            m_Canvas.transform.SetPositionAndRotation(position, rotation);
            m_InputScope.Begin(m_Canvas.transform);
            RefreshRootPage();
            if (path == null || !m_Context.Navigator.ShowPath(path))
                ShowFromRoot(pageId);
            m_Settings.RefreshAll();
        }

        void BuildRootPage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, RootId, "Paused", null, null);
            var titleTransform = page.Content.Find("Title");
            m_Title = titleTransform != null ? titleTransform.GetComponent<TMP_Text>() : null;
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 14f;

            m_Detail = b.Text(column, "Context", "", theme.bodySize, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Center);
            m_Detail.enableWordWrapping = true;
            MenuBuilder.AddLayout(m_Detail.rectTransform, 84f);

            m_ResumeButton = b.Button(column, MenuButtonStyle.Primary, "Resume", null, MenuIcon.None, Close);
            m_ResumeButton.Hint = "Back to where you were.";
            b.Button(column, MenuButtonStyle.Secondary, "Settings", null, MenuIcon.None, () => m_Context.Navigator.Show(m_Settings.EntryPageId)).Hint = "Movement, comfort, audio, height and accessibility.";
            b.Button(column, MenuButtonStyle.Secondary, "Controls", null, MenuIcon.None, () => m_Context.Navigator.Show(InfoPages.HowToPlayId)).Hint = "What every button does.";
            b.Spacer(column, 6f);
            b.Button(column, MenuButtonStyle.Secondary, "Leave…", null, MenuIcon.None, () => m_Context.Navigator.Show(LeaveId)).Hint = "Restart, go back to the main menu or quit.";
            m_Context.Navigator.Register(page);
        }

        void BuildLeavePage()
        {
            var b = m_Context.Builder;
            var page = b.Page(m_Context.PagesRoot, LeaveId, "Leave", "Your settings are always kept.", Back);
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 14f;
            b.Button(column, MenuButtonStyle.Row, "Restart this area", "Start again from the beginning", MenuIcon.None, ConfirmRestart);
            b.Button(column, MenuButtonStyle.Row, "Main menu", "Go back to the house entrance", MenuIcon.None, ConfirmMainMenu);
            b.Button(column, MenuButtonStyle.Danger, "Quit game", null, MenuIcon.None, ConfirmQuit).Hint = "Close the game.";
            m_Context.Navigator.Register(page);
        }

        void RefreshRootPage()
        {
            var context = Context;
            if (context is Object unityObject && unityObject == null)
                context = Context = null;
            if (m_Title != null)
                m_Title.text = !string.IsNullOrEmpty(context?.PauseTitle) ? context.PauseTitle : "Paused";
            if (m_Detail != null)
            {
                var detail = context?.PauseDetail;
                m_Detail.text = string.IsNullOrEmpty(detail) ? "The game is on hold. Nothing moves until you resume." : detail;
            }
            if (m_ResumeButton != null)
                m_ResumeButton.SetText(!string.IsNullOrEmpty(context?.ResumeLabel) ? context.ResumeLabel : "Resume");
        }

        void Back()
        {
            if (!m_Context.Navigator.Back())
                m_Context.Navigator.ShowRoot(RootId);
        }

        // ---------- Session actions ----------

        void ConfirmRestart()
        {
            m_Context.Dialog.Show("Restart this area?", "What you did here since you arrived will be lost. Your settings are kept.",
                "Restart", () => LeaveTo(SceneManager.GetActiveScene().name, "Restarting"), true, "Cancel", MenuIcon.Restart);
        }

        void ConfirmMainMenu()
        {
            m_Context.Dialog.Show("Go back to the main menu?", "What you did here since you arrived will be lost. Your settings are kept.",
                "Main menu", () =>
                {
                    var catalog = SceneCatalog.Load();
                    LeaveTo(catalog != null && !string.IsNullOrWhiteSpace(catalog.mainMenuScene) ? catalog.mainMenuScene : "MainMenu", "Leaving");
                }, true, "Cancel", MenuIcon.Home);
        }

        void ConfirmQuit()
        {
            m_Context.Dialog.Show("Quit the game?", "Your settings are saved.", "Quit", Quit, true, "Cancel", MenuIcon.Exit);
        }

        void LeaveTo(string sceneName, string status)
        {
            if (m_Leaving)
                return;
            m_Settings?.CancelCalibration();
            m_Leaving = true;
            m_Context.Navigator.Locked = true;
            var catalog = SceneCatalog.Load();
            var entry = catalog != null ? catalog.Find(sceneName) : null;
            System.Action<string> onError = error =>
            {
                m_Leaving = false;
                m_Context.Navigator.Locked = false;
                MenuFeedback.Sound(MenuSound.Error);
                m_Context.Dialog.Show("Cannot leave", error, "OK", null, false, null, MenuIcon.Warning);
            };
            var service = SceneTransitionService.Instance;
            var started = service != null && (entry != null
                ? service.TryLoad(entry, null, onError, status)
                : service.TryLoad(sceneName, null, onError, status));
            if (!started && !SceneTransitionService.Busy)
                onError($"'{sceneName}' could not be loaded.");
        }

        void Quit()
        {
            m_Settings?.CancelCalibration();
            MenuSettings.SaveNow();
            m_InputScope.End();
            GamePause.ForceResume();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Test hook: what the input scope currently holds.</summary>
        public PauseInputScope InputScope => m_InputScope;
    }
}
