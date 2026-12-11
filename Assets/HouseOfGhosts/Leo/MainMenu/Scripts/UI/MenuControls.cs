using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Slider add-on: formats the value label, gives a small tick (sound + haptic) on meaningful steps while dragging,
    /// eases the fill when the value is changed from code, and shows a hover outline.
    /// </summary>
    public sealed class MenuSliderFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IDragHandler
    {
        Slider m_Slider;
        TMP_Text m_ValueLabel;
        Func<float, string> m_Format;
        Image m_Outline;
        BaseEventData m_LastEvent;
        int m_LastStep;
        int m_StepCount = 10;

        public Slider Slider => m_Slider;
        public event Action<MenuSliderFeedback> Hovered;
        public string Hint { get; set; }

        public void Configure(Slider slider, TMP_Text valueLabel, Func<float, string> format, Image outline, int steps)
        {
            m_Slider = slider;
            m_ValueLabel = valueLabel;
            m_Format = format;
            m_Outline = outline;
            m_StepCount = Mathf.Max(1, steps);
            m_Slider.onValueChanged.AddListener(OnValueChanged);
            m_LastStep = StepOf(m_Slider.value);
            RefreshLabel();
            SetOutline(0.15f);
        }

        /// <summary>Sets the value without raising change events (used when settings change elsewhere).</summary>
        public void SetValueSilently(float value)
        {
            m_Slider.SetValueWithoutNotify(value);
            m_LastStep = StepOf(value);
            RefreshLabel();
        }

        public void RefreshLabel()
        {
            if (m_ValueLabel != null && m_Format != null)
                m_ValueLabel.text = m_Format(m_Slider.value);
        }

        void OnValueChanged(float value)
        {
            RefreshLabel();
            var step = StepOf(value);
            if (step == m_LastStep)
                return;
            m_LastStep = step;
            if (MenuAudio.Instance != null)
                MenuAudio.Instance.PlayInterface(MenuSound.SliderStep, 0.6f, (step / (float)m_StepCount) * 0.2f);
            MenuFeedback.Haptic(m_LastEvent, MenuHaptic.SliderStep);
        }

        int StepOf(float value)
        {
            if (m_Slider == null || Mathf.Approximately(m_Slider.maxValue, m_Slider.minValue))
                return 0;
            return Mathf.RoundToInt(Mathf.InverseLerp(m_Slider.minValue, m_Slider.maxValue, value) * m_StepCount);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            m_LastEvent = eventData;
            if (m_Slider != null && m_Slider.IsInteractable())
            {
                SetOutline(0.7f);
                MenuFeedback.Play(MenuSound.Hover, eventData, MenuHaptic.Hover);
            }
            Hovered?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetOutline(0.15f);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            m_LastEvent = eventData;
            if (m_Slider != null && !m_Slider.IsInteractable())
                MenuFeedback.Play(MenuSound.Error, eventData, MenuHaptic.Invalid);
        }

        public void OnDrag(PointerEventData eventData)
        {
            m_LastEvent = eventData;
        }

        void OnDisable()
        {
            m_LastEvent = null;
            SetOutline(0.15f);
        }

        void SetOutline(float alpha)
        {
            if (m_Outline == null)
                return;
            var color = m_Outline.color;
            color.a = alpha;
            m_Outline.color = color;
        }
    }

    /// <summary>On/off switch drawn inside a row button: the knob slides and the label says ON/OFF (not colour only).</summary>
    public sealed class MenuSwitch : MonoBehaviour
    {
        RectTransform m_Knob;
        Image m_Track;
        TMP_Text m_StateLabel;
        MenuButton m_Button;
        Coroutine m_Slide;
        bool m_Value;

        public MenuButton Button => m_Button;
        public bool Value => m_Value;

        public void Configure(MenuButton button, Image track, RectTransform knob, TMP_Text stateLabel)
        {
            m_Button = button;
            m_Track = track;
            m_Knob = knob;
            m_StateLabel = stateLabel;
            SetValue(false, true);
        }

        public void SetValue(bool value, bool instant = false)
        {
            m_Value = value;
            if (m_Button != null)
                m_Button.IsOn = value;
            var theme = MenuTheme.Current;
            if (m_Track != null)
                m_Track.color = value ? MenuTheme.WithAlpha(theme.antiqueGold, 0.85f) : theme.Track;
            if (m_StateLabel != null)
            {
                m_StateLabel.text = value ? "ON" : "OFF";
                m_StateLabel.color = value ? theme.antiqueGold : theme.mutedText;
            }
            if (m_Knob == null)
                return;

            var target = new Vector2(value ? 17f : -17f, 0f);
            if (instant || MenuSettings.ReduceMotion || !isActiveAndEnabled)
            {
                m_Knob.anchoredPosition = target;
                return;
            }
            if (m_Slide != null)
                StopCoroutine(m_Slide);
            m_Slide = StartCoroutine(Slide(target));
        }

        IEnumerator Slide(Vector2 target)
        {
            var start = m_Knob.anchoredPosition;
            var elapsed = 0f;
            const float k_Duration = 0.12f;
            while (elapsed < k_Duration)
            {
                elapsed += Time.unscaledDeltaTime;
                m_Knob.anchoredPosition = Vector2.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / k_Duration));
                yield return null;
            }
            m_Knob.anchoredPosition = target;
            m_Slide = null;
        }

        void OnDisable()
        {
            if (m_Slide != null)
            {
                StopCoroutine(m_Slide);
                m_Slide = null;
                if (m_Knob != null)
                    m_Knob.anchoredPosition = new Vector2(m_Value ? 17f : -17f, 0f);
            }
        }
    }

    /// <summary>A row of mutually exclusive options (e.g. TELEPORT | SMOOTH). Exactly one option is shown as selected.</summary>
    public sealed class MenuSegmented : MonoBehaviour
    {
        MenuButton[] m_Options = Array.Empty<MenuButton>();
        int m_Selected = -1;

        public event Action<int> Changed;
        public int Selected => m_Selected;
        public MenuButton[] Options => m_Options;

        public void Configure(MenuButton[] options)
        {
            m_Options = options;
            for (var i = 0; i < options.Length; i++)
            {
                var index = i;
                options[i].onClick.AddListener(() => Choose(index));
            }
        }

        public void SetSelected(int index)
        {
            m_Selected = index;
            for (var i = 0; i < m_Options.Length; i++)
                m_Options[i].IsOn = i == index;
        }

        void Choose(int index)
        {
            if (index == m_Selected)
                return;
            SetSelected(index);
            Changed?.Invoke(index);
        }
    }

    /// <summary>Slowly rotating ring for loading feedback (unscaled time, only runs while visible).</summary>
    public sealed class MenuSpinner : MonoBehaviour
    {
        public float degreesPerSecond = -140f;

        void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * Time.unscaledDeltaTime, Space.Self);
        }
    }
}
