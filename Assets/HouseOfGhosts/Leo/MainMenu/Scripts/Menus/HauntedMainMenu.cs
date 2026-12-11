using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// The House of Ghosts main menu on the front door. Builds the whole menu at runtime with the shared
    /// <see cref="MenuBuilder"/> (so main and pause menu look identical), uses the scene's existing XR rig and
    /// EventSystem (it never creates a second XR Origin, EventSystem or interaction manager) and talks to the house only
    /// through <see cref="MenuEnvironmentBinding"/>.
    /// Pages: first-launch welcome, main, investigation selection, settings (4 categories), How to Play, credits.
    /// Add this component plus a binding to the MainMenu scene (already done in MainMenu.unity).
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class HauntedMainMenu : MonoBehaviour
    {
        const string k_MainId = "main";
        const string k_ScenesId = "investigations";
        const string k_WelcomeId = "welcome";

        [SerializeField] MenuEnvironmentBinding environment;
        [Tooltip("Tunneling vignette prefab placed on the camera for the comfort vignette (same as the old door menu).")]
        [SerializeField] GameObject vignettePrefab;
        [Tooltip("Label of the primary action. The team may prefer PLAY.")]
        [SerializeField] string primaryActionLabel = "ENTER THE HOUSE";
        [SerializeField] string primaryActionDescription = "Begin your investigation";
        [Tooltip("Show the welcome page the first time the game starts.")]
        [SerializeField] bool firstLaunchWelcome = true;
        [Tooltip("Design size of the menu canvas in canvas units.")]
        [SerializeField] Vector2 designSize = new Vector2(1100f, 900f);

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
            m_Context?.Rig?.RestoreLocomotion();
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
                BuildMainPage();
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

            BuildMainPage();
            BuildWelcomePage();
            BuildScenePage();
            m_Settings = new SettingsPages(m_Context);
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
            var builder = new MenuBuilder(theme, MenuSettings.LargeText ? 1.12f : 1f);
            var anchor = environment != null && environment.menuAnchor != null ? environment.menuAnchor : null;
            var worldWidth = environment != null ? environment.menuWorldWidth : 2.4f;
            var camera = Camera.main;

            m_Canvas = builder.CreateWorldCanvas(canvasName, anchor != null ? anchor : transform, designSize, worldWidth, camera, 10);
            if (anchor == null)
                PlaceInFrontOfPlayer(m_Canvas.transform, camera, 2.5f);
            m_CanvasGroup = m_Canvas.gameObject.AddComponent<CanvasGroup>();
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
            MenuBuilder.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(designSize.x - 200f, 40f));
            m_Context.Footer = footer;
            m_Context.SetDefaultFooter("Point with a controller and pull the trigger to select.");
            var version = builder.Text(panel, "Build Info", Debug.isDebugBuild ? InfoPages.BuildInfo : "", theme.captionSize * 0.8f, MenuTheme.WithAlpha(theme.mutedText, 0.6f), theme.BodyFont, TextAlignmentOptions.BottomRight);
            MenuBuilder.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-190f, 26f), new Vector2(320f, 26f));
            return navigator;
        }

        /// <summary>Rebuilds every page (used by Large Text) and reopens <paramref name="pageId"/>.</summary>
        void Rebuild(string pageId)
        {
            if (m_Loading)
                return;
            m_Settings?.Dispose();
            if (m_Canvas != null)
                Destroy(m_Canvas.gameObject);
            BuildMenu(k_MainId);
            if (pageId != k_MainId)
            {
                // Keep Back working after the rebuild.
                m_Context.Navigator.ShowRoot(k_MainId);
                m_Context.Navigator.Show(SettingsPages.HubId);
                if (pageId != SettingsPages.HubId)
                    m_Context.Navigator.Show(pageId);
            }
        }

        void BuildMainPage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, k_MainId, null, null, null);
            var body = page.Content;

            var glow = b.Image(body, "Title Glow", MenuIcons.Glow, MenuTheme.WithAlpha(theme.antiqueGold, 0.1f));
            MenuBuilder.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(900f, 260f));
            m_Overline = b.Text(body, "Overline", "KAMER VOL SPOKEN", theme.overlineSize, theme.antiqueGold, theme.DisplayFont, TextAlignmentOptions.Center);
            m_Overline.characterSpacing = 22f;
            MenuBuilder.Place(m_Overline.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(900f, 40f));
            m_Title = b.Text(body, "Title", "HOUSE OF GHOSTS", theme.titleSize, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Center);
            m_Title.characterSpacing = 8f;
            MenuBuilder.Place(m_Title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(960f, 96f));
            var divider = b.Divider(body, 560f);
            MenuBuilder.Place(divider, new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(560f, 14f));

            var column = MenuBuilder.Rect("Actions", body);
            column.anchorMin = new Vector2(0.5f, 0f);
            column.anchorMax = new Vector2(0.5f, 1f);
            column.pivot = new Vector2(0.5f, 1f);
            column.sizeDelta = new Vector2(660f, -330f);
            column.anchoredPosition = new Vector2(0f, -250f);
            var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            var enter = b.Button(column, MenuButtonStyle.Primary, primaryActionLabel, primaryActionDescription, MenuIcon.Door, () => m_Context.Navigator.Show(k_ScenesId));
            enter.Hovered += _ => m_Atmosphere?.SetFocus(true);
            enter.Unhovered += _ => m_Atmosphere?.SetFocus(false);
            b.Spacer(column, 4f);
            b.Button(column, MenuButtonStyle.Row, "SETTINGS", "Customize your experience", MenuIcon.Gear, () => m_Context.Navigator.Show(SettingsPages.HubId));
            b.Button(column, MenuButtonStyle.Row, "HOW TO PLAY", "Learn the controls", MenuIcon.Question, () => m_Context.Navigator.Show(InfoPages.HowToPlayId));
            b.Button(column, MenuButtonStyle.Row, "CREDITS", "Meet the development team", MenuIcon.Quill, () => m_Context.Navigator.Show(InfoPages.CreditsId));
            b.Button(column, MenuButtonStyle.Row, "QUIT", "Leave the house", MenuIcon.Exit, ConfirmQuit);

            page.Opened += () => StartCoroutine(RevealTitle());
            m_Context.Navigator.Register(page);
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
                m_Title.characterSpacing = Mathf.Lerp(16f, 8f, t);
                m_Overline.alpha = Mathf.Lerp(0f, 1f, Mathf.Clamp01(t * 1.6f));
                yield return null;
            }
            if (m_Title != null)
            {
                m_Title.alpha = 1f;
                m_Title.characterSpacing = 8f;
                m_Overline.alpha = 1f;
            }
        }

        void BuildWelcomePage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, k_WelcomeId, "WELCOME", "A few seconds to get comfortable", null);
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 10f;
            b.InfoPanel(column, MenuIcon.Play, "1   POINT AND PULL", "Point a controller at a button and pull the trigger to select it.", 104f, out _);
            b.InfoPanel(column, MenuIcon.Move, "2   CHOOSE YOUR COMFORT", "New to VR? Pick COMFORTABLE. You can change this any time in Settings.", 104f, out _);
            var presets = b.ButtonRow(column, MenuBuilder.RowHeight);
            var comfortable = b.Button(presets, MenuButtonStyle.Segment, "COMFORTABLE", null, MenuIcon.None, () => ChoosePreset(ComfortPreset.Comfortable));
            comfortable.Hint = "Teleport, snap turning and a strong comfort vignette.";
            var balanced = b.Button(presets, MenuButtonStyle.Segment, "BALANCED", null, MenuIcon.None, () => ChoosePreset(ComfortPreset.Balanced));
            balanced.Hint = "Smooth walking with snap turning.";
            var experienced = b.Button(presets, MenuButtonStyle.Segment, "EXPERIENCED", null, MenuIcon.None, () => ChoosePreset(ComfortPreset.Experienced));
            experienced.Hint = "Smooth walking and smooth turning, light vignette.";
            var presetButtons = new[] { comfortable, balanced, experienced };
            page.Opened += () =>
            {
                var current = MenuSettings.DetectPreset();
                for (var i = 0; i < presetButtons.Length; i++)
                    presetButtons[i].IsOn = (int)current - 1 == i;
            };
            m_PresetButtons = presetButtons;
            b.InfoPanel(column, MenuIcon.Person, "3   CALIBRATE (OPTIONAL)", "Standing? Calibrate so your arms match your body. Seated players can set their height by hand.", 104f, out _);
            var actions = b.ButtonRow(column, MenuBuilder.RowHeight);
            b.Button(actions, MenuButtonStyle.Secondary, "CALIBRATE", null, MenuIcon.Person, () => { CompleteOnboarding(false); m_Context.Navigator.Show(SettingsPages.PlayerId); });
            b.Button(actions, MenuButtonStyle.Secondary, "SKIP", null, MenuIcon.Back, () => CompleteOnboarding(true)).Hint = "Go straight to the main menu. You can find everything in Settings.";
            b.Button(actions, MenuButtonStyle.Primary, "CONTINUE", null, MenuIcon.Check, () => CompleteOnboarding(true));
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

        void CompleteOnboarding(bool goToMain)
        {
            MenuSettings.OnboardingCompleted = true;
            if (goToMain)
                m_Context.Navigator.ShowRoot(k_MainId);
            else
            {
                // Back from calibration returns to the main menu, not to the welcome page.
                m_Context.Navigator.ShowRoot(k_MainId);
            }
        }

        // ---------- Investigation selection ----------

        void BuildScenePage()
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var page = b.Page(m_Context.PagesRoot, k_ScenesId, "CHOOSE AN INVESTIGATION", "Where will you begin?", BackToMain);
            var column = MenuBuilder.ColumnOf(page);
            var catalog = SceneCatalog.Load();
            var entries = catalog != null ? catalog.VisibleEntries() : new List<SceneCatalog.Entry>();
            if (entries.Count == 0)
            {
                b.Paragraph(column, "No investigations are configured yet.\nAdd scenes to Resources/HouseOfGhostsMenu/SceneCatalog.", theme.bodySize, theme.mutedText, 120f, TextAlignmentOptions.Center);
            }
            foreach (var entry in entries)
                BuildSceneCard(column, entry);
            m_Context.Navigator.Register(page);
        }

        void BuildSceneCard(Transform parent, SceneCatalog.Entry entry)
        {
            var b = m_Context.Builder;
            var theme = b.Theme;
            var canLoad = entry.available && SceneTransitionService.SceneCanLoad(entry.sceneName);
            var title = string.IsNullOrWhiteSpace(entry.displayName) ? entry.sceneName : entry.displayName;
            var card = b.Button(parent, MenuButtonStyle.Card, title.ToUpperInvariant(), entry.description, MenuIcon.None, () => ConfirmScene(entry));
            card.Hint = canLoad ? entry.note : "This investigation is not available in this build.";
            card.SetInteractable(canLoad);
            var root = (RectTransform)card.transform;

            // Thumbnail (or a neutral placeholder: never a fake screenshot).
            var thumbFrame = b.Image(root, "Thumbnail", MenuIcons.RoundedRect, MenuTheme.WithAlpha(theme.midnight, 0.9f), true);
            MenuBuilder.Place(thumbFrame.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, 0f), new Vector2(180f, 118f));
            if (entry.thumbnail != null)
            {
                var image = b.Image(thumbFrame.rectTransform, "Image", entry.thumbnail, Color.white);
                MenuBuilder.Stretch(image.rectTransform, 4f);
                image.preserveAspect = true;
            }
            else
            {
                var placeholder = b.Image(thumbFrame.rectTransform, "Placeholder Icon", MenuIcons.Get(MenuIcon.Door), MenuTheme.WithAlpha(theme.antiqueGold, 0.45f));
                MenuBuilder.Place(placeholder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(46f, 46f));
                var noPreview = b.Text(thumbFrame.rectTransform, "No Preview", "NO PREVIEW", theme.captionSize * 0.75f, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Center);
                noPreview.characterSpacing = 4f;
                MenuBuilder.Place(noPreview.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(170f, 24f));
            }

            // Move the card text to the right of the thumbnail.
            ShiftLeft(card.Label, 224f);
            ShiftLeft(card.Description, 224f);
            if (card.Description != null)
                card.Description.textWrappingMode = TextWrappingModes.Normal;

            var badgeText = entry.developmentOnly ? "DEV" : !string.IsNullOrWhiteSpace(entry.difficulty) ? entry.difficulty.ToUpperInvariant() : null;
            if (badgeText != null)
            {
                var badge = b.Image(root, "Badge", MenuIcons.RoundedOutline, MenuTheme.WithAlpha(entry.developmentOnly ? theme.mutedText : theme.antiqueGold, 0.9f), true);
                MenuBuilder.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(-70f, -30f), new Vector2(100f, 34f));
                var text = b.Text(badge.rectTransform, "Text", badgeText, theme.captionSize * 0.8f, entry.developmentOnly ? theme.mutedText : theme.antiqueGold, theme.BodyFont, TextAlignmentOptions.Center);
                text.fontStyle = FontStyles.Bold;
                MenuBuilder.Stretch(text.rectTransform, 2f);
                if (card.Label != null)
                    card.Label.rectTransform.offsetMax = new Vector2(-130f, card.Label.rectTransform.offsetMax.y);
            }
            if (!canLoad)
            {
                var locked = b.Image(root, "Unavailable", MenuIcons.Get(MenuIcon.Lock), theme.mutedText);
                MenuBuilder.Place(locked.rectTransform, new Vector2(1f, 0f), new Vector2(-46f, 40f), new Vector2(34f, 34f));
            }
        }

        static void ShiftLeft(TMP_Text text, float left)
        {
            if (text == null)
                return;
            var rect = text.rectTransform;
            rect.offsetMin = new Vector2(left, rect.offsetMin.y);
        }

        void ConfirmScene(SceneCatalog.Entry entry)
        {
            if (m_Loading)
                return;
            var title = string.IsNullOrWhiteSpace(entry.displayName) ? entry.sceneName : entry.displayName;
            m_Context.Dialog.Show(title.ToUpperInvariant(), "The door is unlocked. Step inside when you are ready.", "ENTER", () => LoadScene(entry.sceneName), false, "NOT YET", MenuIcon.Door);
        }

        void LoadScene(string sceneName)
        {
            if (m_Loading)
                return;
            m_Settings?.CancelCalibration();
            var service = SceneTransitionService.Instance;
            m_Loading = true;
            m_Context.Navigator.Locked = true;
            if (m_Events != null)
                m_Events.Suspended = true;

            var started = service.TryLoad(sceneName, MenuExitSequence, error =>
            {
                // Loading could not start (or failed): give the player a usable menu and a clear message.
                m_Loading = false;
                if (m_CanvasGroup != null)
                    m_CanvasGroup.alpha = 1f;
                m_Context.Navigator.Locked = false;
                if (m_Events != null)
                    m_Events.Suspended = false;
                MenuFeedback.Sound(MenuSound.Error);
                m_Context.Dialog.Show("THE DOOR WILL NOT OPEN", error, "OK", null, false, null, MenuIcon.Warning);
            });
            if (!started)
                m_Loading = false;
        }

        // Runs before the fade: menu fades away, unlock sound, the door swings open (if the house has a bound door).
        IEnumerator MenuExitSequence()
        {
            var fadeTime = MenuSettings.ReduceMotion ? 0.05f : 0.45f;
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
                while (opening.MoveNext() && swingTime < 1.1f)
                {
                    swingTime += Time.unscaledDeltaTime;
                    yield return null;
                }
                StartCoroutine(Finish(opening));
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
            m_Context.Dialog.Show("LEAVE THE HOUSE?", "The game will close. Your settings are saved.", "QUIT", Quit, true, "STAY", MenuIcon.Exit);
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
            target.position = camera.transform.position + forward * distance;
            target.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }
}
