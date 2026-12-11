using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// What the shared page builders (settings, calibration, How to Play) need from the menu that hosts them.
    /// The main menu and the pause menu each create one.
    /// </summary>
    public sealed class MenuContext
    {
        public MonoBehaviour Host;
        public MenuBuilder Builder;
        public MenuNavigator Navigator;
        public MenuDialog Dialog;
        public RectTransform PagesRoot;
        public PlayerComfortRig Rig;
        public ArmsVRController Arms;
        public TMP_Text Footer;
        public bool InGame;

        string m_DefaultFooter = "";

        /// <summary>Set by the host to rebuild the whole menu (Large Text). Receives the page id to reopen.</summary>
        public System.Action<string> RequestRebuild;

        public bool ArmsAvailable => Arms != null && Arms.isActiveAndEnabled;

        public void SetDefaultFooter(string text)
        {
            m_DefaultFooter = text ?? "";
            ShowHint(null);
        }

        /// <summary>Shows a hint in the footer (null restores the default line).</summary>
        public void ShowHint(string text)
        {
            if (Footer == null)
                return;
            var value = string.IsNullOrEmpty(text) ? m_DefaultFooter : text;
            if (Footer.text != value)
                Footer.text = value;
        }

        /// <summary>Hooks hover hints and the "player is using the menu" timestamp onto every control under <paramref name="root"/>.</summary>
        public void WireHints(Transform root)
        {
            foreach (var button in root.GetComponentsInChildren<MenuButton>(true))
            {
                button.Hovered -= OnButtonHovered;
                button.Hovered += OnButtonHovered;
                button.Unhovered -= OnButtonUnhovered;
                button.Unhovered += OnButtonUnhovered;
                button.onClick.AddListener(MarkInteraction);
            }
            foreach (var slider in root.GetComponentsInChildren<MenuSliderFeedback>(true))
            {
                slider.Hovered -= OnSliderHovered;
                slider.Hovered += OnSliderHovered;
                if (slider.Slider != null)
                    slider.Slider.onValueChanged.AddListener(_ => MarkInteraction());
            }
        }

        static void MarkInteraction()
        {
            SupernaturalEventDirector.LastMenuInteractionTime = Time.unscaledTime;
        }

        void OnButtonHovered(MenuButton button)
        {
            MarkInteraction();
            ShowHint(button.IsInteractable() ? button.Hint : (string.IsNullOrEmpty(button.Hint) ? "Not available right now." : button.Hint + "  (not available right now)"));
        }

        void OnButtonUnhovered(MenuButton button) => ShowHint(null);

        void OnSliderHovered(MenuSliderFeedback slider)
        {
            MarkInteraction();
            ShowHint(slider.Hint);
        }
    }
}
