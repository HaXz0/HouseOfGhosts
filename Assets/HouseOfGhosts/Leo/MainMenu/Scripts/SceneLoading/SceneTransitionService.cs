using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Loads scenes asynchronously behind a fade to black. Only one load can run at a time; invalid scene names never
    /// start a load (the caller gets an error message and the menu stays usable). Settings are saved before leaving.
    /// An optional "before fade" step (e.g. the front door opening) can run first; it is skipped if it takes too long,
    /// so a missing or broken environment object can never block loading.
    /// Survives scene loads (DontDestroyOnLoad) so it can fade the new scene in.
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

        const float k_FadeOutTime = 0.75f;
        const float k_FadeInTime = 0.9f;
        const float k_MaxPreTransitionTime = 4f;
        const float k_SlowLoadWarning = 15f;
        const float k_LoadGiveUp = 120f;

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

        /// <summary>
        /// Starts a transition. Returns false (and calls <paramref name="onError"/>) when the scene cannot be loaded or a
        /// transition is already running. <paramref name="beforeFade"/> is optional and time-limited.
        /// </summary>
        public bool TryLoad(string sceneName, Func<IEnumerator> beforeFade, Action<string> onError, string status = "ENTERING")
        {
            if (IsBusy)
            {
                onError?.Invoke("A scene is already loading.");
                return false;
            }
            if (!SceneCanLoad(sceneName))
            {
                var message = $"'{sceneName}' cannot be loaded. Check that it is enabled in the Build Profiles scene list.";
                Debug.LogError("SceneTransitionService: " + message, this);
                onError?.Invoke(message);
                return false;
            }

            m_TargetScene = sceneName;
            StartCoroutine(Transition(sceneName, beforeFade, onError, status));
            return true;
        }

        IEnumerator Transition(string sceneName, Func<IEnumerator> beforeFade, Action<string> onError, string status)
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
                operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            if (operation == null)
            {
                yield return Recover(onError, $"Could not start loading '{sceneName}'.");
                yield break;
            }

            operation.allowSceneActivation = false;
            var started = Time.realtimeSinceStartup;
            var warned = false;
            while (operation.progress < 0.9f)
            {
                var elapsed = Time.realtimeSinceStartup - started;
                if (!warned && elapsed > k_SlowLoadWarning)
                {
                    warned = true;
                    m_Fader.SetStatus("STILL LOADING...");
                    Debug.LogWarning($"SceneTransitionService: '{sceneName}' has been loading for {elapsed:0} s (progress {operation.progress:P0}).", this);
                }
                else if (!warned)
                {
                    m_Fader.SetStatus(elapsed > 0.6f ? status : null);
                }
                if (elapsed > k_LoadGiveUp)
                {
                    Debug.LogError($"SceneTransitionService: giving up waiting for '{sceneName}' after {elapsed:0} s; activating whatever is loaded.", this);
                    break;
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

        IEnumerator Recover(Action<string> onError, string message)
        {
            Debug.LogError("SceneTransitionService: " + message, this);
            m_Fader.SetStatus(null);
            yield return m_Fader.FadeTo(0f, 0.5f);
            m_State = State.Idle;
            m_TargetScene = null;
            onError?.Invoke(message);
        }
    }
}
