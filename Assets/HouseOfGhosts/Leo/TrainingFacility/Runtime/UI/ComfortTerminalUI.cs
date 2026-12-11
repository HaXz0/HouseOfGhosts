using HouseOfGhosts.Menu;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Comfort terminal of the movement room. It edits the game's own <see cref="ComfortSettings"/> and applies them
    /// through <see cref="PlayerComfortRig"/>, exactly like the wrist menu and the pause menu, and stays in sync with
    /// them through <c>ComfortSettings.Changed</c>. No second settings system.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ComfortTerminalUI : MonoBehaviour
    {
        [SerializeField] float worldWidth = 1.15f;

        TrainingPanel m_Panel;
        PlayerComfortRig m_Rig;
        ComfortSettings m_Own;
        MenuSegmented m_Movement;
        MenuSegmented m_Turning;
        MenuSwitch m_Vignette;
        MenuSliderFeedback m_MoveSpeed;
        MenuSliderFeedback m_SnapAngle;
        bool m_Refreshing;

        ComfortSettings Settings => MenuSettings.Comfort ?? m_Own;

        void Start()
        {
            m_Rig = PlayerComfortRig.FindInScene();
            if (m_Rig == null)
            {
                enabled = false;
                return;
            }
            m_Own = m_Rig.LoadSettings();
            Build();
            ComfortSettings.Changed += OnChangedElsewhere;
            Refresh();
        }

        void OnDestroy()
        {
            ComfortSettings.Changed -= OnChangedElsewhere;
        }

        void Build()
        {
            m_Panel = TrainingUI.CreatePanel(transform, "Comfort Terminal Canvas", new Vector2(1300f, 1020f), worldWidth);
            var b = m_Panel.Builder;
            var theme = m_Panel.Theme;
            var column = m_Panel.Column;
            m_Panel.Overline("COMFORT SETTINGS");
            m_Panel.Title("MOVE YOUR WAY");
            b.Paragraph(column, "These are the same settings as in the pause menu and on your wrist. Every exercise works with teleport or with smooth movement, standing or seated.", theme.bodySize, theme.mutedText, 104f);

            m_Movement = b.Segmented(column, "MOVEMENT", new[] { "TELEPORT", "SMOOTH" }, value => Change(s => s.SmoothMovement = value == 1));
            m_Turning = b.Segmented(column, "TURNING", new[] { "SNAP", "SMOOTH" }, value => Change(s => s.SmoothTurning = value == 1));
            m_Vignette = b.Toggle(column, "COMFORT VIGNETTE", "Darkens the edges of your view while moving.", value => Change(s => s.VignetteEnabled = value));
            m_MoveSpeed = b.Slider(column, "MOVE SPEED", ComfortSettings.MinMoveSpeed, ComfortSettings.MaxMoveSpeed, Settings.MoveSpeed, false, value => value.ToString("0.0") + " m/s", value => Change(s => s.MoveSpeed = value));
            m_SnapAngle = b.Slider(column, "SNAP ANGLE", ComfortSettings.MinSnapAngle, ComfortSettings.MaxSnapAngle, Settings.SnapAngle, true, value => Mathf.RoundToInt(value) + "°", value => Change(s => s.SnapAngle = value));
        }

        void Change(System.Action<ComfortSettings> edit)
        {
            if (m_Refreshing)
                return;
            var settings = Settings;
            edit(settings);
            m_Rig.Apply(settings);
            settings.Save();
            settings.NotifyChanged();
        }

        void OnChangedElsewhere(ComfortSettings other)
        {
            if (other != Settings)
            {
                Settings.CopyFrom(other);
                m_Rig.Apply(Settings);
            }
            Refresh();
        }

        void Refresh()
        {
            if (m_Panel == null)
                return;
            m_Refreshing = true;
            var settings = Settings;
            m_Movement.SetSelected(settings.SmoothMovement ? 1 : 0);
            m_Turning.SetSelected(settings.SmoothTurning ? 1 : 0);
            m_Vignette.SetValue(settings.VignetteEnabled, true);
            m_MoveSpeed.SetValueSilently(settings.MoveSpeed);
            m_SnapAngle.SetValueSilently(settings.SnapAngle);
            m_Refreshing = false;
        }
    }
}
