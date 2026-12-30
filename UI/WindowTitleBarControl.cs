using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;
using GamepadTesterOffline.Core;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Custom theme-integrated window titlebar for Win7..Win11 with RTL mirroring,
    /// double-click maximize, drag-to-move, and pass-through corner resize hit-testing.
    /// </summary>
    public sealed class WindowTitleBarControl : UserControl, IThemeableView, ILocalizableView
    {
        private int _hoverBtn = -1; // 0=Min, 1=Max/Restore, 2=Close, 3=Help
        private int _downBtn = -1;
        private Rectangle _helpRect;

        public event EventHandler ShortcutHelpRequested;

        public WindowTitleBarControl()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Top;
            Height = 32;
            BackColor = Theme.BgWindow;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
        }

        public void ApplyTheme()
        {
            BackColor = Theme.BgWindow;
            Invalidate();
        }

        public void ApplyLocalization()
        {
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) // WM_NCHITTEST: pass top/corner border grip through to owner Form
            {
                Form f = FindForm();
                if (f != null && f.WindowState != FormWindowState.Maximized)
                {
                    long lp = m.LParam.ToInt64();
                    int sx = (short)(lp & 0xFFFF);
                    int sy = (short)((lp >> 16) & 0xFFFF);
                    Point pt = PointToClient(new Point(sx, sy));
                    if (pt.Y < 4 || pt.X < 4 || pt.X >= Width - 4)
                    {
                        m.Result = (IntPtr)(-1); // HTTRANSPARENT
                        return;
                    }
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = HitCaptionButton(Width, Height, e.Location);
            if (hit == -1 && _helpRect.Width > 0 && _helpRect.Contains(e.Location))
                hit = 3;
            if (hit != _hoverBtn)
            {
                _hoverBtn = hit;
                Cursor = (hit == 3) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverBtn != -1 || _downBtn != -1)
            {
                _hoverBtn = -1;
                _downBtn = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            int hit = HitCaptionButton(Width, Height, e.Location);
            if (hit == -1 && _helpRect.Width > 0 && _helpRect.Contains(e.Location))
                hit = 3;
            if (hit >= 0)
            {
                _downBtn = hit;
                Invalidate();
                return;
            }
            if (e.Clicks == 2)
            {
                ToggleMaximize();
                return;
            }
            Form owner = FindForm();
            if (owner != null)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(owner.Handle, 0x00A1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN HTCAPTION
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int down = _downBtn;
            _downBtn = -1;
            if (down >= 0)
            {
                Invalidate();
                int hit = HitCaptionButton(Width, Height, e.Location);
                if (hit == -1 && _helpRect.Width > 0 && _helpRect.Contains(e.Location))
                    hit = 3;
                Form owner = FindForm();
                if (hit == down)
                {
                    if (hit == 3)
                    {
                        if (ShortcutHelpRequested != null) ShortcutHelpRequested(this, EventArgs.Empty);
                    }
                    else if (owner != null)
                    {
                        if (hit == 0) owner.WindowState = FormWindowState.Minimized;
                        else if (hit == 1) ToggleMaximize();
                        else if (hit == 2) owner.Close();
                    }
                }
            }
        }

        private void ToggleMaximize()
        {
            Form owner = FindForm();
            if (owner == null) return;
            owner.WindowState = (owner.WindowState == FormWindowState.Maximized)
                ? FormWindowState.Normal
                : FormWindowState.Maximized;
        }

        private static int HitCaptionButton(int w, int h, Point p)
        {
            const int btnW = 38;
            if (p.Y < 0 || p.Y >= h) return -1;
            if (Theme.IsPersian)
            {
                if (p.X < 0 || p.X >= btnW * 3) return -1;
                return Math.Min(2, Math.Max(0, 2 - (p.X / btnW)));
            }
            int startX = w - btnW * 3;
            if (p.X < startX || p.X >= w) return -1;
            return Math.Min(2, Math.Max(0, (p.X - startX) / btnW));
        }

        private static void DrawMiniLogoIcon(Graphics g, int x, int y)
        {
            GamepadIconRenderer.DrawAppLogoGamepad(g, new RectangleF(x, y, 24f, 16f));
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);
            Graphics g = pe.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = Width;
            int h = Height;
            if (w <= 4 || h <= 4) return;

            using (var bg = new LinearGradientBrush(ClientRectangle, Theme.TitleBarTop, Theme.TitleBarBot, LinearGradientMode.Vertical))
                g.FillRectangle(bg, ClientRectangle);

            using (var line = new LinearGradientBrush(
                new Rectangle(0, h - 1, w, 1),
                Color.FromArgb(Theme.IsLightTheme ? 120 : 90, Theme.AccentBlue),
                Color.FromArgb(Theme.IsLightTheme ? 90 : 60, Theme.AccentIndigo),
                LinearGradientMode.Horizontal))
            {
                g.FillRectangle(line, 0, h - 1, w, 1);
            }

            bool rtl = Theme.IsPersian;
            const int btnW = 38;
            int btnsTotal = btnW * 3;
            Form owner = FindForm();
            bool isMax = (owner != null && owner.WindowState == FormWindowState.Maximized);

            for (int idx = 0; idx < 3; idx++)
            {
                int bx = rtl ? (2 - idx) * btnW : (w - (3 - idx) * btnW);
                Rectangle brRect = new Rectangle(bx, 0, btnW, h - 1);
                bool hovered = (_hoverBtn == idx);
                bool pressed = (_downBtn == idx);
                if (hovered || pressed)
                {
                    Color hoverFill = Theme.IsLightTheme ? Color.FromArgb(208, 220, 238) : Color.FromArgb(30, 40, 62);
                    Color pressFill = Theme.IsLightTheme ? Color.FromArgb(186, 202, 226) : Color.FromArgb(44, 58, 88);
                    Color fill = (idx == 2)
                        ? (pressed ? Color.FromArgb(165, 32, 44) : Color.FromArgb(204, 46, 58))
                        : (pressed ? pressFill : hoverFill);
                    g.FillRectangle(Theme.CachedBrush(fill), brRect);
                }

                Color iconCol = (idx == 2 && (hovered || pressed)) ? Color.White
                    : hovered ? Theme.TextPrimary
                    : Theme.TextSecondary;
                int cx = bx + btnW / 2;
                int cy = (h - 1) / 2;
                Pen pen = Theme.CachedPen(iconCol, 1.3f);
                if (idx == 0)
                {
                    g.DrawLine(pen, cx - 5, cy + 2, cx + 5, cy + 2);
                }
                else if (idx == 1)
                {
                    if (isMax)
                    {
                        g.DrawRectangle(pen, cx - 3, cy - 5, 7, 7);
                        Color underCol = hovered
                            ? (Theme.IsLightTheme ? Color.FromArgb(208, 220, 238) : Color.FromArgb(30, 40, 62))
                            : Theme.TitleBarTop;
                        g.FillRectangle(Theme.CachedBrush(underCol), cx - 5, cy - 3, 7, 7);
                        g.DrawRectangle(pen, cx - 5, cy - 3, 7, 7);
                    }
                    else
                    {
                        g.DrawRectangle(pen, cx - 4, cy - 4, 8, 8);
                    }
                }
                else
                {
                    g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4);
                    g.DrawLine(pen, cx + 4, cy - 4, cx - 4, cy + 4);
                }
            }

            string cap = LocalizationStrings.Get("win.caption");
            Font fTitle = Theme.CachedUiFont(8.8f);
            Font fVer = Theme.CachedUiFont(7.8f, FontStyle.Bold);
            string verTag = Theme.GetThemeName();
            int tagW = TextRenderer.MeasureText(verTag, fVer, new Size(220, 20), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + 14;
            int helpW = 20;
            Color tagBg = Theme.IsLightTheme ? Color.FromArgb(228, 238, 250) : Theme.BgCardAlt;
            bool helpHot = (_hoverBtn == 3);
            _helpRect = Rectangle.Empty;

            if (rtl)
            {
                int iconX = w - 34;
                DrawMiniLogoIcon(g, iconX, (h - 16) / 2);
                int helpX = btnsTotal + 8;
                int tagX = helpX + helpW + 6;
                if (w - tagX - tagW > 200)
                {
                    _helpRect = new Rectangle(helpX, (h - 19) / 2, helpW, 18);
                    using (var hp = Theme.CreateRoundedRect(_helpRect, 4))
                    {
                        g.FillPath(Theme.CachedBrush(helpHot ? Theme.AccentIndigo : tagBg), hp);
                        g.DrawPath(Theme.CachedPen(helpHot ? Theme.AccentBlue : Color.FromArgb(90, Theme.AccentBlue), 1f), hp);
                    }
                    TextRenderer.DrawText(g, "?", fVer, _helpRect, helpHot ? Color.White : Theme.AccentBlue, helpHot ? Theme.AccentIndigo : tagBg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                    Rectangle tagRect = new Rectangle(tagX, (h - 19) / 2, tagW, 18);
                    using (var tagPath = Theme.CreateRoundedRect(tagRect, 4))
                    {
                        g.FillPath(Theme.CachedBrush(tagBg), tagPath);
                        g.DrawPath(Theme.CachedPen(Color.FromArgb(90, Theme.AccentBlue), 1f), tagPath);
                    }
                    TextRenderer.DrawText(g, verTag, fVer, tagRect, Theme.AccentBlue, tagBg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.RightToLeft);
                }
                int tLeft = (w - tagX - tagW > 200) ? (tagX + tagW + 10) : (btnsTotal + 10);
                int tW = Math.Max(40, iconX - 8 - tLeft);
                TextRenderer.DrawText(g, cap, fTitle, new Rectangle(tLeft, 0, tW, h - 1), Theme.TextSecondary,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.RightToLeft);
            }
            else
            {
                int iconX = 10;
                DrawMiniLogoIcon(g, iconX, (h - 16) / 2);
                int helpX = w - btnsTotal - helpW - 10;
                int tagX = helpX - tagW - 6;
                if (tagX > iconX + 200)
                {
                    _helpRect = new Rectangle(helpX, (h - 19) / 2, helpW, 18);
                    using (var hp = Theme.CreateRoundedRect(_helpRect, 4))
                    {
                        g.FillPath(Theme.CachedBrush(helpHot ? Theme.AccentIndigo : tagBg), hp);
                        g.DrawPath(Theme.CachedPen(helpHot ? Theme.AccentBlue : Color.FromArgb(90, Theme.AccentBlue), 1f), hp);
                    }
                    TextRenderer.DrawText(g, "?", fVer, _helpRect, helpHot ? Color.White : Theme.AccentBlue, helpHot ? Theme.AccentIndigo : tagBg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                    Rectangle tagRect = new Rectangle(tagX, (h - 19) / 2, tagW, 18);
                    using (var tagPath = Theme.CreateRoundedRect(tagRect, 4))
                    {
                        g.FillPath(Theme.CachedBrush(tagBg), tagPath);
                        g.DrawPath(Theme.CachedPen(Color.FromArgb(90, Theme.AccentBlue), 1f), tagPath);
                    }
                    TextRenderer.DrawText(g, verTag, fVer, tagRect, Theme.AccentBlue, tagBg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                }
                int maxTitleW = Math.Max(40, (tagX > iconX + 200 ? tagX - 8 : w - btnsTotal - 8) - (iconX + 30));
                TextRenderer.DrawText(g, cap, fTitle, new Rectangle(iconX + 30, 0, maxTitleW, h - 1), Theme.TextSecondary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
