using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>How to Play and Credits pages, shared by the main menu and the pause menu.</summary>
    public static class InfoPages
    {
        public const string HowToPlayId = "howtoplay";
        public const string CreditsId = "credits";

        struct ControlInfo
        {
            public MenuIcon icon;
            public string title;
            public string body;
        }

        // Only controls that exist in the project (checked against the XR rig setup, FlashlightController,
        // BeltSlot, PlayerTestSceneComfortSettings and HolyPistolReloadController). Update when bindings change.
        static readonly ControlInfo[] k_Controls =
        {
            new ControlInfo { icon = MenuIcon.Play, title = "Menus", body = "Point either controller at a button and pull the trigger." },
            new ControlInfo { icon = MenuIcon.Move, title = "Move", body = "Teleport: left stick forward, aim, release. Smooth walk: left stick." },
            new ControlInfo { icon = MenuIcon.Turn, title = "Turn", body = "Right stick left or right. Snap or smooth turning in Settings." },
            new ControlInfo { icon = MenuIcon.Hand, title = "Grab", body = "Reach for an object and hold grip. Let go of grip to drop it." },
            new ControlInfo { icon = MenuIcon.Flashlight, title = "Flashlight", body = "While holding it: trigger switches it on or off, A / X toggles UV light." },
            new ControlInfo { icon = MenuIcon.Belt, title = "Belt", body = "Let go of the flashlight at your left hip to put it on your belt." },
            new ControlInfo { icon = MenuIcon.Wrist, title = "Wrist card", body = "Turn your left wrist towards you and look at it: status and quick access to Settings." },
            new ControlInfo { icon = MenuIcon.Pause, title = "Pause", body = "Left controller menu button. Press again to resume; hold it to bring the menu in front of you." },
        };

        public static MenuPage BuildHowToPlay(MenuContext context, UnityEngine.Events.UnityAction onBack)
        {
            var b = context.Builder;
            var page = b.Page(context.PagesRoot, HowToPlayId, "Controls", "Meta Quest controllers", onBack);
            var column = MenuBuilder.ColumnOf(page);
            // Two columns where the menu is wide, one column otherwise; the cell height grows with Large Text and the
            // page scrolls when it gets longer than the panel.
            var columns = b.Wide ? 2 : 1;
            var cellWidth = (b.ContentWidth - 14f - 14f * (columns - 1)) / columns;
            var cellHeight = b.Scaled(140f);
            var rows = Mathf.CeilToInt(k_Controls.Length / (float)columns);
            var grid = b.Grid(column, new Vector2(cellWidth, cellHeight), columns, rows * cellHeight + (rows - 1) * 12f, 12f);
            foreach (var control in k_Controls)
            {
                var panel = b.InfoPanel(grid, control.icon, control.title, control.body, 140f, cellWidth, out _);
                var element = panel.GetComponent<LayoutElement>();
                if (element != null)
                    cellHeight = Mathf.Max(cellHeight, element.preferredHeight);
            }
            // Every cell takes the height of the longest text, so the grid stays even and nothing is cut off.
            grid.GetComponent<GridLayoutGroup>().cellSize = new Vector2(cellWidth, cellHeight);
            var gridHeight = rows * cellHeight + (rows - 1) * 12f;
            MenuBuilder.AddLayout(grid, gridHeight);
            b.Paragraph(column, "Holy pistol (ghost scenes): trigger fires, B or Y ejects the magazine.", b.Theme.captionSize, b.Theme.mutedText, 40f, TextAlignmentOptions.Center);
            context.Navigator.Register(page);
            return page;
        }

        public static MenuPage BuildCredits(MenuContext context, UnityEngine.Events.UnityAction onBack)
        {
            var b = context.Builder;
            var theme = b.Theme;
            var credits = Resources.Load<MenuCredits>(MenuCredits.ResourcePath);
            var page = b.Page(context.PagesRoot, CreditsId, "Credits", credits != null ? credits.teamName : "", onBack);
            var column = MenuBuilder.ColumnOf(page);
            column.GetComponent<VerticalLayoutGroup>().spacing = 6f;

            if (credits == null || credits.team.Count == 0)
            {
                b.Paragraph(column, "Credits have not been filled in yet (Resources/HouseOfGhostsMenu/MenuCredits).", theme.bodySize, theme.mutedText, 60f, TextAlignmentOptions.Center);
            }
            else
            {
                foreach (var person in credits.team)
                {
                    if (person == null || string.IsNullOrWhiteSpace(person.name))
                        continue;
                    var row = MenuBuilder.Rect(person.name, column);
                    MenuBuilder.AddLayout(row, 62f);
                    var name = b.Text(row, "Name", person.name.ToUpperInvariant(), theme.labelSize, theme.ivory, theme.DisplayFont, TextAlignmentOptions.Right);
                    name.characterSpacing = 3f;
                    name.rectTransform.anchorMin = new Vector2(0f, 0f);
                    name.rectTransform.anchorMax = new Vector2(0.44f, 1f);
                    name.rectTransform.offsetMin = Vector2.zero;
                    name.rectTransform.offsetMax = Vector2.zero;
                    var role = b.Text(row, "Role", string.IsNullOrEmpty(person.description) ? person.role : person.role + "\n<size=80%><color=#99958B>" + person.description + "</color></size>",
                        theme.bodySize, theme.antiqueGold, theme.BodyFont, TextAlignmentOptions.Left);
                    role.textWrappingMode = TextWrappingModes.Normal;
                    role.rectTransform.anchorMin = new Vector2(0.48f, 0f);
                    role.rectTransform.anchorMax = new Vector2(1f, 1f);
                    role.rectTransform.offsetMin = Vector2.zero;
                    role.rectTransform.offsetMax = Vector2.zero;
                    // The row grows with its text (Large Text, long role descriptions) instead of cutting it off.
                    var roleWidth = b.ContentWidth * 0.52f;
                    var needed = role.GetPreferredValues(role.text, roleWidth, 0f).y + 8f;
                    MenuBuilder.AddLayout(row, Mathf.Max(b.Scaled(62f), Mathf.Ceil(needed)));
                }
            }

            var divider = MenuBuilder.Rect("Divider Row", column);
            MenuBuilder.AddLayout(divider, 24f);
            var line = b.Divider(divider, 420f);
            MenuBuilder.Place(line, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 14f));

            var thirdParty = credits != null ? credits.thirdParty : "";
            if (!string.IsNullOrWhiteSpace(thirdParty))
                b.Paragraph(column, thirdParty, theme.captionSize, theme.mutedText, 150f, TextAlignmentOptions.Top);
            var footer = (credits != null && !string.IsNullOrWhiteSpace(credits.footer) ? credits.footer + "   " : "") + BuildInfo;
            b.Paragraph(column, footer, theme.captionSize * 0.9f, MenuTheme.WithAlpha(theme.mutedText, 0.8f), 30f, TextAlignmentOptions.Center);
            context.Navigator.Register(page);
            return page;
        }

        /// <summary>Version from Player Settings (read-only) plus a DEV tag in development builds and the Editor.</summary>
        public static string BuildInfo => "v" + Application.version + (Debug.isDebugBuild ? "  ·  DEVELOPMENT BUILD" : "");
    }
}
