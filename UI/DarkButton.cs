using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamepadTesterOffline.UI
{
    public sealed class DarkButton : Control
    {
        private bool _hovered;
        private bool _pressed;

        public Color BaseBackColor { get; set; }
        public bool IsActiveTab { get; set; }
        public Color? IndicatorDotColor { get; set; }

        public DarkButton()
        {
            BaseBackColor = Theme.BgControl;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw
                   | ControlStyles.SupportsTransparentBackColor
                   | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, false);
            BackColor = Theme.BgCard;
            Cursor = Cursors.Hand;
            Size = new Size(90, 28);
        }

        public void PerformClick()
        {
            if (Enabled && Visible)
                OnClick(EventArgs.Empty);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            bool wasPressed = _pressed;
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
            if (wasPressed && Enabled && mevent.Button == MouseButtons.Left && ClientRectangle.Contains(mevent.Location))
            {
                OnClick(EventArgs.Empty);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                e.Handled = true;
                PerformClick();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // All pixels (backdrop + rounded chrome) are painted deterministically in OnPaint.
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (Width <= 4 || Height <= 4) return;
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Theme.PaintChildBackdrop(this, g);

            bool isAccent = (BaseBackColor.ToArgb() != Theme.BgControl.ToArgb()) && (BaseBackColor == Theme.AccentIndigo || BaseBackColor.R > 80 || BaseBackColor.G > 80 || BaseBackColor.B > 110);
            bool light = Theme.IsLightTheme;
            Color topCol, botCol;
            if (!Enabled)
            {
                topCol = light ? Color.FromArgb(232, 237, 245) : Color.FromArgb(20, 24, 34);
                botCol = light ? Color.FromArgb(221, 228, 238) : Color.FromArgb(15, 19, 27);
            }
            else if (_pressed)
            {
                topCol = isAccent ? ControlPaint.Dark(BaseBackColor, 0.14f) : ControlPaint.Dark(Theme.BgControl, 0.12f);
                botCol = isAccent ? ControlPaint.Light(BaseBackColor, 0.04f) : Theme.BgControl;
            }
            else if (_hovered)
            {
                topCol = isAccent ? ControlPaint.Light(BaseBackColor, 0.20f)
                    : (light ? Color.FromArgb(254, 255, 255) : ControlPaint.Light(Theme.BgControl, 0.18f));
                botCol = isAccent ? ControlPaint.Dark(BaseBackColor, 0.06f)
                    : (light ? Color.FromArgb(229, 237, 248) : ControlPaint.Dark(Theme.BgControl, 0.04f));
            }
            else if (IsActiveTab)
            {
                topCol = ControlPaint.Light(BaseBackColor, 0.16f);
                botCol = ControlPaint.Dark(BaseBackColor, 0.10f);
            }
            else
            {
                topCol = isAccent ? ControlPaint.Light(BaseBackColor, 0.14f)
                    : (light ? Color.FromArgb(245, 248, 253) : ControlPaint.Light(Theme.BgControl, 0.06f));
                botCol = isAccent ? ControlPaint.Dark(BaseBackColor, 0.14f)
                    : (light ? Color.FromArgb(221, 229, 241) : ControlPaint.Dark(Theme.BgControl, 0.12f));
            }

            Color fg = !Enabled
                ? (light ? Color.FromArgb(88, 102, 124) : Theme.TextMuted)
                : ((isAccent || IsActiveTab) ? Color.White : Theme.TextPrimary);
            Color border = !Enabled
                ? (light ? Color.FromArgb(164, 178, 198) : Theme.Border)
                : IsActiveTab ? Theme.AccentBlue
                : (_hovered || Focused) ? Theme.AccentBlue
                : isAccent ? Color.FromArgb(170, Theme.AccentBlue)
                : (light ? Theme.Border : Color.FromArgb(58, 72, 102));

            float rad = Math.Max(4.0f, Math.Min(5.5f, Height * 0.22f));
            RectangleF r = new RectangleF(0.5f, 0.5f, Math.Max(4f, Width - 2f), Math.Max(4f, Height - 2f));
            using (var path = Theme.CreateRoundedRectF(r, rad))
            {
                using (var br = new LinearGradientBrush(ClientRectangle, topCol, botCol, LinearGradientMode.Vertical))
                {
                    br.WrapMode = WrapMode.TileFlipXY;
                    g.FillPath(br, path);
                }

                if (Enabled && Width > 14)
                {
                    GraphicsState saved = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    int sheenAlpha = IsActiveTab ? 62 : (_hovered ? 36 : (isAccent ? 32 : (light ? 220 : 18)));
                    g.DrawLine(Theme.CachedPen(Color.FromArgb(sheenAlpha, 255, 255, 255), 1f), 2f, 1.5f, Width - 3f, 1.5f);
                    g.Restore(saved);
                }

                g.DrawPath(Theme.CachedPen(border, IsActiveTab || ((_hovered || Focused) && Enabled) ? 1.25f : 1f), path);

                if (Enabled && !isAccent && !IsActiveTab && !_pressed && Width > 14)
                {
                    Color lip = light ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(64, 0, 0, 0);
                    g.DrawLine(Theme.CachedPen(lip, 1f), r.X + rad, r.Bottom, r.Right - rad, r.Bottom);
                }
            }

            if (Focused && Enabled && Width > 12 && Height > 12)
            {
                RectangleF focusRect = new RectangleF(2.5f, 2.5f, Math.Max(4f, Width - 6f), Math.Max(4f, Height - 6f));
                using (var fp = Theme.CreateRoundedRectF(focusRect, Math.Max(2f, rad - 1.5f)))
                using (var focusPen = new Pen(Color.FromArgb(155, Color.White), 1f) { DashStyle = DashStyle.Dot })
                {
                    g.DrawPath(focusPen, fp);
                }
            }

            Rectangle txtRect = _pressed && Enabled
                ? new Rectangle(ClientRectangle.X, ClientRectangle.Y + 1, ClientRectangle.Width, ClientRectangle.Height)
                : ClientRectangle;

            if (IndicatorDotColor.HasValue && Width > 36)
            {
                bool rtl = (RightToLeft == RightToLeft.Yes);
                int dotD = 9;
                int dx = rtl ? (txtRect.Right - 17) : (txtRect.X + 8);
                int dy = txtRect.Y + (txtRect.Height - dotD) / 2;
                Color dotC = Enabled ? IndicatorDotColor.Value : Theme.TextMuted;
                g.FillEllipse(Theme.CachedBrush(dotC), dx, dy, dotD, dotD);
                g.DrawEllipse(Theme.CachedPen(Color.FromArgb(Enabled ? 190 : 90, Color.White), 1f), dx, dy, dotD, dotD);
                txtRect = rtl
                    ? new Rectangle(txtRect.X, txtRect.Y, Math.Max(12, txtRect.Width - 18), txtRect.Height)
                    : new Rectangle(txtRect.X + 14, txtRect.Y, Math.Max(12, txtRect.Width - 14), txtRect.Height);
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (RightToLeft == RightToLeft.Yes)
                flags |= TextFormatFlags.RightToLeft;

            TextRenderer.DrawText(g, Text, Font, txtRect, fg, flags);
        }
    }
}
