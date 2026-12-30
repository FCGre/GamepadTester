using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    public sealed class ProLabControl : UserControl, ICustomChildBackdrop, IThemeableView, ILocalizableView
    {
        private readonly AudioTester _audio = new AudioTester();
        private readonly PollingMetricsEngine _polling = new PollingMetricsEngine();
        private readonly double[] _plotSamples = new double[PollingMetricsEngine.Capacity];
        private PointF[] _ptsScratch;
        private PointF[] _polyScratch;
        private long _lastPacketCount = -1;

        private int _lSteps;
        private int _rSteps;
        private double _lAxial;
        private double _rAxial;
        private float _micPeakSmoothed;
        private float _micPeakHold;
        private bool _ctrlSpkTesting;
        private string _audioStatusNote;
        private string _currentMac = "--";
        private ShopHistoryEntry _prevMacVisit;
        private bool _filterByCurrentMac;
        private bool _statusPass = true;
        private int _healthScore = 100;

        private List<ShopHistoryEntry> _history = new List<ShopHistoryEntry>();
        private int _historyScrollOffset;

        private readonly DarkComboBox _cbMic;
        private readonly DarkComboBox _cbSpk;
        private readonly DarkButton _btnMic;
        private readonly DarkButton _btnTone;
        private readonly DarkButton _btnCtrlSpk;
        private readonly DarkButton _btnRescan;
        private readonly DarkButton _btnStatus;
        private readonly DarkButton _btnLog;
        private readonly DarkButton _btnFilter;
        private readonly DarkButton _btnCsv;
        private readonly DarkButton _btnReceipt;
        private readonly DarkButton _btnClear;

        public string SelectedStatus { get { return _statusPass ? "PASS" : "FAIL"; } }
        public int PollingDropCount { get { return _polling.DropCount; } }

        public void SetHealthScore(int score)
        {
            _healthScore = Math.Max(0, Math.Min(100, score));
        }

        // Card bounds computed in LayoutChildren
        private Rectangle _rectTopLeft;
        private Rectangle _rectTopRight;
        private Rectangle _rectAudio;
        private Rectangle _rectHistory;
        private Rectangle _rectVuBar;

        public event EventHandler RequestLogHistory;
        public event EventHandler RequestReceiptExport;
        public event Action<bool> RequestSpeakerRoute;

        public ProLabControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.BgWindow;

            _cbMic = new DarkComboBox { Font = Theme.UiFont(8f), DropDownStyle = ComboBoxStyle.DropDownList };
            _cbSpk = new DarkComboBox { Font = Theme.UiFont(8f), DropDownStyle = ComboBoxStyle.DropDownList };

            _btnMic = new DarkButton { BaseBackColor = Theme.AccentIndigo, BackColor = Theme.AccentIndigo, Font = Theme.UiFont(8f, FontStyle.Bold) };
            _btnTone = new DarkButton { Font = Theme.UiFont(7.8f, FontStyle.Bold) };
            _btnCtrlSpk = new DarkButton { BaseBackColor = Theme.AccentIndigo, BackColor = Theme.AccentIndigo, Font = Theme.UiFont(7.8f, FontStyle.Bold) };
            _btnRescan = new DarkButton { Font = Theme.UiFont(8f) };
            _btnStatus = new DarkButton { Font = Theme.UiFont(7.8f, FontStyle.Bold) };
            _btnLog = new DarkButton { BaseBackColor = Theme.AccentIndigo, BackColor = Theme.AccentIndigo, Font = Theme.UiFont(8f, FontStyle.Bold) };
            _btnFilter = new DarkButton { Font = Theme.UiFont(7.8f) };
            _btnCsv = new DarkButton { Font = Theme.UiFont(7.8f) };
            _btnReceipt = new DarkButton { Font = Theme.UiFont(7.8f) };
            _btnClear = new DarkButton { Font = Theme.UiFont(7.8f) };

            _btnMic.Click += BtnMic_Click;
            _btnTone.Click += BtnTone_Click;
            _btnCtrlSpk.Click += BtnCtrlSpk_Click;
            _btnRescan.Click += delegate { RefreshAudioDevices(); };
            _btnStatus.Click += delegate
            {
                _statusPass = !_statusPass;
                UpdateLocalizedLabels();
            };
            _btnLog.Click += delegate
            {
                if (RequestLogHistory != null)
                    RequestLogHistory(this, EventArgs.Empty);
            };
            _btnFilter.Click += delegate
            {
                _filterByCurrentMac = !_filterByCurrentMac;
                RefreshHistory();
                UpdateLocalizedLabels();
            };
            _btnCsv.Click += BtnCsv_Click;
            _btnReceipt.Click += delegate
            {
                if (RequestReceiptExport != null)
                    RequestReceiptExport(this, EventArgs.Empty);
            };
            _btnClear.Click += delegate
            {
                ShopHistoryLogger.ClearAll();
                RefreshHistory();
            };

            Controls.AddRange(new Control[] { _cbMic, _cbSpk, _btnMic, _btnTone, _btnCtrlSpk, _btnRescan, _btnStatus, _btnLog, _btnFilter, _btnCsv, _btnReceipt, _btnClear });

            RefreshAudioDevices();
            RefreshHistory();
            UpdateLocalizedLabels();
            Resize += delegate { LayoutChildren(); };
            LayoutChildren();
        }

        public void UpdateLocalizedLabels()
        {
            Font f8 = Theme.CachedUiFont(8f);
            Font f8b = Theme.CachedUiFont(8f, FontStyle.Bold);
            Font f76b = Theme.CachedUiFont(7.6f, FontStyle.Bold);
            SuspendLayout();
            try
            {
                _cbMic.Font = f8;
                _cbSpk.Font = f8;
                _btnMic.Font = f8b;
                _btnTone.Font = f76b;
                _btnCtrlSpk.Font = f76b;
                _btnRescan.Font = f8;
                _btnStatus.Font = f76b;
                _btnLog.Font = f8b;
                _btnFilter.Font = f8;
                _btnCsv.Font = f8;
                _btnReceipt.Font = f8;
                _btnClear.Font = f8;

                _btnMic.Text = _audio.IsMicActive
                    ? LocalizationStrings.Get("pro.stop_mic")
                    : LocalizationStrings.Get("pro.mic_test");
                Color micBg = _audio.IsMicActive ? Color.FromArgb(185, 28, 28) : Theme.AccentIndigo;
                _btnMic.BaseBackColor = micBg;
                _btnMic.BackColor = micBg;
                _btnLog.BaseBackColor = Theme.AccentIndigo;
                _btnLog.BackColor = Theme.AccentIndigo;

                Color stBg = _statusPass ? Color.FromArgb(16, 86, 56) : Color.FromArgb(148, 28, 48);
                _btnStatus.BaseBackColor = stBg;
                _btnStatus.BackColor = stBg;
                _btnStatus.Text = _statusPass ? "PASS" : "FAIL";

                Color spkBg = _ctrlSpkTesting ? Color.FromArgb(16, 130, 88) : Theme.AccentIndigo;
                _btnCtrlSpk.BaseBackColor = spkBg;
                _btnCtrlSpk.BackColor = spkBg;

                _btnTone.Text = LocalizationStrings.Get("pro.jack_lr");
                _btnCtrlSpk.Text = _ctrlSpkTesting
                    ? LocalizationStrings.Get("pro.playing")
                    : LocalizationStrings.Get("pro.ctrl_spk");
                _btnRescan.Text = "↻";
                _btnLog.Text = LocalizationStrings.Get("pro.log_add");
                _btnFilter.Text = _filterByCurrentMac
                    ? LocalizationStrings.Get("pro.filter_mac")
                    : LocalizationStrings.Get("pro.filter_all");
                _btnCsv.Text = "CSV";
                _btnReceipt.Text = LocalizationStrings.Get("pro.receipt");
                _btnClear.Text = LocalizationStrings.Get("pro.clear");
                LayoutChildren();
            }
            finally
            {
                ResumeLayout(false);
            }
            Invalidate();
        }

        public bool TryGetChildBackdropBounds(Control child, out Rectangle cardBounds, out Color topColor, out Color botColor)
        {
            topColor = Theme.HudTop;
            botColor = Theme.HudBot;
            if (child == _cbMic || child == _cbSpk || child == _btnMic || child == _btnTone || child == _btnCtrlSpk || child == _btnRescan)
            {
                cardBounds = _rectAudio;
                return _rectAudio.Height > 0;
            }
            if (child == _btnStatus || child == _btnLog || child == _btnFilter || child == _btnCsv || child == _btnReceipt || child == _btnClear)
            {
                cardBounds = _rectHistory;
                return _rectHistory.Height > 0;
            }
            cardBounds = ClientRectangle;
            return false;
        }

        public void ApplyTheme()
        {
            ApplyThemeRefresh();
        }

        public void ApplyLocalization()
        {
            UpdateLocalizedLabels();
        }

        public void ApplyThemeRefresh()
        {
            BackColor = Theme.BgWindow;
            _btnMic.BaseBackColor = Theme.AccentIndigo;
            _btnCtrlSpk.BaseBackColor = Theme.AccentIndigo;
            _btnLog.BaseBackColor = Theme.AccentIndigo;
            _btnTone.BaseBackColor = Theme.BgControl;
            _btnRescan.BaseBackColor = Theme.BgControl;
            _btnStatus.BaseBackColor = Theme.BgControl;
            _btnFilter.BaseBackColor = Theme.BgControl;
            _btnCsv.BaseBackColor = Theme.BgControl;
            _btnReceipt.BaseBackColor = Theme.BgControl;
            _btnClear.BaseBackColor = Theme.BgControl;
            Invalidate(true);
        }

        public void RefreshAudioDevices()
        {
            _cbMic.Items.Clear();
            var mics = AudioTester.GetInputDevices();
            int micSelect = 0;
            for (int i = 0; i < mics.Count; i++)
            {
                _cbMic.Items.Add(mics[i]);
                if (mics[i].IsControllerAudio) micSelect = i;
            }
            if (_cbMic.Items.Count > 0)
                _cbMic.SelectedIndex = micSelect;
            else
                _cbMic.Items.Add(LocalizationStrings.Get("pro.no_mic"));
            if (_cbMic.SelectedIndex < 0 && _cbMic.Items.Count > 0) _cbMic.SelectedIndex = 0;

            _cbSpk.Items.Clear();
            var spks = AudioTester.GetOutputDevices();
            int spkSelect = 0;
            for (int i = 0; i < spks.Count; i++)
            {
                _cbSpk.Items.Add(spks[i]);
                if (spks[i].IsControllerAudio) spkSelect = i;
            }
            if (_cbSpk.Items.Count > 0)
                _cbSpk.SelectedIndex = spkSelect;
            else
                _cbSpk.Items.Add(LocalizationStrings.Get("pro.no_spk"));
            if (_cbSpk.SelectedIndex < 0 && _cbSpk.Items.Count > 0) _cbSpk.SelectedIndex = 0;
        }

        public void RefreshHistory()
        {
            _historyScrollOffset = 0;
            string macFilter = _filterByCurrentMac ? _currentMac : null;
            _history = ShopHistoryLogger.LoadRecent(20, macFilter);
            _prevMacVisit = ShopHistoryLogger.FindLatestByMac(_currentMac);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_rectHistory.Contains(e.Location) && _history.Count > 1)
            {
                int delta = e.Delta < 0 ? 1 : -1;
                int next = Math.Max(0, Math.Min(_history.Count - 1, _historyScrollOffset + delta));
                if (next != _historyScrollOffset)
                {
                    _historyScrollOffset = next;
                    Invalidate(_rectHistory);
                }
            }
        }

        public void ResetTelemetry()
        {
            _polling.Reset();
            _lastPacketCount = -1;
            if (Visible) Invalidate();
        }

        public void UpdateTelemetry(ControllerSnapshot snap, int lSteps, double lAxial, int rSteps, double rAxial)
        {
            UpdateTelemetry(snap, null, 0, lSteps, lAxial, rSteps, rAxial);
        }

        public void UpdateTelemetry(ControllerSnapshot snap, double[] rawIntervals, int rawCount, int lSteps, double lAxial, int rSteps, double rAxial)
        {
            _lSteps = lSteps;
            _rSteps = rSteps;
            _lAxial = lAxial;
            _rAxial = rAxial;

            if (snap != null && snap.HardwareInfo != null && !string.IsNullOrEmpty(snap.HardwareInfo.MacAddress))
            {
                if (!string.Equals(_currentMac, snap.HardwareInfo.MacAddress, StringComparison.OrdinalIgnoreCase))
                {
                    _currentMac = snap.HardwareInfo.MacAddress;
                    _prevMacVisit = ShopHistoryLogger.FindLatestByMac(_currentMac);
                    if (_filterByCurrentMac)
                        RefreshHistory();
                }
            }

            if (rawIntervals != null && rawCount > 0)
            {
                for (int i = 0; i < rawCount; i++)
                    _polling.PushInterval(rawIntervals[i]);
                if (snap != null) _lastPacketCount = snap.PacketCount;
            }
            else if (snap != null && snap.Connected && snap.PacketCount != _lastPacketCount)
            {
                _lastPacketCount = snap.PacketCount;
                _polling.PushInterval(snap.IntervalMs);
            }

            float rawPeak = _audio.IsMicActive ? _audio.GetMicPeak() : 0f;
            _micPeakSmoothed = Math.Max(rawPeak, _micPeakSmoothed * 0.80f);
            if (_micPeakSmoothed < 0.005f) _micPeakSmoothed = 0f;
            _micPeakHold = Math.Max(_micPeakSmoothed, _micPeakHold * 0.96f);
            if (_micPeakHold < 0.01f) _micPeakHold = 0f;

            if (Visible) Invalidate();
        }

        private void BtnMic_Click(object sender, EventArgs e)
        {
            if (_audio.IsMicActive)
            {
                _audio.StopMicMonitor();
            }
            else
            {
                var item = _cbMic.SelectedItem as AudioDeviceItem;
                if (item != null)
                    _audio.StartMicMonitor(item.DeviceId);
            }
            UpdateLocalizedLabels();
        }

        private void BtnTone_Click(object sender, EventArgs e)
        {
            var item = _cbSpk.SelectedItem as AudioDeviceItem;
            if (item != null)
                AudioTester.PlayStereoTestToneAsync(item.DeviceId);
        }

        private void BtnCtrlSpk_Click(object sender, EventArgs e)
        {
            if (_ctrlSpkTesting) return;
            RefreshAudioDevices();
            uint? targetId = null;
            var sel = _cbSpk.SelectedItem as AudioDeviceItem;
            if (sel != null && sel.IsControllerAudio)
                targetId = sel.DeviceId;
            else
                targetId = AudioTester.FindControllerOutputDeviceId();

            if (!targetId.HasValue)
            {
                _audioStatusNote = "USB Audio N/A";
                Invalidate();
                return;
            }

            _ctrlSpkTesting = true;
            _audioStatusNote = "SPK TEST";
            UpdateLocalizedLabels();

            AudioTester.PlayControllerSpeakerTestAsync(
                targetId.Value,
                delegate(bool enable)
                {
                    if (RequestSpeakerRoute != null)
                        RequestSpeakerRoute(enable);
                },
                delegate
                {
                    try
                    {
                        if (!IsDisposed && IsHandleCreated)
                        {
                            BeginInvoke((Action)delegate
                            {
                                _ctrlSpkTesting = false;
                                _audioStatusNote = null;
                                UpdateLocalizedLabels();
                            });
                        }
                    }
                    catch { }
                });
        }

        private void BtnCsv_Click(object sender, EventArgs e)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = LocalizationStrings.Get("pro.csv_title");
                dlg.Filter = "CSV Spreadsheet (*.csv)|*.csv";
                dlg.FileName = string.Format("ShopHistory_{0:yyyyMMdd_HHmm}.csv", DateTime.Now);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    ShopHistoryLogger.ExportCsv(dlg.FileName, _filterByCurrentMac ? _currentMac : null);
                }
            }
        }

        private void LayoutChildren()
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 40 || h < 40) return;

            int pad = 5;
            int topH = Math.Max(64, Math.Min(138, (int)(h * 0.40)));
            int rightW = Math.Max(148, Math.Min(280, (int)(w * 0.36)));
            int leftW = Math.Max(130, w - rightW - pad * 3);

            _rectTopLeft = new Rectangle(pad, pad, leftW, topH);
            _rectTopRight = new Rectangle(_rectTopLeft.Right + pad, pad, Math.Max(100, w - _rectTopLeft.Right - pad * 2), topH);

            int botY = _rectTopLeft.Bottom + pad;
            int botH = Math.Max(78, h - botY - pad);
            int halfW = Math.Max(120, (w - pad * 3) / 2);

            _rectAudio = new Rectangle(pad, botY, halfW, botH);
            _rectHistory = new Rectangle(_rectAudio.Right + pad, botY, Math.Max(120, w - _rectAudio.Right - pad * 2), botH);

            // Controls inside _rectAudio (responsive spacing across compact 720p and tall 1080p viewports)
            int ax = _rectAudio.X + 7;
            int aw = _rectAudio.Width - 14;
            int btnW = Math.Min(92, Math.Max(64, (int)(aw * 0.33)));
            int rescanW = 24;

            bool tallAudio = _rectAudio.Height >= 112;
            int rowH = _rectAudio.Height >= 100 ? 22 : (_rectAudio.Height >= 90 ? 20 : 19);
            int vuH = tallAudio ? 7 : 5;
            int row1Y = _rectAudio.Y + (tallAudio ? 26 : 23);
            int micComboW = Math.Max(50, aw - btnW - 5);
            if (Theme.IsPersian)
            {
                _btnMic.SetBounds(ax, row1Y, btnW, rowH);
                _cbMic.SetBounds(_btnMic.Right + 5, row1Y, micComboW, rowH);
            }
            else
            {
                _cbMic.SetBounds(ax, row1Y, micComboW, rowH);
                _btnMic.SetBounds(_cbMic.Right + 5, row1Y, btnW, rowH);
            }

            int vuGap = tallAudio ? 6 : 3;
            _rectVuBar = new Rectangle(ax, row1Y + rowH + vuGap, aw, vuH);

            int row2Y = Math.Min(_rectAudio.Bottom - rowH - (tallAudio ? 8 : 4), _rectVuBar.Bottom + (tallAudio ? 8 : 4));
            int jackW = Math.Min(60, Math.Max(46, (int)(aw * 0.21)));
            int ctrlSpkW = Math.Min(76, Math.Max(58, (int)(aw * 0.27)));
            rescanW = 24;
            int spkComboW = Math.Max(44, aw - jackW - ctrlSpkW - rescanW - 12);
            if (Theme.IsPersian)
            {
                _btnRescan.SetBounds(ax, row2Y, rescanW, rowH);
                _btnCtrlSpk.SetBounds(_btnRescan.Right + 4, row2Y, ctrlSpkW, rowH);
                _btnTone.SetBounds(_btnCtrlSpk.Right + 4, row2Y, jackW, rowH);
                _cbSpk.SetBounds(_btnTone.Right + 4, row2Y, Math.Max(44, _rectAudio.Right - 7 - (_btnTone.Right + 4)), rowH);
            }
            else
            {
                _cbSpk.SetBounds(ax, row2Y, spkComboW, rowH);
                _btnTone.SetBounds(_cbSpk.Right + 4, row2Y, jackW, rowH);
                _btnCtrlSpk.SetBounds(_btnTone.Right + 4, row2Y, ctrlSpkW, rowH);
                _btnRescan.SetBounds(_btnCtrlSpk.Right + 4, row2Y, Math.Max(22, _rectAudio.Right - 7 - (_btnCtrlSpk.Right + 4)), rowH);
            }

            // Controls inside _rectHistory header & bottom action strip
            int hy = _rectHistory.Y + 4;
            int hw = _rectHistory.Width - 14;
            int logW = Math.Min(60, Math.Max(48, (int)(hw * 0.25)));
            int stW = Math.Min(46, Math.Max(38, (int)(hw * 0.19)));
            if (Theme.IsPersian)
            {
                _btnLog.SetBounds(_rectHistory.X + 7, hy, logW, 19);
                _btnStatus.SetBounds(_btnLog.Right + 4, hy, stW, 19);
            }
            else
            {
                _btnLog.SetBounds(_rectHistory.Right - 7 - logW, hy, logW, 19);
                _btnStatus.SetBounds(_btnLog.Left - 4 - stW, hy, stW, 19);
            }

            int footH = _rectHistory.Height >= 96 ? 19 : 18;
            int by = _rectHistory.Bottom - footH - 4;
            int footW = Math.Max(36, (hw - 12) / 4);
            _btnFilter.SetBounds(_rectHistory.X + 7, by, footW, footH);
            _btnCsv.SetBounds(_btnFilter.Right + 4, by, footW, footH);
            _btnReceipt.SetBounds(_btnCsv.Right + 4, by, footW, footH);
            _btnClear.SetBounds(_btnReceipt.Right + 4, by, Math.Max(34, _rectHistory.Right - 7 - (_btnReceipt.Right + 4)), footH);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BgWindow);

            ProLabCardRenderers.DrawPollingCard(g, _rectTopLeft, _polling, _plotSamples, ref _ptsScratch, ref _polyScratch);
            ProLabCardRenderers.DrawResolutionCard(g, _rectTopRight, _healthScore, _lSteps, _lAxial, _rSteps, _rAxial);
            ProLabCardRenderers.DrawAudioCard(g, _rectAudio, _rectVuBar, _audioStatusNote, _ctrlSpkTesting, _audio.IsMicActive, _micPeakSmoothed, _micPeakHold);
            ProLabCardRenderers.DrawHistoryCard(g, _rectHistory, _btnStatus.Bounds, _prevMacVisit, _history, ref _historyScrollOffset);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _audio.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
