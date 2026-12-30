using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    public sealed class DeviceInfoControl : Control, IThemeableView, ILocalizableView
    {
        private ControllerSnapshot _snapshot;
        private bool _imuEverChanged;
        private short _firstAx, _firstAy, _firstAz;
        private bool _hasFirstImu;
        private long _lastPacketCount = -1;
        private bool _lastConnected;

        public DeviceInfoControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.BgCardAlt;
        }

        public void ResetTracking()
        {
            _imuEverChanged = false;
            _hasFirstImu = false;
            Invalidate();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.BgCardAlt;
            Invalidate();
        }

        public void ApplyLocalization()
        {
            Invalidate();
        }

        public void UpdateState(ControllerSnapshot snap)
        {
            _snapshot = snap;
            if (snap != null && snap.Connected && snap.HasIMU)
            {
                if (!_hasFirstImu)
                {
                    _hasFirstImu = true;
                    _firstAx = snap.AccelX;
                    _firstAy = snap.AccelY;
                    _firstAz = snap.AccelZ;
                }
                else if (Math.Abs(snap.AccelX - _firstAx) > 4 || Math.Abs(snap.AccelY - _firstAy) > 4 || Math.Abs(snap.AccelZ - _firstAz) > 4)
                {
                    _imuEverChanged = true;
                }
            }
            bool connected = snap != null && snap.Connected;
            bool dirty = (connected != _lastConnected) || (snap != null && snap.PacketCount != _lastPacketCount);
            _lastConnected = connected;
            _lastPacketCount = snap != null ? snap.PacketCount : -1;
            if (Visible && dirty) Invalidate();
        }

        public string GetAuthenticityVerdict(ControllerSnapshot s)
        {
            if (s == null || !s.Connected) return "Disconnected";
            if (s.Kind == ControllerKind.XInput) return "Standard XInput Controller";
            if (s.Kind == ControllerKind.GenericWinMM) return s.IsThirdParty ? "3rd-Party DirectInput / WinMM" : "Generic DirectInput / WinMM";
            if (s.Kind == ControllerKind.GenericHid) return s.IsThirdParty ? "3rd-Party Standard HID Controller" : "Standard HID Gamepad";
            if (s.IsThirdParty && s.Kind == ControllerKind.SwitchPro) return "3rd-Party Switch Pro Controller";
            if (s.IsThirdParty && s.Kind == ControllerKind.DualShock4) return "Licensed / 3rd-Party PS4 Controller";

            int score = 0;
            if (s.VendorId == 0x054C) score++;
            if (s.HardwareInfo != null && s.HardwareInfo.FirmwareSupported) score++;
            if (s.HardwareInfo != null && s.HardwareInfo.MacSupported) score++;
            if (_imuEverChanged) score++;
            if (s.PollingRateHz >= 90.0) score++;

            if (score >= 4) return "Genuine Sony HID Signatures Verified";
            if (score >= 2) return "Partial Sony Signatures (Check BT / Third-Party)";
            return "Suspicious / Generic Clone Signatures";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Theme.DrawHudPanelChrome(g, Width, Height, false);

            var s = _snapshot ?? new ControllerSnapshot();
            if (!s.Connected)
            {
                Font f = Theme.CachedUiFont(9.5f);
                {
                    Theme.DrawClearTypeText(g, LocalizationStrings.Get("info.idle"),
                        f, ClientRectangle, Theme.TextMuted, Theme.BgCardAlt,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                return;
            }

            bool isSony = (s.Kind == ControllerKind.DualSense || s.Kind == ControllerKind.DualSenseEdge || (s.Kind == ControllerKind.DualShock4 && !s.IsThirdParty));
            var hw = s.HardwareInfo ?? new ControllerHardwareInfo();

            int leftW = (Width - 28) / 2;
            int rightX = 12 + leftW + 10;
            int rightW = Math.Max(100, Width - rightX - 10);

            g.DrawLine(Theme.CachedPen(Color.FromArgb(35, 45, 65), 1f), rightX - 5, 10, rightX - 5, Height - 10);

            Font fHdr = Theme.CachedUiFont(9.2f, FontStyle.Bold);
            Font fScore = Theme.CachedMonoFont(7.8f, FontStyle.Bold);
            {
                Rectangle leftHdrRect = new Rectangle(10, 6, leftW, 20);
                Theme.DrawClearTypeText(g, LocalizationStrings.Get("info.hw_fw"),
                    fHdr, leftHdrRect, Theme.AccentBlue, Theme.BgCard,
                    Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left);

                // Compute authenticity / protocol check score for gauge
                bool[] checks;
                string[] labels;
                if (!isSony)
                {
                    bool isSwitch = (s.Kind == ControllerKind.SwitchPro);
                    if (isSwitch)
                    {
                        checks = new bool[] { true, s.SupportsRumble, s.HasBattery, s.PollingRateHz >= 50.0, _imuEverChanged };
                        labels = new string[]
                        {
                            LocalizationStrings.Get("info.switch_proto"),
                            LocalizationStrings.Get("info.rumble_ok"),
                            LocalizationStrings.Get("info.bat_ok"),
                            string.Format(LocalizationStrings.Get("info.rate_fmt"), s.PollingRateHz),
                            LocalizationStrings.Get("info.imu_ok")
                        };
                    }
                    else
                    {
                        checks = new bool[] { true, s.SupportsRumble, s.HasBattery, s.PollingRateHz >= 50.0 };
                        string protoLbl = s.Kind == ControllerKind.GenericHid
                            ? LocalizationStrings.Get("info.hid3p_proto")
                            : LocalizationStrings.Get("info.xinput_proto");
                        labels = new string[]
                        {
                            protoLbl,
                            LocalizationStrings.Get("info.rumble_ok"),
                            LocalizationStrings.Get("info.bat_ok"),
                            string.Format(LocalizationStrings.Get("info.rate_fmt"), s.PollingRateHz)
                        };
                    }
                }
                else
                {
                    checks = new bool[] { s.VendorId == 0x054C, hw.FirmwareSupported, hw.MacSupported, _imuEverChanged, s.PollingRateHz >= 90.0 };
                    labels = new string[]
                    {
                        LocalizationStrings.Get("info.sony_vid"),
                        LocalizationStrings.Get("info.sony_fw"),
                        LocalizationStrings.Get("info.sony_mac"),
                        LocalizationStrings.Get("info.imu_ok"),
                        string.Format(LocalizationStrings.Get("info.stable_rate_fmt"), s.PollingRateHz)
                    };
                }

                int passCount = 0;
                for (int i = 0; i < checks.Length; i++)
                    if (checks[i]) passCount++;

                // Header + segmented authenticity score gauge
                int gaugeSegments = checks.Length;
                int segW = 10;
                int segGap = 3;
                int gaugeW = gaugeSegments * segW + (gaugeSegments - 1) * segGap;
                int chipW = 36;
                int titleReserve = gaugeW + chipW + 10;

                if (Theme.IsPersian)
                {
                    Theme.DrawClearTypeText(g, LocalizationStrings.Get("info.auth_title"),
                        fHdr, new Rectangle(rightX + titleReserve, 6, Math.Max(40, rightW - titleReserve), 20),
                        Theme.AccentBlue, Theme.BgCard, TextFormatFlags.Right);
                    DrawScoreGauge(g, rightX, 7, gaugeSegments, passCount, fScore);
                }
                else
                {
                    Theme.DrawClearTypeText(g, LocalizationStrings.Get("info.auth_title"),
                        fHdr, new Rectangle(rightX, 6, Math.Max(40, rightW - titleReserve), 20),
                        Theme.AccentBlue, Theme.BgCard, TextFormatFlags.Left);
                    DrawScoreGauge(g, rightX + rightW - (gaugeW + chipW + 6), 7, gaugeSegments, passCount, fScore);
                }

                int y = 30;
                int rowH = Math.Max(18, Math.Min(30, (Height - 38) / 6));
                DrawKVRow(g, 10, y + rowH * 0, leftW, rowH, true, LocalizationStrings.Get("info.model"), s.Kind.ToString(), true);
                DrawKVRow(g, 10, y + rowH * 1, leftW, rowH, false, LocalizationStrings.Get("info.vid_pid"), string.Format("0x{0:X4} / 0x{1:X4}", s.VendorId, s.ProductId), true);
                DrawKVRow(g, 10, y + rowH * 2, leftW, rowH, true, LocalizationStrings.Get("info.firmware"), hw.FirmwareVersion, false);
                DrawKVRow(g, 10, y + rowH * 3, leftW, rowH, false, LocalizationStrings.Get("info.build"), hw.BuildDate, false);
                DrawKVRow(g, 10, y + rowH * 4, leftW, rowH, true, LocalizationStrings.Get("info.board"), hw.BoardGuess + " (" + hw.HardwareInfo + ")", false);
                DrawKVRow(g, 10, y + rowH * 5, leftW, rowH, false, LocalizationStrings.Get("info.bt_mac"), hw.MacAddress, true);

                for (int i = 0; i < checks.Length; i++)
                    DrawCheck(g, rightX, y + rowH * i, rightW, rowH, checks[i], labels[i]);

                // Bottom Verdict Pill (Sony authenticity or Non-Sony protocol status)
                Rectangle pill = new Rectangle(rightX, y + rowH * 5 + 1, rightW, Math.Max(20, rowH - 1));
                bool allOk = (passCount == checks.Length);
                bool sonyOk = isSony && GetAuthenticityVerdict(s).IndexOf("Verified", StringComparison.OrdinalIgnoreCase) >= 0;
                bool pillGreen = isSony ? sonyOk : allOk;

                Color pillTop = pillGreen ? Color.FromArgb(16, 64, 46) : (isSony ? Color.FromArgb(68, 46, 18) : Color.FromArgb(24, 42, 68));
                Color pillBot = pillGreen ? Color.FromArgb(11, 44, 32) : (isSony ? Color.FromArgb(46, 30, 12) : Color.FromArgb(18, 30, 50));
                Color pillBd = pillGreen ? Theme.Green : (isSony ? Theme.Amber : Theme.AccentBlue);

                using (var pPath = Theme.CreateRoundedRect(pill, 6))
                using (var pGrad = new LinearGradientBrush(pill, pillTop, pillBot, LinearGradientMode.Vertical))
                {
                    g.FillPath(pGrad, pPath);
                    g.DrawPath(Theme.CachedPen(pillBd, 1f), pPath);
                }

                string pillText;
                if (isSony)
                {
                    pillText = sonyOk
                        ? LocalizationStrings.Get("info.verdict_sony_ok")
                        : LocalizationStrings.Get("info.verdict_sony_part");
                }
                else
                {
                    pillText = allOk
                        ? LocalizationStrings.Get("info.verdict_std_ok")
                        : LocalizationStrings.Get("info.verdict_std_act");
                }

                Font fV = Theme.CachedUiFont(8.4f, FontStyle.Bold);
                Theme.DrawClearTypeText(g, pillText, fV, pill, pillBd, pillTop,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private static void DrawScoreGauge(Graphics g, int x, int y, int total, int passed, Font fScore)
        {
            Color fillCol = (passed == total) ? Theme.Green : (passed >= total - 1 ? Theme.AccentBlue : Theme.Amber);
            int segW = 10;
            int segGap = 3;
            int barY = y + 5;
            for (int i = 0; i < total; i++)
            {
                Rectangle segRect = new Rectangle(x + i * (segW + segGap), barY, segW, 6);
                using (var segPath = Theme.CreateRoundedRect(segRect, 2))
                {
                    Color sc = (i < passed) ? fillCol : (Theme.IsLightTheme ? Color.FromArgb(204, 214, 228) : Color.FromArgb(40, 48, 66));
                    g.FillPath(Theme.CachedBrush(sc), segPath);
                }
            }

            int chipX = x + total * segW + (total - 1) * segGap + 6;
            Rectangle chip = new Rectangle(chipX, y + 1, 34, 15);
            Color chipBg = Color.FromArgb(Theme.IsLightTheme ? 38 : 24, fillCol.R, fillCol.G, fillCol.B);
            using (var cPath = Theme.CreateRoundedRect(chip, 4))
            {
                g.FillPath(Theme.CachedBrush(chipBg), cPath);
                g.DrawPath(Theme.CachedPen(Color.FromArgb(140, fillCol), 1f), cPath);
            }
            TextRenderer.DrawText(g, string.Format("{0}/{1}", passed, total), fScore, chip, fillCol, Color.Transparent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void DrawKVRow(Graphics g, int x, int y, int w, int h, bool alt, string key, string val, bool accentVal)
        {
            Color rowBg = Theme.IsLightTheme
                ? (alt ? Color.FromArgb(234, 240, 249) : Color.FromArgb(246, 249, 254))
                : (alt ? Theme.BgCardAlt : Theme.BgCard);
            Color rowBd = Theme.IsLightTheme ? Theme.Border : (alt ? Color.FromArgb(36, 46, 66) : Color.FromArgb(28, 36, 52));
            Rectangle rowRect = new Rectangle(x, y + 1, w, h - 3);
            using (var rPath = Theme.CreateRoundedRect(rowRect, 5))
            {
                g.FillPath(Theme.CachedBrush(rowBg), rPath);
                g.DrawPath(Theme.CachedPen(rowBd, 1f), rPath);
            }
            Color accentStrip = accentVal ? Theme.AccentBlue : Theme.Border;
            int stripX = Theme.IsPersian ? (rowRect.Right - 4) : (rowRect.X + 2);
            g.FillRectangle(Theme.CachedBrush(Color.FromArgb(accentVal ? 180 : 90, accentStrip)),
                stripX, rowRect.Y + 4, 2, Math.Max(4, rowRect.Height - 8));

            int kw = 94;
            Font fk = Theme.CachedUiFont(8.2f);
            Font fv = Theme.CachedMonoFont(8.1f);
            Color valCol = accentVal ? Theme.AccentBlue : Theme.TextPrimary;
            if (Theme.IsPersian)
            {
                Theme.DrawClearTypeText(g, key, fk, new Rectangle(x + w - kw - 6, y, kw, h - 1), Theme.TextSecondary, rowBg,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, val, fv, new Rectangle(x + 8, y, Math.Max(40, w - kw - 18), h - 1),
                    valCol, rowBg, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            }
            else
            {
                Theme.DrawClearTypeText(g, key, fk, new Rectangle(x + 8, y, kw, h - 1), Theme.TextSecondary, rowBg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, val, fv, new Rectangle(x + kw + 10, y, Math.Max(40, w - kw - 18), h - 1),
                    valCol, rowBg, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            }
        }

        private static void DrawCheck(Graphics g, int x, int y, int w, int h, bool pass, string text)
        {
            Color c = pass ? (Theme.IsLightTheme ? Color.FromArgb(5, 130, 90) : Theme.Green) : (Theme.IsLightTheme ? Color.FromArgb(180, 100, 5) : Theme.Amber);
            Color bg = Theme.IsLightTheme
                ? (pass ? Color.FromArgb(224, 247, 236) : Color.FromArgb(254, 243, 222))
                : (pass ? Color.FromArgb(16, 36, 33) : Color.FromArgb(34, 28, 19));
            Color bd = Theme.IsLightTheme
                ? (pass ? Color.FromArgb(134, 212, 178) : Color.FromArgb(235, 188, 118))
                : (pass ? Color.FromArgb(36, 86, 68) : Color.FromArgb(74, 58, 28));
            Rectangle rowRect = new Rectangle(x, y + 1, w, h - 3);
            using (var rPath = Theme.CreateRoundedRect(rowRect, 5))
            {
                g.FillPath(Theme.CachedBrush(bg), rPath);
                g.DrawPath(Theme.CachedPen(bd, 1f), rPath);
            }

            int dotSize = 8;
            int dotY = y + (h - dotSize) / 2;
            int pad = 20;
            if (Theme.IsPersian)
            {
                g.FillEllipse(Theme.CachedBrush(c), x + w - 14, dotY, dotSize, dotSize);
                Theme.DrawClearTypeText(g, text, Theme.CachedUiFont(8.2f),
                    new Rectangle(x + 6, y, w - pad - 4, h - 1), c, bg,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
            else
            {
                g.FillEllipse(Theme.CachedBrush(c), x + 7, dotY, dotSize, dotSize);
                Theme.DrawClearTypeText(g, text, Theme.CachedUiFont(8.2f),
                    new Rectangle(x + pad, y, w - pad - 6, h - 1), c, bg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
