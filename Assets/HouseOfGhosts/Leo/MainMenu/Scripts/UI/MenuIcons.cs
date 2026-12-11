using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    public enum MenuIcon
    {
        None,
        Door,
        Gear,
        Question,
        Quill,
        Exit,
        Back,
        Check,
        Speaker,
        Person,
        Eye,
        Restart,
        Home,
        Warning,
        Move,
        Turn,
        Hand,
        Pause,
        Lock,
        Play,
        Recenter,
        Flashlight,
        Belt,
        Wrist,
        Ghost,
    }

    /// <summary>
    /// Small white line icons drawn once in code (no texture files, no third-party icon licence).
    /// Every icon is a 64x64 alpha mask built from anti-aliased lines, rings and discs; tint it with Image.color.
    /// </summary>
    public static class MenuIcons
    {
        const int k_Size = 64;
        const float k_Stroke = 3.4f;

        static readonly Dictionary<MenuIcon, Sprite> s_Cache = new Dictionary<MenuIcon, Sprite>();

        public static Sprite Get(MenuIcon icon)
        {
            if (icon == MenuIcon.None)
                return null;
            if (s_Cache.TryGetValue(icon, out var sprite) && sprite != null)
                return sprite;

            var painter = new Painter(k_Size);
            Draw(icon, painter);
            sprite = painter.ToSprite("Menu Icon " + icon);
            s_Cache[icon] = sprite;
            return sprite;
        }

        static Sprite s_RoundedRect;
        static Sprite s_RoundedOutline;
        static Sprite s_Glow;
        static Sprite s_Diamond;

        /// <summary>White 9-sliced rounded rectangle (radius about 10 canvas units) for panels and buttons.</summary>
        public static Sprite RoundedRect => s_RoundedRect != null ? s_RoundedRect : s_RoundedRect = CreateRoundedRect(false);

        /// <summary>White 9-sliced rounded outline, used for focus rings and the primary button frame.</summary>
        public static Sprite RoundedOutline => s_RoundedOutline != null ? s_RoundedOutline : s_RoundedOutline = CreateRoundedRect(true);

        /// <summary>Soft radial glow for subtle decorative light behind the title and the primary action.</summary>
        public static Sprite Glow
        {
            get
            {
                if (s_Glow != null)
                    return s_Glow;
                var painter = new Painter(k_Size);
                painter.RadialGlow(32, 32, 31);
                s_Glow = painter.ToSprite("Menu Glow");
                return s_Glow;
            }
        }

        /// <summary>Small filled diamond used as a divider ornament.</summary>
        public static Sprite Diamond
        {
            get
            {
                if (s_Diamond != null)
                    return s_Diamond;
                var painter = new Painter(k_Size);
                painter.FilledDiamond(32, 32, 26);
                s_Diamond = painter.ToSprite("Menu Diamond");
                return s_Diamond;
            }
        }

        static Sprite CreateRoundedRect(bool outline)
        {
            const int k_RectSize = 48;
            const float k_Radius = 14f;
            var painter = new Painter(k_RectSize);
            painter.RoundedRect(k_RectSize, k_Radius, outline ? 2.6f : 0f);
            var border = new Vector4(18, 18, 18, 18);
            return painter.ToSprite(outline ? "Menu Rounded Outline" : "Menu Rounded Rect", border);
        }

        static void Draw(MenuIcon icon, Painter p)
        {
            var s = k_Stroke;
            switch (icon)
            {
                case MenuIcon.Door:
                    p.Line(18, 6, 18, 52, s); p.Line(46, 6, 46, 52, s); p.Arc(32, 52, 14, 0f, 180f, s);
                    p.Line(10, 6, 54, 6, s); p.Disc(39, 30, 2.6f);
                    break;
                case MenuIcon.Gear:
                    p.Ring(32, 32, 15, s); p.Ring(32, 32, 6, s);
                    for (var i = 0; i < 8; i++)
                    {
                        var a = i * Mathf.PI / 4f;
                        p.Line(32 + Mathf.Cos(a) * 16, 32 + Mathf.Sin(a) * 16, 32 + Mathf.Cos(a) * 24, 32 + Mathf.Sin(a) * 24, s * 1.6f);
                    }
                    break;
                case MenuIcon.Question:
                    p.Arc(32, 42, 11, -40f, 200f, s); p.Line(32 + 11 * Mathf.Cos(-40f * Mathf.Deg2Rad), 42 + 11 * Mathf.Sin(-40f * Mathf.Deg2Rad), 32, 24, s);
                    p.Line(32, 24, 32, 19, s); p.Disc(32, 10, 2.8f);
                    break;
                case MenuIcon.Quill:
                    p.Line(14, 8, 48, 54, s); p.Arc(40, 34, 18, 60f, 140f, s); p.Line(48, 54, 52, 40, s); p.Line(10, 8, 30, 8, s);
                    break;
                case MenuIcon.Exit:
                    p.Line(12, 8, 12, 56, s); p.Line(12, 56, 36, 56, s); p.Line(12, 8, 36, 8, s); p.Line(36, 56, 36, 44, s); p.Line(36, 8, 36, 20, s);
                    p.Line(24, 32, 56, 32, s); p.Line(56, 32, 46, 42, s); p.Line(56, 32, 46, 22, s);
                    break;
                case MenuIcon.Back:
                    p.Line(14, 32, 50, 32, s); p.Line(14, 32, 28, 46, s); p.Line(14, 32, 28, 18, s);
                    break;
                case MenuIcon.Check:
                    p.Line(12, 32, 26, 18, s * 1.2f); p.Line(26, 18, 52, 46, s * 1.2f);
                    break;
                case MenuIcon.Speaker:
                    p.Line(10, 24, 10, 40, s); p.Line(10, 40, 20, 40, s); p.Line(10, 24, 20, 24, s); p.Line(20, 40, 32, 52, s); p.Line(20, 24, 32, 12, s); p.Line(32, 12, 32, 52, s);
                    p.Arc(34, 32, 10, -50f, 50f, s); p.Arc(34, 32, 18, -50f, 50f, s);
                    break;
                case MenuIcon.Person:
                    p.Ring(32, 44, 9, s); p.Arc(32, 8, 20, 20f, 160f, s);
                    break;
                case MenuIcon.Eye:
                    p.Arc(32, 12, 26, 40f, 140f, s); p.Arc(32, 52, 26, 220f, 320f, s); p.Ring(32, 32, 7, s); p.Disc(32, 32, 2.8f);
                    break;
                case MenuIcon.Restart:
                    p.Arc(32, 32, 18, 60f, 360f, s); p.Line(41, 47.6f, 50, 50, s); p.Line(41, 47.6f, 43, 38, s);
                    break;
                case MenuIcon.Home:
                    p.Line(8, 30, 32, 52, s); p.Line(32, 52, 56, 30, s); p.Line(16, 36, 16, 8, s); p.Line(48, 36, 48, 8, s); p.Line(16, 8, 48, 8, s); p.Line(28, 8, 28, 22, s); p.Line(36, 8, 36, 22, s); p.Line(28, 22, 36, 22, s);
                    break;
                case MenuIcon.Warning:
                    p.Line(32, 54, 8, 10, s); p.Line(8, 10, 56, 10, s); p.Line(56, 10, 32, 54, s); p.Line(32, 40, 32, 24, s); p.Disc(32, 17, 2.6f);
                    break;
                case MenuIcon.Move:
                    p.Line(32, 8, 32, 56, s); p.Line(8, 32, 56, 32, s);
                    p.Line(32, 56, 25, 49, s); p.Line(32, 56, 39, 49, s); p.Line(32, 8, 25, 15, s); p.Line(32, 8, 39, 15, s);
                    p.Line(8, 32, 15, 39, s); p.Line(8, 32, 15, 25, s); p.Line(56, 32, 49, 39, s); p.Line(56, 32, 49, 25, s);
                    break;
                case MenuIcon.Turn:
                    p.Arc(32, 26, 18, 0f, 200f, s); p.Line(50, 26, 56, 34, s); p.Line(50, 26, 42, 32, s); p.Ring(32, 26, 3, s);
                    break;
                case MenuIcon.Hand:
                    p.Line(20, 10, 20, 36, s); p.Line(44, 10, 44, 30, s); p.Arc(32, 10, 12, 180f, 360f, s);
                    p.Line(26, 30, 26, 52, s); p.Line(32, 30, 32, 56, s); p.Line(38, 30, 38, 52, s); p.Line(44, 30, 52, 40, s); p.Line(20, 36, 26, 30, s);
                    break;
                case MenuIcon.Pause:
                    p.Line(24, 14, 24, 50, s * 1.6f); p.Line(40, 14, 40, 50, s * 1.6f);
                    break;
                case MenuIcon.Lock:
                    p.Line(16, 8, 48, 8, s); p.Line(16, 8, 16, 32, s); p.Line(48, 8, 48, 32, s); p.Line(16, 32, 48, 32, s);
                    p.Arc(32, 32, 10, 0f, 180f, s); p.Line(22, 32, 22, 34, s); p.Line(42, 32, 42, 34, s); p.Disc(32, 20, 3f);
                    break;
                case MenuIcon.Play:
                    p.Line(20, 10, 20, 54, s); p.Line(20, 54, 50, 32, s); p.Line(50, 32, 20, 10, s);
                    break;
                case MenuIcon.Recenter:
                    p.Ring(32, 32, 16, s); p.Disc(32, 32, 4f); p.Line(32, 4, 32, 14, s); p.Line(32, 50, 32, 60, s); p.Line(4, 32, 14, 32, s); p.Line(50, 32, 60, 32, s);
                    break;
                case MenuIcon.Flashlight:
                    p.Line(10, 26, 34, 26, s); p.Line(10, 38, 34, 38, s); p.Line(10, 26, 10, 38, s); p.Line(34, 26, 44, 18, s); p.Line(34, 38, 44, 46, s); p.Line(44, 18, 44, 46, s);
                    p.Line(48, 32, 58, 32, s); p.Line(48, 20, 56, 14, s); p.Line(48, 44, 56, 50, s);
                    break;
                case MenuIcon.Belt:
                    p.Line(6, 30, 58, 30, s); p.Line(6, 40, 58, 40, s); p.Line(26, 24, 38, 24, s); p.Line(26, 46, 38, 46, s); p.Line(26, 24, 26, 46, s); p.Line(38, 24, 38, 46, s);
                    break;
                case MenuIcon.Wrist:
                    p.Line(14, 18, 50, 18, s); p.Line(14, 46, 50, 46, s); p.Line(14, 18, 14, 46, s); p.Line(50, 18, 50, 46, s); p.Line(22, 28, 42, 28, s); p.Line(22, 36, 36, 36, s);
                    p.Line(24, 46, 24, 58, s); p.Line(40, 46, 40, 58, s); p.Line(24, 18, 24, 6, s); p.Line(40, 18, 40, 6, s);
                    break;
                case MenuIcon.Ghost:
                    p.Arc(32, 34, 16, 0f, 180f, s); p.Line(16, 34, 16, 10, s); p.Line(48, 34, 48, 10, s);
                    p.Line(16, 10, 24, 16, s); p.Line(24, 16, 32, 10, s); p.Line(32, 10, 40, 16, s); p.Line(40, 16, 48, 10, s);
                    p.Disc(26, 36, 2.8f); p.Disc(38, 36, 2.8f);
                    break;
            }
        }

        /// <summary>Tiny anti-aliased rasteriser; coordinates are pixels with the origin at the bottom left.</summary>
        sealed class Painter
        {
            readonly int m_Size;
            readonly float[] m_Alpha;

            public Painter(int size)
            {
                m_Size = size;
                m_Alpha = new float[size * size];
            }

            public void Line(float x0, float y0, float x1, float y1, float width)
            {
                var a = new Vector2(x0, y0);
                var b = new Vector2(x1, y1);
                var half = width * 0.5f;
                Plot(Mathf.Min(x0, x1) - width, Mathf.Min(y0, y1) - width, Mathf.Max(x0, x1) + width, Mathf.Max(y0, y1) + width,
                    p => half - DistanceToSegment(p, a, b));
            }

            public void Ring(float cx, float cy, float radius, float width)
            {
                var c = new Vector2(cx, cy);
                var half = width * 0.5f;
                Plot(cx - radius - width, cy - radius - width, cx + radius + width, cy + radius + width,
                    p => half - Mathf.Abs(Vector2.Distance(p, c) - radius));
            }

            public void Disc(float cx, float cy, float radius)
            {
                var c = new Vector2(cx, cy);
                Plot(cx - radius - 2, cy - radius - 2, cx + radius + 2, cy + radius + 2, p => radius - Vector2.Distance(p, c));
            }

            /// <summary>Arc from startDegrees to endDegrees, counter-clockwise, 0 = +X.</summary>
            public void Arc(float cx, float cy, float radius, float startDegrees, float endDegrees, float width)
            {
                const int k_Segments = 24;
                var previous = Vector2.zero;
                for (var i = 0; i <= k_Segments; i++)
                {
                    var angle = Mathf.Lerp(startDegrees, endDegrees, i / (float)k_Segments) * Mathf.Deg2Rad;
                    var point = new Vector2(cx + Mathf.Cos(angle) * radius, cy + Mathf.Sin(angle) * radius);
                    if (i > 0)
                        Line(previous.x, previous.y, point.x, point.y, width);
                    previous = point;
                }
            }

            void Plot(float minX, float minY, float maxX, float maxY, System.Func<Vector2, float> signedDistance)
            {
                var x0 = Mathf.Clamp(Mathf.FloorToInt(minX), 0, m_Size - 1);
                var x1 = Mathf.Clamp(Mathf.CeilToInt(maxX), 0, m_Size - 1);
                var y0 = Mathf.Clamp(Mathf.FloorToInt(minY), 0, m_Size - 1);
                var y1 = Mathf.Clamp(Mathf.CeilToInt(maxY), 0, m_Size - 1);
                for (var y = y0; y <= y1; y++)
                {
                    for (var x = x0; x <= x1; x++)
                    {
                        var coverage = Mathf.Clamp01(signedDistance(new Vector2(x + 0.5f, y + 0.5f)) + 0.5f);
                        var index = y * m_Size + x;
                        if (coverage > m_Alpha[index])
                            m_Alpha[index] = coverage;
                    }
                }
            }

            public void RoundedRect(int size, float radius, float outlineWidth)
            {
                var half = size * 0.5f;
                Plot(0, 0, size, size, p =>
                {
                    var q = new Vector2(Mathf.Abs(p.x - half) - (half - radius - 1f), Mathf.Abs(p.y - half) - (half - radius - 1f));
                    var outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
                    return outlineWidth > 0f ? outlineWidth * 0.5f - Mathf.Abs(outside + outlineWidth * 0.5f) : -outside;
                });
            }

            public void RadialGlow(float cx, float cy, float radius)
            {
                var c = new Vector2(cx, cy);
                for (var y = 0; y < m_Size; y++)
                {
                    for (var x = 0; x < m_Size; x++)
                    {
                        var t = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c) / radius);
                        m_Alpha[y * m_Size + x] = t * t * (3f - 2f * t) * t;
                    }
                }
            }

            public void FilledDiamond(float cx, float cy, float radius)
            {
                Plot(cx - radius - 2, cy - radius - 2, cx + radius + 2, cy + radius + 2,
                    p => (radius - (Mathf.Abs(p.x - cx) + Mathf.Abs(p.y - cy))) * 0.7071f);
            }

            static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
            {
                var ab = b - a;
                var lengthSquared = ab.sqrMagnitude;
                var t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSquared) : 0f;
                return Vector2.Distance(p, a + ab * t);
            }

            public Sprite ToSprite(string name) => ToSprite(name, Vector4.zero);

            public Sprite ToSprite(string name, Vector4 border)
            {
                var texture = new Texture2D(m_Size, m_Size, TextureFormat.RGBA32, true)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[m_Alpha.Length];
                for (var i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(m_Alpha[i] * 255f));
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                var sprite = Sprite.Create(texture, new Rect(0, 0, m_Size, m_Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
                sprite.name = name;
                sprite.hideFlags = HideFlags.DontSave;
                return sprite;
            }
        }
    }
}
