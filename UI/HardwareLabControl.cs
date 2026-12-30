using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Modular Hardware Lab control encapsulating Rumble Motors, Lightbar &amp; Player LEDs,
    /// and DualSense Adaptive Trigger controls with theme and localization contracts.
    /// </summary>
    public sealed class HardwareLabControl : UserControl, IThemeableView, ILocalizableView
    {
        private Panel _grpRumble;
        private Label _hdrRumble;
        private Label _lblLeftRumble;
        private Label _lblRightRumble;
        private DarkSlider _trkLeftRumble;
        private DarkSlider _trkRightRumble;
        private DarkButton _btnPulseRumble;
        private DarkButton _btnStopRumble;

        private Panel _grpLightbar;
        private Label _hdrLightbar;
        private Color _lightbarColor = Color.FromArgb(0, 112, 255);
        private byte _playerLedMask = 0x04;
        private readonly List<Button> _ledSwatches = new List<Button>();
        private DarkButton _btnCustomColor;
        private DarkComboBox _cmbPlayerLeds;

        private Panel _grpTriggers;
        private Label _hdrTriggers;
        private DarkComboBox _cmbL2Mode;
        private DarkComboBox _cmbR2Mode;
        private Label _lblTrigStrength;
        private DarkSlider _trkTriggerStrength;
        private DarkButton _btnApplyTriggers;
        private DarkButton _btnResetTriggers;

        private bool _suppressFeedback;
        private bool _rumbleCap = true;
        private bool _lightbarCap = true;
        private bool _triggerCap = true;

        public DarkSlider TrkLeftRumble { get { return _trkLeftRumble; } }
        public DarkSlider TrkRightRumble { get { return _trkRightRumble; } }
        public DarkButton BtnPulseRumble { get { return _btnPulseRumble; } }
        public DarkButton BtnStopRumble { get { return _btnStopRumble; } }
        public DarkButton BtnCustomColor { get { return _btnCustomColor; } }
        public DarkComboBox CmbPlayerLeds { get { return _cmbPlayerLeds; } }
        public DarkComboBox CmbL2Mode { get { return _cmbL2Mode; } }
        public DarkComboBox CmbR2Mode { get { return _cmbR2Mode; } }
        public DarkSlider TrkTriggerStrength { get { return _trkTriggerStrength; } }
        public DarkButton BtnApplyTriggers { get { return _btnApplyTriggers; } }
        public DarkButton BtnResetTriggers { get { return _btnResetTriggers; } }
        public List<Button> LedSwatches { get { return _ledSwatches; } }
        public Color LightbarColor { get { return _lightbarColor; } set { _lightbarColor = value; } }
        public byte PlayerLedMask { get { return _playerLedMask; } }

        public event EventHandler FeedbackChanged;
        public event EventHandler PulseStarted;
        public event EventHandler PulseStopped;

        public HardwareLabControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.SupportsTransparentBackColor
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            BuildCards();
        }

        private void OnFeedbackChanged()
        {
            if (!_suppressFeedback && FeedbackChanged != null)
                FeedbackChanged(this, EventArgs.Empty);
        }

        private static Color BlendColor(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        private static Panel CreateCardPanel(out Label header)
        {
            var card = new CardPanel();
            header = new Label
            {
                Location = new Point(8, 6),
                Size = new Size(180, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                ForeColor = Theme.AccentBlue,
                BackColor = Color.Transparent
            };
            card.Controls.Add(header);
            return card;
        }

        private static DarkButton MakeDarkBtn(string text, Point loc, int w, int h, Color bg)
        {
            return new DarkButton
            {
                Text = text,
                Location = loc,
                Size = new Size(w, h),
                BaseBackColor = bg,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextPrimary,
                Font = Theme.CachedUiFont(9.0f, FontStyle.Bold)
            };
        }

        private void BuildCards()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4f));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(grid);

            // 1. Rumble
            _grpRumble = CreateCardPanel(out _hdrRumble);
            _lblLeftRumble = new Label { Location = new Point(10, 32), Size = new Size(170, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, ForeColor = Theme.TextSecondary, BackColor = Color.Transparent };
            _trkLeftRumble = new DarkSlider { Minimum = 0, Maximum = 255, Location = new Point(10, 53), Size = new Size(170, 18), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AccentColor = Theme.AccentBlue, BackColor = Theme.BgCardAlt };
            _lblRightRumble = new Label { Location = new Point(10, 77), Size = new Size(170, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, ForeColor = Theme.TextSecondary, BackColor = Color.Transparent };
            _trkRightRumble = new DarkSlider { Minimum = 0, Maximum = 255, Location = new Point(10, 98), Size = new Size(170, 18), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AccentColor = Theme.AccentIndigo, BackColor = Theme.BgCardAlt };
            _trkLeftRumble.ValueChanged += delegate { UpdateRumbleLabels(); OnFeedbackChanged(); };
            _trkRightRumble.ValueChanged += delegate { UpdateRumbleLabels(); OnFeedbackChanged(); };

            _btnPulseRumble = MakeDarkBtn("Pulse 1s", new Point(10, 128), 86, 30, Theme.AccentIndigo);
            _btnPulseRumble.Click += delegate
            {
                _trkLeftRumble.Value = 220;
                _trkRightRumble.Value = 220;
                UpdateRumbleLabels();
                OnFeedbackChanged();
                if (PulseStarted != null) PulseStarted(this, EventArgs.Empty);
            };
            _btnStopRumble = MakeDarkBtn("Stop", new Point(102, 128), 78, 30, Theme.BgControl);
            _btnStopRumble.Click += delegate
            {
                if (PulseStopped != null) PulseStopped(this, EventArgs.Empty);
                _trkLeftRumble.Value = 0;
                _trkRightRumble.Value = 0;
                UpdateRumbleLabels();
                OnFeedbackChanged();
            };
            _grpRumble.Controls.AddRange(new Control[] { _lblLeftRumble, _trkLeftRumble, _lblRightRumble, _trkRightRumble, _btnPulseRumble, _btnStopRumble });
            _grpRumble.Resize += delegate { LayoutRumbleCard(); };
            grid.Controls.Add(_grpRumble, 0, 0);

            // 2. Lightbar & LEDs
            _grpLightbar = CreateCardPanel(out _hdrLightbar);
            var presets = new[]
            {
                new { Name = "PS Blue", C = Color.FromArgb(29, 111, 255) },
                new { Name = "Cyan", C = Color.FromArgb(14, 165, 233) },
                new { Name = "Green", C = Color.FromArgb(16, 185, 129) },
                new { Name = "Red", C = Color.FromArgb(244, 63, 94) },
                new { Name = "Purple", C = Color.FromArgb(99, 102, 241) },
                new { Name = "Off", C = Color.FromArgb(0, 0, 0) }
            };
            for (int i = 0; i < presets.Length; i++)
            {
                var p = presets[i];
                var swatch = new LedSwatchButton(p.C, p.Name == "Off" ? "OFF" : "", () => _lightbarColor);
                swatch.Click += delegate
                {
                    _lightbarColor = p.C;
                    SyncLightbarIndicators();
                    OnFeedbackChanged();
                };
                _ledSwatches.Add(swatch);
                _grpLightbar.Controls.Add(swatch);
            }

            _btnCustomColor = MakeDarkBtn("Custom RGB...", new Point(10, 95), 160, 28, Theme.BgControl);
            _btnCustomColor.IndicatorDotColor = _lightbarColor;
            _btnCustomColor.Click += delegate
            {
                using (var dlg = new ColorDialog { Color = _lightbarColor, FullOpen = true })
                {
                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    {
                        _lightbarColor = dlg.Color;
                        SyncLightbarIndicators();
                        OnFeedbackChanged();
                    }
                }
            };
            _cmbPlayerLeds = new DarkComboBox { Location = new Point(10, 130), Width = 160 };
            _cmbPlayerLeds.SelectedIndexChanged += delegate
            {
                byte[] masks = { 0x04, 0x0A, 0x15, 0x1B, 0x1F, 0x00 };
                int idx = _cmbPlayerLeds.SelectedIndex;
                _playerLedMask = (idx >= 0 && idx < masks.Length) ? masks[idx] : (byte)0x04;
                OnFeedbackChanged();
            };
            _grpLightbar.Controls.AddRange(new Control[] { _btnCustomColor, _cmbPlayerLeds });
            _grpLightbar.Resize += delegate { LayoutLightbarCard(); };
            grid.Controls.Add(_grpLightbar, 1, 0);

            // 3. Adaptive Triggers
            _grpTriggers = CreateCardPanel(out _hdrTriggers);
            _cmbL2Mode = new DarkComboBox { Location = new Point(10, 32), Width = 164 };
            _cmbR2Mode = new DarkComboBox { Location = new Point(10, 62), Width = 164 };
            _lblTrigStrength = new Label { Location = new Point(10, 91), Size = new Size(164, 18), ForeColor = Theme.TextSecondary, BackColor = Color.Transparent };
            _trkTriggerStrength = new DarkSlider { Minimum = 1, Maximum = 8, Value = 6, Location = new Point(10, 110), Size = new Size(164, 16), AccentColor = Theme.Purple, BackColor = Theme.BgCardAlt };
            _trkTriggerStrength.ValueChanged += delegate { UpdateRumbleLabels(); };

            _btnApplyTriggers = MakeDarkBtn("Apply", new Point(10, 130), 82, 28, Theme.AccentIndigo);
            _btnApplyTriggers.Click += delegate { OnFeedbackChanged(); };
            _btnResetTriggers = MakeDarkBtn("Reset", new Point(96, 130), 78, 28, Theme.BgControl);
            _btnResetTriggers.Click += delegate
            {
                _cmbL2Mode.SelectedIndex = 0;
                _cmbR2Mode.SelectedIndex = 0;
                OnFeedbackChanged();
            };
            _grpTriggers.Controls.AddRange(new Control[] { _cmbL2Mode, _cmbR2Mode, _lblTrigStrength, _trkTriggerStrength, _btnApplyTriggers, _btnResetTriggers });
            _grpTriggers.Resize += delegate { LayoutTriggersCard(); };
            grid.Controls.Add(_grpTriggers, 2, 0);
        }

        public void SetCapabilities(bool rumble, bool lightbar, bool triggers)
        {
            _rumbleCap = rumble;
            _lightbarCap = lightbar;
            _triggerCap = triggers;

            _hdrRumble.ForeColor = rumble ? Theme.AccentBlue : Theme.TextMuted;
            _lblLeftRumble.ForeColor = rumble ? Theme.TextSecondary : Theme.TextMuted;
            _lblRightRumble.ForeColor = rumble ? Theme.TextSecondary : Theme.TextMuted;
            _trkLeftRumble.Enabled = rumble;
            _trkRightRumble.Enabled = rumble;
            _btnPulseRumble.Enabled = rumble;
            _btnStopRumble.Enabled = rumble;

            _hdrLightbar.ForeColor = lightbar ? Theme.AccentBlue : Theme.TextMuted;
            foreach (var sw in _ledSwatches) sw.Enabled = lightbar;
            _btnCustomColor.Enabled = lightbar;
            _cmbPlayerLeds.Enabled = lightbar;

            _hdrTriggers.ForeColor = triggers ? Theme.AccentBlue : Theme.TextMuted;
            _lblTrigStrength.ForeColor = triggers ? Theme.TextSecondary : Theme.TextMuted;
            _cmbL2Mode.Enabled = triggers;
            _cmbR2Mode.Enabled = triggers;
            _trkTriggerStrength.Enabled = triggers;
            _btnApplyTriggers.Enabled = triggers;
            _btnResetTriggers.Enabled = triggers;
        }

        public void GetTriggerSettings(out AdaptiveTriggerMode lMode, out AdaptiveTriggerMode rMode, out byte strength)
        {
            AdaptiveTriggerMode[] modes =
            {
                AdaptiveTriggerMode.Off,
                AdaptiveTriggerMode.Feedback,
                AdaptiveTriggerMode.Weapon,
                AdaptiveTriggerMode.Bow,
                AdaptiveTriggerMode.Vibration,
                AdaptiveTriggerMode.MachineGun
            };
            lMode = modes[Math.Max(0, Math.Min(modes.Length - 1, _cmbL2Mode.SelectedIndex))];
            rMode = modes[Math.Max(0, Math.Min(modes.Length - 1, _cmbR2Mode.SelectedIndex))];
            strength = (byte)_trkTriggerStrength.Value;
        }

        public void UpdateRumbleLabels()
        {
            int lPct = (int)Math.Round(_trkLeftRumble.Value * 100.0 / 255.0);
            int rPct = (int)Math.Round(_trkRightRumble.Value * 100.0 / 255.0);
            _lblLeftRumble.Text = string.Format(LocalizationStrings.Get("hw.left_rumble_fmt"), lPct);
            _lblRightRumble.Text = string.Format(LocalizationStrings.Get("hw.right_rumble_fmt"), rPct);
            _lblTrigStrength.Text = string.Format(LocalizationStrings.Get("hw.trig_strength_fmt"), _trkTriggerStrength.Value);
        }

        public void LayoutCards()
        {
            LayoutRumbleCard();
            LayoutLightbarCard();
            LayoutTriggersCard();
        }

        private void LayoutRumbleCard()
        {
            if (_grpRumble == null || _btnPulseRumble == null) return;
            int w = _grpRumble.ClientSize.Width;
            int h = _grpRumble.ClientSize.Height;
            int pad = 10;
            int innerW = Math.Max(60, w - pad * 2);

            _hdrRumble.Bounds = new Rectangle(pad, 6, innerW, 20);
            int topY = 30;
            int btnH = h < 158 ? 24 : 28;
            int maxStackBtnY = Math.Min(h - btnH - 10, topY + 118);
            int btnY = Math.Max(topY + 76, maxStackBtnY);
            int step = Math.Min(50, Math.Max(36, (btnY - topY - 4) / 2));

            _lblLeftRumble.Bounds = new Rectangle(pad, topY, innerW, 17);
            _trkLeftRumble.Bounds = new Rectangle(pad, topY + 18, innerW, 18);
            _lblRightRumble.Bounds = new Rectangle(pad, topY + step, innerW, 17);
            _trkRightRumble.Bounds = new Rectangle(pad, topY + step + 18, innerW, 18);

            int gap = 6;
            int bw = Math.Max(40, (innerW - gap) / 2);
            _btnPulseRumble.Bounds = new Rectangle(pad, btnY, bw, btnH);
            _btnStopRumble.Bounds = new Rectangle(pad + bw + gap, btnY, innerW - bw - gap, btnH);
            if (Theme.IsPersian)
                _btnPulseRumble.Text = bw < 76 ? "تست" : "تست ۱ ثانیه";
        }

        private void LayoutLightbarCard()
        {
            if (_grpLightbar == null || _cmbPlayerLeds == null) return;
            int w = _grpLightbar.ClientSize.Width;
            int h = _grpLightbar.ClientSize.Height;
            int pad = 10;
            int innerW = Math.Max(60, w - pad * 2);

            _hdrLightbar.Bounds = new Rectangle(pad, 6, innerW, 20);
            int cmbH = 24;
            int btnH = h < 158 ? 24 : 28;
            int cmbY = h - cmbH - 8;
            int btnY = cmbY - btnH - 5;

            int topY = 28;
            int gap = 5;
            int swAvailH = Math.Max(42, btnY - topY - 6);
            int swH = Math.Max(18, Math.Min(34, (swAvailH - gap) / 2));
            int swW = Math.Max(28, (innerW - gap * 2) / 3);
            for (int i = 0; i < _ledSwatches.Count; i++)
            {
                int col = i % 3;
                int row = i / 3;
                _ledSwatches[i].Bounds = new Rectangle(pad + col * (swW + gap), topY + row * (swH + gap), swW, swH);
            }

            _btnCustomColor.Bounds = new Rectangle(pad, btnY, innerW, btnH);
            _cmbPlayerLeds.Bounds = new Rectangle(pad, cmbY, innerW, cmbH);
        }

        private void LayoutTriggersCard()
        {
            if (_grpTriggers == null || _btnApplyTriggers == null) return;
            int w = _grpTriggers.ClientSize.Width;
            int h = _grpTriggers.ClientSize.Height;
            int pad = 10;
            int innerW = Math.Max(60, w - pad * 2);

            _hdrTriggers.Bounds = new Rectangle(pad, 6, innerW, 20);
            int btnH = h < 158 ? 24 : 28;
            int btnY = Math.Max(104, Math.Min(h - btnH - 10, 148));
            int topY = 30;
            int midH = Math.Max(74, btnY - topY - 4);

            int cmb1Y = topY;
            int cmb2Y = topY + Math.Min(30, Math.Max(26, midH / 3));
            int sliderY = btnY - 20;
            int lblY = sliderY - 18;

            _cmbL2Mode.Bounds = new Rectangle(pad, cmb1Y, innerW, 24);
            _cmbR2Mode.Bounds = new Rectangle(pad, cmb2Y, innerW, 24);
            _lblTrigStrength.Bounds = new Rectangle(pad, lblY, innerW, 17);
            _trkTriggerStrength.Bounds = new Rectangle(pad, sliderY, innerW, 16);

            int gap = 6;
            int bw = Math.Max(40, (innerW - gap) / 2);
            _btnApplyTriggers.Bounds = new Rectangle(pad, btnY, bw, btnH);
            _btnResetTriggers.Bounds = new Rectangle(pad + bw + gap, btnY, innerW - bw - gap, btnH);
        }

        public void ApplyTheme()
        {
            _hdrRumble.ForeColor = _rumbleCap ? Theme.AccentBlue : Theme.TextMuted;
            _hdrLightbar.ForeColor = _lightbarCap ? Theme.AccentBlue : Theme.TextMuted;
            _hdrTriggers.ForeColor = _triggerCap ? Theme.AccentBlue : Theme.TextMuted;
            _lblLeftRumble.ForeColor = _rumbleCap ? Theme.TextSecondary : Theme.TextMuted;
            _lblRightRumble.ForeColor = _rumbleCap ? Theme.TextSecondary : Theme.TextMuted;
            _lblTrigStrength.ForeColor = _triggerCap ? Theme.TextSecondary : Theme.TextMuted;
            _trkLeftRumble.AccentColor = Theme.AccentBlue;
            _trkRightRumble.AccentColor = Theme.AccentIndigo;
            _btnStopRumble.BaseBackColor = Theme.BgControl;
            _btnCustomColor.BaseBackColor = Theme.BgControl;
            _btnResetTriggers.BaseBackColor = Theme.BgControl;
            _btnPulseRumble.BaseBackColor = Theme.AccentIndigo;
            _btnApplyTriggers.BaseBackColor = Theme.AccentIndigo;
            foreach (var sw in _ledSwatches) sw.Invalidate();
            Invalidate(true);
        }

        public void ApplyLocalization()
        {
            RightToLeft rtl = Theme.IsPersian ? RightToLeft.Yes : RightToLeft.No;
            Font ui10Bold = Theme.CachedUiFont(10.0f, FontStyle.Bold);
            Font ui92 = Theme.CachedUiFont(9.2f);
            Font ui90Bold = Theme.CachedUiFont(9.0f, FontStyle.Bold);

            _suppressFeedback = true;
            _grpRumble.SuspendLayout();
            _grpLightbar.SuspendLayout();
            _grpTriggers.SuspendLayout();
            try
            {
                _hdrRumble.RightToLeft = rtl;
                _hdrRumble.Font = ui10Bold;
                _hdrRumble.Text = LocalizationStrings.Get("hw.rumble");
                _lblLeftRumble.RightToLeft = rtl;
                _lblLeftRumble.Font = ui92;
                _lblRightRumble.RightToLeft = rtl;
                _lblRightRumble.Font = ui92;
                _btnPulseRumble.RightToLeft = rtl;
                _btnPulseRumble.Font = ui90Bold;
                _btnPulseRumble.Text = LocalizationStrings.Get("hw.pulse");
                _btnStopRumble.RightToLeft = rtl;
                _btnStopRumble.Font = ui90Bold;
                _btnStopRumble.Text = LocalizationStrings.Get("hw.stop");

                _hdrLightbar.RightToLeft = rtl;
                _hdrLightbar.Font = ui10Bold;
                _hdrLightbar.Text = LocalizationStrings.Get("hw.lightbar");
                _btnCustomColor.RightToLeft = rtl;
                _btnCustomColor.Font = ui90Bold;
                _btnCustomColor.Text = LocalizationStrings.Get("hw.custom_rgb");
                _cmbPlayerLeds.RightToLeft = rtl;
                _cmbPlayerLeds.Font = ui92;

                int ledIdx = Math.Max(0, _cmbPlayerLeds.SelectedIndex);
                _cmbPlayerLeds.Items.Clear();
                _cmbPlayerLeds.Items.AddRange(new object[]
                {
                    LocalizationStrings.Get("hw.led_p1"),
                    LocalizationStrings.Get("hw.led_p2"),
                    LocalizationStrings.Get("hw.led_p3"),
                    LocalizationStrings.Get("hw.led_p4"),
                    LocalizationStrings.Get("hw.led_all"),
                    LocalizationStrings.Get("hw.led_off")
                });
                _cmbPlayerLeds.SelectedIndex = Math.Min(ledIdx, _cmbPlayerLeds.Items.Count - 1);

                _hdrTriggers.RightToLeft = rtl;
                _hdrTriggers.Font = ui10Bold;
                _hdrTriggers.Text = LocalizationStrings.Get("hw.triggers");
                _cmbL2Mode.RightToLeft = rtl;
                _cmbL2Mode.Font = ui92;
                _cmbR2Mode.RightToLeft = rtl;
                _cmbR2Mode.Font = ui92;
                _lblTrigStrength.RightToLeft = rtl;
                _lblTrigStrength.Font = ui92;

                int l2Idx = Math.Max(0, _cmbL2Mode.SelectedIndex);
                int r2Idx = Math.Max(0, _cmbR2Mode.SelectedIndex);
                object[] trigModes =
                {
                    LocalizationStrings.Get("hw.trig_off"),
                    LocalizationStrings.Get("hw.trig_fb"),
                    LocalizationStrings.Get("hw.trig_wp"),
                    LocalizationStrings.Get("hw.trig_bow"),
                    LocalizationStrings.Get("hw.trig_vib"),
                    LocalizationStrings.Get("hw.trig_mg")
                };
                _cmbL2Mode.Items.Clear();
                _cmbR2Mode.Items.Clear();
                _cmbL2Mode.Items.AddRange(trigModes);
                _cmbR2Mode.Items.AddRange(trigModes);
                _cmbL2Mode.SelectedIndex = Math.Min(l2Idx, trigModes.Length - 1);
                _cmbR2Mode.SelectedIndex = Math.Min(r2Idx, trigModes.Length - 1);

                _btnApplyTriggers.RightToLeft = rtl;
                _btnApplyTriggers.Font = ui90Bold;
                _btnApplyTriggers.Text = LocalizationStrings.Get("hw.apply");
                _btnResetTriggers.RightToLeft = rtl;
                _btnResetTriggers.Font = ui90Bold;
                _btnResetTriggers.Text = LocalizationStrings.Get("hw.reset");

                UpdateRumbleLabels();
            }
            finally
            {
                _grpTriggers.ResumeLayout(false);
                _grpLightbar.ResumeLayout(false);
                _grpRumble.ResumeLayout(false);
                _suppressFeedback = false;
            }
            LayoutCards();
        }

        private void SyncLightbarIndicators()
        {
            foreach (var swBtn in _ledSwatches) swBtn.Invalidate();
            if (_btnCustomColor != null)
            {
                _btnCustomColor.IndicatorDotColor = _lightbarColor;
                _btnCustomColor.Invalidate();
            }
        }

        private sealed class LedSwatchButton : Button
        {
            private readonly Func<Color> _getActiveColor;

            public LedSwatchButton(Color swatchColor, string caption, Func<Color> getActiveColor)
            {
                _getActiveColor = getActiveColor;
                Size = new Size(48, 24);
                BackColor = Theme.BgCardAlt;
                ForeColor = Color.White;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                Cursor = Cursors.Hand;
                Tag = swatchColor;
                Font = Theme.CachedUiFont(7.6f, FontStyle.Bold);
                Text = caption ?? "";
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaint(PaintEventArgs pe)
            {
                Graphics g = pe.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.BgCardAlt);
                Color c = (Color)Tag;
                bool isOff = (c.R == 0 && c.G == 0 && c.B == 0);
                bool active = (_getActiveColor().ToArgb() == c.ToArgb());
                Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
                Color baseCol = isOff ? (Theme.IsLightTheme ? Color.FromArgb(206, 214, 228) : Color.FromArgb(28, 35, 50)) : c;
                if (!Enabled && !isOff)
                    baseCol = BlendColor(baseCol, Theme.BgCardAlt, 0.45f);
                else if (!Enabled && isOff)
                    baseCol = BlendColor(baseCol, Theme.BgCardAlt, 0.55f);

                using (var path = Theme.CreateRoundedRect(r, 6))
                {
                    using (var br = new LinearGradientBrush(r,
                        ControlPaint.Light(baseCol, isOff ? 0.08f : 0.14f),
                        ControlPaint.Dark(baseCol, isOff ? 0.08f : 0.16f),
                        LinearGradientMode.Vertical))
                        g.FillPath(br, path);

                    if (!isOff)
                    {
                        int dotD = Math.Max(8, Math.Min(14, r.Height - 8));
                        Rectangle dotR = new Rectangle(r.X + (r.Width - dotD) / 2, r.Y + (r.Height - dotD) / 2, dotD, dotD);
                        g.FillEllipse(Theme.CachedBrush(ControlPaint.Light(baseCol, Enabled ? 0.35f : 0.15f)), dotR);
                        g.DrawEllipse(Theme.CachedPen(Color.FromArgb(Enabled ? 185 : 95, Color.White), 1f), dotR);
                    }

                    Color borderCol = active
                        ? (Theme.IsLightTheme ? Color.FromArgb(20, 30, 50) : Color.White)
                        : (isOff ? Theme.Border : Color.FromArgb(Enabled ? 130 : 75, ControlPaint.Light(c, 0.25f)));
                    g.DrawPath(Theme.CachedPen(borderCol, active ? 2.0f : 1.1f), path);
                }
                if (!string.IsNullOrEmpty(Text))
                    TextRenderer.DrawText(g, Text, Font, r,
                        Enabled ? Theme.TextPrimary : Theme.TextMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class CardPanel : Panel, IGradientBackdrop
        {
            public bool HasGradientBackdrop { get { return true; } }
            public Color BackdropTop { get { return Theme.HudTop; } }
            public Color BackdropBottom { get { return Theme.HudBot; } }

            public CardPanel()
            {
                DoubleBuffered = true;
                Dock = DockStyle.Fill;
                Margin = new Padding(4);
                BackColor = Theme.BgCard;
                SetStyle(ControlStyles.AllPaintingInWmPaint
                       | ControlStyles.UserPaint
                       | ControlStyles.OptimizedDoubleBuffer
                       | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.DrawHudPanelChrome(e.Graphics, Width, Height, false);
            }
        }
    }
}
