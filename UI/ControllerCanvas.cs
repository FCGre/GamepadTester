using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    public sealed partial class ControllerCanvas : Control, IThemeableView, ILocalizableView
    {
        private sealed class Ripple
        {
            public float X;
            public float Y;
            public float Progress;
            public Color Color;
        }

        private static readonly StringFormat _sfTypoCenter = CreateTypoCenter();
        private static readonly StringFormat _sfTypoTopCenter = CreateTypoTopCenter();

        private static StringFormat CreateTypoCenter()
        {
            var sf = (StringFormat)StringFormat.GenericTypographic.Clone();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            return sf;
        }

        public void ApplyTheme()
        {
            BackColor = Theme.BgCard;
            if (_host3D != null) _host3D.PushTheme();
            Invalidate();
        }

        public void ApplyLocalization()
        {
            if (_host3D != null) _host3D.PushTheme();
            Invalidate();
        }

        private static StringFormat CreateTypoTopCenter()
        {
            var sf = (StringFormat)StringFormat.GenericTypographic.Clone();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Near;
            sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            return sf;
        }

        private static void DrawCrispLabel(Graphics g, string text, Font font, Color color, RectangleF bounds, bool darkBackdrop, float dy = 0.4f)
        {
            Color shadowCol = darkBackdrop ? Color.FromArgb(145, 0, 0, 0) : Color.FromArgb(135, 255, 255, 255);
            RectangleF sr = new RectangleF(bounds.X, bounds.Y + dy + 0.65f, bounds.Width, bounds.Height);
            g.DrawString(text, font, Theme.CachedBrush(shadowCol), sr, _sfTypoCenter);
            RectangleF r = new RectangleF(bounds.X, bounds.Y + dy, bounds.Width, bounds.Height);
            g.DrawString(text, font, Theme.CachedBrush(color), r, _sfTypoCenter);
        }

        private static void DrawMicroCaption(Graphics g, string text, Font font, Color color, float cx, float topY, bool darkBackdrop)
        {
            Color shadowCol = darkBackdrop ? Color.FromArgb(140, 0, 0, 0) : Color.FromArgb(145, 255, 255, 255);
            g.DrawString(text, font, Theme.CachedBrush(shadowCol), cx, topY + 0.65f, _sfTypoTopCenter);
            g.DrawString(text, font, Theme.CachedBrush(color), cx, topY, _sfTypoTopCenter);
        }

        private static readonly GraphicsPath _cachedDs5Body = CreateDualSenseBodyPath(0f, 0f);
        private static readonly GraphicsPath _cachedDs5Trim = CreateDualSenseTrimPath();
        private static readonly GraphicsPath _cachedDs5Touchpad = CreateDs5TouchpadPath();
        private static readonly GraphicsPath _cachedDs4Body = CreateDS4BodyPath(0f, 0f);
        private static readonly GraphicsPath _cachedXboxBody = CreateXboxBodyPath(0f, 0f);

        private ControllerSnapshot _snapshot;
        private ButtonStates _prevButtons;
        private Color _lightbarColor = Color.FromArgb(0, 112, 255);
        private byte _rumbleLeft;
        private byte _rumbleRight;
        private AdaptiveTriggerMode _l2Mode = AdaptiveTriggerMode.Off;
        private AdaptiveTriggerMode _r2Mode = AdaptiveTriggerMode.Off;

        // Smooth animation state
        private float _animL2;
        private float _animR2;
        private float _animLX;
        private float _animLY;
        private float _animRX;
        private float _animRY;
        private float _pulsePhase;
        private float _rumbleAngleL;
        private float _rumbleAngleR;
        private readonly Random _rng = new Random();
        private readonly List<Ripple> _ripples = new List<Ripple>();
        private readonly float[] _btnGlow = new float[19]; // smooth glow decay envelope for every button!
        private readonly bool[] _curBtnScratch = new bool[19];

        private Bitmap _auraBmp;
        private int _auraW, _auraH, _auraKeyArgb;
        private Bitmap _shellBmp;
        private int _shellW, _shellH, _shellThemeIdx = -1, _shellModelKey = -1;
        private long _lastRenderedPacket = -1;
        private bool _lastConnected;
        private int _lastAuraColorArgb;
        private AdaptiveTriggerMode _lastRenderedL2 = AdaptiveTriggerMode.Off;
        private AdaptiveTriggerMode _lastRenderedR2 = AdaptiveTriggerMode.Off;

        // Offline WebGL Three.js + WebView2 3D Controller Host (exact GLB/GLTF models from KevzPeter/Online-Controller-Tester)
        private Controller3DHost _host3D;
        private readonly bool _web3DAvailable;
        private bool _is3DMode;
        private Rectangle _modePillRect;
        private bool _modeHovered;

        public bool Is3DMode
        {
            get { return _is3DMode; }
            set
            {
                bool target = value && _web3DAvailable;
                if (_is3DMode == target) return;
                _is3DMode = target;
                if (_is3DMode && _host3D == null && IsHandleCreated && !DesignMode)
                {
                    EnsureHost3D();
                }
                if (_host3D != null)
                {
                    _host3D.SetVisible(_is3DMode);
                    if (_is3DMode) _host3D.PushState(_snapshot, _lightbarColor, true);
                }
                Invalidate();
            }
        }

        public bool IsWeb3DActive { get { return _is3DMode && _host3D != null && _host3D.IsReady; } }

        public void SetRenderActive(bool active)
        {
            if (_host3D != null)
                _host3D.SetActive(active && _is3DMode);
        }

        public bool IsWeb3DAvailable { get { return _web3DAvailable; } }

        public void Recenter3D()
        {
            if (_host3D != null)
                _host3D.Recenter();
        }

        private static bool ProbeWeb3D()
        {
            try
            {
                return Controller3DHost.IsRuntimeAvailable();
            }
            catch
            {
                return false;
            }
        }

        public ControllerCanvas()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.BgCard;
            _web3DAvailable = ProbeWeb3D();
            _is3DMode = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Lazy-init WebView2 only when user actually switches to 3D mode (saves startup RAM & boot time)
            if (_is3DMode && _web3DAvailable && _host3D == null && !DesignMode)
                EnsureHost3D();
        }

        private void EnsureHost3D()
        {
            if (_host3D != null || !_web3DAvailable || IsDisposed || DesignMode) return;
            try
            {
                _host3D = new Controller3DHost(
                    this,
                    delegate
                    {
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke((MethodInvoker)delegate { Is3DMode = false; });
                    },
                    delegate
                    {
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (_host3D != null)
                                {
                                    _host3D.SetVisible(_is3DMode);
                                    _host3D.PushState(_snapshot, _lightbarColor, true);
                                }
                            });
                    });
                _host3D.EnsureInitialized();
                _host3D.SetVisible(_is3DMode);
            }
            catch
            {
                _is3DMode = false;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && _modePillRect.Width > 0 && _modePillRect.Contains(e.Location))
            {
                Is3DMode = !Is3DMode;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hovMode = _modePillRect.Width > 0 && _modePillRect.Contains(e.Location);
            if (hovMode != _modeHovered)
            {
                _modeHovered = hovMode;
                Cursor = hovMode ? Cursors.Hand : Cursors.Default;
                Invalidate(_modePillRect);
            }
        }

        public void UpdateState(ControllerSnapshot snapshot, Color lightbarColor, byte rumbleLeft = 0, byte rumbleRight = 0,
            AdaptiveTriggerMode l2Mode = AdaptiveTriggerMode.Off, AdaptiveTriggerMode r2Mode = AdaptiveTriggerMode.Off)
        {
            _snapshot = snapshot;
            _lightbarColor = lightbarColor;
            _rumbleLeft = rumbleLeft;
            _rumbleRight = rumbleRight;
            _l2Mode = l2Mode;
            _r2Mode = r2Mode;

            var s = snapshot ?? new ControllerSnapshot();
            if (_host3D != null && _is3DMode)
            {
                _host3D.PushState(s, lightbarColor);
                if (_host3D.IsReady)
                    return;
            }

            // Smooth interpolation for crisp 60fps movement
            _animL2 += (s.L2 - _animL2) * 0.45f;
            _animR2 += (s.R2 - _animR2) * 0.45f;
            _animLX += (s.LeftStickX - _animLX) * 0.65f;
            _animLY += (s.LeftStickY - _animLY) * 0.65f;
            _animRX += (s.RightStickX - _animRX) * 0.65f;
            _animRY += (s.RightStickY - _animRY) * 0.65f;
            _pulsePhase = (_pulsePhase + 0.06f) % ((float)Math.PI * 2f);
            if (rumbleLeft > 0) _rumbleAngleL = (_rumbleAngleL + 12f + rumbleLeft * 0.22f) % 360f;
            if (rumbleRight > 0) _rumbleAngleR = (_rumbleAngleR + 18f + rumbleRight * 0.28f) % 360f;

            UpdateButtonGlows(s.Buttons);
            DetectButtonRipples(s);
            _prevButtons = s.Buttons;

            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                _ripples[i].Progress += 0.07f;
                if (_ripples[i].Progress >= 1f)
                    _ripples.RemoveAt(i);
            }

            bool hasAnim = _ripples.Count > 0 || (rumbleLeft > 4 || rumbleRight > 4);
            for (int i = 0; i < _btnGlow.Length; i++)
            {
                if (_btnGlow[i] > 0.02f) { hasAnim = true; break; }
            }
            bool stateChanged = s.Connected != _lastConnected
                || s.PacketCount != _lastRenderedPacket
                || l2Mode != _lastRenderedL2
                || r2Mode != _lastRenderedR2
                || lightbarColor.ToArgb() != _lastAuraColorArgb;

            if (s.Connected || hasAnim || stateChanged)
            {
                _lastConnected = s.Connected;
                _lastRenderedPacket = s.PacketCount;
                _lastRenderedL2 = l2Mode;
                _lastRenderedR2 = r2Mode;
                _lastAuraColorArgb = lightbarColor.ToArgb();
                Invalidate();
            }
        }

        private void UpdateButtonGlows(ButtonStates b)
        {
            _curBtnScratch[0] = b.Cross;
            _curBtnScratch[1] = b.Circle;
            _curBtnScratch[2] = b.Square;
            _curBtnScratch[3] = b.Triangle;
            _curBtnScratch[4] = b.L1;
            _curBtnScratch[5] = b.R1;
            _curBtnScratch[6] = b.L2Digital;
            _curBtnScratch[7] = b.R2Digital;
            _curBtnScratch[8] = b.DPadUp;
            _curBtnScratch[9] = b.DPadDown;
            _curBtnScratch[10] = b.DPadLeft;
            _curBtnScratch[11] = b.DPadRight;
            _curBtnScratch[12] = b.L3;
            _curBtnScratch[13] = b.R3;
            _curBtnScratch[14] = b.Share;
            _curBtnScratch[15] = b.Options;
            _curBtnScratch[16] = b.PS;
            _curBtnScratch[17] = b.TouchpadClick;
            _curBtnScratch[18] = b.Mute;
            for (int i = 0; i < _curBtnScratch.Length; i++)
            {
                if (_curBtnScratch[i]) _btnGlow[i] = 1f;
                else _btnGlow[i] *= 0.82f;
                if (_btnGlow[i] < 0.02f) _btnGlow[i] = 0f;
            }
        }

        private void DetectButtonRipples(ControllerSnapshot s)
        {
            if (!s.Connected) return;
            bool isXbox = s.Kind == ControllerKind.XInput;
            var b = s.Buttons;
            var p = _prevButtons;

            if (isXbox)
            {
                if (b.Triangle && !p.Triangle) AddRipple(406, 100, Theme.Amber);
                if (b.Circle && !p.Circle) AddRipple(436, 130, Theme.Red);
                if (b.Cross && !p.Cross) AddRipple(406, 160, Theme.Green);
                if (b.Square && !p.Square) AddRipple(376, 130, Theme.AccentBlue);
                if (b.L3 && !p.L3) AddRipple(116, 130, Theme.Green);
                if (b.R3 && !p.R3) AddRipple(336, 206, Theme.Green);
                if (b.PS && !p.PS) AddRipple(260, 102, Theme.Green);
                if (b.DPadUp && !p.DPadUp) AddRipple(180, 180, Theme.AccentBlue);
                if (b.DPadDown && !p.DPadDown) AddRipple(180, 232, Theme.AccentBlue);
                if (b.DPadLeft && !p.DPadLeft) AddRipple(154, 206, Theme.AccentBlue);
                if (b.DPadRight && !p.DPadRight) AddRipple(206, 206, Theme.AccentBlue);
            }
            else
            {
                if (b.Triangle && !p.Triangle) AddRipple(406, 102, Theme.Green);
                if (b.Circle && !p.Circle) AddRipple(436, 132, Theme.Red);
                if (b.Cross && !p.Cross) AddRipple(406, 162, Theme.AccentBlue);
                if (b.Square && !p.Square) AddRipple(376, 132, Theme.Pink);
                if (b.L3 && !p.L3) AddRipple(184, 210, Theme.Green);
                if (b.R3 && !p.R3) AddRipple(336, 210, Theme.Green);
                if (b.PS && !p.PS) AddRipple(260, 192, Theme.AccentBlue);
                if (b.DPadUp && !p.DPadUp) AddRipple(114, 104, Theme.AccentBlue);
                if (b.DPadDown && !p.DPadDown) AddRipple(114, 160, Theme.AccentBlue);
                if (b.DPadLeft && !p.DPadLeft) AddRipple(86, 132, Theme.AccentBlue);
                if (b.DPadRight && !p.DPadRight) AddRipple(142, 132, Theme.AccentBlue);
            }
        }

        private void AddRipple(float x, float y, Color c)
        {
            if (_ripples.Count > 16) _ripples.RemoveAt(0);
            _ripples.Add(new Ripple { X = x, Y = y, Progress = 0f, Color = c });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.TextContrast = 1;

            Theme.DrawHudPanelChrome(g, Width, Height, true);

            var s = _snapshot ?? new ControllerSnapshot();
            bool isXbox = s.IsXboxLayout;
            bool isDs4 = s.Kind == ControllerKind.DualShock4;
            bool isSwitch = s.IsSwitchLayout;

            // Cached radial gaming spotlight glow behind controller (quantized pulse avoids per-frame PathGradientBrush churn)
            bool lowPower = Core.SystemCaps.IsLowPowerOrRdp;
            if (Width > 40 && Height > 40)
            {
                float breath = lowPower ? 0.92f : (0.85f + 0.15f * (float)Math.Sin(_pulsePhase));
                int rawAlpha = s.Connected ? (int)(66 * breath) : (int)(32 * breath);
                int qAlpha = (rawAlpha / 6) * 6;
                Color baseCol = s.Connected
                    ? (isXbox ? Theme.Green : isSwitch ? Theme.Red : _lightbarColor)
                    : Theme.AccentBlue;
                Color aura = Color.FromArgb(qAlpha, baseCol);
                EnsureAuraBitmap(Width, Height, aura);
                if (_auraBmp != null)
                    g.DrawImageUnscaled(_auraBmp, 0, 0);
            }

            // Virtual coordinate space: 520 x 340
            float vw = 520f, vh = 340f;
            float bottomPad = s.Connected ? 16f : 52f;
            float scale = Math.Min((Width - 16f) / vw, Math.Max(40f, Height - bottomPad - 8f) / vh);
            if (scale <= 0.1f) return;

            float ox = (Width - vw * scale) * 0.5f;
            float oy = Math.Max(6f, (Height - bottomPad - vh * scale) * 0.5f);

            // Live vibration shake animation when rumble motors are running (skipped on battery/RDP)
            float shakeX = 0f, shakeY = 0f;
            int totalRumble = _rumbleLeft + _rumbleRight;
            if (!lowPower && s.Connected && totalRumble > 10)
            {
                float mag = Math.Min(4.5f, totalRumble / 110f);
                shakeX = (float)(_rng.NextDouble() * 2.0 - 1.0) * mag;
                shakeY = (float)(_rng.NextDouble() * 2.0 - 1.0) * mag;
            }

            g.TranslateTransform(ox + shakeX, oy + shakeY);
            g.ScaleTransform(scale, scale);

            // Top Triggers & Bumpers (drawn behind top edge of controller shell)
            DrawTriggerGauge(g, 82, 8 + _animL2 * 3.5f, 100, 22, s.LeftTriggerLabel, _animL2, s.Buttons.L2Digital, _l2Mode);
            DrawTriggerGauge(g, 338, 8 + _animR2 * 3.5f, 100, 22, s.RightTriggerLabel, _animR2, s.Buttons.R2Digital, _r2Mode);

            DrawShoulderBumper(g, 80, 36 + _btnGlow[4] * 2f, 102, 22, isSwitch ? "L" : (isXbox ? "LB" : "L1"), s.Buttons.L1 || _btnGlow[4] > 0.25f, true);
            DrawShoulderBumper(g, 338, 36 + _btnGlow[5] * 2f, 102, 22, isSwitch ? "R" : (isXbox ? "RB" : "R1"), s.Buttons.R1 || _btnGlow[5] > 0.25f, false);

            bool isThirdParty = s.IsThirdParty || s.Kind == ControllerKind.GenericHid || s.Kind == ControllerKind.GenericWinMM;
            int shellKey = isSwitch ? 3 : (isXbox ? (isThirdParty ? 4 : 2) : (isDs4 ? 1 : 0));
            EnsureShellBitmap(Width, Height, ox, oy, scale, shellKey);
            if (_shellBmp != null)
            {
                GraphicsState st = g.Save();
                g.ResetTransform();
                g.DrawImageUnscaled(_shellBmp, (int)Math.Round(shakeX), (int)Math.Round(shakeY));
                g.Restore(st);
            }

            if (isXbox || isSwitch)
                DrawXboxOrSwitchController(g, s, isSwitch);
            else if (isDs4)
                DrawDualShock4Controller(g, s);
            else
                DrawDualSenseController(g, s);

            // Live Rumble Motor Visualizers inside left/right grips
            if (s.Connected && (_rumbleLeft > 4 || _rumbleRight > 4))
            {
                DrawRumbleMotor(g, 92f, 232f, _rumbleLeft, _rumbleAngleL, Theme.Amber);
                DrawRumbleMotor(g, 428f, 232f, _rumbleRight, _rumbleAngleR, Theme.AccentBlue);
            }

            // Expanding Press Ripples
            foreach (var r in _ripples)
            {
                float rad = 12f + r.Progress * 22f;
                int alpha = Math.Max(0, (int)((1f - r.Progress) * 190));
                g.DrawEllipse(Theme.CachedPen(Color.FromArgb(alpha, r.Color), 2.2f), r.X - rad, r.Y - rad, rad * 2f, rad * 2f);
            }

            // Top-right 3D switch pill (only when WebGL 3D is available; inside WebView2 the 2D button lives in the HUD)
            g.ResetTransform();
            if (_web3DAvailable)
            {
                Font fm = Theme.CachedLatinFont(7.8f, FontStyle.Bold);
                int mw = 46;
                _modePillRect = new Rectangle(Math.Max(12, Width - mw - 12), 10, mw, 22);
                using (var mp2 = Theme.CreateRoundedRect(_modePillRect, 6))
                {
                    Color pBg = _modeHovered ? Theme.AccentIndigo : Theme.BgCardAlt;
                    g.FillPath(Theme.CachedBrush(pBg), mp2);
                    g.DrawPath(Theme.CachedPen(_modeHovered ? Theme.AccentBlue : Theme.Border, 1.1f), mp2);
                }
                TextRenderer.DrawText(g, "3D", fm, _modePillRect, _modeHovered ? Color.White : Theme.AccentBlue, Color.Transparent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            else
            {
                _modePillRect = Rectangle.Empty;
            }

            if (s.Connected)
            {
                g.ResetTransform();
                string badgeTxt = s.IsThirdParty
                    ? string.Format("{0} • 3rd-Party", s.Kind)
                    : (s.Kind == ControllerKind.DualSenseEdge ? "DualSense Edge"
                        : s.Kind == ControllerKind.DualSense ? "DualSense"
                        : s.Kind == ControllerKind.DualShock4 ? "DualShock 4"
                        : s.Kind == ControllerKind.SwitchPro ? "Switch Pro"
                        : "Xbox / XInput");
                Font fb = Theme.CachedLatinFont(7.6f, FontStyle.Bold);
                int txtW = TextRenderer.MeasureText(badgeTxt, fb).Width;
                int bw = txtW + 34;
                Rectangle mPill = new Rectangle(12, 10, bw, 22);
                Color mBg = Theme.IsLightTheme ? Color.FromArgb(228, 236, 248) : Color.FromArgb(200, 18, 25, 38);
                Color mFg = isXbox ? Theme.Green : (isSwitch ? Theme.Amber : Theme.AccentBlue);
                using (var mp = Theme.CreateRoundedRect(mPill, 6))
                {
                    g.FillPath(Theme.CachedBrush(mBg), mp);
                    g.DrawPath(Theme.CachedPen(Color.FromArgb(120, mFg), 1f), mp);
                }
                GamepadIconRenderer.DrawMiniGamepad(g, new RectangleF(mPill.X + 6f, mPill.Y + 5f, 17f, 11.5f), s.Kind, mFg, !Theme.IsLightTheme);
                Rectangle mTxtRect = new Rectangle(mPill.X + 24, mPill.Y, mPill.Width - 26, mPill.Height);
                TextRenderer.DrawText(g, badgeTxt, fb, mTxtRect, mFg, Color.Transparent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            if (s.Connected && s.IsReadOnlyMode)
            {
                g.ResetTransform();
                Font fw = Theme.CachedUiFont(8.0f, FontStyle.Bold);
                string warn = string.IsNullOrEmpty(s.InterferenceWarning)
                    ? LocalizationStrings.Get("canvas.readonly")
                    : string.Format(LocalizationStrings.Get("canvas.readonly_locked_fmt"), s.InterferenceWarning);
                int ww = Math.Min(Width - 20, TextRenderer.MeasureText(warn, fw).Width + 24);
                Rectangle wPill = new Rectangle((Width - ww) / 2, Height - 30, ww, 22);
                Color wBg = Theme.IsLightTheme ? Color.FromArgb(254, 240, 214) : Color.FromArgb(210, 48, 32, 12);
                using (var wp = Theme.CreateRoundedRect(wPill, 11))
                {
                    g.FillPath(Theme.CachedBrush(wBg), wp);
                    g.DrawPath(Theme.CachedPen(Theme.Amber, 1.1f), wp);
                }
                TextRenderer.DrawText(g, warn, fw, wPill, Theme.Amber, Color.Transparent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            // Sleek Pulsing Disconnected HUD Badge + soft Idle Dimming veil over controller diagram
            if (!s.Connected)
            {
                g.ResetTransform();
                g.FillRectangle(Theme.CachedBrush(Color.FromArgb(Theme.IsLightTheme ? 72 : 88, Theme.BgWindow)), 4, 4, Width - 8, Height - 8);
                float breath = 0.55f + 0.45f * (float)Math.Sin(_pulsePhase);
                Font f = Theme.CachedUiFont(9.0f, FontStyle.Bold);
                string msg = LocalizationStrings.Get("canvas.waiting");
                int bw = Math.Min(Width - 24, Math.Max(260, TextRenderer.MeasureText(msg, f).Width + 38));
                int bh = 28;
                Rectangle pill = new Rectangle((Width - bw) / 2, Height - bh - 10, bw, bh);
                Color pillBg = Color.FromArgb(232, Theme.BgCard);
                using (var path = Theme.CreateRoundedRect(pill, 14))
                {
                    g.FillPath(Theme.CachedBrush(pillBg), path);
                    g.DrawPath(Theme.CachedPen(Color.FromArgb((int)(140 * breath) + 40, Theme.AccentBlue), 1.2f), path);
                }
                int dotX = Theme.IsPersian ? (pill.Right - 16) : (pill.X + 10);
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb((int)(255 * breath), Theme.Amber)), dotX, pill.Y + (bh - 7) / 2, 7, 7);

                Rectangle txtRect = Theme.IsPersian
                    ? new Rectangle(pill.X + 10, pill.Y, pill.Width - 30, bh)
                    : new Rectangle(pill.X + 20, pill.Y, pill.Width - 28, bh);
                TextFormatFlags pFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (Theme.IsPersian) pFlags |= TextFormatFlags.RightToLeft;
                TextRenderer.DrawText(g, msg, f, txtRect, Theme.TextPrimary, pFlags);
            }
        }

        private void EnsureAuraBitmap(int w, int h, Color aura)
        {
            int argb = aura.ToArgb();
            if (_auraBmp != null && _auraW == w && _auraH == h && _auraKeyArgb == argb)
                return;

            if (_auraBmp != null)
            {
                _auraBmp.Dispose();
                _auraBmp = null;
            }
            if (w <= 8 || h <= 8 || aura.A <= 0)
                return;

            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics bg = Graphics.FromImage(bmp))
            using (var gp = new GraphicsPath())
            {
                bg.SmoothingMode = SmoothingMode.AntiAlias;
                gp.AddEllipse(w * 0.12f, h * 0.06f, w * 0.76f, h * 0.88f);
                using (var pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = aura;
                    pgb.SurroundColors = new[] { Color.FromArgb(0, aura) };
                    bg.FillPath(pgb, gp);
                }
            }
            _auraBmp = bmp;
            _auraW = w;
            _auraH = h;
            _auraKeyArgb = argb;
        }

        private void EnsureShellBitmap(int w, int h, float ox, float oy, float scale, int shellKey)
        {
            if (_shellBmp != null && _shellW == w && _shellH == h && _shellThemeIdx == Theme.ColorThemeIndex && _shellModelKey == shellKey)
                return;

            if (_shellBmp != null)
            {
                _shellBmp.Dispose();
                _shellBmp = null;
            }
            if (w <= 8 || h <= 8) return;

            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics bg = Graphics.FromImage(bmp))
            {
                bg.SmoothingMode = SmoothingMode.AntiAlias;
                bg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                bg.TranslateTransform(ox, oy);
                bg.ScaleTransform(scale, scale);
                RenderStaticShell(bg, shellKey);
            }
            _shellBmp = bmp;
            _shellW = w;
            _shellH = h;
            _shellThemeIdx = Theme.ColorThemeIndex;
            _shellModelKey = shellKey;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_host3D != null)
                {
                    _host3D.Dispose();
                    _host3D = null;
                }
                if (_auraBmp != null)
                {
                    _auraBmp.Dispose();
                    _auraBmp = null;
                }
                if (_shellBmp != null)
                {
                    _shellBmp.Dispose();
                    _shellBmp = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
