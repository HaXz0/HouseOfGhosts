using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// The range control terminal: challenge, difficulty, run length, target distance, free-practice target set,
    /// ammunition and feedback toggles, Start / Stop / Restart / Reset and the current range state.
    /// It only shows settings that <see cref="RangeController"/> really implements.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RangeTerminalUI : MonoBehaviour
    {
        [SerializeField] RangeController range;
        [SerializeField] float worldWidth = 1.35f;

        TrainingPanel m_Panel;
        TMP_Text m_State;
        TMP_Text m_Description;
        MenuButton[] m_ChallengeButtons;
        MenuSegmented m_Difficulty;
        MenuSegmented m_Duration;
        MenuSegmented m_Distance;
        MenuSegmented m_FreeConfig;
        MenuSwitch m_Unlimited;
        MenuSwitch m_Rapid;
        MenuSwitch m_Visual;
        MenuSwitch m_Audio;
        MenuButton m_Start;
        MenuButton m_Stop;
        MenuButton m_Restart;
        MenuButton m_Reset;

        void Start()
        {
            if (range == null)
            {
                enabled = false;
                return;
            }
            Build();
            range.StateChanged += Refresh;
            range.SettingsChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (range != null)
            {
                range.StateChanged -= Refresh;
                range.SettingsChanged -= Refresh;
            }
        }

        void Build()
        {
            m_Panel = TrainingUI.CreatePanel(transform, "Range Terminal Canvas", new Vector2(1700f, 1640f), worldWidth);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            var column = m_Panel.Column;

            m_Panel.Overline("RANGE CONTROL");
            m_State = m_Panel.Label(column, "READY", theme.headingSize, theme.ivory, 62f, TextAlignmentOptions.Left, true);

            // Challenges: two rows of three.
            m_ChallengeButtons = new MenuButton[range.challenges.Length];
            RectTransform row = null;
            for (var index = 0; index < range.challenges.Length; index++)
            {
                if (index % 3 == 0)
                    row = b.ButtonRow(column, MenuBuilder.RowHeight);
                var captured = index;
                var definition = range.challenges[index];
                var button = b.Button(row, MenuButtonStyle.Segment, definition != null ? definition.displayName.ToUpperInvariant() : "?", null, MenuIcon.None, () => Choose(captured));
                button.SetFeedback(MenuSound.Toggle, MenuHaptic.Toggle);
                m_ChallengeButtons[index] = button;
            }
            m_Description = b.Paragraph(column, string.Empty, theme.bodySize, theme.mutedText, 78f);

            m_Difficulty = b.Segmented(column, "DIFFICULTY", new[] { "EASY", "NORMAL", "HARD" }, value => Guard(range.SetDifficulty((RangeDifficulty)value)));
            m_Duration = b.Segmented(column, "RUN LENGTH", new[] { "SHORT", "STANDARD", "LONG" }, value => Guard(range.SetDuration(value)));
            m_Distance = b.Segmented(column, "TARGET DISTANCE", range.rackDistanceNames, value => Guard(range.SetDistance(value)), "Moves the stationary target rack.");
            m_FreeConfig = b.Segmented(column, "PRACTICE TARGETS", RangeController.ConfigNames, value => Guard(range.SetFreeConfig(value)), "Which targets are up in free practice.");

            var toggles = b.ButtonRow(column, MenuBuilder.RowHeight);
            m_Unlimited = b.Toggle(toggles, "UNLIMITED AMMO", "Tops up the magazine after every shot. Slide rack and cooldown stay real.", range.SetUnlimitedAmmo);
            m_Rapid = b.Toggle(toggles, "RAPID-FIRE ASSIST", "Training only: no cooldown, no slide rack. Records are kept separately.", range.SetRapidFireAssist);
            toggles = b.ButtonRow(column, MenuBuilder.RowHeight);
            m_Visual = b.Toggle(toggles, "HIT EFFECTS", null, range.SetVisualFeedback);
            m_Audio = b.Toggle(toggles, "RANGE SOUNDS", null, range.SetAudioFeedback);

            m_Start = b.Button(column, MenuButtonStyle.Primary, "START", "Begin the selected challenge", MenuIcon.Play, () => Guard(range.StartChallenge()));
            var actions = b.ButtonRow(column, MenuBuilder.RowHeight);
            m_Stop = b.Button(actions, MenuButtonStyle.Secondary, "STOP", null, MenuIcon.Pause, range.StopChallenge);
            m_Restart = b.Button(actions, MenuButtonStyle.Secondary, "RESTART", null, MenuIcon.Restart, () => Guard(range.RestartChallenge()));
            m_Reset = b.Button(actions, MenuButtonStyle.Secondary, "RESET CONFIG", null, MenuIcon.Recenter, () =>
            {
                if (!range.ResetConfiguration())
                    range.ResetRange();
            });
        }

        void Choose(int index)
        {
            Guard(range.SelectChallenge(index));
            Refresh();
        }

        static void Guard(bool accepted)
        {
            if (!accepted)
                MenuFeedback.Sound(MenuSound.Error);
        }

        void Refresh()
        {
            if (m_Panel == null)
                return;
            var theme = m_Panel.Theme;
            var challenge = range.Challenge;
            var state = range.State;

            string label;
            Color color;
            switch (state)
            {
                case RangeState.Starting: label = $"STARTING  {Mathf.CeilToInt(Mathf.Max(0f, range.Countdown))}"; color = theme.antiqueGold; break;
                case RangeState.Active: label = "ACTIVE"; color = new Color(0.44f, 0.61f, 0.52f); break;
                case RangeState.Paused: label = "PAUSED"; color = theme.mutedText; break;
                case RangeState.Completed: label = "COMPLETED"; color = theme.antiqueGold; break;
                case RangeState.Resetting: label = "RESETTING"; color = theme.mutedText; break;
                case RangeState.Error: label = "ERROR"; color = theme.danger; break;
                default: label = range.IsFreePractice ? "READY  ·  FREE PRACTICE" : "READY"; color = theme.ivory; break;
            }
            m_State.text = label;
            m_State.color = color;

            for (var index = 0; index < m_ChallengeButtons.Length; index++)
            {
                m_ChallengeButtons[index].IsOn = index == range.ChallengeIndex;
                m_ChallengeButtons[index].SetInteractable(range.CanConfigure);
            }
            m_Description.text = state == RangeState.Error ? range.StatusMessage : challenge != null ? challenge.description : string.Empty;
            m_Description.color = state == RangeState.Error ? theme.danger : theme.mutedText;

            m_Difficulty.SetSelected((int)range.Difficulty);
            m_Duration.SetSelected(range.DurationIndex);
            m_Distance.SetSelected(range.DistanceIndex);
            m_FreeConfig.SetSelected(range.FreeConfig);
            SetSegmentsInteractable(m_Difficulty, range.CanConfigure && !range.IsFreePractice);
            SetSegmentsInteractable(m_Duration, range.CanConfigure && !range.IsFreePractice);
            SetSegmentsInteractable(m_Distance, range.CanConfigure);
            SetSegmentsInteractable(m_FreeConfig, range.CanConfigure && range.IsFreePractice);
            if (challenge != null && !range.IsFreePractice)
            {
                for (var index = 0; index < m_Duration.Options.Length; index++)
                    m_Duration.Options[index].SetText(TrainingUtil.FormatTime(challenge.DurationAt(index)));
            }

            m_Unlimited.SetValue(range.UnlimitedAmmo, true);
            m_Rapid.SetValue(range.RapidFireAssist, true);
            m_Visual.SetValue(range.VisualFeedback, true);
            m_Audio.SetValue(range.AudioFeedback, true);

            var canStart = (state == RangeState.Ready || state == RangeState.Completed) && !range.IsFreePractice;
            m_Start.SetInteractable(canStart);
            m_Start.SetText(state == RangeState.Completed ? "RETRY" : "START");
            m_Start.SetDescription(range.IsFreePractice ? "Free practice is always live. Pick a challenge to start a scored run." : "Begin the selected challenge");
            m_Stop.SetInteractable(range.IsRunning);
            m_Restart.SetInteractable(state != RangeState.Resetting && state != RangeState.Error);
        }

        static void SetSegmentsInteractable(MenuSegmented segmented, bool value)
        {
            for (var index = 0; index < segmented.Options.Length; index++)
                segmented.Options[index].SetInteractable(value);
        }
    }
}
