using System;
using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Small reusable wall terminal: a title, a short text, the real controls for the thing next to it and up to a few
    /// buttons wired in the Inspector (the builder wires them). Used for equipment stations, reset controls, the exit
    /// terminal and the developer panel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingActionPanel : MonoBehaviour
    {
        [Serializable]
        public sealed class Action
        {
            public string label = "ACTION";
            public MenuIcon icon = MenuIcon.None;
            [Tooltip("Shown in red and asks for a second press before it runs.")]
            public bool confirm;
            public UnityEvent onClick = new UnityEvent();
        }

        public string overline = "STATION";
        public string title = "Title";
        [TextArea(2, 6)] public string body;
        [Tooltip("Real controller inputs, e.g. 'Grip: pick up · Trigger: on/off'.")]
        [TextArea(1, 4)] public string controls;
        public Action[] actions = Array.Empty<Action>();
        public Vector2 designSize = new Vector2(1100f, 900f);
        public float worldWidth = 0.9f;
        [Tooltip("Hidden in non-development player builds.")]
        public bool developerOnly;
        [Tooltip("Adds a live frame-time line (developer panel).")]
        public bool showPerformance;

        TrainingPanel m_Panel;
        TMP_Text m_Performance;
        MenuButton[] m_Buttons;
        int m_PendingConfirm = -1;
        float m_ConfirmUntil;
        float m_FrameAccumulator;
        int m_FrameCount;
        float m_NextPerformance;

        void Start()
        {
            if (developerOnly && !TrainingFacilityManager.DeveloperTools)
            {
                gameObject.SetActive(false);
                return;
            }
            Build();
        }

        void Build()
        {
            m_Panel = TrainingUI.CreatePanel(transform, title + " Panel Canvas", designSize, worldWidth, 48f);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            var column = m_Panel.Column;
            var buttonsHeight = actions.Length * (MenuBuilder.RowHeight + 10f);
            var free = designSize.y - 96f - 34f - 64f - buttonsHeight - 40f;

            m_Panel.Overline(overline);
            m_Panel.Title(title.ToUpperInvariant());
            var hasControls = !string.IsNullOrEmpty(controls);
            if (!string.IsNullOrEmpty(body))
                b.Paragraph(column, body, theme.bodySize, theme.ivory, Mathf.Max(60f, hasControls ? free * 0.58f : free));
            if (hasControls)
            {
                var controlsText = b.Paragraph(column, controls, theme.bodySize, theme.antiqueGold, Mathf.Max(50f, free * 0.38f));
                controlsText.richText = true;
            }
            if (showPerformance)
                m_Performance = b.Paragraph(column, "-- ms", theme.bodySize, theme.mutedText, 40f);

            m_Buttons = new MenuButton[actions.Length];
            for (var index = 0; index < actions.Length; index++)
            {
                var captured = index;
                var action = actions[index];
                m_Buttons[index] = b.Button(column, action.confirm ? MenuButtonStyle.Danger : MenuButtonStyle.Secondary, action.label, null, action.icon, () => Press(captured));
            }
        }

        void Press(int index)
        {
            var action = actions[index];
            if (action.confirm && (m_PendingConfirm != index || Time.unscaledTime > m_ConfirmUntil))
            {
                // First press arms, second press within a few seconds runs.
                ClearConfirm();
                m_PendingConfirm = index;
                m_ConfirmUntil = Time.unscaledTime + 4f;
                m_Buttons[index].SetText("PRESS AGAIN TO CONFIRM");
                return;
            }
            ClearConfirm();
            action.onClick.Invoke();
        }

        void ClearConfirm()
        {
            if (m_PendingConfirm >= 0 && m_Buttons != null && m_PendingConfirm < m_Buttons.Length)
                m_Buttons[m_PendingConfirm].SetText(actions[m_PendingConfirm].label);
            m_PendingConfirm = -1;
        }

        void Update()
        {
            if (m_PendingConfirm >= 0 && Time.unscaledTime > m_ConfirmUntil)
                ClearConfirm();

            if (m_Performance == null)
                return;
            m_FrameAccumulator += Time.unscaledDeltaTime;
            m_FrameCount++;
            if (Time.unscaledTime < m_NextPerformance)
                return;
            m_NextPerformance = Time.unscaledTime + 1f;
            var milliseconds = m_FrameCount > 0 ? m_FrameAccumulator / m_FrameCount * 1000f : 0f;
            m_Performance.text = $"Frame time {milliseconds:0.0} ms  ·  {(milliseconds > 0.01f ? 1000f / milliseconds : 0f):0} fps (this device)";
            m_FrameAccumulator = 0f;
            m_FrameCount = 0;
        }
    }
}
