using System;
using System.Drawing;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Modular top-right Stick Analysis workspace containing circularity toggle, baseline comparison,
    /// deadzone slider, and synchronized L3 / R3 radar canvases.
    /// </summary>
    public sealed class StickLabControl : UserControl, IGradientBackdrop, IThemeableView, ILocalizableView
    {
        private readonly Panel _topBar;
        private bool _lastStickConnected;
        private long _lastStickPacket = -1;
        private readonly DarkToggle _chkCircularity;
        private readonly DarkButton _btnResetCircularity;
        private readonly DarkButton _btnBaseline;
        private readonly Label _lblDeadzone;
        private readonly DarkSlider _trkDeadzone;
        private readonly StickRadarControl _leftStickRadar;
        private readonly StickRadarControl _rightStickRadar;

        public bool HasGradientBackdrop { get { return true; } }
        public Color BackdropTop { get { return Theme.HudTop; } }
        public Color BackdropBottom { get { return Theme.HudBot; } }

        public DarkToggle ChkCircularity { get { return _chkCircularity; } }
        public DarkButton BtnResetCircularity { get { return _btnResetCircularity; } }
        public DarkButton BtnBaseline { get { return _btnBaseline; } }
        public Label LblDeadzone { get { return _lblDeadzone; } }
        public DarkSlider TrkDeadzone { get { return _trkDeadzone; } }
        public StickRadarControl LeftStickRadar { get { return _leftStickRadar; } }
        public StickRadarControl RightStickRadar { get { return _rightStickRadar; } }

        public event EventHandler CircularityChanged;
        public event EventHandler DeadzoneChanged;

        public StickLabControl()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = Theme.BgCard;
            Margin = new Padding(5);
            Padding = new Padding(8, 10, 8, 8);
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);

            _topBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.Transparent };
            _chkCircularity = new DarkToggle
            {
                Checked = true,
                Location = new Point(6, 7),
                Size = new Size(148, 26),
                ForeColor = Theme.TextPrimary
            };
            _chkCircularity.CheckedChanged += delegate
            {
                _leftStickRadar.CircularityEnabled = _chkCircularity.Checked;
                _rightStickRadar.CircularityEnabled = _chkCircularity.Checked;
                if (CircularityChanged != null) CircularityChanged(this, EventArgs.Empty);
            };

            _btnResetCircularity = new DarkButton
            {
                Text = "Reset",
                Location = new Point(175, 5),
                Size = new Size(112, 30),
                BaseBackColor = Theme.BgControl,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextPrimary,
                Font = Theme.CachedUiFont(9.0f, FontStyle.Bold)
            };
            _btnResetCircularity.Click += delegate
            {
                _leftStickRadar.ResetCircularity();
                _rightStickRadar.ResetCircularity();
            };

            _btnBaseline = new DarkButton
            {
                Text = "Set Ref",
                Location = new Point(292, 5),
                Size = new Size(76, 30),
                BaseBackColor = Theme.BgControl,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextPrimary,
                Font = Theme.CachedUiFont(9.0f, FontStyle.Bold)
            };
            _btnBaseline.Click += delegate
            {
                if (_leftStickRadar.HasBaseline || _rightStickRadar.HasBaseline)
                {
                    _leftStickRadar.ClearBaseline();
                    _rightStickRadar.ClearBaseline();
                }
                else
                {
                    _leftStickRadar.CaptureBaseline();
                    _rightStickRadar.CaptureBaseline();
                }
                UpdateBaselineButtonText();
            };

            _lblDeadzone = new Label
            {
                AutoSize = true,
                Location = new Point(332, 10),
                BackColor = Color.Transparent,
                ForeColor = Theme.TextSecondary,
                Text = "DZ  8%"
            };
            _trkDeadzone = new DarkSlider
            {
                Minimum = 0,
                Maximum = 25,
                Value = 8,
                Location = new Point(408, 11),
                Size = new Size(110, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                AccentColor = Theme.Green,
                BackColor = Color.Transparent
            };
            _trkDeadzone.ValueChanged += delegate
            {
                float dz = _trkDeadzone.Value / 100.0f;
                _leftStickRadar.DeadzoneRadius = dz;
                _rightStickRadar.DeadzoneRadius = dz;
                UpdateDeadzoneLabel();
                if (DeadzoneChanged != null) DeadzoneChanged(this, EventArgs.Empty);
            };

            _topBar.Controls.AddRange(new Control[] { _chkCircularity, _btnResetCircularity, _btnBaseline, _lblDeadzone, _trkDeadzone });
            _topBar.Resize += delegate { LayoutTopBar(); };

            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _leftStickRadar = new StickRadarControl("Left Stick (L3)") { Dock = DockStyle.Fill, Margin = new Padding(3) };
            _rightStickRadar = new StickRadarControl("Right Stick (R3)") { Dock = DockStyle.Fill, Margin = new Padding(3) };
            split.Controls.Add(_leftStickRadar, 0, 0);
            split.Controls.Add(_rightStickRadar, 1, 0);

            Controls.Add(split);
            Controls.Add(_topBar);
        }

        public void UpdateBaselineButtonText()
        {
            bool hasRef = _leftStickRadar.HasBaseline || _rightStickRadar.HasBaseline;
            _btnBaseline.Text = hasRef ? LocalizationStrings.Get("stick.clear_ref") : LocalizationStrings.Get("stick.set_ref");
            _btnBaseline.BaseBackColor = hasRef ? Theme.AccentIndigo : Theme.BgControl;
            _btnBaseline.Invalidate();
        }

        public void UpdateDeadzoneLabel()
        {
            _lblDeadzone.Text = string.Format(LocalizationStrings.Get("stick.dz_fmt"), _trkDeadzone.Value);
        }

        public void LayoutTopBar()
        {
            if (_topBar == null || _trkDeadzone == null) return;
            int w = _topBar.ClientSize.Width;
            int gap = w < 460 ? 4 : 6;
            int resetW = w < 460 ? 84 : (w < 540 ? 94 : 112);
            int baseW = w < 460 ? 62 : (w < 540 ? 70 : 78);
            _btnResetCircularity.Width = resetW;
            _btnBaseline.Width = baseW;

            if (Theme.IsPersian)
            {
                _chkCircularity.Location = new Point(Math.Max(4, w - _chkCircularity.Width - 4), 7);
                _btnResetCircularity.Location = new Point(Math.Max(4, _chkCircularity.Left - resetW - gap), 5);
                _btnBaseline.Location = new Point(Math.Max(4, _btnResetCircularity.Left - baseW - gap), 5);
                _lblDeadzone.Location = new Point(Math.Max(4, _btnBaseline.Left - _lblDeadzone.Width - gap), 10);
                int availW = Math.Max(32, _lblDeadzone.Left - 8);
                int sliderW = Math.Min(210, availW);
                _trkDeadzone.Location = new Point(Math.Max(4, _lblDeadzone.Left - sliderW - 4), 11);
                _trkDeadzone.Width = sliderW;
            }
            else
            {
                _chkCircularity.Location = new Point(4, 7);
                _btnResetCircularity.Location = new Point(_chkCircularity.Right + gap, 5);
                _btnBaseline.Location = new Point(_btnResetCircularity.Right + gap, 5);
                _lblDeadzone.Location = new Point(_btnBaseline.Right + gap, 10);
                int sliderX = _lblDeadzone.Right + 4;
                int sliderW = Math.Min(210, Math.Max(32, w - sliderX - 6));
                _trkDeadzone.Location = new Point(sliderX, 11);
                _trkDeadzone.Width = sliderW;
            }
        }

        public void UpdateSticks(ControllerSnapshot snap)
        {
            bool connected = snap != null && snap.Connected;
            long pkt = snap != null ? snap.PacketCount : -1;
            if (!connected && !_lastStickConnected)
                return;
            if (connected && _lastStickConnected && pkt == _lastStickPacket)
                return;

            _lastStickConnected = connected;
            _lastStickPacket = pkt;
            if (snap == null) snap = new ControllerSnapshot();
            _leftStickRadar.UpdateStick(snap.LeftStickX, snap.LeftStickY, snap.RawLX, snap.RawLY, snap.Buttons.L3);
            _rightStickRadar.UpdateStick(snap.RightStickX, snap.RightStickY, snap.RawRX, snap.RawRY, snap.Buttons.R3);
        }

        public void ResetAll()
        {
            _leftStickRadar.ResetCircularity();
            _rightStickRadar.ResetCircularity();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.BgCard;
            _chkCircularity.ForeColor = Theme.TextPrimary;
            _lblDeadzone.ForeColor = Theme.TextSecondary;
            _btnResetCircularity.BaseBackColor = Theme.BgControl;
            UpdateBaselineButtonText();
            Invalidate(true);
        }

        public void ApplyLocalization()
        {
            RightToLeft rtl = Theme.IsPersian ? RightToLeft.Yes : RightToLeft.No;
            Font ui92 = Theme.CachedUiFont(9.2f);
            Font ui90Bold = Theme.CachedUiFont(9.0f, FontStyle.Bold);

            _topBar.SuspendLayout();
            try
            {
                _chkCircularity.RightToLeft = rtl;
                _chkCircularity.Font = Theme.CachedUiFont(9.3f, FontStyle.Bold);
                _chkCircularity.Text = LocalizationStrings.Get("stick.circ");
                _chkCircularity.FitWidth();

                _btnResetCircularity.RightToLeft = rtl;
                _btnResetCircularity.Font = ui90Bold;
                _btnResetCircularity.Text = LocalizationStrings.Get("stick.reset_circ");

                _btnBaseline.RightToLeft = rtl;
                _btnBaseline.Font = ui90Bold;
                UpdateBaselineButtonText();

                _lblDeadzone.RightToLeft = rtl;
                _lblDeadzone.Font = ui92;
                UpdateDeadzoneLabel();

                _leftStickRadar.StickTitle = LocalizationStrings.Get("stick.left_title");
                _rightStickRadar.StickTitle = LocalizationStrings.Get("stick.right_title");
            }
            finally
            {
                _topBar.ResumeLayout(false);
            }
            LayoutTopBar();
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);
            Theme.DrawHudPanelChrome(pe.Graphics, Width, Height, true);
        }
    }
}
