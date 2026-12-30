using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Top application toolbar control housing controller selector, live telemetry pills,
    /// export/screenshot buttons, theme switcher, and language toggle.
    /// </summary>
    public sealed class HeaderBarControl : UserControl, IGradientBackdrop, IThemeableView, ILocalizableView
    {
        private readonly Label _lblAppTitle;
        private readonly DarkComboBox _cmbDevices;
        private readonly DarkButton _btnRefresh;
        private readonly Label _lblConnBadge;
        private readonly Label _lblBatteryBadge;
        private readonly Label _lblRateBadge;
        private readonly DarkButton _btnExport;
        private readonly DarkButton _btnShot;
        private readonly DarkButton _btnCredits;
        private readonly DarkButton _btnTheme;
        private readonly DarkButton _btnLang;

        private ControllerSnapshot _snapshot;
        private bool _suppressSelection;

        public bool HasGradientBackdrop { get { return true; } }
        public Color BackdropTop { get { return Theme.TopBarTop; } }
        public Color BackdropBottom { get { return Theme.TopBarBot; } }

        public Label LblAppTitle { get { return _lblAppTitle; } }
        public DarkComboBox CmbDevices { get { return _cmbDevices; } }
        public DarkButton BtnRefresh { get { return _btnRefresh; } }
        public Label LblConnBadge { get { return _lblConnBadge; } }
        public Label LblBatteryBadge { get { return _lblBatteryBadge; } }
        public Label LblRateBadge { get { return _lblRateBadge; } }
        public DarkButton BtnExport { get { return _btnExport; } }
        public DarkButton BtnShot { get { return _btnShot; } }
        public DarkButton BtnCredits { get { return _btnCredits; } }
        public DarkButton BtnTheme { get { return _btnTheme; } }
        public DarkButton BtnLang { get { return _btnLang; } }

        public bool SuppressDeviceSelection
        {
            get { return _suppressSelection; }
            set { _suppressSelection = value; }
        }

        public event EventHandler DeviceSelectionChanged;
        public event EventHandler RefreshRequested;
        public event EventHandler ExportRequested;
        public event EventHandler ScreenshotRequested;
        public event EventHandler CreditsRequested;
        public event EventHandler ThemeCycleRequested;
        public event EventHandler LanguageToggleRequested;

        public HeaderBarControl()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Top;
            Height = 56;
            BackColor = Theme.BgCard;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);

            _lblAppTitle = new Label
            {
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Theme.AccentBlue
            };
            Controls.Add(_lblAppTitle);

            _cmbDevices = new DarkComboBox
            {
                Width = 310,
                DropDownWidth = 360,
                ItemHeight = 26
            };
            _cmbDevices.SelectedIndexChanged += delegate
            {
                if (!_suppressSelection && DeviceSelectionChanged != null)
                    DeviceSelectionChanged(this, EventArgs.Empty);
            };
            Controls.Add(_cmbDevices);

            _btnRefresh = MakeBtn("Refresh", 88, Theme.BgControl);
            _btnRefresh.Click += delegate { if (RefreshRequested != null) RefreshRequested(this, EventArgs.Empty); };
            Controls.Add(_btnRefresh);

            _lblConnBadge = MakeBadge("Disconnected", Theme.BgControl, Theme.TextSecondary);
            _lblBatteryBadge = MakeBadge("Battery --", Theme.BgControl, Theme.TextSecondary);
            _lblRateBadge = MakeBadge("0 Hz", Theme.BgControl, Theme.TextSecondary);
            Controls.Add(_lblConnBadge);
            Controls.Add(_lblBatteryBadge);
            Controls.Add(_lblRateBadge);

            _btnExport = MakeBtn("Export", 108, Theme.BgControl);
            _btnExport.Click += delegate { if (ExportRequested != null) ExportRequested(this, EventArgs.Empty); };
            Controls.Add(_btnExport);

            _btnShot = MakeBtn("PNG", 58, Theme.BgControl);
            _btnShot.Click += delegate { if (ScreenshotRequested != null) ScreenshotRequested(this, EventArgs.Empty); };
            Controls.Add(_btnShot);

            _btnCredits = MakeBtn("Credits", 68, Theme.BgControl);
            _btnCredits.Click += delegate { if (CreditsRequested != null) CreditsRequested(this, EventArgs.Empty); };
            Controls.Add(_btnCredits);

            _btnTheme = MakeBtn("Theme", 86, Theme.BgControl);
            _btnTheme.Click += delegate { if (ThemeCycleRequested != null) ThemeCycleRequested(this, EventArgs.Empty); };
            Controls.Add(_btnTheme);

            _btnLang = MakeBtn("فارسی", 78, Theme.AccentIndigo);
            _btnLang.Click += delegate { if (LanguageToggleRequested != null) LanguageToggleRequested(this, EventArgs.Empty); };
            Controls.Add(_btnLang);

            Resize += delegate { LayoutHeader(); };
        }

        private static DarkButton MakeBtn(string text, int w, Color bg)
        {
            return new DarkButton
            {
                Text = text,
                Location = new Point(0, 12),
                Size = new Size(w, 30),
                BaseBackColor = bg,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextPrimary,
                Font = Theme.CachedUiFont(9.0f, FontStyle.Bold)
            };
        }

        private Label MakeBadge(string text, Color bg, Color fg)
        {
            var lbl = new Label
            {
                Text = text,
                Location = new Point(0, 14),
                AutoSize = false,
                Size = new Size(80, 30),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent,
                ForeColor = fg,
                Font = Theme.CachedUiFont(9.0f, FontStyle.Bold),
                Tag = bg
            };
            lbl.Paint += delegate(object s, PaintEventArgs pe)
            {
                PaintBadge(lbl, pe.Graphics);
            };
            return lbl;
        }

        private void PaintBadge(Label lbl, Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.PaintChildBackdrop(lbl, g);
            Color baseCol = lbl.BackColor != Color.Transparent && lbl.BackColor != Theme.BgCard ? lbl.BackColor : (Color)lbl.Tag;
            Rectangle rect = new Rectangle(0, 0, lbl.Width - 1, lbl.Height - 1);
            using (var path = Theme.CreateRoundedRect(rect, 6))
            {
                using (var fill = new LinearGradientBrush(lbl.ClientRectangle,
                    ControlPaint.Light(baseCol, 0.08f), ControlPaint.Dark(baseCol, 0.08f), LinearGradientMode.Vertical))
                {
                    fill.WrapMode = WrapMode.TileFlipXY;
                    g.FillPath(fill, path);
                }
                g.DrawPath(Theme.CachedPen(Theme.IsLightTheme ? Theme.Border : Color.FromArgb(62, 76, 106), 1f), path);
            }

            Rectangle txtRect = lbl.ClientRectangle;
            bool rtl = (lbl.RightToLeft == RightToLeft.Yes);
            var snap = _snapshot;
            if (ReferenceEquals(lbl, _lblConnBadge))
            {
                bool online = (snap != null && snap.Connected);
                Color dotCol = online ? Theme.Green : Color.FromArgb(120, Theme.Amber);
                int dotX = rtl ? (lbl.Width - 14) : 8;
                int dotY = (lbl.Height - 7) / 2;
                if (online)
                    g.FillEllipse(Theme.CachedBrush(Color.FromArgb(75, dotCol)), dotX - 3, dotY - 3, 13, 13);
                g.FillEllipse(Theme.CachedBrush(dotCol), dotX, dotY, 7, 7);
                txtRect = rtl ? new Rectangle(4, 0, lbl.Width - 20, lbl.Height) : new Rectangle(16, 0, lbl.Width - 20, lbl.Height);
            }
            else if (ReferenceEquals(lbl, _lblBatteryBadge))
            {
                int bw = 20, bh = 11;
                int bx = rtl ? (lbl.Width - bw - 8) : 8;
                int by = (lbl.Height - bh) / 2;
                bool active = (snap != null && snap.Connected && snap.HasBattery);
                bool charging = active && snap.IsCharging;
                Color bCol = active
                    ? (charging ? Color.FromArgb(52, 211, 153) : (snap.BatteryPercent <= 20 ? Theme.Amber : Theme.Green))
                    : Theme.TextMuted;
                Color frameCol = active
                    ? (Theme.IsLightTheme ? Color.FromArgb(72, 92, 124) : Color.FromArgb(178, 198, 228))
                    : Theme.TextMuted;

                Rectangle bodyRect = new Rectangle(bx, by, 17, bh - 1);
                using (var bodyPath = Theme.CreateRoundedRect(bodyRect, 2))
                {
                    g.FillPath(Theme.CachedBrush(Theme.IsLightTheme ? Color.FromArgb(206, 216, 232) : Color.FromArgb(13, 18, 28)), bodyPath);
                    g.DrawPath(Theme.CachedPen(frameCol, 1.15f), bodyPath);
                }
                g.FillRectangle(Theme.CachedBrush(frameCol), bx + 17, by + 3, 2, bh - 6);

                if (active)
                {
                    int pct = Math.Max(0, Math.Min(100, snap.BatteryPercent));
                    int fw = pct > 0 ? Math.Max(2, (int)Math.Round(13 * pct / 100.0)) : 0;
                    if (fw > 0)
                    {
                        Rectangle fillRect = new Rectangle(bx + 2, by + 2, fw, bh - 4);
                        using (var fillBr = new LinearGradientBrush(fillRect,
                            ControlPaint.Light(bCol, 0.22f), bCol, LinearGradientMode.Vertical))
                            g.FillRectangle(fillBr, fillRect);
                    }
                    if (charging)
                    {
                        PointF[] bolt = new PointF[]
                        {
                            new PointF(bx + 9.4f, by + 1.4f),
                            new PointF(bx + 6.4f, by + 5.4f),
                            new PointF(bx + 8.7f, by + 5.4f),
                            new PointF(bx + 7.4f, by + 9.2f),
                            new PointF(bx + 11.2f, by + 4.7f),
                            new PointF(bx + 8.8f, by + 4.7f)
                        };
                        g.FillPolygon(Theme.CachedBrush(Color.FromArgb(254, 240, 138)), bolt);
                    }
                }

                txtRect = rtl
                    ? new Rectangle(5, 0, lbl.Width - bw - 16, lbl.Height)
                    : new Rectangle(bx + bw + 3, 0, lbl.Width - (bx + bw + 8), lbl.Height);
            }

            TextFormatFlags tf = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (rtl) tf |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(g, lbl.Text, lbl.Font, txtRect, lbl.ForeColor, tf);
        }

        public void UpdateTelemetry(ControllerSnapshot snap)
        {
            _snapshot = snap;
            if (snap != null && snap.Connected)
            {
                string tr = snap.Transport == ConnectionTransport.XInput
                    ? "WIRELESS"
                    : (snap.Transport == ConnectionTransport.GenericHID ? "HID" : snap.Transport.ToString().ToUpperInvariant());
                if (_lblConnBadge.Text != tr) _lblConnBadge.Text = tr;
                Color connBg = Theme.IsLightTheme ? Color.FromArgb(208, 244, 226) : Color.FromArgb(20, 83, 45);
                Color connFg = Theme.IsLightTheme ? Color.FromArgb(5, 130, 86) : Theme.Green;
                if (_lblConnBadge.BackColor != connBg) _lblConnBadge.BackColor = connBg;
                if (_lblConnBadge.ForeColor != connFg) _lblConnBadge.ForeColor = connFg;

                string batTxt = snap.HasBattery
                    ? string.Format("{0} {1}%", LocalizationStrings.Get("hdr.battery_prefix"), snap.BatteryPercent)
                    : LocalizationStrings.Get("hdr.battery_idle");
                if (_lblBatteryBadge.Text != batTxt) _lblBatteryBadge.Text = batTxt;
                Color batFg = snap.HasBattery && snap.BatteryPercent <= 20 ? Theme.Amber : Theme.TextPrimary;
                if (_lblBatteryBadge.ForeColor != batFg) _lblBatteryBadge.ForeColor = batFg;

                string rateTxt = string.Format("{0:0} Hz ({1:0.0} ms)", snap.PollingRateHz, snap.IntervalMs);
                if (_lblRateBadge.Text != rateTxt) _lblRateBadge.Text = rateTxt;
                if (_lblRateBadge.ForeColor != Theme.AccentBlue) _lblRateBadge.ForeColor = Theme.AccentBlue;
            }
            else
            {
                string disc = LocalizationStrings.Get("hdr.disconnected");
                if (_lblConnBadge.Text != disc) _lblConnBadge.Text = disc;
                if (_lblConnBadge.BackColor != Theme.BgControl) _lblConnBadge.BackColor = Theme.BgControl;
                if (_lblConnBadge.ForeColor != Theme.TextSecondary) _lblConnBadge.ForeColor = Theme.TextSecondary;
                string batDisc = LocalizationStrings.Get("hdr.battery_idle");
                if (_lblBatteryBadge.Text != batDisc) _lblBatteryBadge.Text = batDisc;
                if (_lblBatteryBadge.ForeColor != Theme.TextPrimary) _lblBatteryBadge.ForeColor = Theme.TextPrimary;
                if (_lblRateBadge.Text != "0 Hz") _lblRateBadge.Text = "0 Hz";
            }
        }

        public void LayoutHeader()
        {
            int w = ClientSize.Width;
            if (w <= 20) return;
            bool compact = w < 1350;

            int targetH = compact ? 88 : 56;
            if (Height != targetH) Height = targetH;

            const int itemH = 30;
            int row1Y = compact ? 10 : 12;

            SizeBadge(_lblConnBadge, itemH);
            SizeBadge(_lblBatteryBadge, itemH);
            SizeBadge(_lblRateBadge, itemH);

            _btnLang.Bounds = new Rectangle(Math.Max(10, w - _btnLang.Width - 12), row1Y, _btnLang.Width, itemH);

            int titleY = row1Y + (itemH - _lblAppTitle.Height) / 2;
            int cmbY = row1Y + (itemH - _cmbDevices.Height) / 2;

            if (!compact)
            {
                _btnTheme.Bounds = new Rectangle(_btnLang.Left - _btnTheme.Width - 4, row1Y, _btnTheme.Width, itemH);
                _btnCredits.Bounds = new Rectangle(_btnTheme.Left - _btnCredits.Width - 4, row1Y, _btnCredits.Width, itemH);
                _btnShot.Bounds = new Rectangle(_btnCredits.Left - _btnShot.Width - 4, row1Y, _btnShot.Width, itemH);
                _btnExport.Bounds = new Rectangle(_btnShot.Left - _btnExport.Width - 4, row1Y, _btnExport.Width, itemH);

                int x = 12;
                _lblAppTitle.Location = new Point(x, titleY);
                x += _lblAppTitle.Width + 10;

                int badgesW = _lblConnBadge.Width + _lblBatteryBadge.Width + _lblRateBadge.Width + 10;
                int reservedRight = (w - _btnExport.Left) + _btnRefresh.Width + badgesW + 18;
                int availCombo = Math.Max(220, Math.Min(350, w - x - reservedRight));
                _cmbDevices.Location = new Point(x, cmbY);
                _cmbDevices.Width = availCombo;
                x += _cmbDevices.Width + 5;

                _btnRefresh.Bounds = new Rectangle(x, row1Y, _btnRefresh.Width, itemH);
                x += _btnRefresh.Width + 6;

                _lblConnBadge.Location = new Point(x, row1Y);
                x += _lblConnBadge.Width + 5;

                _lblBatteryBadge.Location = new Point(x, row1Y);
                x += _lblBatteryBadge.Width + 5;

                _lblRateBadge.Location = new Point(x, row1Y);
            }
            else
            {
                _btnExport.Bounds = new Rectangle(Math.Max(10, _btnLang.Left - _btnExport.Width - 6), row1Y, _btnExport.Width, itemH);

                int x = w < 960 ? 10 : 14;
                _lblAppTitle.Location = new Point(x, titleY);
                x += _lblAppTitle.Width + (w < 960 ? 8 : 12);

                int rightEdge = _btnExport.Left - _btnRefresh.Width - 12;
                int availCombo = Math.Max(96, Math.Min(400, rightEdge - x));
                if (x + availCombo > rightEdge)
                    availCombo = Math.Max(80, rightEdge - x);
                _cmbDevices.Location = new Point(x, cmbY);
                _cmbDevices.Width = availCombo;
                _btnRefresh.Bounds = new Rectangle(Math.Min(_btnExport.Left - _btnRefresh.Width - 6, _cmbDevices.Right + 6), row1Y, _btnRefresh.Width, itemH);

                int row2Y = 48;
                int row2H = 28;
                SizeBadge(_lblConnBadge, row2H);
                SizeBadge(_lblBatteryBadge, row2H);
                SizeBadge(_lblRateBadge, row2H);

                int badgeGap = w < 940 ? 5 : 8;
                int bx = w < 960 ? 10 : 12;
                _lblConnBadge.Location = new Point(bx, row2Y);
                bx += _lblConnBadge.Width + badgeGap;
                _lblBatteryBadge.Location = new Point(bx, row2Y);
                bx += _lblBatteryBadge.Width + badgeGap;
                _lblRateBadge.Location = new Point(bx, row2Y);

                _btnTheme.Bounds = new Rectangle(Math.Max(10, w - _btnTheme.Width - 12), row2Y, _btnTheme.Width, row2H);
                _btnCredits.Bounds = new Rectangle(Math.Max(bx + 4, _btnTheme.Left - _btnCredits.Width - 5), row2Y, _btnCredits.Width, row2H);
                _btnShot.Bounds = new Rectangle(Math.Max(bx + 4, _btnCredits.Left - _btnShot.Width - 5), row2Y, _btnShot.Width, row2H);
            }
        }

        private void SizeBadge(Label badge, int height)
        {
            string sample;
            int minW, extra;
            if (ReferenceEquals(badge, _lblRateBadge))
            {
                sample = "1000 Hz (10.0 ms)";
                extra = 16;
                minW = 122;
            }
            else if (ReferenceEquals(badge, _lblBatteryBadge))
            {
                sample = Theme.IsPersian ? "باتری 100%" : "Battery 100%";
                extra = 32;
                minW = 104;
            }
            else
            {
                sample = Theme.IsPersian ? "متصل نیست" : "Disconnected";
                extra = 24;
                minW = 92;
            }
            Size measured = TextRenderer.MeasureText(sample, badge.Font, new Size(400, height), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            badge.Size = new Size(Math.Max(minW, measured.Width + extra), height);
        }

        public void ApplyTheme()
        {
            BackColor = Theme.BgCard;
            _lblAppTitle.ForeColor = Theme.AccentBlue;
            bool connected = (_snapshot != null && _snapshot.Connected);
            _lblConnBadge.BackColor = connected
                ? (Theme.IsLightTheme ? Color.FromArgb(208, 244, 226) : Color.FromArgb(20, 83, 45))
                : Theme.BgControl;
            _lblConnBadge.ForeColor = connected
                ? (Theme.IsLightTheme ? Color.FromArgb(5, 130, 86) : Theme.Green)
                : Theme.TextSecondary;
            _lblConnBadge.Tag = Theme.BgControl;
            _lblBatteryBadge.Tag = Theme.BgControl;
            _lblRateBadge.Tag = Theme.BgControl;
            _lblRateBadge.ForeColor = Theme.AccentBlue;
            _lblBatteryBadge.ForeColor = Theme.TextPrimary;

            _btnRefresh.BaseBackColor = Theme.BgControl;
            _btnExport.BaseBackColor = Theme.BgControl;
            _btnShot.BaseBackColor = Theme.BgControl;
            _btnCredits.BaseBackColor = Theme.BgControl;
            _btnTheme.BaseBackColor = Theme.BgControl;
            _btnLang.BaseBackColor = Theme.AccentIndigo;
            _btnTheme.Text = Theme.GetThemeName();
            Invalidate(true);
        }

        public void ApplyLocalization()
        {
            RightToLeft rtl = Theme.IsPersian ? RightToLeft.Yes : RightToLeft.No;
            Font ui90Bold = Theme.CachedUiFont(9.0f, FontStyle.Bold);

            SuspendLayout();
            try
            {
                _lblAppTitle.RightToLeft = rtl;
                _lblAppTitle.Font = Theme.CachedUiFont(11.5f, FontStyle.Bold);
                _lblAppTitle.Text = LocalizationStrings.Get("app.title");

                _cmbDevices.Font = Theme.CachedLatinFont(9.0f);

                _btnRefresh.RightToLeft = rtl;
                _btnRefresh.Font = ui90Bold;
                _btnRefresh.Text = LocalizationStrings.Get("hdr.refresh");
                _btnExport.RightToLeft = rtl;
                _btnExport.Font = ui90Bold;
                _btnExport.Text = LocalizationStrings.Get("hdr.export");
                _btnShot.RightToLeft = rtl;
                _btnShot.Font = ui90Bold;
                _btnShot.Text = LocalizationStrings.Get("hdr.png");
                _btnCredits.RightToLeft = rtl;
                _btnCredits.Font = ui90Bold;
                _btnCredits.Text = LocalizationStrings.Get("hdr.credits");
                _btnTheme.RightToLeft = rtl;
                _btnTheme.Font = ui90Bold;
                _btnTheme.Text = Theme.GetThemeName();

                if (Theme.IsPersian)
                {
                    _btnLang.Font = Theme.CachedLatinFont(9.0f, FontStyle.Bold);
                    _btnLang.Text = "English";
                }
                else
                {
                    _btnLang.Font = Theme.CachedPersianFont(9.5f, FontStyle.Regular);
                    _btnLang.Text = "فارسی";
                }

                _lblConnBadge.RightToLeft = rtl;
                _lblConnBadge.Font = ui90Bold;
                _lblBatteryBadge.RightToLeft = rtl;
                _lblBatteryBadge.Font = ui90Bold;
                _lblRateBadge.Font = Theme.CachedMonoFont(8.2f, FontStyle.Bold);

                UpdateTelemetry(_snapshot);
            }
            finally
            {
                ResumeLayout(false);
            }
            LayoutHeader();
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);
            pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new LinearGradientBrush(
                ClientRectangle, Theme.TopBarTop, Theme.TopBarBot, LinearGradientMode.Vertical))
            {
                bg.WrapMode = WrapMode.TileFlipXY;
                pe.Graphics.FillRectangle(bg, ClientRectangle);
            }
            if (Width > 10)
            {
                using (var line = new LinearGradientBrush(
                    new Rectangle(0, Height - 2, Width, 2),
                    Theme.AccentBlue, Theme.AccentIndigo, LinearGradientMode.Horizontal))
                    pe.Graphics.FillRectangle(line, 0, Height - 2, Width, 2);
            }
        }
    }
}
