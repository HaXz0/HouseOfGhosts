using System.Text;
using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Wall terminal of one training room: what the module is, the list of steps, the current instruction, the extra
    /// hint (only after the player needed it) and Start / Show me / Skip step / Reset room / Skip module.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingModulePanel : MonoBehaviour
    {
        [SerializeField] TutorialModuleController module;
        [SerializeField] int moduleNumber = 1;
        [SerializeField] float worldWidth = 1.4f;

        TrainingPanel m_Panel;
        TMP_Text m_Status;
        TMP_Text m_Steps;
        TMP_Text m_Instruction;
        TMP_Text m_Hint;
        MenuButton m_Start;
        MenuButton m_ShowMe;
        MenuButton m_SkipStep;
        MenuButton m_SkipModule;
        readonly StringBuilder m_Builder = new StringBuilder(512);

        void Start()
        {
            if (module == null || module.definition == null)
            {
                enabled = false;
                return;
            }
            Build();
            module.Changed += Refresh;
            TrainingProgressService.ModuleChanged += OnProgressChanged;
            Refresh();
        }

        void OnDestroy()
        {
            if (module != null)
                module.Changed -= Refresh;
            TrainingProgressService.ModuleChanged -= OnProgressChanged;
        }

        void OnProgressChanged(string id, TrainingModuleState state)
        {
            if (module != null && id == module.ModuleId)
                Refresh();
        }

        void Build()
        {
            var definition = module.definition;
            m_Panel = TrainingUI.CreatePanel(transform, definition.displayName + " Terminal Canvas", new Vector2(1300f, 1560f), worldWidth);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            var column = m_Panel.Column;

            m_Panel.Overline($"MODULE {moduleNumber} OF {TrainingProgressService.ModuleIds.Length}");
            m_Panel.Title(definition.displayName.ToUpperInvariant());
            m_Status = m_Panel.Label(column, string.Empty, theme.labelSize, theme.antiqueGold, 40f);
            m_Status.fontStyle = FontStyles.Bold;
            m_Status.characterSpacing = 4f;
            b.Paragraph(column, definition.description, theme.bodySize, theme.mutedText, 96f);

            m_Steps = b.Paragraph(column, string.Empty, theme.bodySize * 1.08f, theme.ivory, 44f * Mathf.Max(3, definition.objectives.Length));
            m_Steps.lineSpacing = 14f;
            m_Steps.richText = true;

            m_Instruction = b.Paragraph(column, string.Empty, theme.headingSize * 0.9f, theme.ivory, 160f);
            m_Instruction.fontStyle = FontStyles.Bold;
            m_Hint = b.Paragraph(column, string.Empty, theme.bodySize * 1.1f, theme.antiqueGold, 150f);
            m_Hint.richText = true;

            m_Start = b.Button(column, MenuButtonStyle.Primary, "START EXERCISE", "Guided steps for this room", MenuIcon.Play, OnStartPressed);
            var row = b.ButtonRow(column, MenuBuilder.RowHeight);
            m_ShowMe = b.Button(row, MenuButtonStyle.Secondary, "SHOW ME", null, MenuIcon.Eye, module.ShowHelpNow);
            m_ShowMe.Hint = "Shows the extra hint and marks what to use.";
            m_SkipStep = b.Button(row, MenuButtonStyle.Secondary, "SKIP STEP", null, MenuIcon.Play, module.SkipObjective);
            // Room reset and skipping the whole module are the rare, bigger steps: smaller and quieter than the step buttons.
            row = b.ButtonRow(column, MenuBuilder.RowHeight * 0.8f);
            b.Button(row, MenuButtonStyle.Segment, "RESET ROOM", null, MenuIcon.None, module.ResetModule).Hint = "Puts this room's objects back.";
            m_SkipModule = b.Button(row, MenuButtonStyle.Segment, "SKIP MODULE", null, MenuIcon.None, module.SkipModule);
        }

        void OnStartPressed()
        {
            // While a run is active this button restarts from the first step; otherwise it continues a module the
            // player left half-way (saved steps) or starts a new run.
            if (module.RunState == TutorialModuleController.ModuleRunState.Active)
                module.StartModule(false);
            else
                module.StartModule();
        }

        void Refresh()
        {
            if (m_Panel == null)
                return;
            var theme = m_Panel.Theme;
            var definition = module.definition;
            var active = module.RunState == TutorialModuleController.ModuleRunState.Active;
            var record = TrainingProgressService.Get(definition.moduleId);

            m_Status.text = active ? "IN PROGRESS" : TrainingProgressService.Label(record);
            m_Status.color = record == TrainingModuleState.Completed && !active ? new Color(0.44f, 0.61f, 0.52f) : theme.antiqueGold;

            var done = TrainingUI.ColorTag(new Color(0.44f, 0.61f, 0.52f));
            var muted = TrainingUI.ColorTag(theme.mutedText);
            var gold = TrainingUI.ColorTag(theme.antiqueGold);
            m_Builder.Length = 0;
            for (var index = 0; index < definition.objectives.Length; index++)
            {
                var title = definition.objectives[index].title;
                switch (module.StatusOf(index))
                {
                    case ObjectiveStatus.Done: m_Builder.Append($"<color={done}>• {title}  (done)</color>\n"); break;
                    case ObjectiveStatus.Current: m_Builder.Append($"<color={gold}><b>• {title}</b></color>\n"); break;
                    case ObjectiveStatus.Skipped: m_Builder.Append($"<color={muted}><i>• {title}  (skipped)</i></color>\n"); break;
                    case ObjectiveStatus.Unavailable: m_Builder.Append($"<color={muted}><i>• {title}  (not available in this build)</i></color>\n"); break;
                    default: m_Builder.Append($"<color={muted}>• {title}</color>\n"); break;
                }
            }
            m_Steps.text = m_Builder.ToString();

            var current = module.CurrentDefinition;
            if (current != null)
            {
                m_Instruction.text = current.instruction;
                // The control is shown at once; the longer hint only when the player seems stuck or asks for it.
                var hint = string.IsNullOrEmpty(current.inputHint) ? string.Empty : $"<b>Control:</b> {current.inputHint}";
                if (module.HintLevel >= 1 && !string.IsNullOrEmpty(current.hint))
                    hint += (hint.Length > 0 ? "\n" : string.Empty) + current.hint;
                m_Hint.text = hint;
            }
            else if (module.RunState == TutorialModuleController.ModuleRunState.Finished)
            {
                m_Instruction.text = module.LastRunFullyCompleted ? definition.completionMessage : "Module skipped. You can repeat it any time.";
                m_Hint.text = string.Empty;
            }
            else
            {
                m_Instruction.text = record == TrainingModuleState.Completed ? "Completed. Press START to practise again." : "Press START when you are ready. Nothing here is mandatory.";
                m_Hint.text = string.Empty;
            }

            var canContinue = !active && record == TrainingModuleState.InProgress &&
                              TrainingProgressService.GetFinishedSteps(definition.moduleId).Length > 0;
            m_Start.SetText(active ? "RESTART EXERCISE" : record == TrainingModuleState.Completed ? "REPEAT EXERCISE" : canContinue ? "CONTINUE EXERCISE" : "START EXERCISE");
            m_ShowMe.SetInteractable(active);
            m_SkipStep.SetInteractable(active);
            m_SkipModule.SetInteractable(active || record == TrainingModuleState.NotStarted || record == TrainingModuleState.InProgress);
        }
    }
}
