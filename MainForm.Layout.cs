using System;
using System.Drawing;
using System.Windows.Forms;
using GamepadTesterOffline.UI;

namespace GamepadTesterOffline
{
    public sealed partial class MainForm
    {
        private void BuildUI()
        {
            // 0. Custom Theme-Integrated Window Titlebar (Win7/Win8/Win10/Win11)
            var titleBar = new WindowTitleBarControl { Dock = DockStyle.Top };
            _winTitleBar = titleBar;
            titleBar.ShortcutHelpRequested += delegate
            {
                ShowStatusBanner(Core.LocalizationStrings.Get("help.shortcuts"), false);
            };
            Controls.Add(titleBar);

            // 1. Top Header Bar Control
            _headerBar = new HeaderBarControl { Dock = DockStyle.Top };
            _topBar = _headerBar;
            _lblAppTitle = _headerBar.LblAppTitle;
            _cmbDevices = _headerBar.CmbDevices;
            _btnRefresh = _headerBar.BtnRefresh;
            _lblConnBadge = _headerBar.LblConnBadge;
            _lblBatteryBadge = _headerBar.LblBatteryBadge;
            _lblRateBadge = _headerBar.LblRateBadge;
            _btnExport = _headerBar.BtnExport;
            _btnShot = _headerBar.BtnShot;
            _btnTheme = _headerBar.BtnTheme;
            _btnLang = _headerBar.BtnLang;

            _headerBar.DeviceSelectionChanged += delegate { if (!_suppressDeviceSelection) ConnectSelectedDevice(); };
            _headerBar.RefreshRequested += delegate { RefreshDevices(true); };
            _headerBar.ExportRequested += delegate { ExportHealthReport(); };
            _headerBar.ScreenshotRequested += delegate { SaveScreenshotPng(); };
            _headerBar.CreditsRequested += delegate { using (var cf = new CreditsForm()) { cf.ShowDialog(this); } };
            _headerBar.ThemeCycleRequested += delegate { CycleTheme(); };
            _headerBar.LanguageToggleRequested += delegate
            {
                Theme.IsPersian = !Theme.IsPersian;
                if (_settings != null) _settings.IsPersian = Theme.IsPersian;
                ApplyLocalization();
                if (_settings != null && IsHandleCreated && !IsDisposed)
                {
                    BeginInvoke((Action)delegate
                    {
                        if (_settings != null && !IsDisposed) _settings.Save();
                    });
                }
                else if (_settings != null)
                {
                    _settings.Save();
                }
            };
            Controls.Add(_headerBar);

            // Inline Non-Blocking Alert / Exclusive-Lock Banner (docked right below HeaderBar)
            _alertBanner = new AlertBannerControl { Dock = DockStyle.Top };
            Controls.Add(_alertBanner);
            _alertBanner.BringToFront();

            // Main 2x2 Content Grid
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(10),
                BackColor = Theme.BgWindow
            };
            _bodyGrid = body;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 53f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 47f));
            Controls.Add(body);
            body.BringToFront();
            if (_winTitleBar != null)
                _winTitleBar.SendToBack();

            // Top-Left: Realistic Animated Controller Diagram
            var pnlController = new HudPanel(HudBackdropKind.HudCard) { Dock = DockStyle.Fill, BackColor = Theme.BgCard, Margin = new Padding(5) };
            _controllerCanvas = new ControllerCanvas { Dock = DockStyle.Fill };
            pnlController.Controls.Add(_controllerCanvas);
            body.Controls.Add(pnlController, 0, 0);

            // Top-Right: Analog Sticks + Circularity Test + Deadzone Tester
            _stickLab = new StickLabControl { Dock = DockStyle.Fill };
            _chkCircularity = _stickLab.ChkCircularity;
            _btnResetCircularity = _stickLab.BtnResetCircularity;
            _btnBaseline = _stickLab.BtnBaseline;
            _lblDeadzone = _stickLab.LblDeadzone;
            _trkDeadzone = _stickLab.TrkDeadzone;
            _leftStickRadar = _stickLab.LeftStickRadar;
            _rightStickRadar = _stickLab.RightStickRadar;

            _stickLab.CircularityChanged += delegate
            {
                if (_settings != null) { _settings.CircularityEnabled = _chkCircularity.Checked; _settings.Save(); }
            };
            _stickLab.DeadzoneChanged += delegate
            {
                if (!_suppressDeadzoneSave && _session != null)
                {
                    _session.UpdateDeadzoneMemory(_lastSnapshot, _trkDeadzone.Value);
                    if (_dzSaveTimer != null)
                    {
                        _dzSaveTimer.Stop();
                        _dzSaveTimer.Start();
                    }
                }
            };
            body.Controls.Add(_stickLab, 1, 0);

            // Bottom-Left: Touchpad + 6-Axis IMU + Attitude Horizon
            _pnlTouchHost = new HudPanel(HudBackdropKind.HudCard) { Dock = DockStyle.Fill, BackColor = Theme.BgCard, Margin = new Padding(5) };
            _touchImuControl = new TouchAndImuControl { Dock = DockStyle.Fill };
            _touchImuControl.RequestTareSensors += delegate
            {
                if (_session != null) _session.RecenterSticks();
                if (_controllerCanvas != null) _controllerCanvas.Recenter3D();
            };
            _pnlTouchHost.Controls.Add(_touchImuControl);
            body.Controls.Add(_pnlTouchHost, 0, 1);

            // Bottom-Right: Tabbed Pro Diagnostics + Raw Telemetry Strip
            _tabHost = new DiagnosticsTabHost { Dock = DockStyle.Fill };
            _hardwareLab = _tabHost.HardwareLab;
            _checklistControl = _tabHost.ChecklistControl;
            _deviceInfoControl = _tabHost.DeviceInfoControl;
            _proLabControl = _tabHost.ProLabControl;
            _lblRawStats = _tabHost.LblRawStats;

            _trkLeftRumble = _hardwareLab.TrkLeftRumble;
            _trkRightRumble = _hardwareLab.TrkRightRumble;
            _btnPulseRumble = _hardwareLab.BtnPulseRumble;
            _btnStopRumble = _hardwareLab.BtnStopRumble;
            _cmbL2Mode = _hardwareLab.CmbL2Mode;
            _cmbR2Mode = _hardwareLab.CmbR2Mode;

            _tabHost.TabChanged += delegate(int idx)
            {
                _activeTab = idx;
                if (_settings != null && _settings.ActiveTab != idx)
                {
                    _settings.ActiveTab = idx;
                    _settings.Save();
                }
            };
            _tabHost.FeedbackChanged += delegate { PushHardwareFeedback(); };
            _tabHost.PulseStarted += delegate { _pulseTimer.Stop(); _pulseTimer.Start(); };
            _tabHost.PulseStopped += delegate { _pulseTimer.Stop(); };
            _tabHost.RequestResetDiagnostics += delegate { if (_session != null) _session.ResetDiagnostics(); };
            _tabHost.RequestLogHistory += delegate { LogShopHistoryEntry(); };
            _tabHost.RequestReceiptExport += delegate { ExportShopReceipt(); };
            _tabHost.RequestSpeakerRoute += delegate(bool enable)
            {
                if (_session != null)
                    _session.SetControllerSpeakerMode(enable, _hardwareLab.LightbarColor.R, _hardwareLab.LightbarColor.G, _hardwareLab.LightbarColor.B, _hardwareLab.PlayerLedMask);
                if (!enable) PushHardwareFeedback();
            };

            body.Controls.Add(_tabHost, 1, 1);

            _telemetry = new TelemetryCoordinator(
                _controllerCanvas, _stickLab, _leftStickRadar, _rightStickRadar,
                _touchImuControl, _checklistControl, _deviceInfoControl, _proLabControl,
                _headerBar, _tabHost, _hardwareLab, ComputeCurrentHealthScore);
            _telemetry.AlertRequested += delegate(string msg, bool isErr, int autoMs)
            {
                if (_alertBanner != null) _alertBanner.ShowAlert(msg, isErr, autoMs);
            };
        }

        private void UpdateBaselineButtonText()
        {
            if (_stickLab != null)
                _stickLab.UpdateBaselineButtonText();
        }

        private void LayoutTopBar()
        {
            if (_headerBar != null)
                _headerBar.LayoutHeader();
        }

        private void SwitchBottomRightTab(int idx)
        {
            if (_tabHost != null)
                _tabHost.SwitchTab(idx);
        }

        private void ApplyLocalization()
        {
            SuspendLayout();
            if (_topBar != null) _topBar.SuspendLayout();
            if (_bodyGrid != null) _bodyGrid.SuspendLayout();
            _suppressHardwareFeedback = true;
            try
            {
                ApplyViewHierarchyLocalization(this);
                UpdateToolTipTexts();
                if (_tabHost != null && (_lastSnapshot == null || !_lastSnapshot.Connected))
                    _tabHost.UpdateRawTelemetry(_lastSnapshot);
            }
            finally
            {
                _suppressHardwareFeedback = false;
                if (_bodyGrid != null) _bodyGrid.ResumeLayout(false);
                if (_topBar != null) _topBar.ResumeLayout(false);
                ResumeLayout(false);
            }

            LayoutTopBar();
            if (_winTitleBar != null) _winTitleBar.Invalidate();
            Invalidate(true);
        }

        private void InitDarkToolTip()
        {
            _toolTip = new ToolTip
            {
                OwnerDraw = true,
                InitialDelay = 380,
                ReshowDelay = 120,
                AutoPopDelay = 5000
            };
            _toolTip.Popup += delegate(object s, PopupEventArgs e)
            {
                string txt = _toolTip.GetToolTip(e.AssociatedControl);
                Font f = Theme.CachedUiFont(8.4f);
                Size sz = TextRenderer.MeasureText(txt, f);
                e.ToolTipSize = new Size(sz.Width + 14, sz.Height + 10);
            };
            _toolTip.Draw += delegate(object s, DrawToolTipEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                e.Graphics.FillRectangle(Theme.CachedBrush(Theme.BgControl), e.Bounds);
                e.Graphics.DrawRectangle(Theme.CachedPen(Theme.AccentBlue, 1f), r);
                Font f = Theme.CachedUiFont(8.4f);
                Theme.DrawClearTypeText(e.Graphics, e.ToolTipText, f, e.Bounds, Theme.TextPrimary, Theme.BgControl,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }

        private void UpdateToolTipTexts()
        {
            if (_toolTip == null) return;
            _toolTip.SetToolTip(_btnRefresh, Core.LocalizationStrings.Get("tip.refresh"));
            _toolTip.SetToolTip(_btnExport, Core.LocalizationStrings.Get("tip.export"));
            _toolTip.SetToolTip(_btnShot, Core.LocalizationStrings.Get("tip.shot"));
            _toolTip.SetToolTip(_btnTheme, Core.LocalizationStrings.Get("tip.theme"));
            _toolTip.SetToolTip(_chkCircularity, Core.LocalizationStrings.Get("tip.circ"));
            _toolTip.SetToolTip(_btnResetCircularity, Core.LocalizationStrings.Get("tip.reset"));
            _toolTip.SetToolTip(_btnPulseRumble, Core.LocalizationStrings.Get("tip.pulse"));
        }

        private enum HudBackdropKind
        {
            None = 0,
            HudCard = 1
        }

        private sealed class HudPanel : Panel, IGradientBackdrop
        {
            private readonly HudBackdropKind _kind;

            public bool HasGradientBackdrop { get { return _kind != HudBackdropKind.None; } }
            public Color BackdropTop { get { return Theme.HudTop; } }
            public Color BackdropBottom { get { return Theme.HudBot; } }

            public HudPanel(HudBackdropKind kind)
            {
                _kind = kind;
                DoubleBuffered = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint
                       | ControlStyles.UserPaint
                       | ControlStyles.OptimizedDoubleBuffer
                       | ControlStyles.ResizeRedraw
                       | ControlStyles.SupportsTransparentBackColor, true);
            }
        }
    }
}
