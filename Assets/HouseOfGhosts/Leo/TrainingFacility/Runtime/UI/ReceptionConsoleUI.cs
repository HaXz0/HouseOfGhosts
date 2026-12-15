using System.Text;
using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// The reception desk display: welcome, guided / free-practice switch, the recommended next module, the training
    /// record of all seven modules and the cosmetic "Investigator Certified" screen.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReceptionConsoleUI : MonoBehaviour
    {
        [SerializeField] TrainingFacilityManager manager;
        [SerializeField] float worldWidth = 2.2f;
        [Tooltip("Display names in the order of TrainingProgressService.ModuleIds.")]
        [SerializeField] string[] moduleNames = { "VR Orientation", "Movement & Comfort", "Physical Interaction", "Equipment", "Shooting Range", "Paranormal Laboratory", "Final Investigation" };
        [SerializeField] string[] moduleRooms = { "Reception", "Movement Room", "Interaction Room", "Equipment Room", "Shooting Range", "Laboratory", "Simulation" };

        TrainingPanel m_Panel;
        MenuSegmented m_Mode;
        TMP_Text m_ModeHelp;
        TMP_Text m_Next;
        TMP_Text m_Progress;
        TMP_Text m_Summary;
        GameObject m_Certificate;
        MenuSwitch m_Effects;
        readonly StringBuilder m_Builder = new StringBuilder(512);

        void Start()
        {
            if (manager == null)
            {
                enabled = false;
                return;
            }
            Build();
            TrainingProgressService.ModuleChanged += OnProgress;
            TrainingProgressService.Certified += OnCertified;
            TrainingProgressService.RecordReset += OnRecordReset;
            TrainingFacilityManager.ModeChanged += Refresh;
            Refresh();
            // Shown once after the last module; afterwards the record line keeps saying "certified".
            if (TrainingProgressService.IsCertified && !TrainingProgressService.CertificateSeen)
                OnCertified();
        }

        void OnDestroy()
        {
            TrainingProgressService.ModuleChanged -= OnProgress;
            TrainingProgressService.Certified -= OnCertified;
            TrainingProgressService.RecordReset -= OnRecordReset;
            TrainingFacilityManager.ModeChanged -= Refresh;
        }

        void OnRecordReset()
        {
            if (m_Certificate != null)
                m_Certificate.SetActive(false);
            Refresh();
        }

        void OnProgress(string id, TrainingModuleState state) => Refresh();

        void OnCertified()
        {
            if (m_Certificate != null)
                m_Certificate.SetActive(true);
            TrainingAudio.Play(TrainingSound.PersonalRecord, transform.position);
        }

        void Build()
        {
            var size = new Vector2(2300f, 1300f);
            m_Panel = TrainingUI.CreatePanel(transform, "Reception Console Canvas", size, worldWidth);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            var root = m_Panel.Root;
            m_Panel.Column.gameObject.SetActive(false);

            // Left: welcome and mode.
            var left = MenuBuilder.Rect("Left", root);
            left.anchorMin = new Vector2(0f, 0f);
            left.anchorMax = new Vector2(0.5f, 1f);
            left.offsetMin = new Vector2(70f, 60f);
            left.offsetMax = new Vector2(-30f, -60f);
            TrainingPanel.MakeColumn(left, 12f);

            var overline = b.Text(left, "Overline", "PARANORMAL INVESTIGATION TRAINING", theme.overlineSize * 0.85f, theme.antiqueGold, theme.BodyFont, TextAlignmentOptions.Left);
            overline.fontStyle = FontStyles.Bold;
            overline.characterSpacing = 6f;
            MenuBuilder.AddLayout(overline.rectTransform, 34f);
            var title = b.Text(left, "Title", "THE TRAINING FACILITY", theme.headingSize * 1.25f, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Left);
            MenuBuilder.AddLayout(title.rectTransform, 84f);
            b.Paragraph(left, "Welcome, investigator. Everything down here is safe: nothing can hurt you, nothing you do here changes your game. Follow the guided course or go straight to any room.", theme.bodySize, theme.mutedText, 132f);

            m_Mode = b.Segmented(left, "MODE", new[] { "GUIDED TRAINING", "FREE PRACTICE" }, value => manager.SetMode((TrainingMode)value));
            m_ModeHelp = b.Paragraph(left, string.Empty, theme.bodySize, theme.ivory, 100f);
            m_Next = b.Paragraph(left, string.Empty, theme.labelSize, theme.antiqueGold, 90f);
            m_Next.richText = true;

            m_Effects = b.Toggle(left, "OPTIONAL HORROR EFFECTS", "Lamp dips and ghost energy sounds in the lab and the simulation.", manager.SetOptionalEffects);
            var row = b.ButtonRow(left, MenuBuilder.RowHeight);
            b.Button(row, MenuButtonStyle.Secondary, "SETTINGS", null, MenuIcon.Gear, manager.OpenSettings).Hint = "Opens the pause menu: movement, comfort, audio, calibration.";
            b.Button(row, MenuButtonStyle.Secondary, "RESET EQUIPMENT", null, MenuIcon.Restart, manager.ResetAllEquipment).Hint = "Puts every tool and prop back.";

            // Right: training record.
            var right = MenuBuilder.Rect("Right", root);
            right.anchorMin = new Vector2(0.5f, 0f);
            right.anchorMax = new Vector2(1f, 1f);
            right.offsetMin = new Vector2(40f, 60f);
            right.offsetMax = new Vector2(-70f, -60f);
            TrainingPanel.MakeColumn(right, 12f);
            var recordTitle = b.Text(right, "Record Title", "TRAINING RECORD", theme.overlineSize * 0.85f, theme.antiqueGold, theme.BodyFont, TextAlignmentOptions.Left);
            recordTitle.fontStyle = FontStyles.Bold;
            recordTitle.characterSpacing = 6f;
            MenuBuilder.AddLayout(recordTitle.rectTransform, 34f);
            m_Summary = b.Text(right, "Summary", string.Empty, theme.headingSize, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Left);
            MenuBuilder.AddLayout(m_Summary.rectTransform, 70f);
            m_Progress = b.Paragraph(right, string.Empty, theme.bodySize * 1.12f, theme.ivory, 760f);
            m_Progress.richText = true;
            m_Progress.lineSpacing = 22f;

            // Certificate overlay.
            var certificate = MenuBuilder.Rect("Certificate", root);
            MenuBuilder.Stretch(certificate, 40f);
            var background = b.Image(certificate, "Background", MenuIcons.RoundedRect, MenuTheme.WithAlpha(theme.midnight, 0.97f), true);
            MenuBuilder.Stretch(background.rectTransform, 0f);
            background.raycastTarget = true;
            var frame = b.Image(certificate, "Frame", MenuIcons.RoundedOutline, theme.antiqueGold, true);
            MenuBuilder.Stretch(frame.rectTransform, 26f);
            var seal = b.Image(certificate, "Seal", MenuIcons.Get(MenuIcon.Ghost), theme.antiqueGold);
            MenuBuilder.Place(seal.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(150f, 150f));
            var certOverline = b.Text(certificate, "Overline", "TRAINING COMPLETE", theme.overlineSize, theme.antiqueGold, theme.BodyFont, TextAlignmentOptions.Center);
            certOverline.characterSpacing = 10f;
            MenuBuilder.Place(certOverline.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1600f, 60f));
            var certTitle = b.Text(certificate, "Title", "INVESTIGATOR CERTIFIED", theme.titleSize * 1.5f, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Center);
            MenuBuilder.Place(certTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(2000f, 160f));
            var certBody = b.Text(certificate, "Body", "You completed all seven training modules. This is a keepsake only: the house was always open to you.", theme.labelSize, theme.mutedText, theme.BodyFont, TextAlignmentOptions.Center);
            certBody.textWrappingMode = TextWrappingModes.Normal;
            MenuBuilder.Place(certBody.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(1500f, 110f));
            var closeHolder = MenuBuilder.Rect("Close", certificate);
            MenuBuilder.Place(closeHolder, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(520f, 120f));
            TrainingPanel.MakeColumn(closeHolder);
            b.Button(closeHolder, MenuButtonStyle.Primary, "CONTINUE", null, MenuIcon.Check, () =>
            {
                TrainingProgressService.CertificateSeen = true;
                m_Certificate.SetActive(false);
            });
            m_Certificate = certificate.gameObject;
            m_Certificate.SetActive(false);
        }

        void Refresh()
        {
            if (m_Panel == null)
                return;
            var theme = m_Panel.Theme;
            m_Mode.SetSelected((int)manager.Mode);
            m_ModeHelp.text = manager.Mode == TrainingMode.Guided
                ? "Each room starts its short exercise when you walk in. Every step can be skipped."
                : "No tutorial interruptions. Every room, the range and all equipment are open.";
            m_Effects.SetValue(TrainingPrefs.GetBool("OptionalEffects", true), true);

            var next = TrainingProgressService.NextRecommended();
            if (TrainingProgressService.IsCertified)
            {
                m_Next.text = "All modules completed. Repeat any room whenever you like.";
            }
            else if (next != null)
            {
                var index = System.Array.IndexOf(TrainingProgressService.ModuleIds, next);
                m_Next.text = $"RECOMMENDED NEXT:  <b>{moduleNames[index].ToUpperInvariant()}</b>\n<size=85%>{moduleRooms[index]}. Follow the floor line from the corridor.</size>";
            }
            else
            {
                m_Next.text = "Skipped modules can be repeated at their room terminal.";
            }

            var done = TrainingUI.ColorTag(new Color(0.44f, 0.61f, 0.52f));
            var muted = TrainingUI.ColorTag(theme.mutedText);
            var gold = TrainingUI.ColorTag(theme.antiqueGold);
            m_Builder.Length = 0;
            for (var index = 0; index < TrainingProgressService.ModuleIds.Length; index++)
            {
                var state = TrainingProgressService.Get(TrainingProgressService.ModuleIds[index]);
                var color = state == TrainingModuleState.Completed ? done : state == TrainingModuleState.InProgress ? gold : muted;
                m_Builder.Append($"{index + 1}.  {moduleNames[index]}   <color={color}><b>{TrainingProgressService.Label(state)}</b></color>\n");
            }
            m_Progress.text = m_Builder.ToString();
            m_Summary.text = TrainingProgressService.IsCertified
                ? "INVESTIGATOR CERTIFIED"
                : $"{TrainingProgressService.CompletedCount} OF {TrainingProgressService.ModuleIds.Length} COMPLETED";
            m_Summary.color = TrainingProgressService.IsCertified ? theme.antiqueGold : theme.ivory;
        }
    }
}
