using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Bottom-right tabbed workspace hosting Hardware Lab, Buttons Checklist, Device Info,
    /// and Pro Lab views alongside the sliding active-tab indicator rail and raw packet telemetry strip.
    /// </summary>
    public sealed class DiagnosticsTabHost : UserControl, IGradientBackdrop, IThemeableView, ILocalizableView
    {
        private readonly Panel _tabStrip;
        private readonly DarkButton _tabBtnHardware;
        private readonly DarkButton _tabBtnButtons;
        private readonly DarkButton _tabBtnInfo;
        private readonly DarkButton _tabBtnProLab;
        private readonly HardwareLabControl _hardwareLab;
        private readonly ButtonChecklistControl _checklistControl;
        private readonly DeviceInfoControl _deviceInfoControl;
        private readonly ProLabControl _proLabControl;
        private readonly Label _lblRawStats;
        private readonly Timer _tabAnimTimer;

        private int _activeTab = 0;
        private float _tabSlideX = -1f;
        private float _tabSlideW = 0f;
        private long _lastRawStatsPacket = -1;
        private bool _wasRawConnected = false;

        public bool HasGradientBackdrop { get { return true; } }
        public Color BackdropTop { get { return Theme.HudTop; } }
        public Color BackdropBottom { get { return Theme.HudBot; } }

        public DarkButton TabBtnHardware { get { return _tabBtnHardware; } }
        public DarkButton TabBtnButtons { get { return _tabBtnButtons; } }
        public DarkButton TabBtnInfo { get { return _tabBtnInfo; } }
        public DarkButton TabBtnProLab { get { return _tabBtnProLab; } }
        public HardwareLabControl HardwareLab { get { return _hardwareLab; } }
        public ButtonChecklistControl ChecklistControl { get { return _checklistControl; } }
        public DeviceInfoControl DeviceInfoControl { get { return _deviceInfoControl; } }
        public ProLabControl ProLabControl { get { return _proLabControl; } }
        public Label LblRawStats { get { return _lblRawStats; } }
        public int ActiveTab { get { return _activeTab; } }

        public event Action<int> TabChanged;
        public event EventHandler FeedbackChanged;
        public event EventHandler PulseStarted;
        public event EventHandler PulseStopped;
        public event EventHandler RequestResetDiagnostics;
        public event EventHandler RequestLogHistory;
        public event EventHandler RequestReceiptExport;
        public event Action<bool> RequestSpeakerRoute;

        public DiagnosticsTabHost()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = Theme.BgCard;
            Margin = new Padding(5);
            Padding = new Padding(8);
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);

            _tabAnimTimer = new Timer { Interval = 12 };
            _tabAnimTimer.Tick += delegate { StepTabSlideAnimation(); };

            _tabStrip = new TabStripPanel(this) { Dock = DockStyle.Top, Height = 36, BackColor = Color.Transparent };
            _tabBtnHardware = MakeTabBtn("Hardware Lab", new Point(4, 3), 120, Theme.AccentIndigo);
            _tabBtnButtons = MakeTabBtn("Buttons & Triggers", new Point(126, 3), 130, Theme.BgControl);
            _tabBtnInfo = MakeTabBtn("Device & Auth", new Point(260, 3), 120, Theme.BgControl);
            _tabBtnProLab = MakeTabBtn("Pro Lab", new Point(384, 3), 120, Theme.BgControl);

            _tabBtnHardware.Click += delegate { SwitchTab(0); };
            _tabBtnButtons.Click += delegate { SwitchTab(1); };
            _tabBtnInfo.Click += delegate { SwitchTab(2); };
            _tabBtnProLab.Click += delegate { SwitchTab(3); };
            _tabStrip.Controls.AddRange(new Control[] { _tabBtnHardware, _tabBtnButtons, _tabBtnInfo, _tabBtnProLab });
            _tabStrip.Resize += delegate { LayoutTabStrip(); };

            _lblRawStats = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 26,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Theme.WaveBg,
                ForeColor = Theme.TextSecondary,
                Font = Theme.CachedMonoFont(8.6f),
                Padding = new Padding(8, 0, 8, 0),
                Text = "Waiting for controller..."
            };

            var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, 4, 0, 4) };
            _hardwareLab = new HardwareLabControl { Dock = DockStyle.Fill };
            _hardwareLab.FeedbackChanged += delegate { if (FeedbackChanged != null) FeedbackChanged(this, EventArgs.Empty); };
            _hardwareLab.PulseStarted += delegate { if (PulseStarted != null) PulseStarted(this, EventArgs.Empty); };
            _hardwareLab.PulseStopped += delegate { if (PulseStopped != null) PulseStopped(this, EventArgs.Empty); };

            _checklistControl = new ButtonChecklistControl { Dock = DockStyle.Fill, Visible = false };
            _checklistControl.RequestResetDiagnostics += delegate { if (RequestResetDiagnostics != null) RequestResetDiagnostics(this, EventArgs.Empty); };

            _deviceInfoControl = new DeviceInfoControl { Dock = DockStyle.Fill, Visible = false };

            _proLabControl = new ProLabControl { Dock = DockStyle.Fill, Visible = false };
            _proLabControl.RequestLogHistory += delegate { if (RequestLogHistory != null) RequestLogHistory(this, EventArgs.Empty); };
            _proLabControl.RequestReceiptExport += delegate { if (RequestReceiptExport != null) RequestReceiptExport(this, EventArgs.Empty); };
            _proLabControl.RequestSpeakerRoute += delegate(bool enable) { if (RequestSpeakerRoute != null) RequestSpeakerRoute(enable); };

            contentHost.Controls.Add(_hardwareLab);
            contentHost.Controls.Add(_checklistControl);
            contentHost.Controls.Add(_deviceInfoControl);
            contentHost.Controls.Add(_proLabControl);

            Controls.Add(contentHost);
            Controls.Add(_lblRawStats);
            Controls.Add(_tabStrip);
        }

        private static DarkButton MakeTabBtn(string text, Point loc, int w, Color bg)
        {
            return new DarkButton
            {
                Text = text,
                Location = loc,
                Size = new Size(w, 28),
                BaseBackColor = bg,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextPrimary,
                Font = Theme.CachedUiFont(9.0f, FontStyle.Bold)
            };
        }

        public void LayoutTabStrip()
        {
            int gap = 3;
            int btnW = Math.Max(64, (_tabStrip.ClientSize.Width - gap * 3 - 8) / 4);
            Font tabFont = Theme.CachedUiFont(btnW < 102 ? 8.1f : 9.0f, FontStyle.Bold);
            _tabBtnHardware.Font = tabFont;
            _tabBtnButtons.Font = tabFont;
            _tabBtnInfo.Font = tabFont;
            _tabBtnProLab.Font = tabFont;
            _tabBtnHardware.Bounds = new Rectangle(4, 3, btnW, 28);
            _tabBtnButtons.Bounds = new Rectangle(4 + btnW + gap, 3, btnW, 28);
            _tabBtnInfo.Bounds = new Rectangle(4 + (btnW + gap) * 2, 3, btnW, 28);
            _tabBtnProLab.Bounds = new Rectangle(4 + (btnW + gap) * 3, 3, Math.Max(64, _tabStrip.ClientSize.Width - (4 + (btnW + gap) * 3) - 4), 28);
            SnapTabSlideToActive();
        }

        public void SwitchTab(int idx)
        {
            if (idx < 0 || idx > 3) idx = 0;
            _activeTab = idx;

            _hardwareLab.Visible = (idx == 0);
            _checklistControl.Visible = (idx == 1);
            _deviceInfoControl.Visible = (idx == 2);
            _proLabControl.Visible = (idx == 3);

            _tabBtnHardware.IsActiveTab = (idx == 0);
            _tabBtnButtons.IsActiveTab = (idx == 1);
            _tabBtnInfo.IsActiveTab = (idx == 2);
            _tabBtnProLab.IsActiveTab = (idx == 3);

            _tabBtnHardware.BaseBackColor = (idx == 0) ? Theme.AccentIndigo : Theme.BgControl;
            _tabBtnButtons.BaseBackColor = (idx == 1) ? Theme.AccentIndigo : Theme.BgControl;
            _tabBtnInfo.BaseBackColor = (idx == 2) ? Theme.AccentIndigo : Theme.BgControl;
            _tabBtnProLab.BaseBackColor = (idx == 3) ? Theme.AccentIndigo : Theme.BgControl;

            _tabBtnHardware.Invalidate();
            _tabBtnButtons.Invalidate();
            _tabBtnInfo.Invalidate();
            _tabBtnProLab.Invalidate();

            if (!IsHandleCreated || !Visible)
                SnapTabSlideToActive();
            else if (!_tabAnimTimer.Enabled)
                _tabAnimTimer.Start();

            if (idx == 1) _checklistControl.Invalidate();
            else if (idx == 2) _deviceInfoControl.Invalidate();
            else if (idx == 3) _proLabControl.Invalidate();

            if (TabChanged != null)
                TabChanged(idx);
        }

        public void StepTabSlideAnimation()
        {
            DarkButton b = GetActiveTabButton();
            if (b == null) return;
            if (_tabSlideX < 0f)
            {
                _tabSlideX = b.Left;
                _tabSlideW = b.Width;
                _tabStrip.Invalidate();
                if (_tabAnimTimer.Enabled) _tabAnimTimer.Stop();
                return;
            }
            float dx = b.Left - _tabSlideX;
            float dw = b.Width - _tabSlideW;
            if (Math.Abs(dx) > 0.4f || Math.Abs(dw) > 0.4f)
            {
                _tabSlideX += dx * 0.24f;
                _tabSlideW += dw * 0.24f;
                _tabStrip.Invalidate();
            }
            else
            {
                if (Math.Abs(dx) > 0.01f || Math.Abs(dw) > 0.01f)
                {
                    _tabSlideX = b.Left;
                    _tabSlideW = b.Width;
                    _tabStrip.Invalidate();
                }
                if (_tabAnimTimer.Enabled)
                    _tabAnimTimer.Stop();
            }
        }

        private void SnapTabSlideToActive()
        {
            DarkButton b = GetActiveTabButton();
            if (b != null)
            {
                _tabSlideX = b.Left;
                _tabSlideW = b.Width;
                _tabStrip.Invalidate();
            }
        }

        private DarkButton GetActiveTabButton()
        {
            if (_activeTab == 1) return _tabBtnButtons;
            if (_activeTab == 2) return _tabBtnInfo;
            if (_activeTab == 3) return _tabBtnProLab;
            return _tabBtnHardware;
        }

        public void ApplyTheme()
        {
            BackColor = Theme.BgCard;
            _lblRawStats.BackColor = Theme.WaveBg;
            _lblRawStats.ForeColor = Theme.TextSecondary;
            SwitchTab(_activeTab);
            Invalidate(true);
        }

        public void UpdateRawTelemetry(ControllerSnapshot snap)
        {
            if (snap != null && snap.Connected)
            {
                if (!_wasRawConnected || snap.PacketCount != _lastRawStatsPacket)
                {
                    _wasRawConnected = true;
                    _lastRawStatsPacket = snap.PacketCount;
                    if (_lblRawStats.RightToLeft != RightToLeft.No) _lblRawStats.RightToLeft = RightToLeft.No;
                    if (_lblRawStats.TextAlign != ContentAlignment.MiddleLeft) _lblRawStats.TextAlign = ContentAlignment.MiddleLeft;
                    _lblRawStats.Font = Theme.CachedMonoFont(8.4f);
                    if (snap.Kind == ControllerKind.XInput)
                    {
                        _lblRawStats.Text = string.Format("XInput  •  Pkts {0}  •  LT {1} ({2:0}%)  •  RT {3} ({4:0}%)  •  Mask 0x{5:X4}",
                            snap.PacketCount, snap.RawL2, snap.L2 * 100f, snap.RawR2, snap.R2 * 100f, snap.RawButtonMask);
                    }
                    else if (snap.Kind == ControllerKind.GenericHid || snap.Kind == ControllerKind.GenericWinMM)
                    {
                        _lblRawStats.Text = string.Format("HID/3rd-Party  •  VID {0:X4}  •  PID {1:X4}  •  Pkts {2}  •  L2 {3} / R2 {4}  •  Mask 0x{5:X4}",
                            snap.VendorId, snap.ProductId, snap.PacketCount, snap.RawL2, snap.RawR2, snap.RawButtonMask);
                    }
                    else
                    {
                        _lblRawStats.Text = string.Format("VID {0:X4}  •  PID {1:X4}  •  Rep 0x{2:X2}  •  Pkts {3}  •  L2 {4} / R2 {5}  •  IMU G({6},{7},{8}) A({9},{10},{11})",
                            snap.VendorId, snap.ProductId, snap.LastReportId, snap.PacketCount,
                            snap.RawL2, snap.RawR2,
                            snap.GyroX, snap.GyroY, snap.GyroZ, snap.AccelX, snap.AccelY, snap.AccelZ);
                    }
                }
            }
            else
            {
                _wasRawConnected = false;
                _lastRawStatsPacket = -1;
                RightToLeft targetRtl = Theme.IsPersian ? RightToLeft.Yes : RightToLeft.No;
                if (_lblRawStats.RightToLeft != targetRtl) _lblRawStats.RightToLeft = targetRtl;
                ContentAlignment targetAlign = Theme.IsPersian ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
                if (_lblRawStats.TextAlign != targetAlign) _lblRawStats.TextAlign = targetAlign;
                _lblRawStats.Font = Theme.CachedUiFont(8.6f);
                string idleMsg = LocalizationStrings.Get("hdr.idle_hint");
                if (_lblRawStats.Text != idleMsg) _lblRawStats.Text = idleMsg;
            }
        }

        public void ApplyLocalization()
        {
            RightToLeft rtl = Theme.IsPersian ? RightToLeft.Yes : RightToLeft.No;
            Font ui90Bold = Theme.CachedUiFont(9.0f, FontStyle.Bold);
            _tabBtnHardware.RightToLeft = rtl;
            _tabBtnHardware.Font = ui90Bold;
            _tabBtnHardware.Text = LocalizationStrings.Get("tab.hardware");
            _tabBtnButtons.RightToLeft = rtl;
            _tabBtnButtons.Font = ui90Bold;
            _tabBtnButtons.Text = LocalizationStrings.Get("tab.buttons");
            _tabBtnInfo.RightToLeft = rtl;
            _tabBtnInfo.Font = ui90Bold;
            _tabBtnInfo.Text = LocalizationStrings.Get("tab.info");
            _tabBtnProLab.RightToLeft = rtl;
            _tabBtnProLab.Font = ui90Bold;
            _tabBtnProLab.Text = LocalizationStrings.Get("tab.prolab");
            if (!_wasRawConnected)
                UpdateRawTelemetry(null);
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);
            Theme.DrawHudPanelChrome(pe.Graphics, Width, Height, true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_tabAnimTimer != null) _tabAnimTimer.Dispose();
                if (_proLabControl != null) _proLabControl.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class TabStripPanel : Panel, IGradientBackdrop
        {
            private readonly DiagnosticsTabHost _owner;

            public bool HasGradientBackdrop { get { return true; } }
            public Color BackdropTop { get { return Theme.TabStripTop; } }
            public Color BackdropBottom { get { return Theme.TabStripBot; } }

            public TabStripPanel(DiagnosticsTabHost owner)
            {
                _owner = owner;
                DoubleBuffered = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint
                       | ControlStyles.UserPaint
                       | ControlStyles.OptimizedDoubleBuffer
                       | ControlStyles.ResizeRedraw
                       | ControlStyles.SupportsTransparentBackColor, true);
            }

            protected override void OnPaint(PaintEventArgs pe)
            {
                base.OnPaint(pe);
                Graphics g = pe.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle pill = new Rectangle(0, 1, Math.Max(20, Width - 1), Height - 4);
                using (var path = Theme.CreateRoundedRect(pill, 8))
                {
                    using (var bg = new LinearGradientBrush(pill, Theme.TabStripTop, Theme.TabStripBot, LinearGradientMode.Vertical))
                    {
                        bg.WrapMode = WrapMode.TileFlipXY;
                        g.FillPath(bg, path);
                    }
                    g.DrawPath(Theme.CachedPen(Theme.Border, 1f), path);
                }

                if (_owner._tabSlideW > 10f)
                {
                    float rx = _owner._tabSlideX + 10f;
                    float rw = Math.Max(14f, _owner._tabSlideW - 20f);
                    RectangleF auraRect = new RectangleF(rx - 4f, Height - 7f, rw + 8f, 6f);
                    g.FillRectangle(Theme.CachedBrush(Color.FromArgb(48, Theme.AccentBlue)), auraRect);

                    RectangleF rail = new RectangleF(rx, Height - 5.2f, rw, 3f);
                    using (var rPath = Theme.CreateRoundedRect(Rectangle.Round(rail), 1))
                    using (var rBr = new LinearGradientBrush(rail, Theme.AccentBlue, Theme.AccentIndigo, LinearGradientMode.Horizontal))
                    {
                        rBr.WrapMode = WrapMode.TileFlipXY;
                        g.FillPath(rBr, rPath);
                    }
                }
            }
        }
    }
}
