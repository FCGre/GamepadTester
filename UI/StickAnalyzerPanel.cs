using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Core;

namespace GamepadTesterOffline.UI
{
    public sealed class StickRadarControl : Control, IThemeableView, ILocalizableView
    {
        private readonly StickMetricsEngine _engine = new StickMetricsEngine();
        private readonly PointF[] _triScratch = new PointF[3];

        private Bitmap _bgCacheBmp;
        private int _bgCacheW, _bgCacheH, _bgCacheThemeIdx;

        private static readonly float[] _sectorCos = new float[StickMetricsEngine.SectorCount];
        private static readonly float[] _sectorSin = new float[StickMetricsEngine.SectorCount];
        private static readonly Pen _guidePen = new Pen(Color.FromArgb(55, 100, 116, 139), 1f) { DashStyle = DashStyle.Dot };
        private static readonly Pen _idealCirclePen = new Pen(Color.FromArgb(95, 56, 189, 248), 1f) { DashStyle = DashStyle.Dash };
        private static readonly Pen _ghostPen = new Pen(Color.FromArgb(195, 245, 158, 11), 1.6f) { DashStyle = DashStyle.Dash };

        static StickRadarControl()
        {
            for (int i = 0; i < StickMetricsEngine.SectorCount; i++)
            {
                double ang = i * (Math.PI * 2.0 / StickMetricsEngine.SectorCount);
                _sectorCos[i] = (float)Math.Cos(ang);
                _sectorSin[i] = (float)Math.Sin(ang);
            }
        }

        private float _x;
        private float _y;
        private byte _rawX = 128;
        private byte _rawY = 128;
        private bool _clicked;
        private bool _circularityEnabled = true;
        private float _deadzonePreview = 0.08f;

        public string StickTitle { get; set; }

        public bool CircularityEnabled
        {
            get { return _circularityEnabled; }
            set { _circularityEnabled = value; Invalidate(); }
        }

        public float DeadzoneRadius
        {
            get { return _deadzonePreview; }
            set { _deadzonePreview = Math.Max(0f, Math.Min(0.30f, value)); Invalidate(); }
        }

        public float MaxRestingDrift { get { return _engine.MaxRestingDrift; } }
        public int UniqueSteps { get { return _engine.UniqueSteps; } }
        public double AxialSnapPercent { get { return _engine.AxialSnapPercent; } }
        public float RestingJitter { get { return _engine.RestingJitter; } }
        public bool HasBaseline { get { return _engine.HasBaseline; } }

        public StickRadarControl(string title)
        {
            StickTitle = title;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.BgCard;
        }

        public void ResetCircularity()
        {
            _engine.Reset();
            Invalidate();
        }

        public bool CaptureBaseline()
        {
            bool ok = _engine.CaptureBaseline();
            if (ok) Invalidate();
            return ok;
        }

        public void ClearBaseline()
        {
            _engine.ClearBaseline();
            Invalidate();
        }

        public float[] CopySectorRadii()
        {
            return _engine.CopySectorRadii();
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

        public void UpdateStick(float x, float y, byte rawX, byte rawY, bool clicked)
        {
            _x = x;
            _y = y;
            _rawX = rawX;
            _rawY = rawY;
            _clicked = clicked;
            _engine.UpdateStick(x, y, rawX, rawY, clicked, _circularityEnabled);
            if (Visible) Invalidate();
        }

        public double ComputeAvgCircularityErrorPercent(out int coveragePercent)
        {
            return _engine.ComputeAvgCircularityErrorPercent(out coveragePercent);
        }

        private void EnsureBackdropCache(int w, int h)
        {
            if (_bgCacheBmp != null && _bgCacheW == w && _bgCacheH == h && _bgCacheThemeIdx == Theme.ColorThemeIndex)
                return;

            if (_bgCacheBmp != null) { _bgCacheBmp.Dispose(); _bgCacheBmp = null; }
            if (w <= 8 || h <= 8) return;

            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics bg = Graphics.FromImage(bmp))
            {
                bg.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.DrawHudPanelChrome(bg, w, h, false);

                float topPad = 36f;
                float bottomPad = 64f;
                float avail = Math.Min(w - 28f, h - topPad - bottomPad);
                if (avail >= 40f)
                {
                    float radius = avail * 0.44f;
                    float cx = w * 0.5f;
                    float cy = topPad + avail * 0.5f;
                    bg.DrawRectangle(Theme.CachedPen(Color.FromArgb(45, 70, 82, 104), 1f), cx - radius, cy - radius, radius * 2, radius * 2);
                    bg.FillEllipse(Theme.CachedBrush(Theme.RadarWell), cx - radius, cy - radius, radius * 2, radius * 2);
                    bg.DrawEllipse(_guidePen, cx - radius * 0.5f, cy - radius * 0.5f, radius, radius);
                    bg.DrawLine(_guidePen, cx - radius, cy, cx + radius, cy);
                    bg.DrawLine(_guidePen, cx, cy - radius, cx, cy + radius);
                    float d45 = radius * 0.7071f;
                    bg.DrawLine(_guidePen, cx - d45, cy - d45, cx + d45, cy + d45);
                    bg.DrawLine(_guidePen, cx - d45, cy + d45, cx + d45, cy - d45);
                    bg.DrawEllipse(_idealCirclePen, cx - radius, cy - radius, radius * 2, radius * 2);
                }
            }
            _bgCacheBmp = bmp;
            _bgCacheW = w;
            _bgCacheH = h;
            _bgCacheThemeIdx = Theme.ColorThemeIndex;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _bgCacheBmp != null)
            {
                _bgCacheBmp.Dispose();
                _bgCacheBmp = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            EnsureBackdropCache(Width, Height);
            if (_bgCacheBmp != null)
                g.DrawImageUnscaled(_bgCacheBmp, 0, 0);
            else
                Theme.DrawHudPanelChrome(g, Width, Height, false);

            int cov;
            double avgErr = ComputeAvgCircularityErrorPercent(out cov);
            string errText = null;
            int pillW = 0;
            Font fErr = Theme.CachedUiFont(8.2f, FontStyle.Bold);
            if (_circularityEnabled)
            {
                if (cov == 0)
                    errText = LocalizationStrings.Get("stick.spin");
                else if (_engine.HasBaseline)
                    errText = string.Format(LocalizationStrings.Get("stick.err_cmp"), avgErr, _engine.BaselineErrPercent);
                else
                    errText = string.Format(LocalizationStrings.Get("stick.err_fmt"), avgErr) + string.Format("  {0}%", cov);
                pillW = Math.Min((int)(Width * 0.52f), TextRenderer.MeasureText(errText, fErr).Width + 14);
            }

            int titleW = Math.Max(70, Width - pillW - 24);
            Font fTitle = Theme.CachedUiFont(10f, FontStyle.Bold);
            {
                Rectangle titleRect = Theme.IsPersian
                    ? new Rectangle(Width - titleW - 10, 8, titleW, 24)
                    : new Rectangle(10, 8, titleW, 24);
                Theme.DrawClearTypeText(g, StickTitle, fTitle, titleRect, Theme.TextPrimary, Theme.BgCard,
                    (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);
            }

            if (_circularityEnabled && errText != null)
            {
                Color errColor = cov == 0 ? Theme.TextMuted
                    : avgErr <= 7.0 ? (Theme.IsLightTheme ? Color.FromArgb(5, 130, 86) : Theme.Green)
                    : avgErr <= 13.0 ? Theme.Amber
                    : Theme.Red;
                {
                    Rectangle pillRect = Theme.IsPersian
                        ? new Rectangle(10, 9, pillW, 21)
                        : new Rectangle(Math.Max(10 + titleW + 4, Width - 10 - pillW), 9, pillW, 21);
                    Color pBg = cov == 0 ? Theme.BgCardAlt : Color.FromArgb(Theme.IsLightTheme ? 48 : 38, errColor);
                    using (var pp = Theme.CreateRoundedRect(pillRect, 6))
                    {
                        g.FillPath(Theme.CachedBrush(pBg), pp);
                        g.DrawPath(Theme.CachedPen(cov == 0 ? Theme.Border : Color.FromArgb(150, errColor), 1f), pp);
                    }
                    TextFormatFlags eFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                    if (Theme.IsPersian) eFlags |= TextFormatFlags.RightToLeft;
                    TextRenderer.DrawText(g, errText, fErr, pillRect, errColor, eFlags);
                }
            }

            float topPad = 36f;
            float bottomPad = 64f;
            float avail = Math.Min(Width - 28f, Height - topPad - bottomPad);
            if (avail < 40f) return;

            float radius = avail * 0.44f;
            float cx = Width * 0.5f;
            float cy = topPad + avail * 0.5f;

            // Deadzone ring (green if resting inside, amber if outside)
            double mag = Math.Sqrt(_x * _x + _y * _y);
            bool insideDz = mag <= _deadzonePreview;
            if (_deadzonePreview > 0.005f)
            {
                float dzR = radius * _deadzonePreview;
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb(26, insideDz ? Theme.Green : Theme.Amber)), cx - dzR, cy - dzR, dzR * 2, dzR * 2);
                g.DrawEllipse(Theme.CachedPen(Color.FromArgb(130, insideDz ? Theme.Green : Theme.Amber), 1.1f), cx - dzR, cy - dzR, dzR * 2, dzR * 2);
            }

            g.DrawEllipse(Theme.CachedPen(Theme.Border, 1.4f), cx - radius, cy - radius, radius * 2, radius * 2);

            if (_circularityEnabled)
            {
                _triScratch[0] = new PointF(cx, cy);
                for (int i = 0; i < StickMetricsEngine.SectorCount; i++)
                {
                    float rVal;
                    if (!_engine.TryGetSectorRadius(i, out rVal)) continue;
                    int next = (i + 1) % StickMetricsEngine.SectorCount;
                    float err = Math.Abs(rVal - 1.0f);

                    Color segColor = err <= 0.06f ? Color.FromArgb(135, 34, 197, 94)
                        : err <= 0.13f ? Color.FromArgb(145, 245, 158, 11)
                        : Color.FromArgb(155, 239, 68, 68);

                    float rr = radius * rVal;
                    _triScratch[1] = new PointF(cx + _sectorCos[i] * rr, cy + _sectorSin[i] * rr);
                    _triScratch[2] = new PointF(cx + _sectorCos[next] * rr, cy + _sectorSin[next] * rr);
                    g.FillPolygon(Theme.CachedBrush(segColor), _triScratch);
                    g.DrawLine(Theme.CachedPen(Color.FromArgb(220, segColor.R, segColor.G, segColor.B), 1.8f), _triScratch[1], _triScratch[2]);
                }

                // Ghost Baseline overlay (Before-Repair comparison)
                if (_engine.HasBaseline)
                {
                    for (int i = 0; i < StickMetricsEngine.SectorCount; i++)
                    {
                        float b0, b1;
                        int next = (i + 1) % StickMetricsEngine.SectorCount;
                        if (!_engine.TryGetBaselineSectorRadius(i, out b0) || !_engine.TryGetBaselineSectorRadius(next, out b1))
                            continue;
                        g.DrawLine(_ghostPen,
                            cx + _sectorCos[i] * radius * b0, cy + _sectorSin[i] * radius * b0,
                            cx + _sectorCos[next] * radius * b1, cy + _sectorSin[next] * radius * b1);
                    }
                }
            }

            // Fading comet trail behind stick position
            int cCount = _engine.CometCount;
            if (cCount > 1)
            {
                for (int k = 1; k < cCount; k++)
                {
                    float x0, y0, x1, y1;
                    _engine.GetCometPoint(k - 1, out x0, out y0);
                    _engine.GetCometPoint(k, out x1, out y1);
                    int alpha = (int)(120f * k / cCount);
                    g.DrawLine(Theme.CachedPen(Color.FromArgb(alpha, Theme.AccentBlue), 1.6f),
                        cx + x0 * radius, cy + y0 * radius,
                        cx + x1 * radius, cy + y1 * radius);
                }
            }

            float px = cx + _x * radius;
            float py = cy + _y * radius;
            g.DrawLine(Theme.CachedPen(Theme.AccentBlue, 1.8f), cx, cy, px, py);

            Color dotColor = _clicked ? Theme.Green : (insideDz ? Theme.AccentBlue : (mag <= 0.35 ? Theme.Red : Theme.Amber));
            g.FillEllipse(Theme.CachedBrush(Color.FromArgb(55, dotColor)), px - 9f, py - 9f, 18f, 18f);
            g.FillEllipse(Theme.CachedBrush(dotColor), px - 5.5f, py - 5.5f, 11f, 11f);
            g.DrawEllipse(Theme.CachedPen(Theme.IsLightTheme ? Theme.TextPrimary : Color.White, 1.4f), px - 5.5f, py - 5.5f, 11f, 11f);

            int textY = Height - 52;
            bool hasDriftWarn = !insideDz && mag < 0.35;
            Color magColor = hasDriftWarn ? Theme.Red : Theme.TextSecondary;
            Font fMono = Theme.CachedMonoFont(8.8f);
            {
                TextRenderer.DrawText(g,
                    string.Format("X:{0:+0.000;-0.000; 0.000} Y:{1:+0.000;-0.000; 0.000}", _x, _y),
                    fMono, new Rectangle(8, textY, Width - 16, 20), Theme.TextPrimary, Theme.BgCard,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                string rawTxt = hasDriftWarn
                    ? string.Format("Raw:({0,3},{1,3}) |r|:{2:0.00} DRIFT!", _rawX, _rawY, mag)
                    : string.Format("Raw:({0,3},{1,3}) |r|:{2:0.00} Jit:{3:0.00}", _rawX, _rawY, mag, RestingJitter);
                TextRenderer.DrawText(g,
                    rawTxt,
                    fMono, new Rectangle(8, textY + 21, Width - 16, 20), magColor, Theme.BgCard,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }
}
