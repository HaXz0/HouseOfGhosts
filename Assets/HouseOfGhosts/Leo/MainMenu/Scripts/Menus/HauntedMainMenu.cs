using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// The House of Ghosts main menu on the sign in front of the house. Builds the whole menu at runtime with the shared
    /// <see cref="MenuBuilder"/> (so main and pause menu look alike), uses the scene's existing XR rig and EventSystem
    /// (it never creates a second XR Origin, EventSystem or interaction manager) and talks to the house only through
    /// <see cref="MenuEnvironmentBinding"/>.
    /// Where the buttons lead comes from the scene catalog (<see cref="SceneCatalog"/>): "Enter the house" for the real
    /// investigation(s), "Training", and (editor / development builds only) a marked page of developer test scenes.
    /// Pages: first-time setup, main, investigation choice (only with several), settings, controls, credits.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class HauntedMainMenu : MonoBehaviour
    {
        const string k_MainId = "main";
        const string k_ScenesId = "investigations";
        const string k_WelcomeId = "welcome";
        const string k_PlaytestId = "playtests";

        [SerializeField] MenuEnvironmentBinding environment;
        [Tooltip("Tunneling vignette prefab placed on the camera for the comfort vignette (same as the old door menu).")]
        [SerializeField] GameObject vignettePrefab;
        [Tooltip("Label of the investigation action.")]
        [SerializeField] string primaryActionLabel = "Enter the house";
        [SerializeField] string primaryActionDescription = "Begin your investigation";
        [Tooltip("Show the welcome page the first time the game starts.")]
        [SerializeField] bool firstLaunchWelcome = true;
        [Tooltip("Design size of the menu canvas in canvas units.")]
        [SerializeField] Vector2 designSize = new Vector2(1300f, 880f);
        [Tooltip("Draw the menu's own dark panel and brass frame. Off when the menu sits on the entrance sign, which has its own brass edge.")]
        [SerializeField] bool framedPanel;

        MenuContext m_Context;
        SettingsPages m_Settings;
        Canvas m_Canvas;
        CanvasGroup m_CanvasGroup;
        MenuDoorController m_Door;
        MenuAtmosphere m_Atmosphere;
        SupernaturalEventDirector m_Events;
        TMP_Text m_Title;
        TMP_Text m_Overline;
        bool m_Loading;
        bool m_Started;
        bool m_TitleRevealed;
        Coroutine m_DoorRoutine;

        public MenuNavigator Navigator => m_Context != null ? m_Context.Navigator : null;
        public bool IsLoading => m_Loading;

        void Start()
        {
            if (!Application.isPlaying)
                return;
            m_Started = true;
            GamePause.ForceResume();
            var camera = Camera.main;
            var arms = FindFirstObjectByType<ArmsVRController>();
            var rig = PlayerComfortRig.FindInScene();
            var comfort = rig.LoadSettings();
            MenuSettings.BindComfort(comfort);
            rig.CreateVignette(vignettePrefab, camera != null ? camera.transform : null, comfort);
            rig.Apply(comfort);
            // The player stands still at the entrance: the sign is placed for this spot and nothing here needs walking.
            rig.SuppressLocomotion(this);

            m_Context = new MenuContext { Host = this, Rig = rig, Arms = arms, InGame = false, RequestRebuild = Rebuild };
            SetUpEnvironment();
            BuildMenu(MenuSettings.OnboardingCompleted || !firstLaunchWelcome ? k_MainId : k_WelcomeId);

            var audio = MenuAudio.Instance;
            if (audio != null)
                audio.StartMenuLoops(3f);

            if (environment != null)
            {
                var missing = environment.DescribeMissing();
                if (missing.Count > 0)
                    Debug.Log("House of Ghosts menu: optional environment bindings not set:\n- " + string.Join("\n- ", missing), environment);
            }
        }

        void OnEnable()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                BuildEditorPreview();
#endif
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyEditorPreview();
#endif
        }

        void OnDestroy()
        {
            if (!Application.isPlaying)
                return;
            m_Settings?.Dispose();
            m_Context?.Rig?.RestoreLocomotion(this);
            if (m_Started && MenuSettings.HasPendingSave)
                MenuSettings.SaveNow();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || !Application.isPlaying)
                return;
            m_Settings?.CancelCalibration();
            MenuSettings.SaveNow();
        }

#if UNITY_EDITOR
        // ---------- Scene view preview (edit mode only) ----------
        // Builds the main page in the Scene view so the menu can be seen and placed without pressing Play.
        // The preview is never saved into the scene or a build, and it is removed before Play mode starts.

        const HideFlags k_PreviewFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.NotEditable;
        GameObject m_Preview;
        bool m_PreviewQueued;

        void OnValidate()
        {
            if (Application.isPlaying || m_PreviewQueued)
                return;
            m_PreviewQueued = true;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null)
                    return;
                m_PreviewQueued = false;
                if (!Application.isPlaying && isActiveAndEnabled)
                    BuildEditorPreview();
            };
        }

        void BuildEditorPreview()
        {
            DestroyEditorPreview();
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (environment == null)
                environment = GetComponent<MenuEnvironmentBinding>();
            try
            {
                m_Context = new MenuContext { Host = this, InGame = false, RequestRebuild = _ => { } };
                var navigator = BuildShell("Haunted Main Menu (Scene view preview)");
                m_Preview = m_Canvas.gameObject;
                m_Settings = new SettingsPages(m_Context);
                BuildMainPage();
                m_Settings = null;
                var page = navigator.Get(k_MainId);
                if (page != null)
                {
                    page.gameObject.SetActive(true);
                    page.Group.alpha = 1f;
                }
                foreach (var t in m_Preview.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.hideFlags = k_PreviewFlags;
                    foreach (var component in t.GetComponents<Component>())
                        if (component != null)
                            component.hideFlags = k_PreviewFlags;
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("House of Ghosts menu: Scene view preview failed (Play mode is not affected).\n" + exception, this);
                DestroyEditorPreview();
            }
            finally
            {
                m_Context = null;
                m_Canvas = null;
                m_CanvasGroup = null;
            }
        }

        void DestroyEditorPreview()
        {
            if (m_Preview != null)
                DestroyImmediate(m_Preview);
            m_Preview = null;
            // Also clean up a preview left behind by a script reload.
            var anchor = environment != null && environment.menuAnchor != null ? environment.menuAnchor : transform;
            if (anchor == null)
                return;
            for (var i = anchor.childCount - 1; i >= 0; i--)
            {
                var child = anchor.GetChild(i).gameObject;
                if ((child.hideFlags & HideFlags.DontSaveInEditor) != 0 && child.name.EndsWith("(Scene view preview)"))
                    DestroyImmediate(child);
            }
        }
#endif

        // ---------- Construction ----------

        void SetUpEnvironment()
        {
            if (environment == null)
                environment = GetComponent<MenuEnvironmentBinding>();
            if (environment == null)
                return;

            m_Door = GetOrAdd<MenuDoorController>();
            m_Door.Initialize(environment);
            m_Atmosphere = GetOrAdd<MenuAtmosphere>();
            m_Atmosphere.Initialize(environment);
            m_Events = GetOrAdd<SupernaturalEventDirector>();
            m_Events.Initialize(environment, m_Atmosphere, m_Door);
        }

        T GetOrAdd<T>() where T : Component
        {
            var component = GetComponent<T>();
            return component != null ? component : gameObject.AddComponent<T>();
        }

        void BuildMenu(string openPage)
        {
            var navigator = BuildShell("Haunted Main Menu Canvas");
            var root = (RectTransform)m_Canvas.transform;
            m_Context.Dialog = MenuDialog.Create(m_Context.Builder, root, navigator);

            m_Settings = new SettingsPages(m_Context) { RunFirstTimeSetup = () => m_Context.Navigator.Show(k_WelcomeId) };
            BuildMainPage();
            BuildWelcomePage();
            BuildScenePage();
            BuildPlaytestPage();
            m_Settings.Build();
            InfoPages.BuildHowToPlay(m_Context, BackToMain);
            InfoPages.BuildCredits(m_Context, BackToMain);
            m_Context.WireHints(root);

            navigator.PageChanged += OnPageChanged;
            navigator.ShowRoot(openPage);
            m_Settings.RefreshAll();
        }

        /// <summary>Canvas, panel, page root, navigator and footer: everything except the pages.</summary>
        MenuNavigator BuildShell(string canvasName)
        {
            var theme = MenuTheme.Current;
            var builder = new MenuBuilder(theme, MenuSettings.TextScale);
            var anchor = environment != null && environment.menuAnchor != null ? environment.menuAnchor : null;
            var worldWidth = environment != null ? environment.menuWorldWidth : 1.55f;
            var camera = Camera.main;

            m_Canvas = builder.CreateWorldCanvas(canvasName, anchor != null ? anchor : transform, designSize, worldWidth, camera, 10);
            if (anchor == null)
                PlaceInFrontOfPlayer(m_Canvas.transform, camera, 1.9f);
            m_CanvasGroup = m_Canvas.gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)m_Canvas.transform;

            var panel = builder.Panel(root, "Panel", designSize, framedPanel || anchor == null);
            MenuBuilder.Stretch(panel, 0f);
            var pages = MenuBuilder.Rect("Pages", panel);
            MenuBuilder.Stretch(pages, 0f);

            var navigator = root.gameObject.AddComponent<MenuNavigator>();
            navigator.Initialize(theme);
            m_Context.Builder = builder;
            m_Context.Navigator = navigator;
            m_Context.PagesRoot = pages;

            var footer = builder.Text(panel, "Footer Hint", "", theme.captionSize, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Center);
            footer.textWrappingMode = TextWrappingModes.Normal;
            MenuBuilder.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(designSize.x - 360f, 60f));
            m_Context.Footer = footer;
            m_Context.SetDefaultFooter("Point with either controller and pull the trigger to select.");
            if (SceneCatalog.DeveloperBuild && Debug.isDebugBuild && !Application.isEditor)
            {
                var version = builder.Text(panel, "Build Info", InfoPages.BuildInfo, theme.captionSize * 0.8f, MenuTheme.WithAlpha(theme.mutedText, 0.6f), theme.BodyFont, TextAlignmentOptions.BottomRight);
                MenuBuilder.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-190f, 26f), new Vector2(320f, 26f));
            }
            return navigator;
        }

        /// <summary>Rebuilds every page (Large Text) and comes back to the same page with the same Back history.</summary>
        void Rebuild(string pageId)
        {
            if (m_Loading)
                return;
            var path = m_Context.Navigator != null ? m_Context.Navigator.CurrentPath() : null;
            m_Settings?.Dispose();
            if (m_Canvas != null)
                Destroy(m_Canvas.gameObject);
            m_TitleRevealed = true;
            BuildMenu(k_MainId);
            if (path == null || !m_Context.Navigator.ShowPath(path))
            {
                m_Context.Navigator.ShowRoot(k_MainId);
                if (pageId != k_MainId)
                    m_Context.Navigator.Show(pageId);
            }
        }

        // ---------- Main page & route ----------

        /// <summary>What the main page offers, worked out from the scene catalog.</summary>
        struct Route
        {
            public List<SceneCatalog.Entry> investigations;
            public List<SceneCatalog.Entry> readyInvestigations;
            public SceneCatalog.Entry training;
            public bool trainingReady;
            public List<SceneCatalog.Entry> playtests;
        }

        static Route ReadRoute()
        {
            var catalog = SceneCatalog.Load();
            var route = new Route
            {
                investigations = catalog != null ? catalog.Investigations() : new List<SceneCatalog.Entry>(),
                readyInvestigations = new List<SceneCatalog.Entry>(),
                training = catalog != null ? catalog.TrainingEntry() : null,
                playtests = catalog != null ? catalog.Playtests() : new List<SceneCatalog.Entry>(),
            };
            foreach (var entry in route.investigations)
            {
                if (SceneCatalog.CanStart(entry))
                    route.readyInvestigations.Add(entry);
            }
            route.trainingReady = route.training != null && SceneCatalog.CanStart(route.training);
            return route;
        }

        void BuildMainPage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, k_MainId, null, null, null);
            var body = page.Content;
            var width = designSize.x;

            m_Title = b.Text(body, "Title", "House of Ghosts", theme.titleSize * 1.1f, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Center);
            m_Title.characterSpacing = 3f;
            MenuBuilder.Place(m_Title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(width - 200f, b.Scaled(110f)));
            m_Overline = b.Text(body, "Subtitle", "Kamer vol spoken", theme.overlineSize, MenuTheme.WithAlpha(theme.antiqueGold, 0.85f), theme.DisplayFont, TextAlignmentOptions.Center);
            m_Overline.characterSpacing = 8f;
            MenuBuilder.Place(m_Overline.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -112f - b.Scaled(72f)), new Vector2(width - 200f, b.Scaled(40f)));

            var column = MenuBuilder.Rect("Actions", body);
            column.anchorMin = new Vector2(0.5f, 0f);
            column.anchorMax = new Vector2(0.5f, 1f);
            column.pivot = new Vector2(0.5f, 1f);
            var top = 112f + b.Scaled(130f);
            column.sizeDelta = new Vector2(620f, -(top + MenuBuilder.FooterHeight));
            column.anchoredPosition = new Vector2(0f, -top);
            var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            var route = ReadRoute();
            var houseReady = route.readyInvestigations.Count > 0;
            var anythingToPlay = houseReady || route.trainingReady;

            // 1. The main action: the house when an investigation is ready, otherwise Training.
            if (houseReady)
            {
                var enter = b.Button(column, MenuButtonStyle.Primary, primaryActionLabel, null, MenuIcon.None, EnterHouse);
                enter.Hint = route.readyInvestigations.Count == 1 ? primaryActionDescription + "." : "Choose which investigation to begin.";
                enter.Hovered += _ => m_Atmosphere?.SetFocus(true);
                enter.Unhovered += _ => m_Atmosphere?.SetFocus(false);
            }
            if (route.training != null)
            {
                var style = !houseReady && route.trainingReady ? MenuButtonStyle.Primary : MenuButtonStyle.Row;
                var training = b.Button(column, style, "Training", route.trainingReady ? null : SceneCatalog.Reason(route.training), MenuIcon.None,
                    () => StartDestination(route.training));
                training.SetInteractable(route.trainingReady);
                training.Hint = route.trainingReady
                    ? "Learn the controls and the ghost-hunting equipment, one short exercise at a time."
                    : SceneCatalog.Reason(route.training) + "." + DeveloperNote(route.training);
            }
            // The house exists in the catalog but cannot start: say so beside the action, never hide it silently.
            if (!houseReady && route.investigations.Count > 0)
            {
                var reason = SceneCatalog.Reason(route.investigations[0]);
                var enter = b.Button(column, MenuButtonStyle.Row, primaryActionLabel, reason, MenuIcon.None, null);
                enter.SetInteractable(false);
                enter.Hint = reason + "." + DeveloperNote(route.investigations[0]);
            }
            if (!anythingToPlay)
            {
                b.Paragraph(column, "There is nothing to play in this version yet. You can still adjust your settings.",
                    theme.bodySize, theme.mutedText, 70f, TextAlignmentOptions.Center);
            }

            b.Spacer(column, 4f);
            b.Button(column, MenuButtonStyle.Row, "Settings", null, MenuIcon.None, () => m_Context.Navigator.Show(m_Settings.EntryPageId))
                .Hint = "Movement, comfort, height, audio and accessibility.";
            b.Button(column, MenuButtonStyle.Row, "Quit", null, MenuIcon.None, ConfirmQuit).Hint = "Close the game.";

            // Quiet secondary links along the bottom of the sign.
            var links = MenuBuilder.Rect("Secondary Links", body);
            MenuBuilder.Place(links, new Vector2(0.5f, 0f), new Vector2(0f, MenuBuilder.FooterHeight + b.Scaled(44f)), new Vector2(Mathf.Min(designSize.x - 160f, b.Scaled(route.playtests.Count > 0 ? 900f : 560f)), b.Scaled(60f)));
            var row = links.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 16f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            b.Button(links, MenuButtonStyle.Segment, "Controls", null, MenuIcon.None, () => m_Context.Navigator.Show(InfoPages.HowToPlayId)).Hint = "What every controller button does.";
            b.Button(links, MenuButtonStyle.Segment, "Credits", null, MenuIcon.None, () => m_Context.Navigator.Show(InfoPages.CreditsId)).Hint = "The people who made the game.";
            if (route.playtests.Count > 0)
                b.Button(links, MenuButtonStyle.Segment, "Developer scenes", null, MenuIcon.None, () => m_Context.Navigator.Show(k_PlaytestId)).Hint = "Test scenes for the team. Only in the editor and development builds.";

            page.Opened += () =>
            {
                // The title reveal plays once per arrival, not every time you come back from Settings.
                if (!m_TitleRevealed && Application.isPlaying)
                {
                    m_TitleRevealed = true;
                    StartCoroutine(RevealTitle());
                }
            };
            m_Context.Navigator.Register(page);
        }

        /// <summary>Editor and development builds only: the exact fix for the team. Never shown to players.</summary>
        static string DeveloperNote(SceneCatalog.Entry entry)
        {
            if (!SceneCatalog.DeveloperBuild || entry == null)
                return "";
            var status = SceneCatalog.StatusOf(entry);
            if (status == DestinationStatus.NotInBuild)
                return $"  (Team: the build owner must enable {entry.scenePath} in the Build Profiles scene list.)";
            if (status == DestinationStatus.Disabled)
                return "  (Team: switched off in the scene catalog.)";
            return "";
        }

        void EnterHouse()
        {
            var route = ReadRoute();
            if (route.readyInvestigations.Count == 1)
                StartDestination(route.readyInvestigations[0]);
            else if (route.readyInvestigations.Count > 1)
                m_Context.Navigator.Show(k_ScenesId);
        }

        IEnumerator RevealTitle()
        {
            if (m_Title == null || MenuSettings.ReduceMotion)
                yield break;
            var duration = m_Context.Builder.Theme.titleRevealTime;
            var elapsed = 0f;
            while (elapsed < duration && m_Title != null)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                m_Title.alpha = Mathf.Lerp(0.15f, 1f, t);
                m_Overline.alpha = Mathf.Lerp(0f, 1f, Mathf.Clamp01(t * 1.6f));
                yield return null;
            }
            if (m_Title != null)
            {
                m_Title.alpha = 1f;
                m_Overline.alpha = 1f;
            }
        }

        // ---------- First-time setup ----------

        void BuildWelcomePage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, k_WelcomeId, "Welcome", "Choose how you want to move. You can change this any time in Settings.", null);
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 14f;

            b.InfoPanel(column, MenuIcon.Hand, "Point and pull the trigger",
                "Point either controller at a choice. When it lights up, pull the trigger with your index finger.", 112f, b.ContentWidth, out _);

            var presets = b.ButtonRow(column, 150f, 16f);
            var comfortable = b.Button(presets, MenuButtonStyle.Card, "Comfortable", "Teleport and turn in steps. Best if VR is new to you.", MenuIcon.None, () => ChoosePreset(ComfortPreset.Comfortable));
            var balanced = b.Button(presets, MenuButtonStyle.Card, "Balanced", "Walk smoothly, turn in steps.", MenuIcon.None, () => ChoosePreset(ComfortPreset.Balanced));
            var experienced = b.Button(presets, MenuButtonStyle.Card, "Experienced", "Walk and turn smoothly. For players used to VR.", MenuIcon.None, () => ChoosePreset(ComfortPreset.Experienced));
            foreach (var card in new[] { comfortable, balanced, experienced })
            {
                if (card.Description != null)
                    card.Description.textWrappingMode = TextWrappingModes.Normal;
            }
            var presetButtons = new[] { comfortable, balanced, experienced };
            page.Opened += () =>
            {
                var current = MenuSettings.DetectPreset();
                for (var i = 0; i < presetButtons.Length; i++)
                    presetButtons[i].IsOn = (int)current - 1 == i;
            };
            m_PresetButtons = presetButtons;

            var actions = b.ButtonRow(column, MenuBuilder.RowHeight, 16f);
            var calibrate = b.Button(actions, MenuButtonStyle.Secondary, "Set my height (optional)", null, MenuIcon.None, () => m_Context.Navigator.Show(SettingsPages.PlayerId));
            calibrate.Hint = "Measure your height so your arms match your body. Back brings you here.";
            var next = b.Button(actions, MenuButtonStyle.Primary, "Continue", null, MenuIcon.None, CompleteOnboarding);
            next.Hint = "Go to the main menu. Your choices are saved.";
            m_Context.Navigator.Register(page);
        }

        MenuButton[] m_PresetButtons;

        void ChoosePreset(ComfortPreset preset)
        {
            MenuSettings.ApplyPreset(preset);
            m_Context.Rig?.Apply(MenuSettings.Comfort);
            if (m_PresetButtons != null)
            {
                for (var i = 0; i < m_PresetButtons.Length; i++)
                    m_PresetButtons[i].IsOn = (int)preset - 1 == i;
            }
        }

        /// <summary>Only Continue marks the setup as done, so a setup interrupted by taking the headset off comes back next time.</summary>
        void CompleteOnboarding()
        {
            MenuSettings.OnboardingCompleted = true;
            MenuSettings.SaveNow();
            m_Context.Navigator.ShowRoot(k_MainId);
        }

        // ---------- Investigation choice (only when there are several) ----------

        void BuildScenePage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, k_ScenesId, "Choose an investigation", null, BackToMain);
            var column = MenuBuilder.ColumnOf(page);
            var route = ReadRoute();
            foreach (var entry in route.investigations)
                BuildSceneCard(column, entry);
            m_Context.Navigator.Register(page);
        }

        void BuildPlaytestPage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, k_PlaytestId, "Developer scenes", "Only in the editor and development builds. Not part of the game.", BackToMain);
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 10f;
            var route = ReadRoute();
            foreach (var entry in route.playtests)
            {
                var ready = SceneCatalog.CanStart(entry);
                var detail = ready ? entry.note : SceneCatalog.Reason(entry);
                var button = b.Button(column, MenuButtonStyle.Row, entry.Title, string.IsNullOrWhiteSpace(detail) ? null : detail, MenuIcon.None, () => StartDestination(entry));
                button.SetInteractable(ready);
                button.Hint = (ready ? entry.description : SceneCatalog.Reason(entry) + ".") + DeveloperNote(entry);
            }
            m_Context.Navigator.Register(page);
        }

        void BuildSceneCard(Transform parent, SceneCatalog.Entry entry)
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var canLoad = SceneCatalog.CanStart(entry);
            var card = b.Button(parent, MenuButtonStyle.Card, entry.Title, canLoad ? entry.description : SceneCatalog.Reason(entry), MenuIcon.None, () => StartDestination(entry));
            card.Hint = canLoad ? entry.description : SceneCatalog.Reason(entry) + "." + DeveloperNote(entry);
            card.SetInteractable(canLoad);
            if (card.Description != null)
                card.Description.textWrappingMode = TextWrappingModes.Normal;
            var root = (RectTransform)card.transform;

            // A real thumbnail when there is one; otherwise just the text (no placeholder box).
            if (entry.thumbnail != null)
            {
                var frame = b.Image(root, "Thumbnail", MenuIcons.RoundedRect, MenuTheme.WithAlpha(theme.midnight, 0.9f), true);
                MenuBuilder.Place(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, 0f), new Vector2(180f, 118f));
                var image = b.Image(frame.rectTransform, "Image", entry.thumbnail, Color.white);
                MenuBuilder.Stretch(image.rectTransform, 4f);
                image.preserveAspect = true;
                ShiftLeft(card.Label, 224f);
                ShiftLeft(card.Description, 224f);
            }
            if (!string.IsNullOrWhiteSpace(entry.difficulty))
            {
                var badge = b.Text(root, "Difficulty", entry.difficulty, theme.captionSize, theme.antiqueGold, theme.BodyFont, TextAlignmentOptions.TopRight);
                MenuBuilder.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(-110f, -30f), new Vector2(180f, 34f));
                if (card.Label != null)
                    card.Label.rectTransform.offsetMax = new Vector2(-210f, card.Label.rectTransform.offsetMax.y);
            }
        }

        static void ShiftLeft(TMP_Text text, float left)
        {
            if (text == null)
                return;
            var rect = text.rectTransform;
            rect.offsetMin = new Vector2(left, rect.offsetMin.y);
        }

        // ---------- Leaving for a scene ----------

        /// <summary>
        /// One press, one result: starts the transition straight away (no "are you sure" for entering), ignores a
        /// second press while it runs, and puts everything back (menu, door, sound, events) if loading fails.
        /// </summary>
        void StartDestination(SceneCatalog.Entry entry)
        {
            if (m_Loading || entry == null || SceneTransitionService.Busy)
                return;
            if (!SceneCatalog.CanStart(entry))
            {
                MenuFeedback.Sound(MenuSound.Error);
                m_Context.Dialog.Show("Not available", SceneCatalog.Reason(entry) + ".", "OK", null, false, null, MenuIcon.Warning);
                return;
            }
            m_Settings?.CancelCalibration();
            var service = SceneTransitionService.Instance;
            m_Loading = true;
            m_Context.Navigator.Locked = true;
            if (m_Events != null)
                m_Events.Suspended = true;

            var status = SceneCatalog.PurposeOf(entry) == ScenePurpose.Training ? "Entering training" : "Entering";
            var started = service != null && service.TryLoad(entry, MenuExitSequence, OnLoadFailed, status);
            if (!started && !SceneTransitionService.Busy)
                OnLoadFailed($"'{entry.Title}' could not be started.");
        }

        void OnLoadFailed(string error)
        {
            // Loading could not start or failed: give the player a usable menu and a clear message.
            m_Loading = false;
            if (m_DoorRoutine != null)
            {
                StopCoroutine(m_DoorRoutine);
                m_DoorRoutine = null;
            }
            m_Door?.ResetClosed();
            if (m_CanvasGroup != null)
                m_CanvasGroup.alpha = 1f;
            m_Context.Navigator.Locked = false;
            if (m_Events != null)
                m_Events.Suspended = false;
            var audio = MenuAudio.Instance;
            if (audio != null)
            {
                audio.StartMenuLoops(1f);
                audio.RestoreEmitters(1f);
            }
            MenuFeedback.Sound(MenuSound.Error);
            m_Context.Dialog.Show("The door will not open", error, "OK", null, false, null, MenuIcon.Warning);
        }

        // Runs before the fade: the sign fades, unlock sound, the door swings open (if the house has a bound door).
        // The player is never moved; the view fades to black while the door is still opening.
        IEnumerator MenuExitSequence()
        {
            var fadeTime = MenuSettings.ReduceMotion ? 0.05f : 0.35f;
            var elapsed = 0f;
            while (elapsed < fadeTime && m_CanvasGroup != null)
            {
                elapsed += Time.unscaledDeltaTime;
                m_CanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeTime);
                yield return null;
            }
            if (m_CanvasGroup != null)
                m_CanvasGroup.alpha = 0f;

            if (m_Door != null && m_Door.HasDoor)
            {
                var opening = m_Door.OpenForTransition(!MenuSettings.ReduceMotion);
                // Let the door start swinging; the fade to black overlaps the rest of the swing.
                var swingTime = 0f;
                while (opening.MoveNext() && swingTime < 1.0f)
                {
                    swingTime += Time.unscaledDeltaTime;
                    yield return null;
                }
                m_DoorRoutine = StartCoroutine(Finish(opening));
            }
        }

        static IEnumerator Finish(IEnumerator routine)
        {
            while (routine.MoveNext())
                yield return routine.Current;
        }

        // ---------- Misc ----------

        void OnPageChanged(MenuPage page)
        {
            m_Context.ShowHint(null);
            if (page.Id != k_MainId)
                m_Atmosphere?.SetFocus(false);
        }

        void BackToMain()
        {
            if (!m_Context.Navigator.Back())
                m_Context.Navigator.ShowRoot(k_MainId);
        }

        void ConfirmQuit()
        {
            m_Context.Dialog.Show("Quit the game?", "Your settings are saved.", "Quit", Quit, true, "Stay", MenuIcon.Exit);
        }

        void Quit()
        {
            m_Settings?.CancelCalibration();
            MenuSettings.SaveNow();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static void PlaceInFrontOfPlayer(Transform target, Camera camera, float distance)
        {
            if (camera == null)
                return;
            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            forward.Normalize();
            target.position = camera.transform.position + forward * distance + Vector3.up * -0.4f;
            target.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }
}
