using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Head-locked fade to black for scene transitions (the only head-locked visual in the menus; it never moves the camera).
    /// A screen-space-camera canvas a few centimetres in front of the XR camera renders in both eyes.
    /// It re-attaches to the new scene's camera after every load. A small status line + spinner can be shown while black.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class ScreenFader : MonoBehaviour
    {
        Canvas m_Canvas;
        CanvasGroup m_Group;
        CanvasGroup m_StatusGroup;
        TMP_Text m_Status;
        Coroutine m_Fade;

        public float Alpha => m_Group != null ? m_Group.alpha : 0f;
        public bool IsFading => m_Fade != null;

        public static ScreenFader Create(Transform parent)
        {
            var root = new GameObject("Screen Fader", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            root.transform.SetParent(parent, false);
            var fader = root.AddComponent<ScreenFader>();
            fader.m_Canvas = root.GetComponent<Canvas>();
            fader.m_Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            fader.m_Canvas.sortingOrder = 32000;
            fader.m_Group = root.GetComponent<CanvasGroup>();
            fader.m_Group.alpha = 0f;
            fader.m_Group.interactable = false;
            fader.m_Group.blocksRaycasts = false;

            var theme = MenuTheme.Current;
            var builder = new MenuBuilder(theme, 1f);
            var black = builder.Image(root.transform, "Black", null, Color.black);
            MenuBuilder.Stretch(black.rectTransform, -200f);

            var status = MenuBuilder.Rect("Status", root.transform);
            MenuBuilder.Place(status, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(600f, 200f));
            fader.m_StatusGroup = status.gameObject.AddComponent<CanvasGroup>();
            fader.m_StatusGroup.alpha = 0f;
            var ring = builder.Image(status, "Spinner", MenuIcons.Get(MenuIcon.Restart), MenuTheme.WithAlpha(theme.antiqueGold, 0.8f));
            MenuBuilder.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(36f, 36f));
            ring.gameObject.AddComponent<MenuSpinner>();
            fader.m_Status = builder.Text(status, "Text", "", 22f, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Center);
            fader.m_Status.characterSpacing = 1f;
            fader.m_Status.textWrappingMode = TextWrappingModes.Normal;
            MenuBuilder.Place(fader.m_Status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(600f, 80f));
            root.SetActive(false);
            return fader;
        }

        /// <summary>Attaches to the current XR camera (Camera.main). Call after a scene load.</summary>
        public void BindCamera()
        {
            var camera = Camera.main;
            if (camera == null)
                return;
            m_Canvas.worldCamera = camera;
            m_Canvas.planeDistance = Mathf.Max(camera.nearClipPlane + 0.02f, 0.06f);
        }

        public void SetStatus(string text)
        {
            if (m_Status != null)
                m_Status.text = text ?? "";
            if (m_StatusGroup != null)
                m_StatusGroup.alpha = string.IsNullOrEmpty(text) ? 0f : 1f;
        }

        public void SetInstant(float alpha)
        {
            StopFade();
            gameObject.SetActive(alpha > 0f);
            BindCamera();
            m_Group.alpha = alpha;
        }

        public Coroutine FadeTo(float target, float duration)
        {
            StopFade();
            gameObject.SetActive(true);
            BindCamera();
            m_Fade = StartCoroutine(Fade(target, duration));
            return m_Fade;
        }

        IEnumerator Fade(float target, float duration)
        {
            var start = m_Group.alpha;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                m_Group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            m_Group.alpha = target;
            m_Fade = null;
            if (target <= 0f)
            {
                SetStatus(null);
                gameObject.SetActive(false);
            }
        }

        void StopFade()
        {
            if (m_Fade != null)
            {
                StopCoroutine(m_Fade);
                m_Fade = null;
            }
        }
    }
}
