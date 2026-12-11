using HouseOfGhosts.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Builds the facility's wall terminals with the main menu's own <see cref="MenuBuilder"/> and
    /// <see cref="MenuTheme"/>, so every panel looks and behaves like the redesigned main menu and pause menu.
    /// </summary>
    public sealed class TrainingPanel
    {
        public MenuBuilder Builder;
        public MenuTheme Theme;
        public Canvas Canvas;
        public RectTransform Root;
        public RectTransform Column;

        public TMP_Text Overline(string text)
        {
            var label = Builder.Text(Column, "Overline", text, Theme.overlineSize * 0.85f, Theme.antiqueGold, Theme.BodyFont, TextAlignmentOptions.Left);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 6f;
            MenuBuilder.AddLayout(label.rectTransform, 34f);
            return label;
        }

        public TMP_Text Title(string text, float height = 64f)
        {
            var label = Builder.Text(Column, "Title", text, Theme.headingSize, Theme.ivory, Theme.DisplayFont, TextAlignmentOptions.Left);
            MenuBuilder.AddLayout(label.rectTransform, height);
            return label;
        }

        public TMP_Text Body(string text, float height, bool muted = false)
        {
            return Builder.Paragraph(Column, text, Theme.bodySize, muted ? Theme.mutedText : Theme.ivory, height);
        }

        public TMP_Text Label(Transform parent, string text, float size, Color color, float height, TextAlignmentOptions alignment = TextAlignmentOptions.Left, bool display = false)
        {
            var label = Builder.Text(parent, "Label", text, size, color, display ? Theme.DisplayFont : Theme.BodyFont, alignment);
            MenuBuilder.AddLayout(label.rectTransform, height);
            return label;
        }

        public void Divider()
        {
            var holder = MenuBuilder.Rect("Divider Row", Column);
            MenuBuilder.AddLayout(holder, 18f);
            var divider = Builder.Divider(holder, Column.rect.width > 10f ? Column.rect.width : 600f);
            MenuBuilder.Place(divider, new Vector2(0.5f, 0.5f), Vector2.zero, divider.sizeDelta);
        }

        /// <summary>A sub-column inside the main column, e.g. the left half of a two-column terminal.</summary>
        public static RectTransform MakeColumn(RectTransform rect, float spacing = 10f)
        {
            var group = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = spacing;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            group.childAlignment = TextAnchor.UpperLeft;
            return rect;
        }
    }

    public static class TrainingUI
    {
        /// <summary>
        /// Creates a framed world-space panel on <paramref name="anchor"/> (the panel faces the anchor's -Z, like Unity UI)
        /// with a vertical content column. <paramref name="worldWidth"/> is in metres.
        /// </summary>
        public static TrainingPanel CreatePanel(Transform anchor, string name, Vector2 designSize, float worldWidth, float padding = 56f)
        {
            EnsureEventSystem();
            var theme = MenuTheme.Current;
            var builder = new MenuBuilder(theme, MenuSettings.LargeText ? 1.12f : 1f);
            var canvas = builder.CreateWorldCanvas(name, anchor, designSize, worldWidth, TrainingPlayer.Head, 5);
            var root = (RectTransform)canvas.transform;
            var panel = builder.Panel(root, "Panel", designSize);
            var column = MenuBuilder.Rect("Column", panel);
            MenuBuilder.Stretch(column, padding);
            TrainingPanel.MakeColumn(column);
            return new TrainingPanel { Builder = builder, Theme = theme, Canvas = canvas, Root = panel, Column = column };
        }

        /// <summary>
        /// The scene has exactly one EventSystem with the XR UI input module (placed by the builder). This only repairs
        /// a scene where it was deleted; it never adds a second one.
        /// </summary>
        public static void EnsureEventSystem()
        {
            var eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var eventSystemObject = new GameObject("XR UI Event System", typeof(EventSystem));
                eventSystem = eventSystemObject.GetComponent<EventSystem>();
            }
            if (eventSystem.GetComponent<XRUIInputModule>() == null)
            {
                foreach (var module in eventSystem.GetComponents<BaseInputModule>())
                    module.enabled = false;
                eventSystem.gameObject.AddComponent<XRUIInputModule>();
            }
        }

        public static string ColorTag(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);
    }
}
