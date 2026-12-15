using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Loads scenes asynchronously behind a fade to black. Only one load can run at a time; a second request is
    /// rejected, and a scene the build cannot load never starts a load (the caller gets a message and the menu stays
    /// usable). Settings are saved before leaving.
    /// An optional "before fade" step (e.g. the front door opening) can run first; it is time-limited, so a missing or
    /// broken environment object can never block loading.
    /// Unity cannot cancel a scene load once it has started. A slow load therefore keeps the black screen with a
    /// visible status line until it finishes; it never activates a half-loaded scene and never promises a recovery it
    /// cannot make. Survives scene loads (DontDestroyOnLoad) so it can fade the new scene in.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class SceneTransitionService : MonoBehaviour
    {
        public enum State
        {
            Idle,
            Leaving,
            Loading,
            Arriving,
        }

        const float k_FadeOutTime = 0.6f;
        const float k_FadeInTime = 0.8f;
        const float k_MaxPreTransitionTime = 4f;
        const float k_StatusDelay = 0.6f;
        const float k_SlowLoadWarning = 12f;
        const float k_VerySlowLoad = 45f;

        static SceneTransitionService s_Instance;

        ScreenFader m_Fader;
        State m_State;
        string m_TargetScene;

        public State CurrentState => m_State;
        public bool IsBusy => m_State != State.Idle;

        /// <summary>True while any transition runs (does not create the service).</summary>
        public static bool Busy => s_Instance != null && s_Instance.IsBusy;
        public string TargetScene => m_TargetScene;

        /// <summary>Raised just before the new scene is activated (old scene still loaded, screen black).</summary>
        public static event Action<string> BeforeSceneActivation;
        /// <summary>Raised after the new scene faded in.</summary>
        public static event Action<string> TransitionFinished;
        /// <summary>Raised when a started transition could not load its scene (after the screen faded back in).</summary>
        public static event Action<string, string> TransitionFailed;

        public static SceneTransitionService Instance
        {
            get
            {
                if (s_Instance == null && Application.isPlaying)
                {
                    var serviceObject = new GameObject("[Scene Transitions]");
                    DontDestroyOnLoad(serviceObject);
                    s_Instance = serviceObject.AddComponent<SceneTransitionService>();
                }
                return s_Instance;
            }
        }

        void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            s_Instance = this;
            m_Fader = ScreenFader.Create(transform);
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        public static bool SceneCanLoad(string sceneName)
        {
            return !string.IsNullOrWhiteSpace(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
        }

        /// <summary>Starts a catalog destination. In the Editor a scene that is not in the build yet is opened from its path.</summary>
        public bool TryLoad(SceneCatalog.Entry entry, Func<IEnumerator> beforeFade, Action<string> onError, string status = "Entering")
        {
            if (entry == null)
            {
                onError?.Invoke("Nothing to load.");
                return false;
            }
            var editorPath = SceneCatalog.StatusOf(entry) == DestinationStatus.EditorOnly ? entry.scenePath : null;
            return TryLoad(entry.sceneName, beforeFade, onError, status, editorPath);
        }

        /// <summary>
        /// Starts a transition. Returns false (and calls <paramref name="onError"/>) when the scene cannot be loaded or a
        /// transition is already running. <paramref name="beforeFade"/> is optional and time-limited.
        /// </summary>
        public bool TryLoad(string sceneName, Func<IEnumerator> beforeFade, Action<string> onError, string status = "Entering", string editorScenePath = null)
        {
            if (IsBusy)
            {
                // A duplicate request (double trigger, second hand) is ignored, not reported as a failure.
                return false;
            }
            var editorOnly = false;
#if UNITY_EDITOR
            editorOnly = !SceneCanLoad(sceneName) && !string.IsNullOrEmpty(editorScenePath) && System.IO.File.Exists(editorScenePath);
#endif
            if (!SceneCanLoad(sceneName) && !editorOnly)
            {
                var message = $"'{sceneName}' is not included in this version of the game.";
                Debug.LogError($"SceneTransitionService: '{sceneName}' cannot be loaded. It is not an enabled scene in the Build Profiles scene list.", this);
                onError?.Invoke(message);
                return false;
            }
            if (editorOnly)
                Debug.LogWarning($"SceneTransitionService: '{sceneName}' is not in the build scene list; opening it from '{editorScenePath}' because this is the Editor. A player build cannot load it.", this);

            m_TargetScene = sceneName;
            StartCoroutine(Transition(sceneName, editorOnly ? editorScenePath : null, beforeFade, onError, status));
            return true;
        }

        IEnumerator Transition(string sceneName, string editorScenePath, Func<IEnumerator> beforeFade, Action<string> onError, string status)
        {
            m_State = State.Leaving;
            MenuSettings.SaveNow();

            if (beforeFade != null)
                yield return RunLimited(beforeFade);

            var audio = MenuAudio.Instance;
            if (audio != null)
            {
                audio.StopMenuLoops(k_FadeOutTime + 0.3f);
                audio.FadeOutEmitters(k_FadeOutTime);
            }
            yield return m_Fader.FadeTo(1f, k_FadeOutTime);

            m_State = State.Loading;
            AsyncOperation operation = null;
            try
            {
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(editorScenePath))
                    operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(editorScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                else
#endif
                    operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            if (operation == null)
            {
                yield return Recover(sceneName, onError, "The scene could not be started. Your settings are saved.");
                yield break;
            }

            operation.allowSceneActivation = false;
            var started = Time.realtimeSinceStartup;
            var stage = 0;
            while (operation.progress < 0.9f)
            {
                var elapsed = Time.realtimeSinceStartup - started;
                // Feedback stays visible for as long as the load takes. Unity cannot cancel it, so no false "cancel".
                if (stage < 1 && elapsed > k_StatusDelay)
                {
                    stage = 1;
                    m_Fader.SetStatus(status);
                }
                if (stage < 2 && elapsed > k_SlowLoadWarning)
                {
                    stage = 2;
                    m_Fader.SetStatus("Still loading. This can take a moment the first time.");
                    Debug.LogWarning($"SceneTransitionService: '{sceneName}' has been loading for {elapsed:0} s (progress {operation.progress:P0}).", this);
                }
                if (stage < 3 && elapsed > k_VerySlowLoad)
                {
                    stage = 3;
                    m_Fader.SetStatus("Still loading. If nothing changes, take the headset off and restart the game.");
                    Debug.LogError($"SceneTransitionService: '{sceneName}' is still loading after {elapsed:0} s (progress {operation.progress:P0}).", this);
                }
                yield return null;
            }

            BeforeSceneActivation?.Invoke(sceneName);
            // The game may have been paused (pause menu -> main menu / restart). The new scene must start unpaused.
            GamePause.ForceResume();
            operation.allowSceneActivation = true;
            while (!operation.isDone)
                yield return null;

            m_State = State.Arriving;
            m_Fader.SetStatus(null);
            // Give the new scene two frames to run Awake/Start (rig, comfort settings, arms) before revealing it.
            yield return null;
            yield return null;
            m_Fader.SetInstant(1f);
            yield return m_Fader.FadeTo(0f, k_FadeInTime);
            m_State = State.Idle;
            m_TargetScene = null;
            TransitionFinished?.Invoke(sceneName);
        }

        IEnumerator RunLimited(Func<IEnumerator> step)
        {
            IEnumerator routine = null;
            try
            {
                routine = step();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
            if (routine == null)
                yield break;

            var started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - started < k_MaxPreTransitionTime)
            {
                bool moved;
                try
                {
                    moved = routine.MoveNext();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                    yield break;
                }
                if (!moved)
                    yield break;
                // Only frame waits are supported inside the pre-fade step; any yielded value waits one frame.
                yield return null;
            }
            Debug.LogWarning("SceneTransitionService: the pre-transition animation took too long and was skipped.", this);
        }

        IEnumerator Recover(string sceneName, Action<string> onError, string message)
        {
            Debug.LogError($"SceneTransitionService: {message} ({sceneName})", this);
            m_Fader.SetStatus(null);
            yield return m_Fader.FadeTo(0f, 0.5f);
            m_State = State.Idle;
            m_TargetScene = null;
            // The caller restores its own state (menu, door, audio) in onError; it runs exactly once.
            onError?.Invoke(message);
            TransitionFailed?.Invoke(sceneName, message);
        }
    }
}
