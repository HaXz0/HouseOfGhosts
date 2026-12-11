using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Shared look of the main menu, the pause menu and every reusable menu control.
    /// One asset lives in Resources/HouseOfGhostsMenu/MenuTheme; when it is missing the built-in defaults are used,
    /// so the menu still works (with the default TextMeshPro font).
    /// </summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Menu/Menu Theme", fileName = "MenuTheme")]
    public sealed class MenuTheme : ScriptableObject
    {
        public const string ResourcePath = "HouseOfGhostsMenu/MenuTheme";

        [Header("Palette")]
        public Color midnight = Hex(0x121619);
        public Color charcoal = Hex(0x292D2C);
        public Color weatheredWood = Hex(0x615548);
        public Color antiqueGold = Hex(0xC5A675);
        public Color ivory = Hex(0xE8DFCD);
        public Color mutedText = Hex(0x99958B);
        public Color danger = Hex(0xB0624F);
        [Range(0f, 1f)] public float panelOpacity = 0.94f;

        [Header("Fonts")]
        [Tooltip("Display font for the game title and page headings (dynamic TextMeshPro asset is created from it at runtime).")]
        public Font displayFontSource;
        [Tooltip("Optional pre-made TextMeshPro asset for the display font. Used instead of Display Font Source when set.")]
        public TMP_FontAsset displayFont;
        [Tooltip("Very readable font for buttons, values and instructions (dynamic TextMeshPro asset is created from it at runtime).")]
        public Font bodyFontSource;
        [Tooltip("Optional bold/semibold file used when body text is bold.")]
        public Font bodyBoldFontSource;
        [Tooltip("Optional pre-made TextMeshPro asset for body text. Used instead of Body Font Source when set.")]
        public TMP_FontAsset bodyFont;

        [Header("Type sizes (canvas units; the main menu canvas uses about 2.2 mm per unit)")]
        public float titleSize = 74f;
        public float overlineSize = 26f;
        public float headingSize = 46f;
        public float primaryLabelSize = 36f;
        public float labelSize = 29f;
        public float bodySize = 25f;
        public float captionSize = 21f;

        [Header("Motion (seconds, unscaled time)")]
        public float hoverFadeTime = 0.08f;
        public float pageFadeTime = 0.16f;
        public float dialogFadeTime = 0.14f;
        public float titleRevealTime = 1.1f;
        [Tooltip("Pressed buttons shrink to this scale for a moment.")]
        public float pressedScale = 0.97f;
        public float hoverScale = 1.015f;

        TMP_FontAsset m_RuntimeDisplayFont;
        TMP_FontAsset m_RuntimeBodyFont;
        static MenuTheme s_Default;

        public Color Panel => WithAlpha(midnight, panelOpacity);
        public Color ButtonNormal => Color.Lerp(midnight, charcoal, 0.75f);
        public Color ButtonHover => Color.Lerp(charcoal, weatheredWood, 0.45f);
        public Color ButtonPressed => Color.Lerp(charcoal, weatheredWood, 0.8f);
        public Color ButtonSelected => Color.Lerp(charcoal, weatheredWood, 0.65f);
        public Color ButtonDisabled => WithAlpha(charcoal, 0.45f);
        public Color TextDisabled => WithAlpha(mutedText, 0.55f);
        public Color Divider => WithAlpha(antiqueGold, 0.55f);
        public Color Track => Color.Lerp(midnight, charcoal, 0.4f);

        /// <summary>The project theme, or a default theme when no asset exists.</summary>
        public static MenuTheme Current
        {
            get
            {
                if (s_Default != null)
                    return s_Default;

                s_Default = Resources.Load<MenuTheme>(ResourcePath);
                if (s_Default == null)
                {
                    s_Default = CreateInstance<MenuTheme>();
                    s_Default.name = "Default Menu Theme (runtime)";
                    s_Default.hideFlags = HideFlags.DontSave;
                }
                return s_Default;
            }
        }

        public TMP_FontAsset DisplayFont
        {
            get
            {
                if (displayFont != null)
                    return displayFont;
                if (m_RuntimeDisplayFont == null && displayFontSource != null)
                    m_RuntimeDisplayFont = CreateDynamic(displayFontSource);
                return m_RuntimeDisplayFont != null ? m_RuntimeDisplayFont : BodyFont;
            }
        }

        public TMP_FontAsset BodyFont
        {
            get
            {
                if (bodyFont != null)
                    return bodyFont;
                if (m_RuntimeBodyFont == null && bodyFontSource != null)
                {
                    m_RuntimeBodyFont = CreateDynamic(bodyFontSource);
                    if (m_RuntimeBodyFont != null && bodyBoldFontSource != null)
                    {
                        // Real semibold glyphs for <b> / FontStyles.Bold instead of synthetic emboldening.
                        var bold = CreateDynamic(bodyBoldFontSource);
                        var weights = m_RuntimeBodyFont.fontWeightTable;
                        if (bold != null && weights != null && weights.Length > 7)
                            weights[7].regularTypeface = bold;
                    }
                }
                return m_RuntimeBodyFont != null ? m_RuntimeBodyFont : TMP_Settings.defaultFontAsset;
            }
        }

        static TMP_FontAsset CreateDynamic(Font source)
        {
            var asset = TMP_FontAsset.CreateFontAsset(source);
            if (asset == null)
            {
                Debug.LogWarning($"MenuTheme: could not create a TextMeshPro font from '{source.name}'. Is 'Include Font Data' enabled on the font?");
                return null;
            }
            asset.name = source.name + " (Dynamic SDF)";
            asset.hideFlags = HideFlags.DontSave;
            if (asset.material != null)
                asset.material.hideFlags = HideFlags.DontSave;
            if (asset.atlasTextures != null)
                foreach (var atlas in asset.atlasTextures)
                    if (atlas != null)
                        atlas.hideFlags = HideFlags.DontSave;
            // Pre-fill the atlas once so text does not hitch the first time a page opens.
            asset.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789&'.,:;-!?()%/°·… ", out _);
            return asset;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
