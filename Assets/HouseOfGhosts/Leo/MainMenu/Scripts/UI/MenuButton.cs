using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    public enum MenuButtonStyle
    {
        Primary,
        Secondary,
        Row,
        Segment,
        Icon,
        Danger,
        Card,
    }

    /// <summary>
    /// The one button used by every menu: primary, secondary, segmented option, icon button, scene card.
    /// It animates its own colours (unscaled time, no Animator), shows hover/pressed/selected/disabled states without
    /// relying on colour alone (accent bar, outline, scale), plays sounds and haptics, and ignores clicks during the
    /// global input guard so a trigger press can never carry over into a page or dialog that just opened.
    /// </summary>
    public sealed class MenuButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        static float s_InputBlockedUntil;

        [SerializeField] MenuButtonStyle style = MenuButtonStyle.Secondary;
        [SerializeField] Image background;
        [SerializeField] Image outline;
        [SerializeField] Image accent;
        [SerializeField] Image glow;
        [SerializeField] Image icon;
        [SerializeField] TMP_Text label;
        [SerializeField] TMP_Text description;
        [SerializeField] MenuSound clickSound = MenuSound.Select;
        [SerializeField] MenuHaptic clickHaptic = MenuHaptic.Select;

        public UnityEvent onClick = new UnityEvent();

        /// <summary>Raised on hover with the button's hint text (shown in the menu footer).</summary>
        public event Action<MenuButton> Hovered;
        public event Action<MenuButton> Unhovered;

        bool m_IsOn;
        // Every pointer (left ray, right ray, mouse) that is over this button. With two controllers pointing, one
        // leaving no longer clears the hover while the other is still on it.
        readonly HashSet<int> m_Pointers = new HashSet<int>();
        bool m_Hovered => m_Pointers.Count > 0;
        float m_LastClickTime = -1f;
        Coroutine m_Tween;
        MenuTheme m_Theme;

        public string Hint { get; set; }
        public TMP_Text Label => label;
        public TMP_Text Description => description;
        public Image Icon => icon;
        public MenuButtonStyle Style => style;

        /// <summary>Selected state for segmented options and toggles (shown with outline + accent, not colour only).</summary>
        public bool IsOn
        {
            get => m_IsOn;
            set
            {
                if (m_IsOn == value)
                    return;
                m_IsOn = value;
                Refresh(false);
            }
        }

        /// <summary>Blocks every menu click for <paramref name="seconds"/> (unscaled). Used when a page or dialog opens.</summary>
        public static void BlockInput(float seconds)
        {
            s_InputBlockedUntil = Mathf.Max(s_InputBlockedUntil, Time.unscaledTime + seconds);
        }

        public static bool InputBlocked => Time.unscaledTime < s_InputBlockedUntil;

        public void Configure(MenuTheme theme, MenuButtonStyle buttonStyle, Image backgroundImage, Image outlineImage, Image accentImage, Image glowImage,
            Image iconImage, TMP_Text labelText, TMP_Text descriptionText)
        {
            m_Theme = theme;
            style = buttonStyle;
            background = backgroundImage;
            outline = outlineImage;
            accent = accentImage;
            glow = glowImage;
            icon = iconImage;
            label = labelText;
            description = descriptionText;
            targetGraphic = background;
            transition = Transition.None;
            if (style == MenuButtonStyle.Danger)
            {
                clickSound = MenuSound.Confirm;
                clickHaptic = MenuHaptic.Destructive;
            }
            Refresh(true);
        }

        public void SetFeedback(MenuSound sound, MenuHaptic haptic)
        {
            clickSound = sound;
            clickHaptic = haptic;
        }

        public void SetText(string text)
        {
            if (label != null && label.text != text)
                label.text = text;
        }

        public void SetDescription(string text)
        {
            if (description != null && description.text != text)
                description.text = text;
        }

        public void SetInteractable(bool value)
        {
            if (interactable == value)
                return;
            interactable = value;
            Refresh(false);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            m_Pointers.Clear();
            Refresh(true);
        }

        protected override void OnDisable()
        {
            if (m_Tween != null)
            {
                StopCoroutine(m_Tween);
                m_Tween = null;
            }
            m_Pointers.Clear();
            transform.localScale = Vector3.one;
            base.OnDisable();
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            var first = m_Pointers.Count == 0;
            m_Pointers.Add(eventData.pointerId);
            if (!IsInteractable())
            {
                if (first)
                    Hovered?.Invoke(this);
                return;
            }
            // Haptic on the pointing hand every time a hand arrives; sound only when the button lights up.
            if (first)
                MenuFeedback.Play(MenuSound.Hover, eventData, MenuHaptic.Hover);
            else
                MenuFeedback.Haptic(eventData, MenuHaptic.Hover);
            if (first)
                Hovered?.Invoke(this);
            Refresh(false);
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            if (!m_Pointers.Remove(eventData.pointerId) || m_Pointers.Count > 0)
                return;
            Unhovered?.Invoke(this);
            Refresh(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            Press(eventData);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            Press(eventData);
        }

        void Press(BaseEventData eventData)
        {
            if (!IsActive())
                return;
            if (!IsInteractable())
            {
                MenuFeedback.Play(MenuSound.Error, eventData, MenuHaptic.Invalid);
                return;
            }
            var now = Time.unscaledTime;
            // One physical press = one action, even if the input module reports a click twice.
            if (InputBlocked || now - m_LastClickTime < 0.25f)
                return;
            m_LastClickTime = now;

            MenuFeedback.Play(clickSound, eventData, clickHaptic);
            onClick.Invoke();
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            Refresh(instant);
        }

        void Refresh(bool instant)
        {
            if (background == null)
                return;
            var theme = m_Theme != null ? m_Theme : MenuTheme.Current;
            var interactableNow = IsInteractable();
            var pressed = interactableNow && currentSelectionState == SelectionState.Pressed;
            var hovered = interactableNow && (m_Hovered || currentSelectionState == SelectionState.Highlighted);

            Color backgroundColor;
            if (!interactableNow)
                backgroundColor = theme.ButtonDisabled;
            else if (pressed)
                backgroundColor = theme.ButtonPressed;
            else if (hovered)
                backgroundColor = theme.ButtonHover;
            else if (m_IsOn)
                backgroundColor = theme.ButtonSelected;
            else
                backgroundColor = style == MenuButtonStyle.Primary ? Color.Lerp(theme.ButtonNormal, theme.weatheredWood, 0.35f) : theme.ButtonNormal;
            if (style == MenuButtonStyle.Icon && !hovered && !pressed && !m_IsOn)
                backgroundColor.a *= 0.6f;

            var textColor = interactableNow ? (hovered || m_IsOn || style == MenuButtonStyle.Primary ? theme.ivory : Color.Lerp(theme.ivory, theme.mutedText, 0.25f)) : theme.TextDisabled;
            if (style == MenuButtonStyle.Danger && interactableNow)
                textColor = hovered ? theme.ivory : Color.Lerp(theme.ivory, theme.danger, 0.45f);
            var iconColor = interactableNow ? (hovered || m_IsOn || style == MenuButtonStyle.Primary ? theme.antiqueGold : Color.Lerp(theme.antiqueGold, theme.mutedText, 0.4f)) : theme.TextDisabled;
            // One focus change (lighter wood + brass bar on the left), one press change (slightly smaller), a brass
            // outline only for the main action and selected options. Disabled buttons are dimmed and say why in the hint.
            var outlineAlpha = !interactableNow ? 0f : m_IsOn ? 0.9f : style == MenuButtonStyle.Primary ? (hovered ? 0.9f : 0.55f) : style == MenuButtonStyle.Segment || style == MenuButtonStyle.Icon ? 0.16f : 0f;
            var accentAlpha = interactableNow && (hovered || m_IsOn) && style != MenuButtonStyle.Segment && style != MenuButtonStyle.Icon ? 1f : 0f;
            var glowAlpha = 0f;
            var reduceMotion = MenuSettings.ReduceMotion;
            var scale = reduceMotion || !interactableNow ? 1f : pressed ? theme.pressedScale : 1f;

            if (instant || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                Apply(backgroundColor, textColor, iconColor, outlineAlpha, accentAlpha, glowAlpha, scale, 1f);
                return;
            }

            if (m_Tween != null)
                StopCoroutine(m_Tween);
            m_Tween = StartCoroutine(Tween(backgroundColor, textColor, iconColor, outlineAlpha, accentAlpha, glowAlpha, scale, theme.hoverFadeTime));
        }

        IEnumerator Tween(Color backgroundColor, Color textColor, Color iconColor, float outlineAlpha, float accentAlpha, float glowAlpha, float scale, float duration)
        {
            var startBackground = background.color;
            var startText = label != null ? label.color : textColor;
            var startIcon = icon != null ? icon.color : iconColor;
            var startOutline = outline != null ? outline.color.a : outlineAlpha;
            var startAccent = accent != null ? accent.color.a : accentAlpha;
            var startGlow = glow != null ? glow.color.a : glowAlpha;
            var startScale = transform.localScale.x;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                background.color = Color.Lerp(startBackground, backgroundColor, t);
                if (label != null) label.color = Color.Lerp(startText, textColor, t);
                if (icon != null) icon.color = Color.Lerp(startIcon, iconColor, t);
                SetAlpha(outline, Mathf.Lerp(startOutline, outlineAlpha, t));
                SetAlpha(accent, Mathf.Lerp(startAccent, accentAlpha, t));
                SetAlpha(glow, Mathf.Lerp(startGlow, glowAlpha, t));
                transform.localScale = Vector3.one * Mathf.Lerp(startScale, scale, t);
                yield return null;
            }
            Apply(backgroundColor, textColor, iconColor, outlineAlpha, accentAlpha, glowAlpha, scale, 1f);
            m_Tween = null;
        }

        void Apply(Color backgroundColor, Color textColor, Color iconColor, float outlineAlpha, float accentAlpha, float glowAlpha, float scale, float t)
        {
            background.color = backgroundColor;
            if (label != null) label.color = textColor;
            if (description != null) description.color = IsInteractable() ? (m_Theme != null ? m_Theme : MenuTheme.Current).mutedText : (m_Theme != null ? m_Theme : MenuTheme.Current).TextDisabled;
            if (icon != null) icon.color = iconColor;
            SetAlpha(outline, outlineAlpha);
            SetAlpha(accent, accentAlpha);
            SetAlpha(glow, glowAlpha);
            transform.localScale = Vector3.one * scale;
        }

        static void SetAlpha(Graphic graphic, float alpha)
        {
            if (graphic == null)
                return;
            var color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
