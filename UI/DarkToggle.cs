using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamepadTesterOffline.UI
{
    public sealed class DarkToggle : Control
    {
        private bool _checked = true;
        private bool _hovered;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null)
                        CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public DarkToggle()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw
                   | ControlStyles.Selectable
                   | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            BackColor = Color.Transparent;
            ForeColor = Theme.TextPrimary;
            Cursor = Cursors.Hand;
            Size = new Size(160, 26);
        }

        public void FitWidth()
        {
            Size measured = TextRenderer.MeasureText(Text ?? "", Font, new Size(400, Height),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            Width = Math.Max(70, measured.Width + 56);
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
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                e.Handled = true;
                Checked = !Checked;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Theme.PaintChildBackdrop(this, g);

            const int pillW = 38;
            const int pillH = 19;
            bool rtl = (RightToLeft == RightToLeft.Yes);
            int px = rtl ? (Width - pillW - 2) : 2;
            int py = (Height - pillH) / 2;
            Rectangle pill = new Rectangle(px, py, pillW, pillH);

            Color pillFill = _checked ? Theme.AccentIndigo : (Theme.IsLightTheme ? Color.FromArgb(245, 245, 245) : Color.FromArgb(38, 38, 42));
            Color pillBorder = _checked ? Theme.AccentBlue : (_hovered || Focused ? Theme.TextPrimary : (Theme.IsLightTheme ? Color.FromArgb(138, 138, 144) : Color.FromArgb(156, 158, 166)));

            using (var pPath = Theme.CreateRoundedRect(pill, pillH / 2))
            {
                if (_checked)
                {
                    g.FillPath(Theme.CachedBrush(Theme.IsLightTheme ? Theme.AccentIndigo : Theme.AccentBlue), pPath);
                }
                else
                {
                    g.FillPath(Theme.CachedBrush(pillFill), pPath);
                }
                g.DrawPath(Theme.CachedPen(pillBorder, (_hovered || Focused) ? 1.25f : 1f), pPath);
            }

            // WinUI 3 ToggleSwitch sliding knob (dark thumb on bright accent in dark theme, white thumb on accent in light theme)
            int knobD = (_hovered && Enabled) ? 13 : 11;
            int kx = _checked ? (pill.Right - knobD - 4) : (pill.X + 4);
            int ky = pill.Y + (pillH - knobD) / 2;
            Color knobColor = _checked
                ? (Theme.IsLightTheme ? Color.White : Color.FromArgb(20, 20, 24))
                : (Theme.IsLightTheme ? Color.FromArgb(90, 94, 102) : Color.FromArgb(212, 214, 220));
            g.FillEllipse(Theme.CachedBrush(knobColor), kx, ky, knobD, knobD);

            // Text label
            Rectangle txtRect = rtl
                ? new Rectangle(2, 0, Math.Max(10, px - 8), Height)
                : new Rectangle(px + pillW + 8, 0, Math.Max(10, Width - (px + pillW + 10)), Height);

            Theme.DrawClearTypeText(g, Text ?? "", Font, txtRect,
                Enabled ? ForeColor : Theme.TextMuted,
                BackColor != Color.Transparent ? BackColor : Color.Transparent,
                (rtl ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);
        }
    }
}
