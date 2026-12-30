using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using GamepadTesterOffline.Core;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Creative WinUI 3 Fluent 2 Credits dialog featuring the animated &lt;FCGRE/&gt; hero badge
    /// and all third-party 3D model / library attributions.
    /// </summary>
    public sealed class CreditsForm : Form
    {
        private readonly Timer _animTimer;
        private float _shimmerPhase;
        private Rectangle _closeRect;
        private bool _closeHover;
        private bool _dragging;
        private Point _dragStart;

        private readonly string[,] _credits = new string[,]
        {
            { "cr.ds_model", "Chizuko V (CC BY 4.0)" },
            { "cr.xb_model", "Rusfort (CC BY 4.0)" },
            { "cr.ref_src",  "KevzPeter / Online-Controller-Tester" },
            { "cr.engine",   "Three.js (MIT) · WebView2" }
        };

        public CreditsForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Size = new Size(468, 360);
            BackColor = Theme.BgCard;

            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer, true);

            _animTimer = new Timer { Interval = 30 };
            _animTimer.Tick += delegate
            {
                _shimmerPhase += 0.045f;
                if (_shimmerPhase > (float)(Math.PI * 2.0))
                    _shimmerPhase -= (float)(Math.PI * 2.0);
                Invalidate(new Rectangle(18, 22, Width - 36, 128));
            };
            _animTimer.Start();

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };

            UpdateRegion();
        }

        private void UpdateRegion()
        {
            using (var path = Theme.CreateRoundedRect(new Rectangle(0, 0, Width, Height), 14))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                if (_closeRect.Contains(e.Location))
                {
                    Close();
                    return;
                }
                if (e.Y < 56)
                {
                    _dragging = true;
                    _dragStart = e.Location;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hov = _closeRect.Contains(e.Location);
            if (hov != _closeHover)
            {
                _closeHover = hov;
                Cursor = hov ? Cursors.Hand : Cursors.Default;
                Invalidate(_closeRect);
            }
            if (_dragging)
            {
                Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            bool light = Theme.IsLightTheme;
            bool fa = Theme.IsPersian;

            // Frosted WinUI 3 Fluent card background
            Color bgTop = light ? Color.FromArgb(248, 251, 255) : Color.FromArgb(26, 33, 49);
            Color bgBot = light ? Color.FromArgb(228, 237, 250) : Color.FromArgb(14, 18, 28);
            using (var bgBrush = new LinearGradientBrush(ClientRectangle, bgTop, bgBot, LinearGradientMode.Vertical))
                g.FillRectangle(bgBrush, ClientRectangle);

            // Subtle ambient radial glow behind <FCGRE/>
            using (var glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse(Width / 2 - 170, -30, 340, 175);
                using (var pgb = new PathGradientBrush(glowPath))
                {
                    pgb.CenterColor = Color.FromArgb(light ? 38 : 65, Theme.AccentBlue);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, Theme.AccentBlue) };
                    g.FillPath(pgb, glowPath);
                }
            }

            // Outer glowing accent border
            using (var borderPath = Theme.CreateRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 14))
            using (var bp = new Pen(Color.FromArgb(light ? 110 : 125, Theme.AccentBlue), 1.4f))
                g.DrawPath(bp, borderPath);

            // Close button (top-right)
            _closeRect = new Rectangle(Width - 40, 12, 28, 28);
            using (var cp = Theme.CreateRoundedRect(_closeRect, 7))
            {
                g.FillPath(Theme.CachedBrush(_closeHover ? Color.FromArgb(220, 38, 38) : Color.FromArgb(light ? 22 : 30, 128, 148, 180)), cp);
                g.DrawPath(Theme.CachedPen(Color.FromArgb(55, Theme.AccentBlue), 1f), cp);
            }
            using (var xPen = new Pen(_closeHover ? Color.White : Theme.TextSecondary, 1.8f))
            {
                g.DrawLine(xPen, _closeRect.X + 9, _closeRect.Y + 9, _closeRect.Right - 9, _closeRect.Bottom - 9);
                g.DrawLine(xPen, _closeRect.Right - 9, _closeRect.Y + 9, _closeRect.X + 9, _closeRect.Bottom - 9);
            }

            // Hero tag pill
            string tagTxt = fa ? "طراحی و توسعه" : "DESIGN & DEVELOPMENT";
            Font tagFont = Theme.CachedUiFont(fa ? 8.6f : 7.6f, FontStyle.Bold);
            Rectangle tagRect = new Rectangle(0, 26, Width, 20);
            TextRenderer.DrawText(g, tagTxt, tagFont, tagRect, Theme.AccentBlue,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            // Exact match to the previous sleek CSS < F C G R E / > spaced wordmark with soft neon glow
            string hero = "< F C G R E / >";
            using (var heroFont = new Font("Segoe UI", 27f, FontStyle.Bold))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var heroPath = new GraphicsPath())
            {
                RectangleF heroRect = new RectangleF(0, 48, Width, 56);
                heroPath.AddString(hero, heroFont.FontFamily, (int)heroFont.Style, g.DpiY * heroFont.Size / 72f, heroRect, sf);

                float shift = (float)Math.Sin(_shimmerPhase) * 85f;
                RectangleF gradRect = new RectangleF(Width * 0.14f + shift, 48, Width * 0.72f, 56);

                // Soft multi-pass radial-like outer glow mimicking CSS filter: drop-shadow(0 0 14px rgba(96,205,255,0.35))
                if (!light)
                {
                    using (var outerHalo = new Pen(Color.FromArgb(20, 96, 205, 255), 11f) { LineJoin = LineJoin.Round })
                        g.DrawPath(outerHalo, heroPath);
                    using (var innerHalo = new Pen(Color.FromArgb(34, 96, 205, 255), 5f) { LineJoin = LineJoin.Round })
                        g.DrawPath(innerHalo, heroPath);
                }

                using (var textBrush = new LinearGradientBrush(gradRect, Color.FromArgb(96, 205, 255), Color.FromArgb(52, 211, 153), LinearGradientMode.Horizontal))
                {
                    textBrush.WrapMode = WrapMode.TileFlipXY;
                    var cb = new ColorBlend(4);
                    cb.Positions = new[] { 0f, 0.35f, 0.65f, 1f };
                    cb.Colors = new[]
                    {
                        light ? Color.FromArgb(0, 95, 184) : Color.FromArgb(96, 205, 255),
                        light ? Color.FromArgb(109, 40, 217) : Color.FromArgb(167, 139, 250),
                        light ? Color.FromArgb(2, 132, 199) : Color.FromArgb(56, 189, 248),
                        light ? Color.FromArgb(5, 150, 105) : Color.FromArgb(52, 211, 153)
                    };
                    textBrush.InterpolationColors = cb;
                    g.FillPath(textBrush, heroPath);
                }
            }

            // Subtitle under hero
            string subTxt = fa ? "سازنده و توسعه‌دهنده اصلی" : "Creator & Lead Developer";
            Font subFont = Theme.CachedUiFont(9.0f, FontStyle.Bold);
            TextRenderer.DrawText(g, subTxt, subFont, new Rectangle(0, 106, Width, 24), light ? Color.FromArgb(82, 96, 116) : Color.FromArgb(169, 180, 200),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            // Divider line
            using (var divPen = new Pen(Color.FromArgb(light ? 35 : 38, Theme.TextPrimary), 1f))
                g.DrawLine(divPen, 28, 144, Width - 28, 144);

            // Transferred attributions list
            int y = 160;
            const int rowH = 38;
            const int gap = 7;
            Font roleFont = Theme.CachedUiFont(8.8f, FontStyle.Bold);
            Font valFont = Theme.CachedLatinFont(8.6f, FontStyle.Bold);

            for (int i = 0; i < _credits.GetLength(0); i++)
            {
                Rectangle row = new Rectangle(24, y, Width - 48, rowH);
                using (var rp = Theme.CreateRoundedRect(row, 8))
                {
                    g.FillPath(Theme.CachedBrush(light ? Color.FromArgb(165, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255)), rp);
                    g.DrawPath(Theme.CachedPen(Color.FromArgb(light ? 28 : 26, Theme.TextPrimary), 1f), rp);
                }

                string roleTxt = GetRoleLabel(_credits[i, 0], fa);
                string valTxt = _credits[i, 1];

                Rectangle roleRect = fa
                    ? new Rectangle(row.X + row.Width - 172, row.Y, 160, row.Height)
                    : new Rectangle(row.X + 12, row.Y, 160, row.Height);
                Rectangle valRect = fa
                    ? new Rectangle(row.X + 12, row.Y, row.Width - 188, row.Height)
                    : new Rectangle(row.X + 174, row.Y, row.Width - 186, row.Height);

                TextFormatFlags rFlags = (fa ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left)
                    | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                TextFormatFlags vFlags = (fa ? TextFormatFlags.Left : TextFormatFlags.Right)
                    | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

                TextRenderer.DrawText(g, roleTxt, roleFont, roleRect, Theme.TextSecondary, rFlags);
                TextRenderer.DrawText(g, valTxt, valFont, valRect, Theme.TextPrimary, vFlags);

                y += rowH + gap;
            }
        }

        private static string GetRoleLabel(string key, bool fa)
        {
            switch (key)
            {
                case "cr.ds_model": return fa ? "مدل سه‌بعدی DualSense" : "DualSense 3D Model";
                case "cr.xb_model": return fa ? "مدل سه‌بعدی Xbox Elite" : "Xbox Elite 3D Model";
                case "cr.ref_src": return fa ? "منبع و مرجع سه‌بعدی" : "3D Reference & Assets";
                case "cr.engine": return fa ? "موتور رندر گرافیکی" : "Rendering Engine";
                default: return key;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animTimer != null)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
