using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Large live scoreboard and results screen. Shows only measured values: the hit percentage appears only after
    /// real shots were counted by <see cref="HolyPistolShotRelay"/>. It redraws on range events, not every frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RangeScoreboardUI : MonoBehaviour
    {
        [SerializeField] RangeController range;
        [SerializeField] float worldWidth = 2.6f;

        TrainingPanel m_Panel;
        TMP_Text m_Header;
        TMP_Text m_Score;
        TMP_Text m_Time;
        TMP_Text m_Stats;
        TMP_Text m_Best;
        GameObject m_Results;
        TMP_Text m_Grade;
        TMP_Text m_ResultText;
        TMP_Text m_Record;
        float m_RecordPulse;

        void Start()
        {
            if (range == null)
            {
                enabled = false;
                return;
            }
            Build();
            range.StateChanged += Refresh;
            range.StatsChanged += Refresh;
            range.SettingsChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (range != null)
            {
                range.StateChanged -= Refresh;
                range.StatsChanged -= Refresh;
                range.SettingsChanged -= Refresh;
            }
        }

        void Build()
        {
            var size = new Vector2(2000f, 1040f);
            m_Panel = TrainingUI.CreatePanel(transform, "Range Scoreboard Canvas", size, worldWidth);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            // Free layout on this board: remove the column and place the blocks by hand.
            var root = m_Panel.Root;
            m_Panel.Column.gameObject.SetActive(false);

            m_Header = b.Text(root, "Header", "FREE PRACTICE", theme.overlineSize, theme.antiqueGold, theme.BodyFont, TextAlignmentOptions.Left);
            m_Header.fontStyle = FontStyles.Bold;
            m_Header.characterSpacing = 6f;
            MenuBuilder.Place(m_Header.rectTransform, new Vector2(0f, 1f), new Vector2(560f, -90f), new Vector2(1000f, 50f));

            m_Best = b.Text(root, "Best", string.Empty, theme.labelSize, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Right);
            MenuBuilder.Place(m_Best.rectTransform, new Vector2(1f, 1f), new Vector2(-460f, -90f), new Vector2(800f, 50f));

            var scoreCaption = b.Text(root, "Score Caption", "SCORE", theme.labelSize, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Left);
            MenuBuilder.Place(scoreCaption.rectTransform, new Vector2(0f, 1f), new Vector2(360f, -170f), new Vector2(600f, 40f));
            m_Score = b.Text(root, "Score", "0", 230f, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Left);
            MenuBuilder.Place(m_Score.rectTransform, new Vector2(0f, 1f), new Vector2(500f, -320f), new Vector2(880f, 250f));

            var timeCaption = b.Text(root, "Time Caption", "TIME", theme.labelSize, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Left);
            MenuBuilder.Place(timeCaption.rectTransform, new Vector2(0f, 1f), new Vector2(360f, -480f), new Vector2(600f, 40f));
            m_Time = b.Text(root, "Time", "--:--", 150f, theme.antiqueGold, theme.DisplayFont, TextAlignmentOptions.Left);
            MenuBuilder.Place(m_Time.rectTransform, new Vector2(0f, 1f), new Vector2(500f, -590f), new Vector2(880f, 170f));

            m_Stats = b.Text(root, "Stats", string.Empty, 44f, theme.ivory, theme.BodyFont, TextAlignmentOptions.TopLeft);
            m_Stats.textWrappingMode = TextWrappingModes.NoWrap;
            m_Stats.lineSpacing = 18f;
            MenuBuilder.Place(m_Stats.rectTransform, new Vector2(1f, 1f), new Vector2(-520f, -430f), new Vector2(900f, 520f));

            // Results strip along the bottom, hidden until a challenge finishes.
            var results = MenuBuilder.Rect("Results", root);
            MenuBuilder.Place(results, new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1860f, 300f));
            var background = b.Image(results, "Background", MenuIcons.RoundedRect, MenuTheme.WithAlpha(theme.charcoal, 0.9f), true);
            MenuBuilder.Stretch(background.rectTransform, 0f);
            m_Grade = b.Text(results, "Grade", "S", 220f, theme.antiqueGold, theme.DisplayFont, TextAlignmentOptions.Center);
            MenuBuilder.Place(m_Grade.rectTransform, new Vector2(0f, 0.5f), new Vector2(170f, 0f), new Vector2(280f, 260f));
            m_ResultText = b.Text(results, "Result", string.Empty, 40f, theme.ivory, theme.BodyFont, TextAlignmentOptions.Left);
            m_ResultText.textWrappingMode = TextWrappingModes.NoWrap;
            MenuBuilder.Place(m_ResultText.rectTransform, new Vector2(0f, 0.5f), new Vector2(760f, -20f), new Vector2(860f, 200f));
            m_Record = b.Text(results, "Record", "NEW PERSONAL RECORD", 38f, new Color(0.44f, 0.9f, 0.6f), theme.BodyFont, TextAlignmentOptions.Left);
            m_Record.fontStyle = FontStyles.Bold;
            m_Record.characterSpacing = 5f;
            MenuBuilder.Place(m_Record.rectTransform, new Vector2(0f, 0.5f), new Vector2(760f, 108f), new Vector2(860f, 50f));

            var buttons = MenuBuilder.Rect("Buttons", results);
            MenuBuilder.Place(buttons, new Vector2(1f, 0.5f), new Vector2(-300f, 0f), new Vector2(520f, 220f));
            TrainingPanel.MakeColumn(buttons, 14f);
            b.Button(buttons, MenuButtonStyle.Secondary, "RETRY", null, MenuIcon.Restart, () => range.RestartChallenge());
            b.Button(buttons, MenuButtonStyle.Secondary, "FREE PRACTICE", null, MenuIcon.Back, range.ReturnToFreePractice);
            m_Results = results.gameObject;
            m_Results.SetActive(false);
        }

        void Update()
        {
            // Gentle pulse on the record line only while it is visible (no flashing when reduced flashing is on).
            if (m_Results == null || !m_Results.activeSelf || !m_Record.gameObject.activeSelf || MenuSettings.ReduceFlashing)
                return;
            m_RecordPulse += Time.unscaledDeltaTime;
            var color = m_Record.color;
            color.a = 0.7f + 0.3f * Mathf.Sin(m_RecordPulse * 3f);
            m_Record.color = color;
        }

        void Refresh()
        {
            if (m_Panel == null)
                return;
            var session = range.Session;
            var challenge = range.Challenge;
            var free = range.IsFreePractice;
            var state = range.State;

            var difficulty = free ? string.Empty : "  ·  " + range.Difficulty.ToString().ToUpperInvariant();
            m_Header.text = (challenge != null ? challenge.displayName.ToUpperInvariant() : "RANGE") + difficulty;

            var best = free ? 0 : range.PersonalBest;
            m_Best.text = free ? string.Empty : best > 0 ? $"PERSONAL BEST  {best}" : "PERSONAL BEST  --";

            var showResult = state == RangeState.Completed && range.HasLastResult;
            m_Score.text = (showResult ? range.LastResult.score : session.Score).ToString();

            if (state == RangeState.Starting)
                m_Time.text = Mathf.CeilToInt(Mathf.Max(0f, range.Countdown)).ToString();
            else if (free || state == RangeState.Ready)
                m_Time.text = free ? "--:--" : TrainingUtil.FormatTime(challenge != null ? challenge.DurationAt(range.DurationIndex) : 0f);
            else
                m_Time.text = TrainingUtil.FormatTime(range.TimeRemaining);

            var accuracy = session.HasAccuracy ? Mathf.RoundToInt(session.Accuracy * 100f) + "%" : "--";
            var wave = challenge != null && challenge.mode == RangeMode.Endurance && !free
                ? $"\nWAVE  <b>{session.Wave} / {challenge.waves}</b>   x{session.Multiplier:0.00}"
                : string.Empty;
            m_Stats.text =
                $"TARGETS HIT  <b>{session.Hits}</b>\n" +
                $"TARGETS UP  <b>{session.TargetsActivated}</b>\n" +
                $"SHOTS FIRED  <b>{session.Shots}</b>\n" +
                $"HIT RATE  <b>{accuracy}</b>\n" +
                $"STREAK  <b>{session.Streak}</b>   BEST  <b>{session.BestStreak}</b>" + wave;

            m_Results.SetActive(showResult);
            if (showResult)
            {
                var result = range.LastResult;
                m_Grade.text = result.grade.ToString();
                var hitRate = result.hasAccuracy ? Mathf.RoundToInt(result.accuracy * 100f) + "%" : "--";
                m_ResultText.text =
                    $"FINAL SCORE  <b>{result.score}</b>\n" +
                    $"{result.hits} hits  ·  {result.shots} shots  ·  {hitRate}\n" +
                    $"Best streak {result.bestStreak}  ·  Bullseyes {result.bullseyes}" +
                    (result.assisted ? "\n<size=80%>Rapid-fire assist was on</size>" : string.Empty);
                m_Record.gameObject.SetActive(result.newRecord);
            }
        }
    }
}
