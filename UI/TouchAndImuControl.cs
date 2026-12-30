using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    public sealed class TouchAndImuControl : Control, IThemeableView, ILocalizableView
    {
        private const int TpCols = 12;
        private const int TpRows = 7;

        private ControllerSnapshot _snapshot;
        private readonly List<PointF> _trail1 = new List<PointF>();
        private readonly List<PointF> _trail2 = new List<PointF>();
        private readonly bool[,] _tpCells = new bool[TpCols, TpRows];
        private int _tpCoveredCells;
        private RectangleF _clearBtnRect;
        private bool _clearHovered;
        private RectangleF _tareBtnRect;
        private bool _tareHovered;

        private float _smoothRollDeg;
        private float _smoothPitchDeg;
        private float _smoothYawDeg;
        private float _rollZeroOffset;
        private float _pitchZeroOffset;
        private float _pulsePhase;
        private float _sGx, _sGy, _sGz, _sAx, _sAy, _sAz;

        private GraphicsPath _horizonClipPath;
        private float _horizonClipX, _horizonClipY, _horizonClipD;
        private LinearGradientBrush _skyBrush;
        private LinearGradientBrush _gndBrush;
        private float _horizonBrushD;

        public event EventHandler RequestTareSensors;

        public TouchAndImuControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.BgCard;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hovClear = _clearBtnRect.Contains(e.Location);
            bool hovTare = _tareBtnRect.Contains(e.Location);
            if (hovClear != _clearHovered || hovTare != _tareHovered)
            {
                _clearHovered = hovClear;
                _tareHovered = hovTare;
                Cursor = (hovClear || hovTare) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_clearHovered || _tareHovered)
            {
                _clearHovered = false;
                _tareHovered = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_clearBtnRect.Contains(e.Location))
                    ClearTrail();
                else if (_tareBtnRect.Contains(e.Location))
                    TareSensors();
            }
            base.OnMouseClick(e);
        }

        public void TareSensors()
        {
            _rollZeroOffset += _smoothRollDeg;
            _pitchZeroOffset += _smoothPitchDeg;
            _smoothRollDeg = 0f;
            _smoothPitchDeg = 0f;
            _smoothYawDeg = 0f;
            if (RequestTareSensors != null)
                RequestTareSensors(this, EventArgs.Empty);
            Invalidate();
        }

        public void ClearTrail()
        {
            _trail1.Clear();
            _trail2.Clear();
            Array.Clear(_tpCells, 0, _tpCells.Length);
            _tpCoveredCells = 0;
            Invalidate();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.BgCard;
            Invalidate();
        }

        public void ApplyLocalization()
        {
            Invalidate();
        }

        private static readonly float[] _padDx = { -0.92f, 0.92f, 1.24f, 1.12f, 0.60f, -0.60f, -1.12f, -1.24f };
        private static readonly float[] _padDz = { -0.68f, -0.68f, -0.18f, 0.88f, 0.44f, 0.44f, 0.88f, -0.18f };
        private readonly PointF[] _projScratch = new PointF[16];
        private readonly PointF[] _topPolyScratch = new PointF[8];
        private readonly PointF[] _sideScratch = new PointF[4];
        private readonly float[] _zDepthScratch = new float[16];
        private long _lastRenderPacket = -1;
        private bool _lastRenderConnected;

        public void UpdateState(ControllerSnapshot snapshot)
        {
            _snapshot = snapshot;
            bool connected = (snapshot != null && snapshot.Connected);
            if (connected)
            {
                _pulsePhase = (_pulsePhase + 0.12f) % ((float)Math.PI * 2f);
                _sGx += (snapshot.GyroX - _sGx) * 0.45f;
                _sGy += (snapshot.GyroY - _sGy) * 0.45f;
                _sGz += (snapshot.GyroZ - _sGz) * 0.45f;
                _sAx += (snapshot.AccelX - _sAx) * 0.45f;
                _sAy += (snapshot.AccelY - _sAy) * 0.45f;
                _sAz += (snapshot.AccelZ - _sAz) * 0.45f;
                if (snapshot.HasTouchpad)
                {
                    if (snapshot.Touch1.Active)
                    {
                        float nx = snapshot.Touch1.X / (float)snapshot.TouchpadMaxX;
                        float ny = snapshot.Touch1.Y / (float)snapshot.TouchpadMaxY;
                        AddTrailPoint(_trail1, nx, ny);
                        MarkTouchCell(nx, ny);
                    }
                    if (snapshot.Touch2.Active)
                    {
                        float nx = snapshot.Touch2.X / (float)snapshot.TouchpadMaxX;
                        float ny = snapshot.Touch2.Y / (float)snapshot.TouchpadMaxY;
                        AddTrailPoint(_trail2, nx, ny);
                        MarkTouchCell(nx, ny);
                    }
                }

                if (snapshot.HasIMU)
                {
                    _smoothYawDeg += snapshot.GyroY * 0.00018f;
                    if (_smoothYawDeg > 180f) _smoothYawDeg -= 360f;
                    else if (_smoothYawDeg < -180f) _smoothYawDeg += 360f;

                    double ax = snapshot.AccelX;
                    double ay = snapshot.AccelY;
                    double az = snapshot.AccelZ;
                    if (Math.Abs(ax) + Math.Abs(ay) + Math.Abs(az) > 200)
                    {
                        float roll = (float)(Math.Atan2(-ax, ay) * 180.0 / Math.PI) - _rollZeroOffset;
                        float pitch = (float)(Math.Atan2(az, Math.Sqrt(ax * ax + ay * ay)) * 180.0 / Math.PI) - _pitchZeroOffset;
                        _smoothRollDeg += (roll - _smoothRollDeg) * 0.25f;
                        _smoothPitchDeg += (pitch - _smoothPitchDeg) * 0.25f;
                    }
                }
            }
            bool dirty = connected || (_lastRenderConnected != connected) || (snapshot != null && snapshot.PacketCount != _lastRenderPacket);
            _lastRenderConnected = connected;
            _lastRenderPacket = snapshot != null ? snapshot.PacketCount : -1;
            if (Visible && dirty) Invalidate();
        }

        private void MarkTouchCell(float nx, float ny)
        {
            int c = Math.Max(0, Math.Min(TpCols - 1, (int)(nx * TpCols)));
            int r = Math.Max(0, Math.Min(TpRows - 1, (int)(ny * TpRows)));
            if (!_tpCells[c, r])
            {
                _tpCells[c, r] = true;
                _tpCoveredCells++;
            }
        }

        private static void AddTrailPoint(List<PointF> trail, float nx, float ny)
        {
            nx = Math.Max(0f, Math.Min(1f, nx));
            ny = Math.Max(0f, Math.Min(1f, ny));
            if (trail.Count > 0)
            {
                PointF last = trail[trail.Count - 1];
                if (Math.Abs(last.X - nx) < 0.002f && Math.Abs(last.Y - ny) < 0.002f)
                    return;
            }
            trail.Add(new PointF(nx, ny));
            if (trail.Count > 120)
                trail.RemoveAt(0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Theme.DrawHudPanelChrome(g, Width, Height, true);

            var s = _snapshot ?? new ControllerSnapshot();

            // Left: Touchpad | Right: 6-Axis IMU Bars + Live Attitude Horizon
            float ratio = Width < 460 ? 0.41f : 0.44f;
            int maxPadW = Math.Max(130, Width - 210);
            int padW = Math.Max(130, Math.Min(maxPadW, (int)((Width - 28) * ratio)));
            int topHeaderH = 42;
            int padH = Math.Max(60, Height - topHeaderH - 12);
            RectangleF tpRect = new RectangleF(10, topHeaderH, padW, padH);
            float imuX = tpRect.Right + (Width < 460 ? 10 : 14);
            float imuTotalW = Math.Max(120, Width - imuX - 10);

            int btnW = Math.Min(98, Math.Max(72, padW / 2 - 4)), btnH = 28;
            int btnX = Theme.IsPersian ? 10 : (int)(tpRect.Right - btnW);
            _clearBtnRect = new RectangleF(btnX, 7f, btnW, btnH);
            Font fBtn = Theme.CachedUiFont(8.8f, FontStyle.Bold);
            Theme.DrawSleekButtonChrome(g, Rectangle.Round(_clearBtnRect), LocalizationStrings.Get("touch.clear"), fBtn, _clearHovered);

            string tareTxt = LocalizationStrings.Get("touch.tare");
            Font fTare = Theme.CachedUiFont(7.8f, FontStyle.Bold);
            int tareW = Math.Min(84, Math.Max(66, TextRenderer.MeasureText(tareTxt, fTare).Width + 12));
            int tareX = Theme.IsPersian ? (int)imuX : (int)(imuX + imuTotalW - tareW);
            _tareBtnRect = new RectangleF(tareX, 7f, tareW, btnH);
            Theme.DrawSleekButtonChrome(g, Rectangle.Round(_tareBtnRect), tareTxt, fTare, _tareHovered);

            Font fTitle = Theme.CachedUiFont(9.5f, FontStyle.Bold);
            {
                Rectangle tpTitleRect = Theme.IsPersian
                    ? new Rectangle((int)_clearBtnRect.Right + 8, 7, Math.Max(50, (int)tpRect.Right - (int)_clearBtnRect.Right - 8), 28)
                    : new Rectangle(10, 7, Math.Max(50, (int)_clearBtnRect.Left - 14), 28);
                Theme.DrawClearTypeText(g, LocalizationStrings.Get("touch.title"), fTitle, tpTitleRect,
                    Theme.TextPrimary, Theme.BgCard, (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);

                Rectangle imuTitleRect = Theme.IsPersian
                    ? new Rectangle(tareX + tareW + 6, 7, Math.Max(40, (int)imuTotalW - tareW - 6), 28)
                    : new Rectangle((int)imuX, 7, Math.Max(40, tareX - (int)imuX - 6), 28);
                Theme.DrawClearTypeText(g, LocalizationStrings.Get("touch.imu_title"), fTitle, imuTitleRect,
                    Theme.TextPrimary, Theme.BgCard, (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);
            }

            // Draw Touchpad Area
            Color tpBack = Theme.RadarWell;
            g.FillRectangle(Theme.CachedBrush(tpBack), tpRect);
            g.DrawRectangle(Theme.CachedPen(s.Buttons.TouchpadClick ? Theme.AccentBlue : Theme.Border, s.Buttons.TouchpadClick ? 2f : 1.2f),
                tpRect.X, tpRect.Y, tpRect.Width, tpRect.Height);

            if (!s.HasTouchpad && s.Connected)
            {
                Font f = Theme.CachedUiFont(9.2f);
                {
                    Theme.DrawClearTypeText(g, LocalizationStrings.Get("touch.na"),
                        f, Rectangle.Round(tpRect), Theme.TextMuted, tpBack,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
            else
            {
                DrawTouchpadHeatmap(g, tpRect);
                DrawTrail(g, tpRect, _trail1, Color.FromArgb(110, Theme.AccentBlue));
                DrawTrail(g, tpRect, _trail2, Color.FromArgb(110, Theme.Pink));

                DrawTouchFinger(g, tpRect, s.Touch1, s.TouchpadMaxX, s.TouchpadMaxY, Theme.AccentBlue, "F1");
                DrawTouchFinger(g, tpRect, s.Touch2, s.TouchpadMaxX, s.TouchpadMaxY, Theme.Pink, "F2");

                // Crisp footer pill overlay for F1/F2 live coordinates and touchpad coverage %
                int covPct = (int)Math.Round(_tpCoveredCells * 100.0 / (TpCols * TpRows));
                Font fMono = Theme.CachedMonoFont(8.2f);
                Rectangle pillRect = new Rectangle((int)tpRect.X + 4, (int)tpRect.Bottom - 23, Math.Max(60, (int)tpRect.Width - 8), 19);
                Color pillBg = Theme.IsLightTheme ? Color.FromArgb(232, Theme.BgCard) : Color.FromArgb(210, Theme.BgCard);
                using (var pillPath = Theme.CreateRoundedRect(pillRect, 5))
                {
                    g.FillPath(Theme.CachedBrush(pillBg), pillPath);
                    g.DrawPath(Theme.CachedPen(Theme.Border, 1f), pillPath);
                }

                string info = string.Format("F1:{0} F2:{1}{2}",
                    s.Touch1.Active ? (s.Touch1.X + "," + s.Touch1.Y) : "-",
                    s.Touch2.Active ? (s.Touch2.X + "," + s.Touch2.Y) : "-",
                    s.Buttons.TouchpadClick ? " [CLK]" : "");
                Color solidPillBg = Theme.BgCard;
                TextRenderer.DrawText(g, info, fMono,
                    new Rectangle(pillRect.X + 5, pillRect.Y + 1, Math.Max(36, pillRect.Width - 72), pillRect.Height - 2),
                    Theme.TextSecondary, solidPillBg, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);

                string covTxt = string.Format("Cov {0}%", covPct);
                TextRenderer.DrawText(g, covTxt, fMono,
                    new Rectangle(pillRect.Right - 65, pillRect.Y + 1, 60, pillRect.Height - 2),
                    covPct >= 85 ? Theme.Green : Theme.AccentBlue, solidPillBg,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            // Draw IMU Bars + Horizon
            if (!s.HasIMU && s.Connected)
            {
                Font f = Theme.CachedUiFont(9.2f);
                {
                    Theme.DrawClearTypeText(g, LocalizationStrings.Get("touch.no_imu"),
                        f, new Rectangle((int)imuX, topHeaderH, (int)imuTotalW, padH), Theme.TextMuted, Theme.BgCard,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
            else
            {
                float rightPanelW = Math.Min(116f, Math.Max(78f, imuTotalW * 0.36f));
                float barsW = Math.Max(90f, imuTotalW - rightPanelW - 10f);
                float rowH = Math.Max(14f, (padH - 8f) / 6f);
                DrawBipolarBar(g, imuX, topHeaderH + 2 + rowH * 0, barsW, rowH - 3, "GX", (short)_sGx, 16000f, Theme.AccentBlue);
                DrawBipolarBar(g, imuX, topHeaderH + 2 + rowH * 1, barsW, rowH - 3, "GY", (short)_sGy, 16000f, Theme.AccentBlue);
                DrawBipolarBar(g, imuX, topHeaderH + 2 + rowH * 2, barsW, rowH - 3, "GZ", (short)_sGz, 16000f, Theme.AccentBlue);
                DrawBipolarBar(g, imuX, topHeaderH + 2 + rowH * 3, barsW, rowH - 3, "AX", (short)_sAx, 12000f, Theme.Green);
                DrawBipolarBar(g, imuX, topHeaderH + 2 + rowH * 4, barsW, rowH - 3, "AY", (short)_sAy, 12000f, Theme.Green);
                DrawBipolarBar(g, imuX, topHeaderH + 2 + rowH * 5, barsW, rowH - 3, "AZ", (short)_sAz, 12000f, Theme.Green);

                float rx = imuX + barsW + 10f;
                float ry = topHeaderH + 2f;
                float horizonH = Math.Min(padH - 72f, Math.Max(82f, padH * 0.56f));
                DrawAttitudeHorizon(g, rx, ry, rightPanelW, horizonH, s.Connected);
                float boxTop = ry + horizonH + 4f;
                float boxH = Math.Max(46f, (topHeaderH + padH - 2f) - boxTop);
                Draw3DWireframeImu(g, rx, boxTop, rightPanelW, boxH, s.Connected);
            }
        }

        private void DrawTouchpadHeatmap(Graphics g, RectangleF tpRect)
        {
            float padH = Math.Max(16f, tpRect.Height - 20f);
            float cw = tpRect.Width / TpCols;
            float ch = padH / TpRows;
            SolidBrush hitFill = Theme.CachedBrush(Color.FromArgb(Theme.IsLightTheme ? 42 : 48, Theme.Green));
            Pen hitBorder = Theme.CachedPen(Color.FromArgb(80, Theme.Green), 1f);
            Pen gridPen = Theme.CachedPen(Color.FromArgb(Theme.IsLightTheme ? 22 : 24, Theme.TextMuted), 1f);

            for (int c = 0; c < TpCols; c++)
            {
                for (int r = 0; r < TpRows; r++)
                {
                    float cx = tpRect.X + c * cw;
                    float cy = tpRect.Y + r * ch;
                    if (_tpCells[c, r])
                    {
                        g.FillRectangle(hitFill, cx + 1f, cy + 1f, Math.Max(1f, cw - 2f), Math.Max(1f, ch - 2f));
                        g.DrawRectangle(hitBorder, cx + 1f, cy + 1f, Math.Max(1f, cw - 2f), Math.Max(1f, ch - 2f));
                    }
                }
            }
            for (int c = 1; c < TpCols; c++)
            {
                float gx = tpRect.X + c * cw;
                g.DrawLine(gridPen, gx, tpRect.Y + 1f, gx, tpRect.Y + padH - 1f);
            }
            for (int r = 1; r < TpRows; r++)
            {
                float gy = tpRect.Y + r * ch;
                g.DrawLine(gridPen, tpRect.X + 1f, gy, tpRect.Right - 1f, gy);
            }
        }

        private void Draw3DWireframeImu(Graphics g, float x, float y, float w, float h, bool connected)
        {
            if (w < 36f || h < 36f) return;
            Rectangle boxRect = new Rectangle((int)x, (int)y, (int)w, (int)h);
            using (var p = Theme.CreateRoundedRect(boxRect, 6))
            {
                g.FillPath(Theme.CachedBrush(Theme.RadarWell), p);
                g.DrawPath(Theme.CachedPen(Theme.Border, 1f), p);
            }

            // 3D Ergonomic Gamepad Silhouette (16 vertices: top deck 0..7 + bottom shell 8..15)
            float cx = x + w * 0.5f;
            float cy = y + h * 0.54f;
            float scale = Math.Min(w, h) * 0.36f;

            double rx = (_smoothPitchDeg + 24.0) * Math.PI / 180.0;
            double rz = _smoothRollDeg * Math.PI / 180.0;
            double ry = (_smoothYawDeg - 16.0) * Math.PI / 180.0;

            // Top outline (clockwise around gamepad top surface):
            // 0: Left-Shoulder, 1: Right-Shoulder, 2: Right-Mid, 3: Right-Grip Tip,
            // 4: Right-Inner Waist, 5: Left-Inner Waist, 6: Left-Grip Tip, 7: Left-Mid
            const float halfThick = 0.22f;

            double cosY = Math.Cos(ry), sinY = Math.Sin(ry);
            double cosX = Math.Cos(rx), sinX = Math.Sin(rx);
            double cosZ = Math.Cos(rz), sinZ = Math.Sin(rz);

            for (int layer = 0; layer < 2; layer++)
            {
                float yOff = (layer == 0) ? -halfThick : halfThick;
                for (int i = 0; i < 8; i++)
                {
                    int idx = layer * 8 + i;
                    double px = _padDx[i];
                    double py = (i == 3 || i == 6) ? yOff + (layer == 1 ? 0.08f : 0.03f) : yOff;
                    double pz = _padDz[i];

                    // Yaw (Y)
                    double nx = px * cosY + pz * sinY;
                    double nz = -px * sinY + pz * cosY;
                    px = nx; pz = nz;
                    // Pitch (X)
                    double ny = py * cosX - pz * sinX;
                    nz = py * sinX + pz * cosX;
                    py = ny; pz = nz;
                    // Roll (Z)
                    nx = px * cosZ - py * sinZ;
                    ny = px * sinZ + py * cosZ;
                    px = nx; py = ny;

                    double persp = 3.5 / Math.Max(1.4, 3.5 - pz * 0.55);
                    _projScratch[idx] = new PointF(cx + (float)(px * scale * persp), cy + (float)(py * scale * persp));
                    _zDepthScratch[idx] = (float)pz;
                }
            }

            // Subtle translucent shaded 3D side walls + top deck fill for realistic depth
            for (int i = 0; i < 8; i++) _topPolyScratch[i] = _projScratch[i];
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                if ((_zDepthScratch[i] + _zDepthScratch[next]) > -0.35f)
                {
                    _sideScratch[0] = _projScratch[i];
                    _sideScratch[1] = _projScratch[next];
                    _sideScratch[2] = _projScratch[8 + next];
                    _sideScratch[3] = _projScratch[8 + i];
                    int sAlpha = connected ? 32 : 14;
                    g.FillPolygon(Theme.CachedBrush(Color.FromArgb(sAlpha, Theme.AccentIndigo)), _sideScratch);
                }
            }
            using (var topGrad = new LinearGradientBrush(boxRect,
                Color.FromArgb(connected ? 48 : 18, Theme.AccentBlue),
                Color.FromArgb(connected ? 18 : 8, Theme.AccentIndigo), LinearGradientMode.ForwardDiagonal))
                g.FillPolygon(topGrad, _topPolyScratch);

            Color backCol = Color.FromArgb(connected ? 100 : 55, Theme.TextMuted);
            Color topCol = connected ? Theme.AccentBlue : Theme.Border;
            Color noseCol = connected ? Theme.Green : Theme.Border;

            // Bottom rim + side pillars first (depth clarity)
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                g.DrawLine(Theme.CachedPen(backCol, 0.9f), _projScratch[8 + i], _projScratch[8 + next]);
                g.DrawLine(Theme.CachedPen(backCol, 0.9f), _projScratch[i], _projScratch[8 + i]);
            }
            // Top gamepad rim + touchpad bridge accent
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                bool isNose = (i == 0);
                Color col = isNose ? noseCol : ((_zDepthScratch[i] + _zDepthScratch[next]) > -0.25f ? topCol : backCol);
                g.DrawLine(Theme.CachedPen(col, isNose ? 1.8f : 1.35f), _projScratch[i], _projScratch[next]);
            }

            // Small shoulder/touchpad center accent line on top surface
            PointF tpMidL = new PointF((_projScratch[0].X + _projScratch[7].X) * 0.5f, (_projScratch[0].Y + _projScratch[7].Y) * 0.5f);
            PointF tpMidR = new PointF((_projScratch[1].X + _projScratch[2].X) * 0.5f, (_projScratch[1].Y + _projScratch[2].Y) * 0.5f);
            PointF tpL = new PointF(tpMidL.X + (tpMidR.X - tpMidL.X) * 0.30f, tpMidL.Y + (tpMidR.Y - tpMidL.Y) * 0.30f);
            PointF tpR = new PointF(tpMidL.X + (tpMidR.X - tpMidL.X) * 0.70f, tpMidL.Y + (tpMidR.Y - tpMidL.Y) * 0.70f);
            g.DrawLine(Theme.CachedPen(Color.FromArgb(connected ? 120 : 60, noseCol), 1.1f), tpL, tpR);

            Font mini = Theme.CachedMonoFont(6.8f, FontStyle.Bold);
            TextRenderer.DrawText(g, "3D PAD", mini, new Rectangle((int)x + 4, (int)y + 2, 46, 12),
                Theme.TextMuted, Theme.RadarWell, TextFormatFlags.NoPrefix);
        }

        private void EnsureHorizonCache(RectangleF circleRect, float d)
        {
            if (_horizonClipPath == null
                || Math.Abs(_horizonClipX - circleRect.X) > 0.2f
                || Math.Abs(_horizonClipY - circleRect.Y) > 0.2f
                || Math.Abs(_horizonClipD - d) > 0.2f)
            {
                if (_horizonClipPath != null) _horizonClipPath.Dispose();
                _horizonClipPath = new GraphicsPath();
                _horizonClipPath.AddEllipse(circleRect);
                _horizonClipX = circleRect.X;
                _horizonClipY = circleRect.Y;
                _horizonClipD = d;
            }
            if (_skyBrush == null || _gndBrush == null || Math.Abs(_horizonBrushD - d) > 0.2f)
            {
                if (_skyBrush != null) _skyBrush.Dispose();
                if (_gndBrush != null) _gndBrush.Dispose();
                _skyBrush = new LinearGradientBrush(new RectangleF(-d, -d, d * 2, d * 2),
                    Color.FromArgb(18, 36, 68), Color.FromArgb(30, 64, 112), LinearGradientMode.Vertical);
                _gndBrush = new LinearGradientBrush(new RectangleF(-d, 0, d * 2, d * 2),
                    Color.FromArgb(20, 56, 44), Color.FromArgb(12, 32, 26), LinearGradientMode.Vertical);
                _horizonBrushD = d;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_horizonClipPath != null) { _horizonClipPath.Dispose(); _horizonClipPath = null; }
                if (_skyBrush != null) { _skyBrush.Dispose(); _skyBrush = null; }
                if (_gndBrush != null) { _gndBrush.Dispose(); _gndBrush = null; }
            }
            base.Dispose(disposing);
        }

        private void DrawAttitudeHorizon(Graphics g, float x, float y, float w, float h, bool connected)
        {
            float d = Math.Min(w, Math.Max(46f, h - 22f));
            float cx = x + w * 0.5f;
            float cy = y + d * 0.5f + 2f;
            float r = d * 0.5f;

            RectangleF circleRect = new RectangleF(cx - r, cy - r, d, d);
            EnsureHorizonCache(circleRect, d);
            GraphicsState clipState = g.Save();
            g.SetClip(_horizonClipPath);

            float pitchOffset = Math.Max(-r * 0.8f, Math.Min(r * 0.8f, _smoothPitchDeg / 45f * r * 0.7f));
            g.TranslateTransform(cx, cy);
            g.RotateTransform(_smoothRollDeg);

            RectangleF skyRect = new RectangleF(-d, -d + pitchOffset - d, d * 2, d * 2);
            g.FillRectangle(_skyBrush, skyRect);
            RectangleF gndRect = new RectangleF(-d, pitchOffset, d * 2, d * 2);
            g.FillRectangle(_gndBrush, gndRect);

            // Pitch ladder reference ticks (-25 / +25 deg)
            Pen ladPen = Theme.CachedPen(Color.FromArgb(95, 226, 232, 240), 1f);
            float step = r * 0.34f;
            g.DrawLine(ladPen, -10f, pitchOffset - step, 10f, pitchOffset - step);
            g.DrawLine(ladPen, -6f, pitchOffset - step * 2, 6f, pitchOffset - step * 2);
            g.DrawLine(ladPen, -10f, pitchOffset + step, 10f, pitchOffset + step);
            g.DrawLine(ladPen, -6f, pitchOffset + step * 2, 6f, pitchOffset + step * 2);

            g.DrawLine(Theme.CachedPen(connected ? Theme.AccentBlue : Theme.Border, 2f), -d, pitchOffset, d, pitchOffset);

            g.Restore(clipState);

            // Aviation roll bezel tick marks around circle perimeter
            Pen tickPen = Theme.CachedPen(Color.FromArgb(95, Theme.TextSecondary), 1.2f);
            int[] degs = { -60, -30, 0, 30, 60 };
            foreach (int deg in degs)
            {
                double rad = (deg - 90) * Math.PI / 180.0;
                float rIn = r - (deg == 0 ? 5f : 3.5f);
                g.DrawLine(tickPen,
                    cx + (float)Math.Cos(rad) * rIn, cy + (float)Math.Sin(rad) * rIn,
                    cx + (float)Math.Cos(rad) * (r + 1f), cy + (float)Math.Sin(rad) * (r + 1f));
            }

            Color bezelOuter = Theme.IsLightTheme ? Color.FromArgb(148, 163, 184) : Color.FromArgb(52, 66, 94);
            g.DrawEllipse(Theme.CachedPen(bezelOuter, 3.2f), circleRect);
            g.DrawEllipse(Theme.CachedPen(connected ? Color.FromArgb(165, Theme.AccentBlue) : Theme.Border, 1.4f), circleRect);

            // Center crosshair marker
            Pen cPen = Theme.CachedPen(Color.FromArgb(180, 241, 245, 249), 1.3f);
            g.DrawLine(cPen, cx - 10, cy, cx - 3, cy);
            g.DrawLine(cPen, cx + 3, cy, cx + 10, cy);
            g.DrawEllipse(cPen, cx - 2, cy - 2, 4, 4);

            Font fMono = Theme.CachedMonoFont(7.6f);
            {
                TextRenderer.DrawText(g,
                    string.Format("R:{0:0}° P:{1:0}°", _smoothRollDeg, _smoothPitchDeg),
                    fMono, new Rectangle((int)x, (int)(cy + r + 3), (int)w, 16),
                    Theme.TextSecondary, Theme.BgCard,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter);
            }
        }

        private static void DrawTrail(Graphics g, RectangleF pad, List<PointF> pts, Color color)
        {
            if (pts.Count < 2) return;
            for (int i = 1; i < pts.Count; i++)
            {
                int alpha = Math.Max(15, Math.Min(210, (int)(210f * i / pts.Count)));
                float width = 1.0f + 2.2f * i / pts.Count;
                g.DrawLine(Theme.CachedPen(Color.FromArgb(alpha, color), width),
                    pad.X + pts[i - 1].X * pad.Width,
                    pad.Y + pts[i - 1].Y * pad.Height,
                    pad.X + pts[i].X * pad.Width,
                    pad.Y + pts[i].Y * pad.Height);
            }
        }

        private void DrawTouchFinger(Graphics g, RectangleF pad, TouchPointState tp, int maxX, int maxY, Color c, string tag)
        {
            if (!tp.Active || maxX <= 0 || maxY <= 0) return;
            float nx = Math.Max(0f, Math.Min(1f, tp.X / (float)maxX));
            float ny = Math.Max(0f, Math.Min(1f, tp.Y / (float)maxY));
            float px = pad.X + nx * pad.Width;
            float py = pad.Y + ny * pad.Height;

            float pulseR = 10f + 5f * (float)(0.5 + 0.5 * Math.Sin(_pulsePhase));
            g.DrawEllipse(Theme.CachedPen(Color.FromArgb(90, c), 1.4f), px - pulseR, py - pulseR, pulseR * 2, pulseR * 2);
            g.FillEllipse(Theme.CachedBrush(Color.FromArgb(55, c)), px - 9, py - 9, 18, 18);
            g.FillEllipse(Theme.CachedBrush(c), px - 6, py - 6, 12, 12);
            g.DrawEllipse(Theme.CachedPen(Color.White, 1.3f), px - 8, py - 8, 16, 16);
            Font f = Theme.CachedLatinFont(7.5f, FontStyle.Bold);
            g.DrawString(tag, f, Theme.CachedBrush(Theme.TextPrimary), px + 10, py - 7);
        }

        private static void DrawBipolarBar(Graphics g, float x, float y, float w, float h, string label, short val, float maxVal, Color barColor)
        {
            int labelW = 28;
            int valW = 54;
            float barX = x + labelW;
            float barW = Math.Max(24f, w - labelW - valW);

            Font f = Theme.CachedMonoFont(8.5f);
            {
                TextRenderer.DrawText(g, label, f,
                    new Rectangle((int)x, (int)y, labelW, (int)h),
                    Theme.TextSecondary, Theme.BgCard,
                    TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            }

            g.FillRectangle(Theme.CachedBrush(Theme.RadarWell), barX, y + 2, barW, h - 4);

            float mid = barX + barW * 0.5f;
            float norm = Math.Max(-1f, Math.Min(1f, val / maxVal));
            float fillW = Math.Abs(norm) * (barW * 0.5f);
            float fillX = norm >= 0 ? mid : (mid - fillW);

            if (fillW >= 1f)
                g.FillRectangle(Theme.CachedBrush(barColor), fillX, y + 3, fillW, h - 6);

            Pen midPen = Theme.CachedPen(Theme.Border, 1f);
            g.DrawRectangle(midPen, barX, y + 2, barW, h - 4);
            g.DrawLine(midPen, mid, y + 2, mid, y + h - 2);

            Font fVal = Theme.CachedMonoFont(8.5f);
            {
                TextRenderer.DrawText(g, val.ToString(), fVal,
                    new Rectangle((int)(barX + barW), (int)y, valW, (int)h),
                    Theme.TextPrimary, Theme.BgCard,
                    TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
