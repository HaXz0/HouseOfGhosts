using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Builds every reusable menu control from code with one shared <see cref="MenuTheme"/>:
    /// world-space canvas, framed panel, pages with header and Back button, primary/secondary/icon buttons,
    /// toggles, sliders, segmented selectors, settings rows, info panels, scene cards and dividers.
    /// Building in code keeps the main menu and the pause menu identical, needs no prefab per control, and lets
    /// the "Large text" option rebuild the menu with bigger type.
    /// All sizes are canvas units (see <see cref="CreateWorldCanvas"/> for the unit-to-metre scale).
    /// </summary>
    public sealed class MenuBuilder
    {
        public const float RowHeight = 74f;
        public const float HeaderHeight = 168f;
        public const float FooterHeight = 86f;
        public const float SidePadding = 70f;

        readonly MenuTheme m_Theme;
        readonly float m_TextScale;

        public MenuTheme Theme => m_Theme;
        public float TextScale => m_TextScale;

        public MenuBuilder(MenuTheme theme, float textScale)
        {
            m_Theme = theme != null ? theme : MenuTheme.Current;
            m_TextScale = Mathf.Clamp(textScale, 0.8f, 1.3f);
        }

        // ---------- Canvas & panel ----------

        /// <summary>
        /// Creates a world-space canvas of <paramref name="designSize"/> canvas units that is <paramref name="worldWidth"/> metres wide.
        /// Uses the XR UI raycaster with 3D occlusion so the laser cannot click through walls or the door.
        /// </summary>
        public Canvas CreateWorldCanvas(string name, Transform parent, Vector2 designSize, float worldWidth, Camera eventCamera, int sortingOrder)
        {
            var canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
            SetLayer(canvasObject, "UI");
            var rect = (RectTransform)canvasObject.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = designSize;
            rect.localScale = Vector3.one * (worldWidth / designSize.x);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eventCamera;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;
            scaler.referencePixelsPerUnit = 100f;

            var raycaster = canvasObject.GetComponent<TrackedDeviceGraphicRaycaster>();
            raycaster.checkFor3DOcclusion = true;
            raycaster.ignoreReversedGraphics = true;
            return canvas;
        }

        /// <summary>Dark rounded panel with a thin inset gold frame and corner ornaments. Not a raycast target.</summary>
        public RectTransform Panel(Transform parent, string name, Vector2 size)
        {
            var panel = Rect(name, parent);
            panel.sizeDelta = size;

            var shadow = Image(panel, "Shadow", MenuIcons.Glow, MenuTheme.WithAlpha(Color.black, 0.55f));
            Stretch(shadow.rectTransform, -70f);
            var background = Image(panel, "Background", MenuIcons.RoundedRect, m_Theme.Panel, true);
            Stretch(background.rectTransform, 0f);
            var frame = Image(panel, "Frame", MenuIcons.RoundedOutline, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0.38f), true);
            Stretch(frame.rectTransform, 16f);
            foreach (var corner in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
            {
                var ornament = Image(panel, "Corner Ornament", MenuIcons.Diamond, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0.7f));
                var r = ornament.rectTransform;
                r.anchorMin = r.anchorMax = corner;
                r.sizeDelta = new Vector2(14f, 14f);
                r.anchoredPosition = new Vector2(corner.x < 0.5f ? 16f : -16f, corner.y < 0.5f ? 16f : -16f);
            }
            return panel;
        }

        // ---------- Pages ----------

        /// <summary>
        /// Full-size page with a consistent header (optional Back icon, title, subtitle, divider) and a vertical content column.
        /// </summary>
        public MenuPage Page(Transform parent, string id, string title, string subtitle, UnityAction onBack, float contentWidth = 0f)
        {
            var root = Rect(id + " Page", parent);
            Stretch(root, 0f);
            var page = root.gameObject.AddComponent<MenuPage>();
            page.Initialize(id, title);

            var body = Rect("Body", root);
            Stretch(body, 0f);
            page.Content = body;

            if (!string.IsNullOrEmpty(title))
            {
                var heading = Text(body, "Title", title, m_Theme.headingSize, m_Theme.ivory, m_Theme.DisplayFont, TextAlignmentOptions.Center);
                heading.characterSpacing = 6f;
                Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(760f, 64f));
                if (!string.IsNullOrEmpty(subtitle))
                {
                    var sub = Text(body, "Subtitle", subtitle, m_Theme.captionSize, m_Theme.mutedText, m_Theme.BodyFont, TextAlignmentOptions.Center);
                    Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(760f, 34f));
                }
                var divider = Divider(body, 520f);
                Place(divider, new Vector2(0.5f, 1f), new Vector2(0f, -144f), new Vector2(520f, 14f));
            }

            if (onBack != null)
            {
                var back = IconButton(body, MenuIcon.Back, "Back", onBack);
                back.SetFeedback(MenuSound.Back, MenuHaptic.Select);
                Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(SidePadding + 18f, -66f), new Vector2(78f, 78f));
            }

            var column = Rect("Content", body);
            column.anchorMin = new Vector2(0.5f, 0f);
            column.anchorMax = new Vector2(0.5f, 1f);
            column.pivot = new Vector2(0.5f, 1f);
            var width = contentWidth > 0f ? contentWidth : 0f;
            column.sizeDelta = new Vector2(width, -(HeaderHeight + FooterHeight));
            column.anchoredPosition = new Vector2(0f, -HeaderHeight);
            if (width <= 0f)
            {
                column.anchorMin = new Vector2(0f, 0f);
                column.anchorMax = new Vector2(1f, 1f);
                column.offsetMin = new Vector2(SidePadding + 20f, FooterHeight);
                column.offsetMax = new Vector2(-(SidePadding + 20f), -HeaderHeight);
            }
            var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = 12f;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            column.name = "Column";
            page.gameObject.AddComponent<MenuPageColumn>().column = column;
            return page;
        }

        public static RectTransform ColumnOf(MenuPage page)
        {
            var holder = page.GetComponent<MenuPageColumn>();
            return holder != null ? holder.column : page.Content;
        }

        // ---------- Buttons ----------

        public MenuButton Button(Transform parent, MenuButtonStyle style, string label, string description, MenuIcon icon, UnityAction onClick)
        {
            var root = Rect(label + " Button", parent);
            var height = style == MenuButtonStyle.Primary ? 118f : style == MenuButtonStyle.Card ? 150f : description != null ? 88f : RowHeight;
            AddLayout(root, height);

            var glow = Image(root, "Glow", MenuIcons.Glow, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0f));
            Stretch(glow.rectTransform, -40f);
            glow.raycastTarget = false;
            var background = Image(root, "Background", MenuIcons.RoundedRect, m_Theme.ButtonNormal, true);
            Stretch(background.rectTransform, 0f);
            background.raycastTarget = true;
            var outline = Image(root, "Outline", MenuIcons.RoundedOutline, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0.2f), true);
            Stretch(outline.rectTransform, 0f);
            var accent = Image(root, "Accent", null, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0f));
            Place(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(5f, height - 26f));

            Image iconImage = null;
            var textLeft = 34f;
            if (icon != MenuIcon.None)
            {
                iconImage = Image(root, "Icon", MenuIcons.Get(icon), m_Theme.antiqueGold);
                var iconSize = style == MenuButtonStyle.Primary ? 56f : 44f;
                Place(iconImage.rectTransform, new Vector2(0f, 0.5f), new Vector2(36f + iconSize * 0.5f, 0f), new Vector2(iconSize, iconSize));
                textLeft = 36f + iconSize + 26f;
            }

            var labelSize = style == MenuButtonStyle.Primary ? m_Theme.primaryLabelSize : m_Theme.labelSize;
            var labelFont = style == MenuButtonStyle.Primary ? m_Theme.DisplayFont : m_Theme.BodyFont;
            var labelText = Text(root, "Label", label, labelSize, m_Theme.ivory, labelFont, TextAlignmentOptions.Left);
            labelText.fontStyle = FontStyles.Bold;
            labelText.characterSpacing = style == MenuButtonStyle.Primary ? 5f : 2f;
            TMP_Text descriptionText = null;
            var labelRect = labelText.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            if (!string.IsNullOrEmpty(description))
            {
                labelRect.offsetMin = new Vector2(textLeft, height * 0.45f);
                labelRect.offsetMax = new Vector2(-24f, -8f);
                labelText.alignment = TextAlignmentOptions.BottomLeft;
                descriptionText = Text(root, "Description", description, m_Theme.captionSize, m_Theme.mutedText, m_Theme.BodyFont, TextAlignmentOptions.TopLeft);
                var descriptionRect = descriptionText.rectTransform;
                descriptionRect.anchorMin = new Vector2(0f, 0f);
                descriptionRect.anchorMax = new Vector2(1f, 1f);
                descriptionRect.offsetMin = new Vector2(textLeft, 8f);
                descriptionRect.offsetMax = new Vector2(-24f, -(height * 0.55f) - 2f);
            }
            else
            {
                labelRect.offsetMin = new Vector2(textLeft, 4f);
                labelRect.offsetMax = new Vector2(-24f, -4f);
                if (style == MenuButtonStyle.Segment || (icon == MenuIcon.None && style != MenuButtonStyle.Row))
                    labelText.alignment = TextAlignmentOptions.Center;
                if (style == MenuButtonStyle.Segment)
                    labelRect.offsetMin = new Vector2(8f, 4f);
            }
            if (style == MenuButtonStyle.Segment)
                labelText.fontSize = m_Theme.bodySize * m_TextScale;

            var button = root.gameObject.AddComponent<MenuButton>();
            button.Configure(m_Theme, style, background, outline, accent, glow, iconImage, labelText, descriptionText);
            button.Hint = description;
            if (onClick != null)
                button.onClick.AddListener(onClick);
            return button;
        }

        public MenuButton IconButton(Transform parent, MenuIcon icon, string hint, UnityAction onClick)
        {
            var root = Rect(hint + " Icon Button", parent);
            root.sizeDelta = new Vector2(78f, 78f);
            var background = Image(root, "Background", MenuIcons.RoundedRect, m_Theme.ButtonNormal, true);
            Stretch(background.rectTransform, 0f);
            var outline = Image(root, "Outline", MenuIcons.RoundedOutline, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0.2f), true);
            Stretch(outline.rectTransform, 0f);
            var iconImage = Image(root, "Icon", MenuIcons.Get(icon), m_Theme.antiqueGold);
            Place(iconImage.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f));
            var button = root.gameObject.AddComponent<MenuButton>();
            button.Configure(m_Theme, MenuButtonStyle.Icon, background, outline, null, null, iconImage, null, null);
            button.Hint = hint;
            if (onClick != null)
                button.onClick.AddListener(onClick);
            return button;
        }

        // ---------- Settings controls ----------

        /// <summary>Container row with a left label and a right-hand control area.</summary>
        public RectTransform SettingsRow(Transform parent, string label, out RectTransform controlArea, out TMP_Text labelText, float height = RowHeight)
        {
            var row = Rect(label + " Row", parent);
            AddLayout(row, height);
            labelText = Text(row, "Label", label, m_Theme.labelSize, m_Theme.ivory, m_Theme.BodyFont, TextAlignmentOptions.Left);
            labelText.fontStyle = FontStyles.Bold;
            labelText.characterSpacing = 1.5f;
            var labelRect = labelText.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0.42f, 1f);
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = Vector2.zero;

            controlArea = Rect("Control", row);
            controlArea.anchorMin = new Vector2(0.42f, 0f);
            controlArea.anchorMax = new Vector2(1f, 1f);
            controlArea.offsetMin = new Vector2(10f, 6f);
            controlArea.offsetMax = new Vector2(0f, -6f);
            return row;
        }

        public MenuSwitch Toggle(Transform parent, string label, string hint, Action<bool> onChanged)
        {
            var button = Button(parent, MenuButtonStyle.Row, label, null, MenuIcon.None, null);
            button.Hint = hint;
            button.SetFeedback(MenuSound.Toggle, MenuHaptic.Toggle);
            var root = (RectTransform)button.transform;

            var track = Image(root, "Switch Track", MenuIcons.RoundedRect, m_Theme.Track, true);
            Place(track.rectTransform, new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(76f, 40f));
            track.raycastTarget = false;
            var knob = Image(track.rectTransform, "Knob", MenuIcons.RoundedRect, m_Theme.ivory, true);
            Place(knob.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 32f));
            knob.raycastTarget = false;
            var state = Text(root, "State", "OFF", m_Theme.captionSize, m_Theme.mutedText, m_Theme.BodyFont, TextAlignmentOptions.Right);
            state.fontStyle = FontStyles.Bold;
            Place(state.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(80f, 40f));

            var toggle = root.gameObject.AddComponent<MenuSwitch>();
            toggle.Configure(button, track, knob.rectTransform, state);
            button.onClick.AddListener(() =>
            {
                toggle.SetValue(!toggle.Value);
                onChanged?.Invoke(toggle.Value);
            });
            return toggle;
        }

        public MenuSliderFeedback Slider(Transform parent, string label, float min, float max, float value, bool wholeNumbers, Func<float, string> format, Action<float> onChanged, string hint = null)
        {
            SettingsRow(parent, label, out var area, out _);
            var sliderRoot = Rect("Slider", area);
            sliderRoot.anchorMin = new Vector2(0f, 0f);
            sliderRoot.anchorMax = new Vector2(1f, 1f);
            sliderRoot.offsetMin = Vector2.zero;
            sliderRoot.offsetMax = new Vector2(-150f, 0f);

            // Generous invisible hit area so small controller movements still grab the slider.
            var hit = Image(sliderRoot, "Hit Area", null, new Color(0f, 0f, 0f, 0.001f));
            Stretch(hit.rectTransform, 0f);
            hit.raycastTarget = true;
            var outline = Image(sliderRoot, "Hover Outline", MenuIcons.RoundedOutline, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0.15f), true);
            Stretch(outline.rectTransform, -4f);

            var track = Image(sliderRoot, "Track", MenuIcons.RoundedRect, m_Theme.Track, true);
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.offsetMin = new Vector2(22f, -7f);
            track.rectTransform.offsetMax = new Vector2(-22f, 7f);
            track.pixelsPerUnitMultiplier = 3f;

            var fillArea = Rect("Fill Area", sliderRoot);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.offsetMin = new Vector2(22f, -7f);
            fillArea.offsetMax = new Vector2(-22f, 7f);
            var fill = Image(fillArea, "Fill", MenuIcons.RoundedRect, MenuTheme.WithAlpha(m_Theme.antiqueGold, 0.9f), true);
            fill.pixelsPerUnitMultiplier = 3f;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = Rect("Handle Area", sliderRoot);
            handleArea.anchorMin = new Vector2(0f, 0f);
            handleArea.anchorMax = new Vector2(1f, 1f);
            handleArea.offsetMin = new Vector2(22f, 0f);
            handleArea.offsetMax = new Vector2(-22f, 0f);
            var handle = Image(handleArea, "Handle", MenuIcons.RoundedRect, m_Theme.ivory, true);
            handle.rectTransform.sizeDelta = new Vector2(30f, 40f);

            var slider = sliderRoot.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.ColorTint;
            slider.targetGraphic = handle;
            var colors = slider.colors;
            colors.normalColor = m_Theme.ivory;
            colors.highlightedColor = Color.white;
            colors.pressedColor = m_Theme.antiqueGold;
            colors.disabledColor = MenuTheme.WithAlpha(m_Theme.mutedText, 0.4f);
            colors.fadeDuration = 0.08f;
            slider.colors = colors;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.SetValueWithoutNotify(value);
            var navigation = slider.navigation;
            navigation.mode = Navigation.Mode.None;
            slider.navigation = navigation;

            var valueLabel = Text(area, "Value", "", m_Theme.labelSize, m_Theme.antiqueGold, m_Theme.BodyFont, TextAlignmentOptions.Right);
            valueLabel.fontStyle = FontStyles.Bold;
            var valueRect = valueLabel.rectTransform;
            valueRect.anchorMin = new Vector2(1f, 0f);
            valueRect.anchorMax = new Vector2(1f, 1f);
            valueRect.pivot = new Vector2(1f, 0.5f);
            valueRect.sizeDelta = new Vector2(140f, 0f);
            valueRect.anchoredPosition = new Vector2(-6f, 0f);

            var feedback = sliderRoot.gameObject.AddComponent<MenuSliderFeedback>();
            feedback.Configure(slider, valueLabel, format, outline, wholeNumbers ? Mathf.Clamp(Mathf.RoundToInt(max - min), 1, 20) : 10);
            feedback.Hint = hint;
            if (onChanged != null)
                slider.onValueChanged.AddListener(v => onChanged(v));
            return feedback;
        }

        public MenuSegmented Segmented(Transform parent, string label, string[] options, Action<int> onChanged, string hint = null)
        {
            SettingsRow(parent, label, out var area, out _);
            var group = area.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = 8f;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = true;

            var buttons = new MenuButton[options.Length];
            for (var i = 0; i < options.Length; i++)
            {
                buttons[i] = Button(area, MenuButtonStyle.Segment, options[i], null, MenuIcon.None, null);
                buttons[i].Hint = hint;
                buttons[i].SetFeedback(MenuSound.Toggle, MenuHaptic.Toggle);
            }

            var segmented = area.gameObject.AddComponent<MenuSegmented>();
            segmented.Configure(buttons);
            if (onChanged != null)
                segmented.Changed += onChanged;
            return segmented;
        }

        // ---------- Content ----------

        public TMP_Text Paragraph(Transform parent, string text, float size, Color color, float height, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var paragraph = Text(parent, "Paragraph", text, size, color, m_Theme.BodyFont, alignment);
            AddLayout(paragraph.rectTransform, height);
            paragraph.textWrappingMode = TextWrappingModes.Normal;
            return paragraph;
        }

        /// <summary>Framed information panel with an icon, a heading and body text (used by How to Play, calibration, onboarding).</summary>
        public RectTransform InfoPanel(Transform parent, MenuIcon icon, string heading, string body, float height, out TMP_Text bodyText)
        {
            var panel = Rect(heading + " Info", parent);
            AddLayout(panel, height);
            var background = Image(panel, "Background", MenuIcons.RoundedRect, MenuTheme.WithAlpha(m_Theme.charcoal, 0.55f), true);
            Stretch(background.rectTransform, 0f);
            var left = 26f;
            if (icon != MenuIcon.None)
            {
                var iconImage = Image(panel, "Icon", MenuIcons.Get(icon), m_Theme.antiqueGold);
                iconImage.rectTransform.anchorMin = iconImage.rectTransform.anchorMax = new Vector2(0f, 1f);
                iconImage.rectTransform.sizeDelta = new Vector2(46f, 46f);
                iconImage.rectTransform.anchoredPosition = new Vector2(48f, -42f);
                left = 92f;
            }
            var title = Text(panel, "Heading", heading, m_Theme.labelSize, m_Theme.ivory, m_Theme.BodyFont, TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.offsetMin = new Vector2(left, -58f);
            title.rectTransform.offsetMax = new Vector2(-20f, -18f);
            bodyText = Text(panel, "Body", body, m_Theme.bodySize, Color.Lerp(m_Theme.ivory, m_Theme.mutedText, 0.35f), m_Theme.BodyFont, TextAlignmentOptions.TopLeft);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.rectTransform.anchorMin = Vector2.zero;
            bodyText.rectTransform.anchorMax = Vector2.one;
            bodyText.rectTransform.offsetMin = new Vector2(left, 14f);
            bodyText.rectTransform.offsetMax = new Vector2(-20f, -60f);
            return panel;
        }

        /// <summary>Gold line with a small diamond in the middle.</summary>
        public RectTransform Divider(Transform parent, float width)
        {
            var root = Rect("Divider", parent);
            root.sizeDelta = new Vector2(width, 14f);
            var left = Image(root, "Line Left", null, m_Theme.Divider);
            Place(left.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-width * 0.25f - 10f, 0f), new Vector2(width * 0.5f - 20f, 2f));
            var right = Image(root, "Line Right", null, m_Theme.Divider);
            Place(right.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(width * 0.25f + 10f, 0f), new Vector2(width * 0.5f - 20f, 2f));
            var diamond = Image(root, "Diamond", MenuIcons.Diamond, m_Theme.antiqueGold);
            Place(diamond.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13f, 13f));
            return root;
        }

        public RectTransform Spacer(Transform parent, float height)
        {
            var spacer = Rect("Spacer", parent);
            AddLayout(spacer, height);
            return spacer;
        }

        /// <summary>Row of equal-width buttons (e.g. CALIBRATE | RESET | CANCEL).</summary>
        public RectTransform ButtonRow(Transform parent, float height, float spacing = 12f)
        {
            var row = Rect("Button Row", parent);
            AddLayout(row, height);
            var group = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = true;
            return row;
        }

        /// <summary>Grid for tiles (settings categories, How to Play entries).</summary>
        public RectTransform Grid(Transform parent, Vector2 cellSize, int columns, float height, float spacing = 14f)
        {
            var grid = Rect("Grid", parent);
            AddLayout(grid, height);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = cellSize;
            layout.spacing = new Vector2(spacing, spacing);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = columns;
            layout.childAlignment = TextAnchor.UpperCenter;
            return grid;
        }

        // ---------- Primitives ----------

        public static RectTransform Rect(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            gameObject.layer = parent != null ? parent.gameObject.layer : gameObject.layer;
            return rect;
        }

        public Image Image(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
        {
            var rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sliced && sprite != null)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f;
            }
            return image;
        }

        public TMP_Text Text(Transform parent, string name, string text, float size, Color color, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            var rect = Rect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
                label.font = font;
            label.text = text;
            label.fontSize = size * m_TextScale;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            // Shrink rather than clip when Large Text or a long translation does not fit.
            label.enableAutoSizing = true;
            label.fontSizeMax = size * m_TextScale;
            label.fontSizeMin = size * 0.7f;
            return label;
        }

        public static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static LayoutElement AddLayout(RectTransform rect, float height)
        {
            var element = rect.gameObject.GetComponent<LayoutElement>();
            if (element == null)
                element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            return element;
        }

        static void SetLayer(GameObject gameObject, string layerName)
        {
            var layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0)
                gameObject.layer = layer;
        }
    }

    /// <summary>Remembers the content column of a page built by <see cref="MenuBuilder"/>.</summary>
    [AddComponentMenu("")]
    public sealed class MenuPageColumn : MonoBehaviour
    {
        public RectTransform column;
    }
}
