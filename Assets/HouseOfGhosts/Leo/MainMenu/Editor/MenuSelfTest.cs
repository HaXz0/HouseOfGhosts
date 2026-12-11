using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Tools > House of Ghosts > Menu > Run Self-Test: automated checks of the menu logic that do not need a headset.
    /// It backs up and restores every PlayerPrefs key it touches and destroys every object it creates.
    /// (Kept out of NUnit on purpose: Leo's scripts live in Assembly-CSharp, which test assemblies cannot reference.)
    /// </summary>
    static class MenuSelfTest
    {
        static readonly string[] k_TouchedKeys =
        {
            "PlayerTestScene.Movement", "PlayerTestScene.Turn", "PlayerTestScene.MoveSpeed", "PlayerTestScene.SnapAngle",
            "PlayerTestScene.TurnSpeed", "PlayerTestScene.Vignette", "PlayerTestScene.VignetteStrength", "Settings.MasterVolume",
            "HouseOfGhosts.Settings.MusicVolume", "HouseOfGhosts.Settings.AmbienceVolume", "HouseOfGhosts.Settings.EffectsVolume",
            "HouseOfGhosts.Settings.InterfaceVolume", "HouseOfGhosts.Settings.MenuHaptics", "HouseOfGhosts.Settings.HapticStrength",
            "HouseOfGhosts.Settings.ReduceFlashing", "HouseOfGhosts.Settings.ReduceMenuMotion", "HouseOfGhosts.Settings.MenuSupernaturalEvents",
            "HouseOfGhosts.Settings.LargeText", "HouseOfGhosts.Settings.SchemaVersion", "HouseOfGhosts.Onboarding.Completed",
            "HouseOfGhosts.SelfTest.Unrelated",
        };

        [MenuItem("Tools/House of Ghosts/Menu/Run Self-Test", priority = 11)]
        static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Run the menu self-test outside Play Mode.");
                return;
            }
            var results = Run();
            var failed = results.FindAll(r => !r.passed);
            var text = $"House of Ghosts menu self-test: {results.Count - failed.Count}/{results.Count} passed.\n" +
                       string.Join("\n", results.ConvertAll(r => (r.passed ? "PASS  " : "FAIL  ") + r.name + (r.passed ? "" : "  -> " + r.message)));
            if (failed.Count > 0) Debug.LogError(text); else Debug.Log(text);
        }

        public struct Result
        {
            public string name;
            public bool passed;
            public string message;
        }

        public static List<Result> Run()
        {
            var results = new List<Result>();
            var backup = Backup();
            try
            {
                Check(results, "Settings clamp invalid saved values", SettingsClamp);
                Check(results, "Presets change only movement, turning, vignette", PresetsAreScoped);
                Check(results, "Reset keeps unrelated PlayerPrefs, height and onboarding", ResetIsScoped);
                Check(results, "Existing comfort keys stay compatible", ComfortKeysCompatible);
                Check(results, "Scene catalog finds duplicates and missing names", CatalogValidation);
                Check(results, "Pause restores the previous time scale", PauseRestoresTimeScale);
                Check(results, "Repeated pause/resume is stable", RepeatedPause);
                Check(results, "Icons and sprites generate", IconsGenerate);
                Check(results, "Menu page builds with one header and working controls", PageBuilds);
                Check(results, "Navigator keeps only one page active under rapid navigation", NavigatorRapid);
                Check(results, "Disabled button never fires", DisabledButton);
            }
            finally
            {
                Restore(backup);
                MenuSettings.Reload();
                MenuSettings.BindComfort(null);
                GamePause.ForceResume();
                Time.timeScale = 1f;
            }
            return results;
        }

        static void Check(List<Result> results, string name, Action test)
        {
            try
            {
                test();
                results.Add(new Result { name = name, passed = true });
            }
            catch (Exception exception)
            {
                results.Add(new Result { name = name, passed = false, message = exception.Message });
            }
        }

        static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
        }

        // ---------- Tests ----------

        static void SettingsClamp()
        {
            PlayerPrefs.SetFloat("HouseOfGhosts.Settings.MusicVolume", 7f);
            PlayerPrefs.SetFloat("HouseOfGhosts.Settings.HapticStrength", float.NaN);
            MenuSettings.Reload();
            Assert(Mathf.Approximately(MenuSettings.MusicVolume, 1f), "music volume should clamp to 1, was " + MenuSettings.MusicVolume);
            Assert(Mathf.Approximately(MenuSettings.HapticStrength, MenuSettings.DefaultHapticStrength), "NaN haptic strength should fall back to the default");

            var comfort = new ComfortSettings { MoveSpeed = 99f, SnapAngle = -5f, TurnSpeed = float.NaN, VignetteStrength = 3f };
            MenuSettings.BindComfort(comfort);
            Assert(comfort.MoveSpeed <= ComfortSettings.MaxMoveSpeed && comfort.SnapAngle >= ComfortSettings.MinSnapAngle, "comfort values should clamp");
            Assert(!float.IsNaN(comfort.TurnSpeed) && comfort.VignetteStrength <= ComfortSettings.MaxVignetteStrength, "invalid comfort values should be replaced");
        }

        static void PresetsAreScoped()
        {
            var comfort = new ComfortSettings { MoveSpeed = 1.3f, SnapAngle = 30f, TurnSpeed = 90f };
            MenuSettings.BindComfort(comfort);
            MenuSettings.MusicVolume = 0.2f;
            MenuSettings.ApplyPreset(ComfortPreset.Experienced);
            Assert(comfort.SmoothMovement && comfort.SmoothTurning, "Experienced = smooth walk + smooth turn");
            Assert(Mathf.Approximately(comfort.MoveSpeed, 1.3f) && Mathf.Approximately(comfort.SnapAngle, 30f) && Mathf.Approximately(comfort.TurnSpeed, 90f), "preset changed speeds");
            Assert(Mathf.Approximately(MenuSettings.MusicVolume, 0.2f), "preset changed audio");
            Assert(MenuSettings.DetectPreset() == ComfortPreset.Experienced, "preset not detected");
            MenuSettings.ApplyPreset(ComfortPreset.Comfortable);
            Assert(!comfort.SmoothMovement && !comfort.SmoothTurning && comfort.VignetteEnabled, "Comfortable = teleport + snap + vignette");
            comfort.VignetteStrength = 0.33f;
            Assert(MenuSettings.DetectPreset() == ComfortPreset.Custom, "edited values should read as Custom");
        }

        static void ResetIsScoped()
        {
            PlayerPrefs.SetString("HouseOfGhosts.SelfTest.Unrelated", "keep me");
            MenuSettings.OnboardingCompleted = true;
            var comfort = new ComfortSettings { SmoothMovement = true, SmoothTurning = true, MoveSpeed = 3f, SnapAngle = 60f, TurnSpeed = 100f, VignetteEnabled = false, VignetteStrength = 0.1f };
            MenuSettings.BindComfort(comfort);
            MenuSettings.ReduceMotion = true;
            MenuSettings.ResetToDefaults(2.5f, 45f, 60f);
            MenuSettings.SaveNow();
            Assert(PlayerPrefs.GetString("HouseOfGhosts.SelfTest.Unrelated", "") == "keep me", "reset removed an unrelated key");
            Assert(MenuSettings.OnboardingCompleted, "reset cleared onboarding progress");
            Assert(!comfort.SmoothMovement && !comfort.SmoothTurning && comfort.VignetteEnabled && Mathf.Approximately(comfort.MoveSpeed, 2.5f), "comfort not reset");
            Assert(!MenuSettings.ReduceMotion, "accessibility not reset");
        }

        static void ComfortKeysCompatible()
        {
            var comfort = new ComfortSettings { SmoothMovement = true, SmoothTurning = false, MoveSpeed = 1.7f, SnapAngle = 30f, TurnSpeed = 70f, VignetteEnabled = true, VignetteStrength = 0.4f };
            MenuSettings.BindComfort(comfort);
            MenuSettings.SaveNow();
            Assert(PlayerPrefs.GetInt("PlayerTestScene.Movement", -1) == 1, "movement key changed");
            Assert(Mathf.Approximately(PlayerPrefs.GetFloat("PlayerTestScene.MoveSpeed", -1f), 1.7f), "move speed key changed");
            var reloaded = ComfortSettings.Load(2.5f, 45f, 60f);
            Assert(reloaded.SmoothMovement && Mathf.Approximately(reloaded.SnapAngle, 30f), "wrist-menu loader reads different values");
        }

        static void CatalogValidation()
        {
            var catalog = ScriptableObject.CreateInstance<SceneCatalog>();
            try
            {
                catalog.entries.Add(new SceneCatalog.Entry { sceneName = "A", displayName = "A" });
                catalog.entries.Add(new SceneCatalog.Entry { sceneName = "A", displayName = "A again" });
                catalog.entries.Add(new SceneCatalog.Entry { sceneName = "", displayName = "Nameless" });
                catalog.entries.Add(new SceneCatalog.Entry { sceneName = "B", displayName = "B", sortOrder = -1 });
                var problems = catalog.Validate(name => name == "A");
                Assert(problems.Exists(p => p.Contains("more than once")), "duplicate not reported");
                Assert(problems.Exists(p => p.Contains("no scene name")), "missing scene name not reported");
                Assert(problems.Exists(p => p.Contains("'B' is not")), "scene missing from build not reported");
                var visible = catalog.VisibleEntries();
                Assert(visible.Count == 3 && visible[0].sceneName == "B", "sorting / filtering wrong");
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        static void PauseRestoresTimeScale()
        {
            Time.timeScale = 0.5f;
            GamePause.Pause();
            Assert(GamePause.IsPaused && Mathf.Approximately(Time.timeScale, 0f), "pause did not stop time");
            Assert(ArmsVRController.UseUnscaledTime && AudioListener.pause, "arms/audio not switched for pause");
            GamePause.Resume();
            Assert(!GamePause.IsPaused && Mathf.Approximately(Time.timeScale, 0.5f), "previous time scale not restored: " + Time.timeScale);
            Assert(!ArmsVRController.UseUnscaledTime && !AudioListener.pause, "arms/audio not restored");
            Assert(GamePause.InteractionLocked, "grabs should stay blocked for a moment after resuming");
            Time.timeScale = 1f;
        }

        static void RepeatedPause()
        {
            for (var i = 0; i < 20; i++)
            {
                GamePause.Pause();
                GamePause.Pause();
                GamePause.Resume();
                GamePause.Resume();
            }
            Assert(!GamePause.IsPaused && Mathf.Approximately(Time.timeScale, 1f), "state drifted after repeated pause/resume");
            GamePause.Pause();
            GamePause.ForceResume();
            Assert(!GamePause.InteractionLocked && Mathf.Approximately(Time.timeScale, 1f), "force resume left a lock");
        }

        static void IconsGenerate()
        {
            foreach (MenuIcon icon in Enum.GetValues(typeof(MenuIcon)))
            {
                if (icon == MenuIcon.None)
                    continue;
                var sprite = MenuIcons.Get(icon);
                Assert(sprite != null && sprite.texture != null, "icon " + icon + " missing");
            }
            Assert(MenuIcons.RoundedRect.border.x > 0f, "rounded rect should be 9-sliced");
            Assert(MenuIcons.Glow != null && MenuIcons.Diamond != null && MenuIcons.RoundedOutline != null, "decor sprites missing");
        }

        static GameObject BuildTestCanvas(out MenuBuilder builder, out RectTransform pages, out MenuNavigator navigator)
        {
            builder = new MenuBuilder(MenuTheme.Current, 1f);
            var canvas = builder.CreateWorldCanvas("Menu Self-Test Canvas", null, new Vector2(1100f, 900f), 2.4f, null, 0);
            canvas.gameObject.hideFlags = HideFlags.HideAndDontSave;
            pages = MenuBuilder.Rect("Pages", canvas.transform);
            navigator = canvas.gameObject.AddComponent<MenuNavigator>();
            navigator.Initialize(builder.Theme);
            return canvas.gameObject;
        }

        static void PageBuilds()
        {
            var root = BuildTestCanvas(out var builder, out var pages, out var navigator);
            try
            {
                var clicks = 0;
                var page = builder.Page(pages, "test", "TEST", "Subtitle", () => { });
                var column = MenuBuilder.ColumnOf(page);
                builder.Button(column, MenuButtonStyle.Primary, "PRIMARY", "desc", MenuIcon.Door, () => clicks++);
                var toggle = builder.Toggle(column, "TOGGLE", "hint", null);
                var slider = builder.Slider(column, "SLIDER", 0f, 1f, 0.5f, false, v => $"{v:0.00}", null);
                var segmented = builder.Segmented(column, "SEG", new[] { "A", "B" }, null);
                navigator.Register(page);
                Assert(page.GetComponentsInChildren<MenuButton>(true).Length == 5, "expected back + primary + toggle + 2 segments");
                toggle.SetValue(true, true);
                Assert(toggle.Value && toggle.Button.IsOn, "toggle state");
                slider.SetValueSilently(0.25f);
                Assert(Mathf.Approximately(slider.Slider.value, 0.25f), "slider value");
                segmented.SetSelected(1);
                Assert(!segmented.Options[0].IsOn && segmented.Options[1].IsOn, "segmented selection");
                var raycastTargets = 0;
                foreach (var graphic in page.GetComponentsInChildren<Graphic>(true))
                {
                    if (graphic.raycastTarget)
                        raycastTargets++;
                }
                Assert(raycastTargets <= 8, "too many raycast targets on a small page: " + raycastTargets);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void NavigatorRapid()
        {
            var root = BuildTestCanvas(out var builder, out var pages, out var navigator);
            try
            {
                var a = builder.Page(pages, "a", "A", null, null);
                var b = builder.Page(pages, "b", "B", null, null);
                var c = builder.Page(pages, "c", "C", null, null);
                navigator.Register(a);
                navigator.Register(b);
                navigator.Register(c);
                navigator.ShowRoot("a");
                for (var i = 0; i < 10; i++)
                {
                    navigator.Show("b");
                    navigator.Show("c");
                    navigator.Back();
                }
                var active = 0;
                foreach (var page in new[] { a, b, c })
                {
                    if (page.gameObject.activeSelf && page.Group.interactable)
                        active++;
                }
                Assert(active == 1, "interactable pages: " + active);
                Assert(navigator.Current != null && navigator.Current.Group.interactable, "current page not interactable");
                navigator.Locked = true;
                Assert(!navigator.Current.Group.interactable, "locked page still interactable");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void DisabledButton()
        {
            var root = BuildTestCanvas(out var builder, out var pages, out _);
            try
            {
                var fired = 0;
                var button = builder.Button(pages, MenuButtonStyle.Secondary, "X", null, MenuIcon.None, () => fired++);
                button.SetInteractable(false);
                button.OnSubmit(null);
                Assert(fired == 0, "disabled button fired");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ---------- PlayerPrefs backup ----------

        static Dictionary<string, object> Backup()
        {
            var backup = new Dictionary<string, object>();
            foreach (var key in k_TouchedKeys)
            {
                if (!PlayerPrefs.HasKey(key))
                {
                    backup[key] = null;
                    continue;
                }
                // PlayerPrefs has no type query: read float, int and string sentinels to find the stored type.
                var asString = PlayerPrefs.GetString(key, "\u0001");
                if (asString != "\u0001")
                    backup[key] = asString;
                else if (!Mathf.Approximately(PlayerPrefs.GetFloat(key, float.MinValue), float.MinValue))
                    backup[key] = PlayerPrefs.GetFloat(key);
                else
                    backup[key] = PlayerPrefs.GetInt(key);
            }
            return backup;
        }

        static void Restore(Dictionary<string, object> backup)
        {
            foreach (var pair in backup)
            {
                switch (pair.Value)
                {
                    case null: PlayerPrefs.DeleteKey(pair.Key); break;
                    case string s: PlayerPrefs.SetString(pair.Key, s); break;
                    case float f: PlayerPrefs.SetFloat(pair.Key, f); break;
                    case int i: PlayerPrefs.SetInt(pair.Key, i); break;
                }
            }
            PlayerPrefs.Save();
        }
    }
}
