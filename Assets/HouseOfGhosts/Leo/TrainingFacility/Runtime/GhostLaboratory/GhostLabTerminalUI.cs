using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Ghost configuration terminal of the laboratory: scenarios, the sandbox controls that the training ghost really
    /// supports (behaviour, visibility, speed, room lighting), respawn and the emergency reset.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GhostLabTerminalUI : MonoBehaviour
    {
        [SerializeField] GhostLabController lab;
        [SerializeField] float worldWidth = 1.3f;

        TrainingPanel m_Panel;
        TMP_Text m_State;
        TMP_Text m_Description;
        TMP_Text m_Progress;
        MenuButton[] m_Scenarios;
        MenuSegmented m_Behaviour;
        MenuSegmented m_Visibility;
        MenuSegmented m_Speed;
        MenuSegmented m_Lighting;
        int m_Selected = 1;

        void Start()
        {
            if (lab == null)
            {
                enabled = false;
                return;
            }
            Build();
            lab.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (lab != null)
                lab.Changed -= Refresh;
        }

        void Build()
        {
            m_Panel = TrainingUI.CreatePanel(transform, "Ghost Lab Terminal Canvas", new Vector2(1700f, 1560f), worldWidth);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            var column = m_Panel.Column;

            m_Panel.Overline("CONTAINMENT CONTROL  ·  TRAINING GHOST");
            m_State = m_Panel.Label(column, "IDLE", theme.headingSize, theme.ivory, 62f, TextAlignmentOptions.Left, true);

            var names = GhostLabController.ScenarioNames;
            m_Scenarios = new MenuButton[names.Length];
            RectTransform row = null;
            for (var index = 0; index < names.Length; index++)
            {
                if (index == 0 || index == 4)
                    row = b.ButtonRow(column, MenuBuilder.RowHeight);
                var captured = index;
                m_Scenarios[index] = b.Button(row, MenuButtonStyle.Segment, names[index], null, MenuIcon.None, () => { m_Selected = captured; Refresh(); });
                m_Scenarios[index].SetFeedback(MenuSound.Toggle, MenuHaptic.Toggle);
            }
            m_Description = b.Paragraph(column, string.Empty, theme.bodySize, theme.mutedText, 104f);
            m_Progress = m_Panel.Label(column, string.Empty, theme.labelSize, theme.antiqueGold, 44f);

            m_Behaviour = b.Segmented(column, "BEHAVIOUR", new[] { "PASSIVE", "WANDERING", "EVASIVE" }, value => lab.SetBehaviour((TrainingGhostBehaviour)value));
            m_Visibility = b.Segmented(column, "VISIBILITY", new[] { "SOLID", "FLICKER", "INTERMITTENT" }, value => lab.SetVisibility((TrainingGhostVisibility)value));
            m_Speed = b.Segmented(column, "SPEED", new[] { "SLOW", "NORMAL", "FAST" }, lab.SetSpeed);
            m_Lighting = b.Segmented(column, "ROOM LIGHT", new[] { "BRIGHT", "DIM", "DARK" }, lab.SetLighting, "Changes gradually.");

            b.Button(column, MenuButtonStyle.Primary, "START SCENARIO", "Spawns the training ghost in the containment area", MenuIcon.Ghost, () =>
            {
                if (!lab.StartScenario((GhostLabScenario)m_Selected))
                    MenuFeedback.Sound(MenuSound.Error);
            });
            var actions = b.ButtonRow(column, MenuBuilder.RowHeight);
            b.Button(actions, MenuButtonStyle.Secondary, "RESPAWN GHOST", null, MenuIcon.Restart, lab.Respawn);
            b.Button(actions, MenuButtonStyle.Danger, "EMERGENCY RESET", null, MenuIcon.Warning, lab.EmergencyReset).Hint = "Ends the exercise and restores the room.";
        }

        void Refresh()
        {
            if (m_Panel == null)
                return;
            var theme = m_Panel.Theme;
            switch (lab.State)
            {
                case GhostLabState.Running: m_State.text = "ACTIVE  ·  " + GhostLabController.ScenarioNames[(int)lab.Scenario]; m_State.color = new Color(0.44f, 0.61f, 0.52f); break;
                case GhostLabState.Completed: m_State.text = "COMPLETED"; m_State.color = theme.antiqueGold; break;
                case GhostLabState.Unavailable: m_State.text = "UNAVAILABLE"; m_State.color = theme.danger; break;
                default: m_State.text = "IDLE"; m_State.color = theme.ivory; break;
            }

            for (var index = 0; index < m_Scenarios.Length; index++)
                m_Scenarios[index].IsOn = index == m_Selected;
            m_Description.text = lab.State == GhostLabState.Unavailable || lab.State == GhostLabState.Completed
                ? lab.StatusMessage
                : GhostLabController.ScenarioDescriptions[m_Selected];

            if (lab.State == GhostLabState.Running)
            {
                var goal = lab.Scenario == GhostLabScenario.Sandbox ? "CAPTURE PROGRESS" : "GOAL";
                m_Progress.text = $"{goal}  {Mathf.RoundToInt(lab.GoalProgress * 100f)}%   ·   {lab.StatusMessage}";
            }
            else
            {
                m_Progress.text = lab.Captures > 0 ? $"CAPTURES THIS SESSION  {lab.Captures}" : string.Empty;
            }

            m_Behaviour.SetSelected((int)lab.Behaviour);
            m_Visibility.SetSelected((int)lab.Visibility);
            m_Speed.SetSelected(lab.SpeedPreset);
            m_Lighting.SetSelected(lab.Lighting);
        }
    }
}
