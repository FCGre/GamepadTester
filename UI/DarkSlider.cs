using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamepadTesterOffline.UI
{
    public sealed class DarkSlider : Control
    {
        private int _min = 0;
        private int _max = 255;
        private int _value = 0;
        private bool _dragging = false;
        private bool _hovered = false;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _min; }
            set { _min = value; if (_value < _min) Value = _min; Invalidate(); }
        }

        public int Maximum
        {
            get { return _max; }
            set { _max = Math.Max(_min + 1, value); if (_value > _max) Value = _max; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_min, Math.Min(_max, value));
                if (clamped != _value)
                {
                    _value = clamped;
                    Invalidate();
                    if (ValueChanged != null)
                        ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        public Color AccentColor { get; set; }

        public DarkSlider()
        {
            AccentColor = Theme.AccentBlue;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw
                   | ControlStyles.SupportsTransparentBackColor, true);
            Height = 20;
            Cursor = Cursors.Hand;
            BackColor = Theme.BgCard;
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Focus();
                _dragging = true;
                Capture = true;
                UpdateFromX(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled)
            {
                int step = Math.Max(1, (_max - _min) / 25);
                if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
                {
                    Value -= step;
                    e.Handled = true;
                    return;
                }
                if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
                {
                    Value += step;
                    e.Handled = true;
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging && Enabled)
            {
                UpdateFromX(e.X);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        private void UpdateFromX(int mouseX)
        {
            int pad = 8;
            int trackW = Math.Max(10, Width - pad * 2);
            float ratio = (mouseX - pad) / (float)trackW;
            ratio = Math.Max(0f, Math.Min(1f, ratio));
            Value = _min + (int)Math.Round(ratio * (_max - _min));
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.PaintChildBackdrop(this, g);

            int pad = 9;
            float trackW = Math.Max(10f, Width - pad * 2f);
            float cy = Height * 0.5f;
            float trackH = 6f;
            float ratio = (_value - _min) / (float)Math.Max(1, _max - _min);
            float thumbX = pad + ratio * trackW;

            FillPill(g, Theme.CachedBrush(Theme.IsLightTheme ? Color.FromArgb(204, 214, 229) : Color.FromArgb(18, 24, 36)), pad, cy - trackH * 0.5f, trackW, trackH);
            DrawPillOutline(g, Theme.CachedPen(Focused && Enabled ? Theme.AccentBlue : Theme.Border, Focused ? 1.3f : 1f), pad, cy - trackH * 0.5f, trackW, trackH);

            Color activeColor = Enabled ? AccentColor : Theme.TextMuted;
            if (ratio > 0.005f)
            {
                float fillW = Math.Max(6f, ratio * trackW);
                using (var fg = new LinearGradientBrush(new RectangleF(pad, cy - trackH * 0.5f, fillW, trackH),
                    ControlPaint.Light(activeColor, 0.15f), activeColor, LinearGradientMode.Horizontal))
                {
                    FillPill(g, fg, pad, cy - trackH * 0.5f, fillW, trackH);
                }
            }

            float thumbR = (_dragging || _hovered || Focused) && Enabled ? 6.5f : 5.5f;
            if ((_dragging || _hovered || Focused) && Enabled)
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb(65, activeColor)), thumbX - thumbR - 3f, cy - thumbR - 3f, (thumbR + 3f) * 2f, (thumbR + 3f) * 2f);
            g.FillEllipse(Theme.CachedBrush(Enabled ? Color.White : Theme.TextMuted), thumbX - thumbR, cy - thumbR, thumbR * 2f, thumbR * 2f);
            g.FillEllipse(Theme.CachedBrush(activeColor), thumbX - 2.3f, cy - 2.3f, 4.6f, 4.6f);
            g.DrawEllipse(Theme.CachedPen(activeColor, 1.5f), thumbX - thumbR, cy - thumbR, thumbR * 2f, thumbR * 2f);

            if (_dragging && Enabled && Width > 64)
            {
                string valTxt = _value.ToString();
                Font fv = Theme.CachedMonoFont(7.2f, FontStyle.Bold);
                int pillW = Math.Max(24, TextRenderer.MeasureText(valTxt, fv).Width + 8);
                int pillH = Math.Min(Height - 2, 14);
                bool placeRight = ratio < 0.55f;
                int px = placeRight
                    ? Math.Min(Width - pillW - 2, (int)(thumbX + thumbR + 5))
                    : Math.Max(2, (int)(thumbX - thumbR - pillW - 5));
                Rectangle pillR = new Rectangle(px, Math.Max(1, (Height - pillH) / 2), pillW, pillH);
                using (var pp = Theme.CreateRoundedRect(pillR, 4))
                {
                    g.FillPath(Theme.CachedBrush(Theme.IsLightTheme ? Color.FromArgb(230, 238, 248) : Color.FromArgb(28, 36, 54)), pp);
                    g.DrawPath(Theme.CachedPen(activeColor, 1f), pp);
                }
                TextRenderer.DrawText(g, valTxt, fv, pillR, Theme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }

        private static void DrawPillOutline(Graphics g, Pen pen, float x, float y, float w, float h)
        {
            float r = h * 0.5f;
            using (var p = new GraphicsPath())
            {
                float d = r * 2f;
                if (w < d) w = d;
                p.AddArc(x, y, d, d, 90, 180);
                p.AddArc(x + w - d, y, d, d, 270, 180);
                p.CloseFigure();
                g.DrawPath(pen, p);
            }
        }

        private static void FillPill(Graphics g, Brush b, float x, float y, float w, float h)
        {
            float r = h * 0.5f;
            using (var p = new GraphicsPath())
            {
                float d = r * 2f;
                if (w < d) w = d;
                p.AddArc(x, y, d, d, 90, 180);
                p.AddArc(x + w - d, y, d, d, 270, 180);
                p.CloseFigure();
                g.FillPath(b, p);
            }
        }
    }
}
