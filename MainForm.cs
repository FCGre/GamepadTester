using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;
using GamepadTesterOffline.Models;
using GamepadTesterOffline.UI;

namespace GamepadTesterOffline
{
    public sealed partial class MainForm : Form
    {
        private readonly Timer _uiTimer;
        private readonly Timer _pulseTimer;
        private readonly Timer _plugDebounceTimer;
        private readonly Timer _dzSaveTimer;
        private TelemetryCoordinator _telemetry;
        private AlertBannerControl _alertBanner;
        private string _lastLostDeviceId = "";
        private DateTime _lastLostUtc = DateTime.MinValue;

        private List<DetectedDeviceInfo> _devices = new List<DetectedDeviceInfo>();
        private Core.DiagnosticsSession _session;
        private GamepadManager _gamepad { get { return _session != null ? _session.Gamepad : null; } }
        private AppSettings _settings { get { return _session != null ? _session.Settings : null; } }
        private IntPtr _devNotifyHandle = IntPtr.Zero;
        private string _lastDeviceSignature = "";
        private ToolTip _toolTip;
        private ControllerSnapshot _lastSnapshot = new ControllerSnapshot();
        private bool _suppressDeviceSelection;

        // Custom Dark Window Title Bar + Top Bar Controls
        private Control _winTitleBar;
        private HeaderBarControl _headerBar;
        private Control _topBar;
        private Label _lblAppTitle;
        private DarkComboBox _cmbDevices;
        private DarkButton _btnRefresh;
        private DarkButton _btnExport;
        private DarkButton _btnShot;
        private DarkButton _btnTheme;
        private DarkButton _btnLang;
        private Label _lblConnBadge;
        private Label _lblBatteryBadge;
        private Label _lblRateBadge;

        // Main Canvases
        private TableLayoutPanel _bodyGrid;
        private ControllerCanvas _controllerCanvas;
        private StickLabControl _stickLab;
        private StickRadarControl _leftStickRadar;
        private StickRadarControl _rightStickRadar;
        private DarkToggle _chkCircularity;
        private Label _lblDeadzone;
        private DarkSlider _trkDeadzone;
        private DarkButton _btnResetCircularity;
        private DarkButton _btnBaseline;
        private Panel _pnlTouchHost;
        private TouchAndImuControl _touchImuControl;

        // Bottom-Right Tabbed Workspace (forwarding references preserved for tests/telemetry)
        private DiagnosticsTabHost _tabHost;
        private HardwareLabControl _hardwareLab;
        private ButtonChecklistControl _checklistControl;
        private DeviceInfoControl _deviceInfoControl;
        private ProLabControl _proLabControl;
        private int _activeTab = 0;
        private bool _suppressDeadzoneSave;
        private bool _suppressHardwareFeedback;

        private DarkSlider _trkLeftRumble;
        private DarkSlider _trkRightRumble;
        private DarkButton _btnPulseRumble;
        private DarkButton _btnStopRumble;

        private Color _lightbarColor = Color.FromArgb(0, 112, 255);
        private byte _playerLedMask = 0x04;
        private DarkComboBox _cmbL2Mode;
        private DarkComboBox _cmbR2Mode;

        // Raw Telemetry Strip (retained for UI binding / diagnostics reflection)
        private Label _lblRawStats;

        public MainForm()
        {
            Text = "PlayStation & Xbox Gamepad Tester";
            Core.SystemCaps.AcquireTimerResolution();
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            Padding = new Padding(2);
            AutoScaleMode = AutoScaleMode.None;
            _session = new Core.DiagnosticsSession(AppSettings.Load());
            Theme.IsPersian = _settings.IsPersian;
            Theme.ApplyColorTheme(_settings.ColorThemeIndex);

            Rectangle wa = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
            int targetW = Math.Min(wa.Width - 20, Theme.ScalePx(1340));
            int targetH = Math.Min(wa.Height - 20, Theme.ScalePx(840));
            Size = new Size(Math.Max(860, targetW), Math.Max(620, targetH));
            MinimumSize = new Size(860, 620);
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.UiFont(9.5f);
            AutoScroll = false;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

            BuildUI();
            InitDarkToolTip();
            _chkCircularity.Checked = _settings.CircularityEnabled;
            _trkDeadzone.Value = Math.Max(0, Math.Min(25, _settings.DeadzonePercent));
            ApplyThemeColors();
            ApplyLocalization();
            SwitchBottomRightTab(_settings.ActiveTab);

            _uiTimer = new Timer { Interval = 16 }; // ~60 FPS
            _uiTimer.Tick += UiTimer_Tick;
            _uiTimer.Start();

            _pulseTimer = new Timer { Interval = 1000 };
            _pulseTimer.Tick += delegate
            {
                _pulseTimer.Stop();
                _trkLeftRumble.Value = 0;
                _trkRightRumble.Value = 0;
                if (_hardwareLab != null) _hardwareLab.UpdateRumbleLabels();
                PushHardwareFeedback();
            };

            _plugDebounceTimer = new Timer { Interval = 180 };
            _plugDebounceTimer.Tick += delegate
            {
                _plugDebounceTimer.Stop();
                RefreshDevices();
            };

            _dzSaveTimer = new Timer { Interval = 300 };
            _dzSaveTimer.Tick += delegate
            {
                _dzSaveTimer.Stop();
                if (_settings != null) _settings.Save();
            };

            RefreshDevices();
        }

        private void RefreshDevices()
        {
            RefreshDevices(false);
        }

        private void RefreshDevices(bool forceReconnect)
        {
            var prev = _cmbDevices.SelectedItem as DetectedDeviceInfo;
            string prevId = prev != null ? prev.Id : null;
            bool wasConnectedHealthy = _session != null && _session.IsConnected
                && _session.ActiveDevice != null
                && _lastSnapshot != null
                && _lastSnapshot.Connected;

            var newDevices = Core.DiagnosticsSession.EnumerateDevices();
            string newSig = Core.DiagnosticsSession.BuildDeviceSignature(newDevices);
            if (!forceReconnect && _cmbDevices.Items.Count == newDevices.Count
                && string.Equals(newSig, _lastDeviceSignature, StringComparison.Ordinal)
                && (wasConnectedHealthy || newDevices.Count == 0))
            {
                return;
            }

            _devices = newDevices;
            _lastDeviceSignature = newSig;

            _suppressDeviceSelection = true;
            if (_headerBar != null) _headerBar.SuppressDeviceSelection = true;
            try
            {
                _cmbDevices.Items.Clear();
                foreach (var d in _devices)
                    _cmbDevices.Items.Add(d);

                if (_devices.Count > 0)
                {
                    int pick = 0;
                    bool foundSameActive = false;
                    if (prevId != null)
                    {
                        for (int i = 0; i < _devices.Count; i++)
                        {
                            if (_devices[i].Id == prevId)
                            {
                                pick = i;
                                foundSameActive = (_session != null && _session.ActiveDevice != null && _session.ActiveDevice.Id == prevId);
                                break;
                            }
                        }
                    }
                    _cmbDevices.SelectedIndex = pick;

                    // Smart Hot-Plug: preserve active controller session if still connected & healthy
                    if (!forceReconnect && foundSameActive && wasConnectedHealthy)
                        return;
                }
                else
                {
                    DisconnectCurrent();
                    return;
                }
            }
            finally
            {
                _suppressDeviceSelection = false;
                if (_headerBar != null) _headerBar.SuppressDeviceSelection = false;
            }

            ConnectSelectedDevice();
        }

        private void ConnectSelectedDevice()
        {
            string prevActiveId = (_session != null && _session.ActiveDevice != null) ? _session.ActiveDevice.Id : null;
            DisconnectCurrent();
            if (_telemetry != null) _telemetry.ResetWarningMemory();

            var dev = _cmbDevices.SelectedItem as DetectedDeviceInfo;
            if (dev == null || _session == null)
            {
                ResetDiagnosticViews();
                return;
            }

            bool isQuickReconnect = !string.IsNullOrEmpty(dev.Id)
                && (string.Equals(dev.Id, _lastLostDeviceId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(dev.Id, prevActiveId, StringComparison.OrdinalIgnoreCase))
                && (DateTime.UtcNow - _lastLostUtc).TotalMilliseconds <= 2500.0;

            if (!isQuickReconnect)
                ResetDiagnosticViews();
            else if (_alertBanner != null)
                _alertBanner.ShowAlert(Core.LocalizationStrings.Get("err.reconnected_grace"), false, 3500);

            _lastLostDeviceId = "";

            string err;
            if (_session.Connect(dev, _lightbarColor.R, _lightbarColor.G, _lightbarColor.B, _playerLedMask, out err))
            {
                if (!isQuickReconnect && _alertBanner != null && _alertBanner.IsErrorBanner)
                    _alertBanner.Dismiss();
                PushHardwareFeedback();
            }
            else
            {
                string rawErr = err ?? "Failed to open controller.";
                string lower = rawErr.ToLowerInvariant();
                bool isLock = lower.Contains("sharing") || lower.Contains("access") || lower.Contains("use") || lower.Contains("32") || lower.Contains("5");
                string displayMsg = isLock
                    ? Core.LocalizationStrings.Get("err.hid_locked_generic")
                    : string.Format(Core.LocalizationStrings.Get("err.hid_open_fmt"), rawErr);
                if (_alertBanner != null)
                    _alertBanner.ShowAlert(displayMsg, true, 10000);
            }
        }

        private void ResetDiagnosticViews()
        {
            _checklistControl.ResetChecklist();
            _deviceInfoControl.ResetTracking();
            _leftStickRadar.ResetCircularity();
            _rightStickRadar.ResetCircularity();
            _proLabControl.ResetTelemetry();
        }

        private void DisconnectCurrent()
        {
            if (_session != null)
                _session.Disconnect(_lightbarColor.R, _lightbarColor.G, _lightbarColor.B, _playerLedMask);
        }

        private void PushHardwareFeedback()
        {
            if (_suppressHardwareFeedback) return;
            if (_hardwareLab == null || _session == null) return;
            _lightbarColor = _hardwareLab.LightbarColor;
            _playerLedMask = _hardwareLab.PlayerLedMask;
            byte lRumble = (byte)_trkLeftRumble.Value;
            byte rRumble = (byte)_trkRightRumble.Value;
            AdaptiveTriggerMode lMode, rMode;
            byte strength;
            _hardwareLab.GetTriggerSettings(out lMode, out rMode, out strength);

            _session.SendFeedback(
                lRumble, rRumble,
                _lightbarColor.R, _lightbarColor.G, _lightbarColor.B,
                _playerLedMask,
                lMode, strength,
                rMode, strength);
        }

        private void UiTimer_Tick(object sender, EventArgs e)
        {
            double[] intervals;
            int nIntervals;
            ControllerSnapshot snap = _session.Poll(out intervals, out nIntervals);
            _lastSnapshot = snap;

            if (snap.ConnectionLost)
            {
                if (_session != null && _session.ActiveDevice != null && !string.IsNullOrEmpty(_session.ActiveDevice.Id))
                {
                    _lastLostDeviceId = _session.ActiveDevice.Id;
                    _lastLostUtc = DateTime.UtcNow;
                }
                _lastDeviceSignature = "";
                if (_plugDebounceTimer != null && !_plugDebounceTimer.Enabled)
                    _plugDebounceTimer.Start();
            }

            bool minimized = (WindowState == FormWindowState.Minimized);
            int targetInterval = Core.SystemCaps.GetRecommendedUiIntervalMs(minimized, snap.Connected);
            if (_uiTimer.Interval != targetInterval)
                _uiTimer.Interval = targetInterval;

            if (minimized)
                return;

            if (_telemetry != null)
                _telemetry.ProcessFrame(snap, intervals, nIntervals, _activeTab, _lightbarColor, (byte)_trkLeftRumble.Value, (byte)_trkRightRumble.Value);

            int savedDz;
            if (_session.TryResolveNewMacDeadzone(snap, out savedDz) && _trkDeadzone.Value != savedDz)
            {
                _suppressDeadzoneSave = true;
                try
                {
                    _trkDeadzone.Value = savedDz;
                }
                finally
                {
                    _suppressDeadzoneSave = false;
                }
            }
        }

        private int ComputeCurrentHealthScore()
        {
            int lCov, rCov;
            double lErr = _leftStickRadar.ComputeAvgCircularityErrorPercent(out lCov);
            double rErr = _rightStickRadar.ComputeAvgCircularityErrorPercent(out rCov);
            return Core.ControllerHealthScorer.ComputeHealthScore(
                lErr, lCov, rErr, rCov,
                _leftStickRadar.MaxRestingDrift, _rightStickRadar.MaxRestingDrift,
                _checklistControl.TotalChatterCount, _proLabControl.PollingDropCount);
        }

        private ReportExportData BuildCurrentReportData()
        {
            var s = _lastSnapshot ?? new ControllerSnapshot();
            int lCov, rCov;
            double lErr = _leftStickRadar.ComputeAvgCircularityErrorPercent(out lCov);
            double rErr = _rightStickRadar.ComputeAvgCircularityErrorPercent(out rCov);

            return Core.DiagnosticsSession.BuildReportData(
                s,
                _deviceInfoControl.GetAuthenticityVerdict(s),
                _checklistControl.GetChatterSummary(),
                lErr, lCov, _leftStickRadar.MaxRestingDrift, _leftStickRadar.RestingJitter, _leftStickRadar.CopySectorRadii(),
                rErr, rCov, _rightStickRadar.MaxRestingDrift, _rightStickRadar.RestingJitter, _rightStickRadar.CopySectorRadii(),
                _checklistControl.MaxL2, _checklistControl.MaxR2,
                _checklistControl.TestedCount, _checklistControl.TotalCount,
                _checklistControl.TotalChatterCount, _proLabControl.PollingDropCount);
        }

        private void ExportHealthReport()
        {
            WindowActions.ExportHealthReport(this, BuildCurrentReportData(), ShowStatusBanner);
        }

        private void ShowStatusBanner(string msg, bool isError)
        {
            if (_alertBanner != null)
                _alertBanner.ShowAlert(msg, isError, 5000);
        }

        private void ExportShopReceipt()
        {
            var data = BuildCurrentReportData();
            string mac = data.Snapshot != null && data.Snapshot.HardwareInfo != null ? data.Snapshot.HardwareInfo.MacAddress : null;
            string html = ReportExporter.BuildThermalReceiptHtml(data, ShopHistoryLogger.FindLatestByMac(mac));
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = Core.LocalizationStrings.Get("dlg.receipt_title");
                dlg.Filter = "Printable Shop Receipt (*.receipt.html)|*.receipt.html";
                dlg.FileName = string.Format("Receipt_{0:yyyyMMdd_HHmm}.receipt.html", DateTime.Now);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    System.IO.File.WriteAllText(dlg.FileName, html, System.Text.Encoding.UTF8);
                    try { System.Diagnostics.Process.Start(dlg.FileName); } catch { }
                }
            }
        }

        private void CycleTheme()
        {
            Theme.CycleColorTheme();
            if (_settings != null)
            {
                _settings.ColorThemeIndex = Theme.ColorThemeIndex;
                _settings.Save();
            }
            ApplyThemeColors();
        }

        private void ApplyThemeColors()
        {
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            if (_bodyGrid != null) _bodyGrid.BackColor = Theme.BgWindow;

            _lblAppTitle.ForeColor = Theme.AccentBlue;
            _chkCircularity.ForeColor = Theme.TextPrimary;
            _lblDeadzone.ForeColor = Theme.TextSecondary;
            _lblRawStats.ForeColor = Theme.TextSecondary;

            _lblRawStats.BackColor = Theme.WaveBg;
            _proLabControl.BackColor = Theme.BgWindow;
            ApplyViewHierarchyTheme(this);
            if (_headerBar != null) _headerBar.UpdateTelemetry(_lastSnapshot);
            SwitchBottomRightTab(_activeTab);
            if (_winTitleBar != null) _winTitleBar.Invalidate();
            ApplyDwmWindowTheme();
            Invalidate(true);
        }

        private static void ApplyViewHierarchyTheme(Control root)
        {
            if (root == null) return;
            foreach (Control child in root.Controls)
            {
                var tv = child as IThemeableView;
                if (tv != null)
                    tv.ApplyTheme();
                if (child.HasChildren)
                    ApplyViewHierarchyTheme(child);
            }
        }

        private static void ApplyViewHierarchyLocalization(Control root)
        {
            if (root == null) return;
            foreach (Control child in root.Controls)
            {
                var lv = child as ILocalizableView;
                if (lv != null)
                    lv.ApplyLocalization();
                if (child.HasChildren)
                    ApplyViewHierarchyLocalization(child);
            }
        }

        private void ApplyDwmWindowTheme()
        {
            if (!IsHandleCreated) return;
            try
            {
                int dark = Theme.IsLightTheme ? 0 : 1;
                NativeMethods.DwmSetWindowAttribute(Handle, 20, ref dark, 4); // DWMWA_USE_IMMERSIVE_DARK_MODE
            }
            catch { }
            try
            {
                int corner = 2; // DWMWCP_ROUND on Win11
                NativeMethods.DwmSetWindowAttribute(Handle, 33, ref corner, 4);
            }
            catch { }
            try
            {
                int bgr = (Theme.AccentIndigo.B << 16) | (Theme.AccentIndigo.G << 8) | Theme.AccentIndigo.R;
                NativeMethods.DwmSetWindowAttribute(Handle, 34, ref bgr, 4); // DWMWA_BORDER_COLOR on Win11
            }
            catch { }
        }

        private void SaveScreenshotPng()
        {
            Control overlay = (_controllerCanvas != null && _controllerCanvas.IsWeb3DActive) ? (Control)_controllerCanvas : null;
            WindowActions.SaveScreenshotPng(this, ShowStatusBanner, overlay);
        }

        private void LogShopHistoryEntry()
        {
            var s = _lastSnapshot ?? new ControllerSnapshot();
            int lCov, rCov;
            double lErr = _leftStickRadar.ComputeAvgCircularityErrorPercent(out lCov);
            double rErr = _rightStickRadar.ComputeAvgCircularityErrorPercent(out rCov);
            string mac = (s.HardwareInfo != null && !string.IsNullOrEmpty(s.HardwareInfo.MacAddress)) ? s.HardwareInfo.MacAddress : "--";

            ShopHistoryLogger.AppendEntry(new ShopHistoryEntry
            {
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Model = s.Connected ? s.Kind.ToString() : "Disconnected",
                Mac = mac,
                LeftErr = string.Format("{0:0.0}%", lErr),
                RightErr = string.Format("{0:0.0}%", rErr),
                LeftDrift = string.Format("{0:0.000}", _leftStickRadar.MaxRestingDrift),
                RightDrift = string.Format("{0:0.000}", _rightStickRadar.MaxRestingDrift),
                Buttons = string.Format("{0}/{1}", _checklistControl.TestedCount, _checklistControl.TotalCount),
                Chatter = _checklistControl.TotalChatterCount.ToString(),
                Status = _proLabControl.SelectedStatus,
                Notes = s.Transport.ToString()
            });
            _proLabControl.RefreshHistory();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F1)
            {
                ShowStatusBanner(Core.LocalizationStrings.Get("help.shortcuts"), false);
                return true;
            }
            if (keyData == Keys.F5)
            {
                RefreshDevices();
                return true;
            }
            if (keyData == Keys.R)
            {
                _leftStickRadar.ResetCircularity();
                _rightStickRadar.ResetCircularity();
                _checklistControl.ResetChecklist();
                _proLabControl.ResetTelemetry();
                if (_session != null) _session.RecenterSticks();
                if (_controllerCanvas != null) _controllerCanvas.Recenter3D();
                return true;
            }
            if (keyData == Keys.C)
            {
                _chkCircularity.Checked = !_chkCircularity.Checked;
                return true;
            }
            if (keyData == Keys.T)
            {
                CycleTheme();
                return true;
            }
            if (keyData == (Keys.Control | Keys.S) || keyData == (Keys.Control | Keys.E))
            {
                ExportHealthReport();
                return true;
            }
            if (keyData == (Keys.Control | Keys.L))
            {
                if (_btnLang != null) _btnLang.PerformClick();
                return true;
            }
            if (keyData == (Keys.Control | Keys.D1) || keyData == (Keys.Control | Keys.NumPad1)) { SwitchBottomRightTab(0); return true; }
            if (keyData == (Keys.Control | Keys.D2) || keyData == (Keys.Control | Keys.NumPad2)) { SwitchBottomRightTab(1); return true; }
            if (keyData == (Keys.Control | Keys.D3) || keyData == (Keys.Control | Keys.NumPad3)) { SwitchBottomRightTab(2); return true; }
            if (keyData == (Keys.Control | Keys.D4) || keyData == (Keys.Control | Keys.NumPad4)) { SwitchBottomRightTab(3); return true; }
            if (keyData == Keys.F12)
            {
                SaveScreenshotPng();
                return true;
            }
            if (keyData == Keys.Space && !DarkComboBox.IsAnyPopupOpen && !_cmbDevices.DroppedDown && !_cmbL2Mode.DroppedDown && !_cmbR2Mode.DroppedDown)
            {
                if (_btnPulseRumble != null && _btnPulseRumble.Enabled)
                    _btnPulseRumble.PerformClick();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x00020000 | 0x00010000 | 0x00080000; // WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDwmWindowTheme();
            try
            {
                if (_devNotifyHandle == IntPtr.Zero)
                {
                    Guid hidGuid;
                    NativeMethods.HidD_GetHidGuid(out hidGuid);
                    var dbi = new NativeMethods.DEV_BROADCAST_DEVICEINTERFACE
                    {
                        dbcc_size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.DEV_BROADCAST_DEVICEINTERFACE)),
                        dbcc_devicetype = NativeMethods.DBT_DEVTYP_DEVICEINTERFACE,
                        dbcc_classguid = hidGuid
                    };
                    _devNotifyHandle = NativeMethods.RegisterDeviceNotification(Handle, ref dbi, NativeMethods.DEVICE_NOTIFY_WINDOW_HANDLE);
                }
            }
            catch { }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_controllerCanvas != null)
                _controllerCanvas.SetRenderActive(WindowState != FormWindowState.Minimized);
            Padding targetPad = (WindowState == FormWindowState.Maximized) ? Padding.Empty : new Padding(2);
            if (Padding != targetPad)
                Padding = targetPad;
            if (_bodyGrid != null)
            {
                bool compactH = ClientSize.Height < 710;
                bool compactW = ClientSize.Width < 980;
                Padding gridPad = compactW ? new Padding(6) : new Padding(10);
                if (_bodyGrid.Padding != gridPad)
                    _bodyGrid.Padding = gridPad;
                if (_bodyGrid.RowStyles.Count >= 2)
                {
                    float topPct = compactH ? 50f : 53f;
                    float botPct = 100f - topPct;
                    if (Math.Abs(_bodyGrid.RowStyles[0].Height - topPct) > 0.1f)
                    {
                        _bodyGrid.RowStyles[0].Height = topPct;
                        _bodyGrid.RowStyles[1].Height = botPct;
                    }
                }
            }
            if (_winTitleBar != null)
                _winTitleBar.Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (WindowState != FormWindowState.Maximized && Width > 4 && Height > 4)
            {
                e.Graphics.DrawRectangle(Theme.CachedPen(Theme.Border, 1f), 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_GETMINMAXINFO = 0x0024;
            const int WM_DISPLAYCHANGE = 0x007E;
            const int WM_NCHITTEST = 0x0084;
            const int WM_POWERBROADCAST = 0x0218;
            const int WM_DEVICECHANGE = 0x0219;
            const int WM_DPICHANGED = 0x02E0;

            if (m.Msg == WM_GETMINMAXINFO)
            {
                var mmi = (NativeMethods.MINMAXINFO)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(NativeMethods.MINMAXINFO));
                IntPtr hMon = NativeMethods.MonitorFromWindow(Handle, 2); // MONITOR_DEFAULTTONEAREST
                if (hMon != IntPtr.Zero)
                {
                    var mi = new NativeMethods.MONITORINFO();
                    mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
                    if (NativeMethods.GetMonitorInfo(hMon, ref mi))
                    {
                        mmi.ptMaxPosition.X = Math.Abs(mi.rcWork.Left - mi.rcMonitor.Left);
                        mmi.ptMaxPosition.Y = Math.Abs(mi.rcWork.Top - mi.rcMonitor.Top);
                        mmi.ptMaxSize.X = Math.Abs(mi.rcWork.Right - mi.rcWork.Left);
                        mmi.ptMaxSize.Y = Math.Abs(mi.rcWork.Bottom - mi.rcWork.Top);
                    }
                }
                mmi.ptMinTrackSize.X = Theme.ScalePx(860);
                mmi.ptMinTrackSize.Y = Theme.ScalePx(620);
                System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, m.LParam, true);
                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_NCHITTEST && WindowState != FormWindowState.Maximized)
            {
                base.WndProc(ref m);
                if (m.Result == (IntPtr)1) // HTCLIENT
                {
                    long lp = m.LParam.ToInt64();
                    int sx = (short)(lp & 0xFFFF);
                    int sy = (short)((lp >> 16) & 0xFFFF);
                    Point pt = PointToClient(new Point(sx, sy));
                    const int grip = 6;
                    bool left = pt.X < grip;
                    bool right = pt.X >= Width - grip;
                    bool top = pt.Y < grip;
                    bool bot = pt.Y >= Height - grip;

                    if (top && left) { m.Result = (IntPtr)13; return; }      // HTTOPLEFT
                    if (top && right) { m.Result = (IntPtr)14; return; }     // HTTOPRIGHT
                    if (bot && left) { m.Result = (IntPtr)16; return; }      // HTBOTTOMLEFT
                    if (bot && right) { m.Result = (IntPtr)17; return; }     // HTBOTTOMRIGHT
                    if (left) { m.Result = (IntPtr)10; return; }             // HTLEFT
                    if (right) { m.Result = (IntPtr)11; return; }            // HTRIGHT
                    if (top) { m.Result = (IntPtr)12; return; }              // HTTOP
                    if (bot) { m.Result = (IntPtr)15; return; }              // HTBOTTOM
                }
                return;
            }

            if (m.Msg == WM_DEVICECHANGE && _plugDebounceTimer != null)
            {
                int wp = m.WParam.ToInt32();
                // React only to device arrival (0x8000), removal (0x8004), or topology change (0x0007)
                if (wp == 0x8000 || wp == 0x8004 || wp == 0x0007)
                {
                    _plugDebounceTimer.Stop();
                    _plugDebounceTimer.Start();
                }
            }
            else if (m.Msg == WM_DPICHANGED && IsHandleCreated)
            {
                Theme.InitializeDpi();
                ApplyLocalization();
                Invalidate(true);
            }
            else if (m.Msg == WM_POWERBROADCAST)
            {
                Core.SystemCaps.SyncPowerProfile();
            }
            else if (m.Msg == WM_DISPLAYCHANGE)
            {
                Core.SystemCaps.RefreshDisplayMetrics();
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_uiTimer != null) _uiTimer.Stop();
            _pulseTimer.Stop();
            _plugDebounceTimer.Stop();
            if (_dzSaveTimer != null) _dzSaveTimer.Stop();
            Core.SystemCaps.ReleaseTimerResolution();
            if (_settings != null) _settings.Save();
            DisconnectCurrent();
            try
            {
                if (_devNotifyHandle != IntPtr.Zero)
                {
                    NativeMethods.UnregisterDeviceNotification(_devNotifyHandle);
                    _devNotifyHandle = IntPtr.Zero;
                }
            }
            catch { }
            if (_session != null) _session.Dispose();
            if (_proLabControl != null)
                _proLabControl.Dispose();
            if (_toolTip != null)
                _toolTip.Dispose();
            base.OnFormClosing(e);
        }
    }
}
