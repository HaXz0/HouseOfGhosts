using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Reusable VR pause menu for gameplay scenes, in the same style as the main menu.
    /// Opens with the LEFT controller's menu button (the right Meta button stays reserved for the system) or Escape in
    /// the Editor, and automatically when the headset is taken off (app loses focus). It appears about one metre in
    /// front of the player and then stays put in the world (it is not glued to the face); RECENTER moves it again.
    /// Pausing goes through <see cref="GamePause"/>; settings are the same pages and data as the main menu and wrist menu.
    /// Drop it on any GameObject in a gameplay scene, or let <see cref="PauseMenuBootstrap"/> add it to scenes marked in the scene catalog.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenuController : MonoBehaviour
    {
        const string k_RootId = "main";

        [SerializeField] Vector2 designSize = new Vector2(1000f, 860f);
        [Tooltip("Menu width in metres.")]
        [SerializeField, Min(0.3f)] float worldWidth = 0.95f;
        [SerializeField, Min(0.4f)] float distance = 1.05f;
        [Tooltip("Menu centre relative to eye height, in metres (negative = slightly below the eyes, more comfortable).")]
        [SerializeField] float heightOffset = -0.12f;
        [Tooltip("Extra bindings besides the left controller menu button.")]
        [SerializeField] string[] extraBindings = { "<Keyboard>/escape" };
        [SerializeField] bool pauseWhenHeadsetRemoved = true;

        MenuContext m_Context;
        SettingsPages m_Settings;
        Canvas m_Canvas;
        InputAction m_PauseAction;
        bool m_Open;
        bool m_Leaving;
        Camera m_Camera;

        public bool IsOpen => m_Open;

        void Awake()
        {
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
            m_PauseAction.performed += OnPausePressed;
        }

        void OnEnable() => m_PauseAction?.Enable();
        void OnDisable() => m_PauseAction?.Disable();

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
        }

        void OnDestroy()
        {
            if (m_PauseAction != null)
            {
                m_PauseAction.performed -= OnPausePressed;
                m_PauseAction.Dispose();
                m_PauseAction = null;
            }
            m_Settings?.Dispose();
            if (m_Open && !m_Leaving)
            {
                m_Context?.Rig?.RestoreLocomotion();
                GamePause.ForceResume();
            }
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && pauseWhenHeadsetRemoved)
                AutoPause();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (pauseWhenHeadsetRemoved)
                    AutoPause();
                MenuSettings.SaveNow();
            }
        }

        void AutoPause()
        {
            if (!m_Open && m_Context != null && !TransitionBusy)
                Open();
        }

        static bool TransitionBusy => SceneTransitionService.Busy;

        void OnPausePressed(InputAction.CallbackContext context)
        {
            if (m_Context == null || m_Leaving)
                return;
            if (m_Open)
            {
                if (m_Context.Dialog != null && m_Context.Dialog.IsOpen)
                    m_Context.Dialog.Close();
                else
                    Close();
            }
            else if (!TransitionBusy)
            {
                Open();
            }
        }

        // ---------- Open / close ----------

        public void Open()
        {
            if (m_Open || m_Context == null || m_Leaving)
                return;
            m_Open = true;
            GamePause.Pause();
            // After GamePause.Pause so the wrist menu has already closed and restored its own locomotion lock.
            m_Context.Rig?.SuppressLocomotion();
            m_Canvas.gameObject.SetActive(true);
            Recenter();
            m_Context.Navigator.ShowRoot(k_RootId);
            m_Settings.RefreshAll();
            MenuButton.BlockInput(0.3f);
            MenuFeedback.Sound(MenuSound.Select);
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
            m_Context.Rig?.RestoreLocomotion();
            m_Open = false;
            MenuFeedback.Sound(MenuSound.Back);
            GamePause.Resume();
            if (MenuSettings.HasPendingSave)
                MenuSettings.SaveNow();
        }

        /// <summary>Places the menu in front of the player's current view, level and upright.</summary>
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
            var position = head.position + forward * distance + Vector3.up * heightOffset;
            m_Canvas.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
        }

        // ---------- Construction ----------

        void BuildMenu()
        {
            var theme = MenuTheme.Current;
            var builder = new MenuBuilder(theme, MenuSettings.LargeText ? 1.12f : 1f);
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
            MenuBuilder.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(designSize.x - 180f, 40f));
            m_Context.Footer = footer;
            m_Context.SetDefaultFooter("Press the left menu button again to resume.");
            m_Context.Dialog = MenuDialog.Create(builder, root, navigator);

            BuildRootPage();
            m_Settings = new SettingsPages(m_Context);
            m_Settings.Build();
            InfoPages.BuildHowToPlay(m_Context, Back);
            m_Context.WireHints(root);
            m_Canvas.gameObject.SetActive(false);
        }

        void Rebuild(string pageId)
        {
            var wasOpen = m_Open;
            m_Settings?.Dispose();
            if (m_Canvas != null)
                Destroy(m_Canvas.gameObject);
            BuildMenu();
            if (!wasOpen)
                return;
            m_Canvas.gameObject.SetActive(true);
            Recenter();
            m_Context.Navigator.ShowRoot(k_RootId);
            m_Context.Navigator.Show(SettingsPages.HubId);
            if (pageId != SettingsPages.HubId)
                m_Context.Navigator.Show(pageId);
            m_Settings.RefreshAll();
        }

        void BuildRootPage()
        {
            var b = m_Context.Builder;
            var page = b.Page(m_Context.PagesRoot, k_RootId, "PAUSED", "Your investigation is suspended", null);
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 10f;

            var recenter = b.IconButton(page.Content, MenuIcon.Recenter, "Move this menu in front of you", Recenter);
            MenuBuilder.Place((RectTransform)recenter.transform, new Vector2(1f, 1f), new Vector2(-(MenuBuilder.SidePadding + 18f), -66f), new Vector2(78f, 78f));

            b.Button(column, MenuButtonStyle.Primary, "RESUME", "Back to the investigation", MenuIcon.Play, Close);
            var row = b.ButtonRow(column, MenuBuilder.RowHeight);
            b.Button(row, MenuButtonStyle.Secondary, "SETTINGS", null, MenuIcon.Gear, () => m_Context.Navigator.Show(SettingsPages.HubId)).Hint = "Movement, comfort, audio, height and accessibility.";
            b.Button(row, MenuButtonStyle.Secondary, "HOW TO PLAY", null, MenuIcon.Question, () => m_Context.Navigator.Show(InfoPages.HowToPlayId)).Hint = "Controls overview.";
            b.Spacer(column, 8f);
            b.Button(column, MenuButtonStyle.Row, "RESTART INVESTIGATION", "Start this scene again from the beginning", MenuIcon.Restart, ConfirmRestart);
            b.Button(column, MenuButtonStyle.Row, "RETURN TO MAIN MENU", "Leave the house", MenuIcon.Home, ConfirmMainMenu);
            b.Button(column, MenuButtonStyle.Danger, "QUIT GAME", null, MenuIcon.Exit, ConfirmQuit).Hint = "Close the game.";
            m_Context.Navigator.Register(page);
        }

        void Back()
        {
            if (!m_Context.Navigator.Back())
                m_Context.Navigator.ShowRoot(k_RootId);
        }

        // ---------- Session actions ----------

        void ConfirmRestart()
        {
            m_Context.Dialog.Show("RESTART INVESTIGATION?", "Everything you did in this investigation will be lost. Your settings are kept.",
                "RESTART", () => LeaveTo(SceneManager.GetActiveScene().name, "RESTARTING"), true, "CANCEL", MenuIcon.Restart);
        }

        void ConfirmMainMenu()
        {
            m_Context.Dialog.Show("RETURN TO THE MAIN MENU?", "Your progress in this investigation will be lost. Your settings are kept.",
                "MAIN MENU", () =>
                {
                    var catalog = SceneCatalog.Load();
                    LeaveTo(catalog != null && !string.IsNullOrWhiteSpace(catalog.mainMenuScene) ? catalog.mainMenuScene : "MainMenu", "LEAVING");
                }, true, "CANCEL", MenuIcon.Home);
        }

        void ConfirmQuit()
        {
            m_Context.Dialog.Show("QUIT THE GAME?", "Your progress in this investigation will be lost. Your settings are saved.",
                "QUIT", Quit, true, "CANCEL", MenuIcon.Exit);
        }

        void LeaveTo(string sceneName, string status)
        {
            m_Settings?.CancelCalibration();
            m_Leaving = true;
            m_Context.Navigator.Locked = true;
            var started = SceneTransitionService.Instance.TryLoad(sceneName, null, error =>
            {
                m_Leaving = false;
                m_Context.Navigator.Locked = false;
                MenuFeedback.Sound(MenuSound.Error);
                m_Context.Dialog.Show("CANNOT LEAVE", error, "OK", null, false, null, MenuIcon.Warning);
            }, status);
            if (!started)
                m_Leaving = false;
        }

        void Quit()
        {
            m_Settings?.CancelCalibration();
            MenuSettings.SaveNow();
            GamePause.ForceResume();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
