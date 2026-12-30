using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamepadTesterOffline.UI
{
    public static partial class Theme
    {
        // Dynamic Theme Palette (Dark Tinted Themes 0..3 + Workshop Light Slate Theme 4)
        public static Color BgWindow = Color.FromArgb(11, 14, 20);
        public static Color BgCard = Color.FromArgb(18, 23, 33);
        public static Color BgCardAlt = Color.FromArgb(22, 28, 41);
        public static Color BgControl = Color.FromArgb(29, 37, 54);
        public static Color Border = Color.FromArgb(44, 55, 78);
        public static Color BorderGlow = Color.FromArgb(56, 189, 248);

        public static Color HudTop = Color.FromArgb(22, 28, 42);
        public static Color HudBot = Color.FromArgb(13, 17, 26);
        public static Color TopBarTop = Color.FromArgb(20, 26, 40);
        public static Color TopBarBot = Color.FromArgb(13, 16, 24);
        public static Color TabStripTop = Color.FromArgb(12, 16, 25);
        public static Color TabStripBot = Color.FromArgb(16, 21, 33);
        public static Color TitleBarTop = Color.FromArgb(15, 20, 32);
        public static Color TitleBarBot = Color.FromArgb(10, 14, 23);
        public static Color RadarWell = Color.FromArgb(18, 21, 28);
        public static Color WaveBg = Color.FromArgb(12, 15, 22);
        public static bool IsLightTheme = false;

        public static Color TextPrimary = Color.FromArgb(248, 250, 252);
        public static Color TextSecondary = Color.FromArgb(148, 163, 184);
        public static Color TextMuted = Color.FromArgb(100, 116, 139);

        public static Color AccentBlue = Color.FromArgb(56, 189, 248);    // Electric Sky Cyan
        public static Color AccentIndigo = Color.FromArgb(37, 99, 235);   // PlayStation Cobalt
        public static readonly Color Green = Color.FromArgb(16, 185, 129);         // Mint Emerald
        public static readonly Color Amber = Color.FromArgb(245, 158, 11);         // Warm Amber
        public static readonly Color Red = Color.FromArgb(244, 63, 94);            // Coral Rose
        public static readonly Color Purple = Color.FromArgb(129, 140, 248);       // Soft Periwinkle
        public static readonly Color Pink = Color.FromArgb(244, 114, 182);         // Soft Magenta

        public static bool IsPersian
        {
            get { return GamepadTesterOffline.Core.LocalizationStrings.IsPersian; }
            set { GamepadTesterOffline.Core.LocalizationStrings.IsPersian = value; }
        }
        public static int ColorThemeIndex = 3;
        public static float DpiScale = 1.0f;

        private static readonly object _gdiCacheLock = new object();
        private static readonly Dictionary<string, Font> _fontCache = new Dictionary<string, Font>();
        private static readonly Dictionary<int, SolidBrush> _brushCache = new Dictionary<int, SolidBrush>();
        private static readonly Dictionary<ulong, Pen> _penCache = new Dictionary<ulong, Pen>();

        public static void InitializeDpi()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float s = g.DpiX / 96.0f;
                    if (s >= 1.0f && s <= 2.5f) DpiScale = s;
                }
            }
            catch { }
        }

        public static int ScalePx(int px)
        {
            return (int)Math.Round(px * DpiScale);
        }

        public static SolidBrush CachedBrush(Color c)
        {
            int argb = c.ToArgb();
            lock (_gdiCacheLock)
            {
                SolidBrush br;
                if (!_brushCache.TryGetValue(argb, out br))
                {
                    br = new SolidBrush(c);
                    _brushCache[argb] = br;
                }
                return br;
            }
        }

        public static Pen CachedPen(Color c, float width = 1f)
        {
            uint argb = (uint)c.ToArgb();
            uint wBits = (uint)Math.Round(width * 10f);
            ulong key = (((ulong)wBits) << 32) | argb;
            lock (_gdiCacheLock)
            {
                Pen p;
                if (!_penCache.TryGetValue(key, out p))
                {
                    p = new Pen(c, width);
                    _penCache[key] = p;
                }
                return p;
            }
        }

        public static void DrawClearTypeText(
            Graphics g,
            string text,
            Font font,
            Rectangle bounds,
            Color foreColor,
            Color backColor,
            TextFormatFlags extraFlags = TextFormatFlags.Default)
        {
            TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | extraFlags;
            if (IsPersian)
                flags |= TextFormatFlags.RightToLeft;

            TextRenderer.DrawText(g, text, font, bounds, foreColor, backColor, flags);
        }

        public static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static GraphicsPath CreateRoundedRectF(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Max(2f, radius * 2f);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void DrawSleekButtonChrome(Graphics g, Rectangle rect, string text, Font font, bool hovered)
        {
            if (rect.Width < 8 || rect.Height < 8) return;
            int rad = Math.Max(4, Math.Min(6, rect.Height / 4));
            Color topCol = IsLightTheme
                ? (hovered ? Color.FromArgb(249, 249, 249) : Color.FromArgb(255, 255, 255))
                : (hovered ? ControlPaint.Light(BgControl, 0.14f) : ControlPaint.Light(BgControl, 0.05f));
            Color botCol = IsLightTheme
                ? (hovered ? Color.FromArgb(243, 243, 243) : Color.FromArgb(249, 249, 249))
                : (hovered ? BgControl : ControlPaint.Dark(BgControl, 0.04f));
            Color borderCol = hovered ? Color.FromArgb(180, AccentBlue) : Border;

            using (var path = CreateRoundedRect(rect, rad))
            {
                using (var br = new LinearGradientBrush(rect, topCol, botCol, LinearGradientMode.Vertical))
                    g.FillPath(br, path);

                if (rect.Width > 14)
                {
                    Pen gloss = CachedPen(Color.FromArgb(IsLightTheme ? 220 : (hovered ? 38 : 22), 255, 255, 255), 1f);
                    g.DrawLine(gloss, rect.X + rad, rect.Y + 1, rect.Right - rad, rect.Y + 1);
                }

                g.DrawPath(CachedPen(borderCol, 1f), path);

                // WinUI 3 directional bottom elevation lip
                if (rect.Width > 12)
                {
                    Color lip = IsLightTheme ? Color.FromArgb(32, 0, 0, 0) : Color.FromArgb(72, 0, 0, 0);
                    g.DrawLine(CachedPen(lip, 1f), rect.X + rad, rect.Bottom, rect.Right - rad, rect.Bottom);
                }
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (IsPersian) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(g, text, font, rect, TextPrimary, flags);
        }

        public static void DrawHudPanelChrome(Graphics g, int w, int h, bool topGlowStrip = false)
        {
            if (w <= 4 || h <= 4) return;
            int rad = 8;

            Rectangle bounds = new Rectangle(0, 0, w - 1, h - 1);
            using (var path = CreateRoundedRect(bounds, rad))
            {
                using (var bg = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                    HudTop, HudBot, LinearGradientMode.Vertical))
                {
                    bg.WrapMode = WrapMode.TileFlipXY;
                    g.FillPath(bg, path);
                }

                // WinUI 3 subtle directional top specular edge
                if (w > 20)
                {
                    Pen gloss = CachedPen(Color.FromArgb(IsLightTheme ? 210 : 18, 255, 255, 255), 1f);
                    g.DrawLine(gloss, rad + 1, 1, w - rad - 2, 1);
                }

                if (topGlowStrip && w > 24)
                {
                    int sw = Math.Min(w - 32, Math.Max(36, (int)(w * 0.18)));
                    int sx = (w - sw) / 2;
                    g.FillRectangle(CachedBrush(AccentBlue), sx, 0, sw, 2);
                }

                g.DrawPath(CachedPen(Border, 1f), path);
            }
        }

        public static string T(string en, string fa)
        {
            return IsPersian ? fa : en;
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(
                a.A + (int)((b.A - a.A) * t),
                a.R + (int)((b.R - a.R) * t),
                a.G + (int)((b.G - a.G) * t),
                a.B + (int)((b.B - a.B) * t));
        }

        public static void PaintChildBackdrop(Control ctrl, Graphics g)
        {
            if (ctrl == null || ctrl.IsDisposed || ctrl.Width <= 0 || ctrl.Height <= 0 || g == null) return;
            int w = ctrl.Width;
            int h = ctrl.Height;
            Rectangle rect = new Rectangle(0, 0, w, h);

            int yOff = 0;
            Control p = ctrl;
            while (p != null && p.Parent != null)
            {
                yOff += p.Top;
                p = p.Parent;
                var custom = p as ICustomChildBackdrop;
                if (custom != null)
                {
                    Rectangle cardRect;
                    Color ct, cb;
                    if (custom.TryGetChildBackdropBounds(ctrl, out cardRect, out ct, out cb) && cardRect.Height > 0)
                    {
                        float denom = Math.Max(1f, cardRect.Height);
                        float relY = (ctrl.Top - cardRect.Top);
                        Color cTop = LerpColor(ct, cb, relY / denom);
                        Color cBot = LerpColor(ct, cb, (relY + h) / denom);
                        using (var br = new LinearGradientBrush(rect, cTop, cBot, LinearGradientMode.Vertical))
                        {
                            br.WrapMode = WrapMode.TileFlipXY;
                            g.FillRectangle(br, rect);
                        }
                        return;
                    }
                }
                var gb = p as IGradientBackdrop;
                if (gb != null && gb.HasGradientBackdrop)
                {
                    float denom = Math.Max(1f, p.Height);
                    Color cTop = LerpColor(gb.BackdropTop, gb.BackdropBottom, yOff / denom);
                    Color cBot = LerpColor(gb.BackdropTop, gb.BackdropBottom, (yOff + h) / denom);
                    using (var br = new LinearGradientBrush(rect, cTop, cBot, LinearGradientMode.Vertical))
                    {
                        br.WrapMode = WrapMode.TileFlipXY;
                        g.FillRectangle(br, rect);
                    }
                    return;
                }
                if (p is UserControl)
                {
                    float denom = Math.Max(1f, p.Height);
                    Color cTop = LerpColor(HudTop, HudBot, yOff / denom);
                    Color cBot = LerpColor(HudTop, HudBot, (yOff + h) / denom);
                    using (var br = new LinearGradientBrush(rect, cTop, cBot, LinearGradientMode.Vertical))
                    {
                        br.WrapMode = WrapMode.TileFlipXY;
                        g.FillRectangle(br, rect);
                    }
                    return;
                }
                if (p.BackColor != Color.Transparent)
                {
                    g.FillRectangle(CachedBrush(p.BackColor), rect);
                    return;
                }
            }
            g.FillRectangle(CachedBrush(BgCard), rect);
        }

        public static void Shutdown()
        {
            lock (_gdiCacheLock)
            {
                foreach (var kv in _fontCache)
                {
                    try { kv.Value.Dispose(); } catch { }
                }
                _fontCache.Clear();
                foreach (var kv in _brushCache)
                {
                    try { kv.Value.Dispose(); } catch { }
                }
                _brushCache.Clear();
                foreach (var kv in _penCache)
                {
                    try { kv.Value.Dispose(); } catch { }
                }
                _penCache.Clear();
            }

            ShutdownFonts();
        }
    }

    public interface IGradientBackdrop
    {
        bool HasGradientBackdrop { get; }
        Color BackdropTop { get; }
        Color BackdropBottom { get; }
    }

    public interface ICustomChildBackdrop
    {
        bool TryGetChildBackdropBounds(Control child, out Rectangle cardBounds, out Color topColor, out Color botColor);
    }
}
