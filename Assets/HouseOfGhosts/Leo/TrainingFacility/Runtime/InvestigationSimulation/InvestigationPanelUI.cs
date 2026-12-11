using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>Briefing board at the mock house: steps, timer, result, Start and Reset, and the two random options.</summary>
    [DisallowMultipleComponent]
    public sealed class InvestigationPanelUI : MonoBehaviour
    {
        [SerializeField] InvestigationSimulationController simulation;
        [SerializeField] float worldWidth = 1.2f;

        TrainingPanel m_Panel;
        TMP_Text m_State;
        TMP_Text m_Steps;
        TMP_Text m_Status;
        TMP_Text m_Result;
        MenuButton m_Start;
        MenuSwitch m_Lighting;
        MenuSwitch m_Events;

        static readonly string[] k_StepTitles =
        {
            "Take the flashlight and the Holy Pistol",
            "Enter the house",
            "Find the ghost",
            "Capture her",
            "Return to the exit",
        };

        void Start()
        {
            if (simulation == null)
            {
                enabled = false;
                return;
            }
            Build();
            simulation.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (simulation != null)
                simulation.Changed -= Refresh;
        }

        void Build()
        {
            m_Panel = TrainingUI.CreatePanel(transform, "Investigation Briefing Canvas", new Vector2(1400f, 1400f), worldWidth);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            var column = m_Panel.Column;

            m_Panel.Overline("FINAL EXERCISE  ·  SIMULATED INVESTIGATION");
            m_State = m_Panel.Label(column, "READY", theme.headingSize, theme.ivory, 62f, TextAlignmentOptions.Left, true);
            b.Paragraph(column, "A training set of a small house. One harmless training ghost hides in a random room. Nothing here can hurt you and you can reset at any time.", theme.bodySize, theme.mutedText, 104f);
            m_Steps = b.Paragraph(column, string.Empty, theme.bodySize * 1.08f, theme.ivory, 230f);
            m_Steps.richText = true;
            m_Steps.lineSpacing = 14f;
            m_Status = b.Paragraph(column, string.Empty, theme.labelSize, theme.antiqueGold, 110f);
            m_Result = b.Paragraph(column, string.Empty, theme.labelSize, theme.ivory, 84f);
            m_Result.richText = true;

            var toggles = b.ButtonRow(column, MenuBuilder.RowHeight);
            m_Lighting = b.Toggle(toggles, "RANDOM LIGHTING", "Some lamps are off in each run.", value => simulation.randomLighting = value);
            m_Events = b.Toggle(toggles, "SUPERNATURAL EVENTS", "A lamp dims softly now and then. Off when flashing is reduced.", value => simulation.supernaturalEvents = value);

            m_Start = b.Button(column, MenuButtonStyle.Primary, "START INVESTIGATION", "The timer starts now", MenuIcon.Door, () =>
            {
                if (!simulation.StartExercise())
                    MenuFeedback.Sound(MenuSound.Error);
            });
            b.Button(column, MenuButtonStyle.Secondary, "RESET SIMULATION", null, MenuIcon.Restart, simulation.ResetExercise).Hint = "Stops the run and restores the house.";
        }

        void Refresh()
        {
            if (m_Panel == null)
                return;
            var theme = m_Panel.Theme;
            var step = simulation.Step;
            var running = simulation.IsRunning;
            m_State.text = running ? "IN PROGRESS  ·  " + TrainingUtil.FormatTime(simulation.Elapsed) : step == InvestigationStep.Done ? "COMPLETED" : "READY";
            m_State.color = running ? new Color(0.44f, 0.61f, 0.52f) : step == InvestigationStep.Done ? theme.antiqueGold : theme.ivory;

            var done = TrainingUI.ColorTag(new Color(0.44f, 0.61f, 0.52f));
            var muted = TrainingUI.ColorTag(theme.mutedText);
            var gold = TrainingUI.ColorTag(theme.antiqueGold);
            var text = string.Empty;
            for (var index = 0; index < k_StepTitles.Length; index++)
            {
                var stepValue = (int)InvestigationStep.Equip + index;
                if (step == InvestigationStep.Done || (running && (int)step > stepValue))
                    text += $"<color={done}>• {k_StepTitles[index]}  (done)</color>\n";
                else if (running && (int)step == stepValue)
                    text += $"<color={gold}><b>• {k_StepTitles[index]}</b></color>\n";
                else
                    text += $"<color={muted}>• {k_StepTitles[index]}</color>\n";
            }
            m_Steps.text = text;
            m_Status.text = simulation.StatusMessage;

            if (simulation.HasResult && !running)
            {
                var best = InvestigationSimulationController.BestTime;
                m_Result.text = $"GRADE <b>{simulation.LastGrade}</b>   ·   TIME <b>{TrainingUtil.FormatTime(simulation.LastTime)}</b>   ·   {(simulation.LastCaptureByPistol ? "Holy Pistol" : "Flashlight")}" +
                                (best > 0f ? $"\nBest time {TrainingUtil.FormatTime(best)}" : string.Empty);
            }
            else
            {
                m_Result.text = string.Empty;
            }

            m_Lighting.SetValue(simulation.randomLighting, true);
            m_Events.SetValue(simulation.supernaturalEvents, true);
            m_Start.SetText(running ? "RESTART INVESTIGATION" : step == InvestigationStep.Done ? "RUN AGAIN" : "START INVESTIGATION");
        }
    }
}
