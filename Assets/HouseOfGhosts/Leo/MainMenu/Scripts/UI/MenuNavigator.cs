using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// One menu page: a full-size panel with a CanvasGroup. Hidden pages are deactivated, so they cost nothing
    /// and can never receive input.
    /// </summary>
    public sealed class MenuPage : MonoBehaviour
    {
        public string Id { get; private set; }
        public string Title { get; private set; }
        public CanvasGroup Group { get; private set; }
        public RectTransform Rect { get; private set; }
        public RectTransform Content { get; set; }

        /// <summary>Called every time the page becomes visible, before it fades in. Refresh values here.</summary>
        public event Action Opened;
        public event Action Closed;

        internal Coroutine fade;

        public void Initialize(string id, string title)
        {
            Id = id;
            Title = title;
            Rect = (RectTransform)transform;
            Group = GetComponent<CanvasGroup>();
            if (Group == null)
                Group = gameObject.AddComponent<CanvasGroup>();
        }

        internal void RaiseOpened() => Opened?.Invoke();
        internal void RaiseClosed() => Closed?.Invoke();
    }

    /// <summary>
    /// Page history with short cross-fades. Safe under rapid navigation: a new request finishes the running
    /// transition instantly, only the visible page is interactable, and a short input guard stops a held trigger
    /// from clicking something on the page that just appeared.
    /// </summary>
    public sealed class MenuNavigator : MonoBehaviour
    {
        const float k_PageInputGuard = 0.18f;

        readonly Dictionary<string, MenuPage> m_Pages = new Dictionary<string, MenuPage>();
        readonly Stack<MenuPage> m_History = new Stack<MenuPage>();

        MenuPage m_Current;
        MenuPage m_Leaving;
        bool m_Locked;
        MenuTheme m_Theme;

        public MenuPage Current => m_Current;
        public event Action<MenuPage> PageChanged;

        /// <summary>When locked (dialog open, scene loading) the current page is visible but not interactable.</summary>
        public bool Locked
        {
            get => m_Locked;
            set
            {
                m_Locked = value;
                if (m_Current != null)
                    SetInteractive(m_Current, !value);
            }
        }

        public void Initialize(MenuTheme theme)
        {
            m_Theme = theme;
        }

        public void Register(MenuPage page)
        {
            m_Pages[page.Id] = page;
            page.gameObject.SetActive(false);
            page.Group.alpha = 0f;
            SetInteractive(page, false);
        }

        public MenuPage Get(string id) => id != null && m_Pages.TryGetValue(id, out var page) ? page : null;

        public bool Show(string id, bool addToHistory = true)
        {
            var page = Get(id);
            if (page == null)
            {
                Debug.LogWarning($"Menu page '{id}' does not exist.", this);
                return false;
            }
            Show(page, addToHistory);
            return true;
        }

        public void Show(MenuPage page, bool addToHistory = true)
        {
            if (page == null || page == m_Current)
                return;

            FinishLeaving();
            if (addToHistory && m_Current != null)
                m_History.Push(m_Current);

            var previous = m_Current;
            m_Current = page;
            if (previous != null)
                BeginLeave(previous);
            BeginEnter(page);
            PageChanged?.Invoke(page);
        }

        /// <summary>Returns to the previous page. Returns false when there is no history.</summary>
        public bool Back()
        {
            while (m_History.Count > 0)
            {
                var previous = m_History.Pop();
                if (previous == null)
                    continue;
                Show(previous, false);
                return true;
            }
            return false;
        }

        /// <summary>Shows a page and forgets the history (e.g. back to the root page).</summary>
        public void ShowRoot(string id)
        {
            m_History.Clear();
            Show(id, false);
        }

        public void ClearHistory() => m_History.Clear();

        /// <summary>The ids from the root page to the current page, oldest first (used to survive a menu rebuild).</summary>
        public List<string> CurrentPath()
        {
            var path = new List<string>(m_History.Count + 1);
            foreach (var page in m_History)
            {
                if (page != null)
                    path.Add(page.Id);
            }
            path.Reverse();
            if (m_Current != null)
                path.Add(m_Current.Id);
            return path;
        }

        /// <summary>Shows the last page of <paramref name="path"/> with the earlier ones as Back history. Unknown ids are skipped.</summary>
        public bool ShowPath(IList<string> path)
        {
            if (path == null || path.Count == 0)
                return false;
            HideAll();
            var shown = false;
            foreach (var id in path)
            {
                var page = Get(id);
                if (page == null)
                    continue;
                if (!shown)
                    Show(page, false);
                else
                    Show(page, true);
                shown = true;
            }
            return shown;
        }

        /// <summary>Hides everything instantly (used before the menu is rebuilt or destroyed).</summary>
        public void HideAll()
        {
            FinishLeaving();
            if (m_Current != null)
            {
                StopFade(m_Current);
                m_Current.RaiseClosed();
                m_Current.Group.alpha = 0f;
                SetInteractive(m_Current, false);
                m_Current.gameObject.SetActive(false);
            }
            m_Current = null;
            m_History.Clear();
        }

        void BeginEnter(MenuPage page)
        {
            StopFade(page);
            page.gameObject.SetActive(true);
            page.transform.SetAsLastSibling();
            page.RaiseOpened();
            SetInteractive(page, !m_Locked);
            MenuButton.BlockInput(k_PageInputGuard);

            if (MenuSettings.ReduceMotion || !isActiveAndEnabled)
            {
                page.Group.alpha = 1f;
                if (page.Content != null)
                    page.Content.anchoredPosition = Vector2.zero;
                return;
            }
            page.fade = StartCoroutine(FadePage(page, 1f, false));
        }

        void BeginLeave(MenuPage page)
        {
            StopFade(page);
            SetInteractive(page, false);
            page.RaiseClosed();
            m_Leaving = page;
            if (MenuSettings.ReduceMotion || !isActiveAndEnabled)
            {
                FinishLeaving();
                return;
            }
            page.fade = StartCoroutine(FadePage(page, 0f, true));
        }

        void FinishLeaving()
        {
            if (m_Leaving == null)
                return;
            StopFade(m_Leaving);
            m_Leaving.Group.alpha = 0f;
            m_Leaving.gameObject.SetActive(false);
            m_Leaving = null;
        }

        IEnumerator FadePage(MenuPage page, float target, bool deactivateAtEnd)
        {
            var theme = m_Theme != null ? m_Theme : MenuTheme.Current;
            var duration = Mathf.Max(0.01f, theme.pageFadeTime);
            var start = page.Group.alpha;
            var entering = target > start;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                page.Group.alpha = Mathf.Lerp(start, target, t);
                if (entering && page.Content != null)
                    page.Content.anchoredPosition = new Vector2(0f, Mathf.Lerp(-10f, 0f, t));
                yield return null;
            }

            page.Group.alpha = target;
            if (page.Content != null)
                page.Content.anchoredPosition = Vector2.zero;
            page.fade = null;
            if (deactivateAtEnd)
            {
                page.gameObject.SetActive(false);
                if (m_Leaving == page)
                    m_Leaving = null;
            }
        }

        void StopFade(MenuPage page)
        {
            if (page.fade != null)
            {
                StopCoroutine(page.fade);
                page.fade = null;
            }
        }

        static void SetInteractive(MenuPage page, bool interactive)
        {
            page.Group.interactable = interactive;
            page.Group.blocksRaycasts = interactive;
        }

        void OnDisable()
        {
            // Coroutines stop with the object; leave pages in a consistent state.
            FinishLeaving();
            if (m_Current != null)
            {
                m_Current.fade = null;
                m_Current.Group.alpha = 1f;
                if (m_Current.Content != null)
                    m_Current.Content.anchoredPosition = Vector2.zero;
            }
        }
    }
}
