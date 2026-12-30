using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamepadTesterOffline.UI
{
    public sealed class AlertBannerControl : Control, IThemeableView, ILocalizableView
    {
        private string _message = "";
        private bool _isError;
        private Rectangle _closeRect;
        private bool _closeHover;
        private Timer _autoHideTimer;

        public string CurrentMessage { get { return _message; } }
        public bool IsErrorBanner { get { return _isError; } }

        public AlertBannerControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            Height = Theme.ScalePx(30);
            Visible = false;
            BackColor = Theme.BgWindow;
            Cursor = Cursors.Default;
        }

        public void ShowAlert(string message, bool isError, int autoHideMs = 0)
        {
            if (string.IsNullOrEmpty(message))
            {
                Dismiss();
                return;
            }
            _message = message;
            _isError = isError;
            Visible = true;
            if (_autoHideTimer == null)
            {
                _autoHideTimer = new Timer();
                _autoHideTimer.Tick += delegate
                {
                    _autoHideTimer.Stop();
                    Dismiss();
                };
            }
            _autoHideTimer.Stop();
            if (autoHideMs > 0)
            {
                _autoHideTimer.Interval = autoHideMs;
                _autoHideTimer.Start();
            }
            Invalidate();
        }

        public void Dismiss()
        {
            if (_autoHideTimer != null) _autoHideTimer.Stop();
            _message = "";
            if (Visible) Visible = false;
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
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_closeHover)
            {
                _closeHover = false;
                Cursor = Cursors.Default;
                Invalidate(_closeRect);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _closeRect.Contains(e.Location))
                Dismiss();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (string.IsNullOrEmpty(_message) || Width <= 24 || Height <= 10) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillRectangle(Theme.CachedBrush(Theme.BgWindow), ClientRectangle);

            Color accent = _isError ? Theme.Red : Theme.Amber;
            Color fillTop = Color.FromArgb(Theme.IsLightTheme ? 36 : 44, accent);
            Color fillBot = Color.FromArgb(Theme.IsLightTheme ? 20 : 24, accent);
            Rectangle card = new Rectangle(12, 2, Math.Max(40, Width - 25), Height - 5);

            using (var path = Theme.CreateRoundedRect(card, 6))
            {
                using (var bg = new LinearGradientBrush(card, fillTop, fillBot, LinearGradientMode.Vertical))
                {
                    bg.WrapMode = WrapMode.TileFlipXY;
                    g.FillPath(bg, path);
                }
                g.DrawPath(Theme.CachedPen(Color.FromArgb(170, accent), 1f), path);
            }

            bool rtl = Theme.IsPersian;
            int closeSize = Height - 10;
            _closeRect = rtl
                ? new Rectangle(card.X + 8, card.Y + 3, closeSize, closeSize)
                : new Rectangle(card.Right - closeSize - 8, card.Y + 3, closeSize, closeSize);

            if (_closeHover)
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb(50, accent)), _closeRect);

            Pen xPen = Theme.CachedPen(_closeHover ? Theme.TextPrimary : accent, 1.5f);
            int pad = 6;
            g.DrawLine(xPen, _closeRect.X + pad, _closeRect.Y + pad, _closeRect.Right - pad, _closeRect.Bottom - pad);
            g.DrawLine(xPen, _closeRect.Right - pad, _closeRect.Y + pad, _closeRect.X + pad, _closeRect.Bottom - pad);

            int dotSize = 8;
            int dotX = rtl ? (card.Right - 18) : (card.X + 10);
            int dotY = card.Y + (card.Height - dotSize) / 2;
            g.FillEllipse(Theme.CachedBrush(accent), dotX, dotY, dotSize, dotSize);

            Rectangle txtRect = rtl
                ? new Rectangle(_closeRect.Right + 8, card.Y, Math.Max(40, (dotX - 8) - (_closeRect.Right + 8)), card.Height)
                : new Rectangle(dotX + dotSize + 8, card.Y, Math.Max(40, (_closeRect.Left - 8) - (dotX + dotSize + 8)), card.Height);

            Font f = Theme.CachedUiFont(8.6f, FontStyle.Bold);
            TextFormatFlags flags = (rtl ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter;
            Theme.DrawClearTypeText(g, _message, f, txtRect, Theme.TextPrimary, Theme.BgCard, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _autoHideTimer != null)
            {
                _autoHideTimer.Dispose();
                _autoHideTimer = null;
            }
            base.Dispose(disposing);
        }
    }
}
