using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Confirmation / message dialog on top of the menu pages. While it is open the pages underneath cannot be clicked,
    /// and its own buttons ignore input for a moment so the trigger press that opened it cannot confirm it.
    /// Cancel is always the obvious, safe option on the left.
    /// </summary>
    public sealed class MenuDialog : MonoBehaviour
    {
        const float k_OpenInputGuard = 0.35f;

        CanvasGroup m_Group;
        TMP_Text m_Title;
        TMP_Text m_Message;
        Image m_Icon;
        MenuButton m_Confirm;
        MenuButton m_Cancel;
        MenuNavigator m_Navigator;
        Action m_OnConfirm;
        Action m_OnCancel;
        Coroutine m_Fade;

        public bool IsOpen { get; private set; }

        public static MenuDialog Create(MenuBuilder builder, RectTransform canvasRoot, MenuNavigator navigator)
        {
            var theme = builder.Theme;
            var root = MenuBuilder.Rect("Dialog", canvasRoot);
            MenuBuilder.Stretch(root, 0f);
            var dialog = root.gameObject.AddComponent<MenuDialog>();
            dialog.m_Navigator = navigator;
            dialog.m_Group = root.gameObject.AddComponent<CanvasGroup>();

            var backdrop = builder.Image(root, "Backdrop", MenuIcons.RoundedRect, MenuTheme.WithAlpha(Color.black, 0.6f), true);
            MenuBuilder.Stretch(backdrop.rectTransform, 0f);
            backdrop.raycastTarget = true;

            var panel = builder.Panel(root, "Dialog Panel", new Vector2(780f, 430f));
            MenuBuilder.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(780f, 430f));

            dialog.m_Icon = builder.Image(panel, "Icon", MenuIcons.Get(MenuIcon.Warning), theme.antiqueGold);
            MenuBuilder.Place(dialog.m_Icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(54f, 54f));
            dialog.m_Title = builder.Text(panel, "Title", "", theme.headingSize * 0.8f, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Center);
            dialog.m_Title.characterSpacing = 4f;
            MenuBuilder.Place(dialog.m_Title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(680f, 56f));
            dialog.m_Message = builder.Text(panel, "Message", "", theme.bodySize, Color.Lerp(theme.ivory, theme.mutedText, 0.3f), theme.BodyFont, TextAlignmentOptions.Top);
            dialog.m_Message.textWrappingMode = TextWrappingModes.Normal;
            MenuBuilder.Place(dialog.m_Message.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -218f), new Vector2(660f, 110f));

            var buttons = MenuBuilder.Rect("Buttons", panel);
            MenuBuilder.Place(buttons, new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(660f, 80f));
            var layout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 20f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            dialog.m_Cancel = builder.Button(buttons, MenuButtonStyle.Secondary, "CANCEL", null, MenuIcon.Back, dialog.OnCancelPressed);
            dialog.m_Cancel.SetFeedback(MenuSound.Back, MenuHaptic.Select);
            dialog.m_Confirm = builder.Button(buttons, MenuButtonStyle.Primary, "CONFIRM", null, MenuIcon.Check, dialog.OnConfirmPressed);

            dialog.m_Group.alpha = 0f;
            dialog.m_Group.interactable = false;
            dialog.m_Group.blocksRaycasts = false;
            root.gameObject.SetActive(false);
            return dialog;
        }

        /// <summary>Opens the dialog. <paramref name="onConfirm"/> runs once when CONFIRM is pressed; Cancel just closes it.</summary>
        public void Show(string title, string message, string confirmLabel, Action onConfirm, bool destructive = false, string cancelLabel = "CANCEL",
            MenuIcon icon = MenuIcon.Warning, Action onCancel = null)
        {
            m_OnConfirm = onConfirm;
            m_OnCancel = onCancel;
            m_Title.text = title;
            m_Message.text = message;
            m_Icon.sprite = MenuIcons.Get(icon);
            m_Confirm.SetText(confirmLabel);
            m_Cancel.SetText(cancelLabel);
            m_Cancel.gameObject.SetActive(!string.IsNullOrEmpty(cancelLabel));
            m_Confirm.SetFeedback(destructive ? MenuSound.Confirm : MenuSound.Select, destructive ? MenuHaptic.Destructive : MenuHaptic.Select);
            if (m_Confirm.Label != null)
                m_Confirm.Label.color = destructive ? MenuTheme.Current.danger : MenuTheme.Current.ivory;

            IsOpen = true;
            if (m_Navigator != null)
                m_Navigator.Locked = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            MenuButton.BlockInput(k_OpenInputGuard);
            m_Group.interactable = true;
            m_Group.blocksRaycasts = true;
            FadeTo(1f, false);
            if (MenuAudio.Instance != null)
                MenuAudio.Instance.DuckMenuLoops(0.6f, 0.3f);
        }

        /// <summary>Closes without running any callback.</summary>
        public void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            m_OnConfirm = null;
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;
            if (m_Navigator != null)
                m_Navigator.Locked = false;
            MenuButton.BlockInput(0.15f);
            FadeTo(0f, true);
            if (MenuAudio.Instance != null)
                MenuAudio.Instance.DuckMenuLoops(1f, 0.4f);
        }

        void OnConfirmPressed()
        {
            var action = m_OnConfirm;
            m_OnCancel = null;
            Close();
            action?.Invoke();
        }

        void OnCancelPressed()
        {
            var action = m_OnCancel;
            m_OnCancel = null;
            Close();
            action?.Invoke();
        }

        void FadeTo(float target, bool deactivate)
        {
            if (m_Fade != null)
                StopCoroutine(m_Fade);
            if (MenuSettings.ReduceMotion || !isActiveAndEnabled)
            {
                m_Group.alpha = target;
                if (deactivate)
                    gameObject.SetActive(false);
                return;
            }
            m_Fade = StartCoroutine(Fade(target, deactivate));
        }

        IEnumerator Fade(float target, bool deactivate)
        {
            var start = m_Group.alpha;
            var duration = Mathf.Max(0.01f, MenuTheme.Current.dialogFadeTime);
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                m_Group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
            }
            m_Group.alpha = target;
            m_Fade = null;
            if (deactivate)
                gameObject.SetActive(false);
        }

        void OnDisable()
        {
            m_Fade = null;
            if (!IsOpen)
                m_Group.alpha = 0f;
        }
    }
}
