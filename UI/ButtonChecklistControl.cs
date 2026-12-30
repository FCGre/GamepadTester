using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    public sealed class ButtonChecklistControl : Control, IThemeableView, ILocalizableView
    {
        private sealed class BtnTrack
        {
            public string Key;
            public string PsLabel;
            public string XboxLabel;
            public string SwitchLabel;
            public bool Pressed;
            public bool Tested;
            public int Clicks;
            public int ChatterCount;
            public long LastReleaseTick;
            public double LastBounceMs;
        }

        private const int TriggerHistoryLen = 90;
        private readonly float[] _l2Hist = new float[TriggerHistoryLen];
        private readonly float[] _r2Hist = new float[TriggerHistoryLen];
        private int _histIdx;

        private readonly List<BtnTrack> _items = new List<BtnTrack>();
        private readonly ButtonChatterEngine _engine = new ButtonChatterEngine();
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private ControllerKind _kind = ControllerKind.DualSense;
        private byte _maxL2;
        private byte _maxR2;

        private RectangleF _resetRect;
        private bool _resetHovered;
        private readonly bool[] _curPressedScratch = new bool[ButtonChatterEngine.ButtonCount];
        private readonly PointF[] _wavePtsScratch = new PointF[TriggerHistoryLen];
        private readonly PointF[] _wavePolyScratch = new PointF[TriggerHistoryLen + 2];
        private readonly Rectangle[] _cellRects = new Rectangle[24];
        private int _hoverCellIdx = -1;
        private int _lastPaintedTotal;
        private long _lastUpdatePacket = -1;
        private bool _lastConnectedState;
        private static readonly Pen _waveGuidePen = new Pen(Color.FromArgb(55, 148, 163, 184), 1f) { DashStyle = DashStyle.Dot };
        private static readonly Pen _trigPenL2 = new Pen(Color.FromArgb(56, 189, 248), 2.0f) { LineJoin = LineJoin.Round };
        private static readonly Pen _trigPenR2 = new Pen(Color.FromArgb(129, 140, 248), 2.0f) { LineJoin = LineJoin.Round };
        private readonly Dictionary<int, Pen> _glyphPenCache = new Dictionary<int, Pen>();

        public event EventHandler RequestResetDiagnostics;

        public void ApplyTheme()
        {
            BackColor = Theme.BgCardAlt;
            Invalidate();
        }

        public void ApplyLocalization()
        {
            Invalidate();
        }

        public int TestedCount
        {
            get
            {
                int c = 0;
                int total = TotalCount;
                for (int i = 0; i < total; i++) if (_items[i].Tested) c++;
                return c;
            }
        }

        public int TotalCount
        {
            get
            {
                return (_kind == ControllerKind.DualSenseEdge) ? 23
                    : (_kind == ControllerKind.DualSense) ? 19
                    : (_kind == ControllerKind.DualShock4 || _kind == ControllerKind.SwitchPro) ? 18 : 17;
            }
        }

        public int TotalChatterCount
        {
            get
            {
                int c = 0;
                foreach (var it in _items) c += it.ChatterCount;
                return c;
            }
        }

        public byte MaxL2 { get { return _maxL2; } }
        public byte MaxR2 { get { return _maxR2; } }

        public ButtonChecklistControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.BgCardAlt;

            string[,] defs = {
                { "Cross", "✕", "A", "B" }, { "Circle", "○", "B", "A" }, { "Square", "□", "X", "Y" }, { "Triangle", "△", "Y", "X" },
                { "L1", "L1", "LB", "L" }, { "R1", "R1", "RB", "R" }, { "L2", "L2", "LT", "ZL" }, { "R2", "R2", "RT", "ZR" },
                { "DUp", "▲", "▲", "▲" }, { "DDown", "▼", "▼", "▼" }, { "DLeft", "◀", "◀", "◀" }, { "DRight", "▶", "▶", "▶" },
                { "L3", "L3", "LS", "L3" }, { "R3", "R3", "RS", "R3" }, { "Share", "CR/SH", "VIEW", "-" }, { "Options", "OPT", "MENU", "+" },
                { "PS", "PS", "XBOX", "HOME" }, { "Touch", "TPAD", "TPAD", "CAP" }, { "Mute", "MUTE", "MUTE", "MUTE" },
                { "FnL", "Fn1", "Fn1", "Fn1" }, { "FnR", "Fn2", "Fn2", "Fn2" }, { "PaddleL", "L4", "L4", "L4" }, { "PaddleR", "R4", "R4", "R4" }
            };
            for (int i = 0; i < defs.GetLength(0); i++)
            {
                _items.Add(new BtnTrack { Key = defs[i, 0], PsLabel = defs[i, 1], XboxLabel = defs[i, 2], SwitchLabel = defs[i, 3] });
            }
        }

        public void ResetChecklist()
        {
            _engine.Reset();
            foreach (var it in _items)
            {
                it.Pressed = false;
                it.Tested = false;
                it.Clicks = 0;
                it.ChatterCount = 0;
                it.LastReleaseTick = 0;
                it.LastBounceMs = 0;
            }
            _maxL2 = 0;
            _maxR2 = 0;
            Array.Clear(_l2Hist, 0, TriggerHistoryLen);
            Array.Clear(_r2Hist, 0, TriggerHistoryLen);
            if (RequestResetDiagnostics != null)
                RequestResetDiagnostics(this, EventArgs.Empty);
            if (Visible) Invalidate();
        }

        public void UpdateState(ControllerSnapshot snap)
        {
            if (snap == null || !snap.Connected)
            {
                if (_lastConnectedState)
                {
                    _lastConnectedState = false;
                    _lastUpdatePacket = -1;
                    if (Visible) Invalidate();
                }
                return;
            }
            bool dirty = !_lastConnectedState || snap.PacketCount != _lastUpdatePacket;
            _lastConnectedState = true;
            _lastUpdatePacket = snap.PacketCount;

            _kind = snap.Kind;
            if (snap.RawL2 > _maxL2) _maxL2 = snap.RawL2;
            if (snap.RawR2 > _maxR2) _maxR2 = snap.RawR2;

            _l2Hist[_histIdx] = snap.L2;
            _r2Hist[_histIdx] = snap.R2;
            _histIdx = (_histIdx + 1) % TriggerHistoryLen;

            var b = snap.Buttons;
            _curPressedScratch[0] = b.Cross; _curPressedScratch[1] = b.Circle;
            _curPressedScratch[2] = b.Square; _curPressedScratch[3] = b.Triangle;
            _curPressedScratch[4] = b.L1; _curPressedScratch[5] = b.R1;
            _curPressedScratch[6] = b.L2Digital || snap.RawL2 > 20;
            _curPressedScratch[7] = b.R2Digital || snap.RawR2 > 20;
            _curPressedScratch[8] = b.DPadUp; _curPressedScratch[9] = b.DPadDown;
            _curPressedScratch[10] = b.DPadLeft; _curPressedScratch[11] = b.DPadRight;
            _curPressedScratch[12] = b.L3; _curPressedScratch[13] = b.R3;
            _curPressedScratch[14] = b.Share; _curPressedScratch[15] = b.Options;
            _curPressedScratch[16] = b.PS; _curPressedScratch[17] = b.TouchpadClick;
            _curPressedScratch[18] = b.Mute;
            _curPressedScratch[19] = b.FnLeft; _curPressedScratch[20] = b.FnRight;
            _curPressedScratch[21] = b.PaddleLeft; _curPressedScratch[22] = b.PaddleRight;

            if (snap.HasHidChatter)
            {
                _engine.ApplyFromSnapshot(snap);
            }
            else
            {
                _engine.ProcessState(b, snap.RawL2, snap.RawR2, _sw.ElapsedTicks);
            }

            int count = Math.Min(_items.Count, ButtonChatterEngine.ButtonCount);
            for (int i = 0; i < count; i++)
            {
                var it = _items[i];
                it.Pressed = _curPressedScratch[i];
                it.Tested = _engine.Tested[i];
                it.Clicks = _engine.Clicks[i];
                it.ChatterCount = _engine.ChatterCount[i];
                it.LastBounceMs = _engine.LastBounceMs[i];
            }
            if (Visible && dirty) Invalidate();
        }

        public string GetChatterSummary()
        {
            var list = new List<string>();
            foreach (var it in _items)
            {
                if (it.ChatterCount > 0)
                    list.Add(string.Format("{0} ({1}x, {2:0.0}ms)", it.Key, it.ChatterCount, it.LastBounceMs));
            }
            return list.Count == 0 ? "None" : string.Join(", ", list.ToArray());
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hov = _resetRect.Contains(e.Location);
            int cellHov = -1;
            for (int i = 0; i < _lastPaintedTotal && i < _cellRects.Length; i++)
            {
                if (_cellRects[i].Contains(e.Location)) { cellHov = i; break; }
            }
            if (hov != _resetHovered || cellHov != _hoverCellIdx)
            {
                _resetHovered = hov;
                _hoverCellIdx = cellHov;
                Cursor = hov ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_resetHovered || _hoverCellIdx != -1)
            {
                _resetHovered = false;
                _hoverCellIdx = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _resetRect.Contains(e.Location))
                ResetChecklist();
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Theme.DrawHudPanelChrome(g, Width, Height, false);

            int tested = 0;
            int total = (_kind == ControllerKind.DualSenseEdge) ? 23
                : (_kind == ControllerKind.DualSense) ? 19
                : (_kind == ControllerKind.DualShock4 || _kind == ControllerKind.SwitchPro) ? 18 : 17;
            for (int i = 0; i < total; i++)
                if (_items[i].Tested) tested++;
            int chatters = TotalChatterCount;

            int cols = total > 20 ? 6 : 5;
            int rows = 4;

            int btnW = 86, btnH = 24;
            int btnX = Theme.IsPersian ? 8 : (Width - btnW - 8);
            _resetRect = new RectangleF(btnX, 6f, btnW, btnH);
            Font fBtn = Theme.CachedUiFont(8.4f, FontStyle.Bold);
            Theme.DrawSleekButtonChrome(g, Rectangle.Round(_resetRect), LocalizationStrings.Get("chk.reset"), fBtn, _resetHovered);

            string summary = string.Format(
                LocalizationStrings.Get("chk.summary_fmt"),
                Math.Min(tested, total), total, chatters);
            Color sumColor = chatters > 0 ? Theme.Red : (tested >= total ? Theme.Green : Theme.TextPrimary);

            Rectangle sumRect = Theme.IsPersian
                ? new Rectangle((int)_resetRect.Right + 8, 6, Math.Max(60, Width - (int)_resetRect.Right - 16), 24)
                : new Rectangle(8, 6, Math.Max(60, (int)_resetRect.Left - 14), 24);
            Font fSum = Theme.CachedUiFont(9.0f, FontStyle.Bold);
            Theme.DrawClearTypeText(g, summary, fSum, sumRect, sumColor, Theme.BgCard,
                (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);

            int topY = 35;
            int availH = Math.Max(80, Height - topY - 8);
            int gridH = (int)(availH * 0.62f);
            int curveY = topY + gridH + 6;
            int curveH = Math.Max(36, Height - curveY - 7);

            float cellW = (Width - 16f - (cols - 1) * 4f) / cols;
            float cellH = (gridH - (rows - 1) * 4f) / rows;
            bool isXbox = _kind == ControllerKind.XInput;
            bool isSwitch = _kind == ControllerKind.SwitchPro;

            _lastPaintedTotal = total;
            for (int i = 0; i < total; i++)
            {
                var it = _items[i];
                int r = i / cols;
                int c = i % cols;
                float cx = 8f + c * (cellW + 4f);
                float cy = topY + r * (cellH + 4f);
                Rectangle cell = new Rectangle((int)cx, (int)cy, (int)cellW, (int)cellH);
                if (i < _cellRects.Length) _cellRects[i] = cell;

                bool light = Theme.IsLightTheme;
                bool isHoverCell = (i == _hoverCellIdx);
                Color fill = it.Pressed ? Theme.AccentBlue
                    : it.ChatterCount > 0 ? (light ? Color.FromArgb(252, 224, 230) : Color.FromArgb(62, 24, 38))
                    : it.Tested ? (light ? Color.FromArgb(214, 244, 232) : Color.FromArgb(18, 62, 46))
                    : (light ? Color.FromArgb(236, 242, 249) : Color.FromArgb(20, 25, 36));
                Color border = it.Pressed ? Theme.AccentIndigo
                    : isHoverCell ? Theme.AccentBlue
                    : it.ChatterCount > 0 ? Theme.Red
                    : it.Tested ? Theme.Green
                    : (light ? Theme.Border : Color.FromArgb(52, 66, 92));
                Color txtCol = it.Pressed ? Color.White
                    : it.ChatterCount > 0 ? (light ? Color.FromArgb(180, 30, 50) : Theme.Amber)
                    : it.Tested ? Theme.TextPrimary
                    : Theme.TextSecondary;

                Rectangle drawCell = new Rectangle(cell.X, cell.Y, Math.Max(8, cell.Width - 1), Math.Max(8, cell.Height - 1));
                using (var cPath = Theme.CreateRoundedRect(drawCell, 5))
                {
                    using (var fillBr = new LinearGradientBrush(cell,
                        ControlPaint.Light(fill, 0.08f), ControlPaint.Dark(fill, 0.06f), LinearGradientMode.Vertical))
                        g.FillPath(fillBr, cPath);
                    g.DrawPath(Theme.CachedPen(border, it.Pressed ? 1.4f : 1f), cPath);
                }

                string lbl = isSwitch ? it.SwitchLabel : (isXbox ? it.XboxLabel : it.PsLabel);
                string badge = it.ChatterCount > 0
                    ? ("!" + it.ChatterCount)
                    : (it.Tested ? ("✓" + (it.Clicks > 1 ? it.Clicks.ToString() : "")) : "");
                Font fCell = Theme.CachedLatinFont(cellW < 58 ? 7.4f : 8.2f, FontStyle.Bold);
                if (!TryDrawVectorCellGlyph(g, cell, lbl, txtCol, badge, fCell))
                {
                    string txt = string.IsNullOrEmpty(badge) ? lbl : (lbl + " " + badge);
                    TextRenderer.DrawText(g, txt, fCell, cell, txtCol,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                }
            }

            Rectangle curveRect = new Rectangle(8, curveY, Width - 16, curveH);
            Color waveBg = Theme.WaveBg;
            using (var wPath = Theme.CreateRoundedRect(curveRect, 6))
            {
                g.FillPath(Theme.CachedBrush(waveBg), wPath);
                float pTop = curveRect.Y + 21f;
                float pBot = curveRect.Bottom - 2f;
                float pMid = (pTop + pBot) * 0.5f;
                g.DrawLine(_waveGuidePen, curveRect.X + 34, pTop, curveRect.Right - 4, pTop);
                g.DrawLine(_waveGuidePen, curveRect.X + 34, pMid, curveRect.Right - 4, pMid);

                DrawTriggerWave(g, curveRect, _l2Hist, Theme.AccentBlue, _trigPenL2);
                DrawTriggerWave(g, curveRect, _r2Hist, Theme.Purple, _trigPenR2);

                Font fScale = Theme.CachedMonoFont(6.6f);
                TextRenderer.DrawText(g, "100%", fScale, new Rectangle(curveRect.X + 4, (int)pTop - 5, 29, 11), Theme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, "50%", fScale, new Rectangle(curveRect.X + 4, (int)pMid - 5, 29, 11), Theme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                g.DrawPath(Theme.CachedPen(Theme.Border, 1f), wPath);
            }

            Font fWave = Theme.CachedMonoFont(7.8f);
            Rectangle lBadge = new Rectangle(curveRect.X + 6, curveRect.Y + 3, 24, 15);
            Rectangle rBadge = new Rectangle(lBadge.Right + 4, curveRect.Y + 3, 24, 15);
            using (var lp = Theme.CreateRoundedRect(lBadge, 3))
                g.FillPath(Theme.CachedBrush(Color.FromArgb(45, Theme.AccentBlue)), lp);
            using (var rp = Theme.CreateRoundedRect(rBadge, 3))
                g.FillPath(Theme.CachedBrush(Color.FromArgb(45, Theme.Purple)), rp);
            TextRenderer.DrawText(g, isXbox ? "LT" : (isSwitch ? "ZL" : "L2"), fWave, lBadge, Theme.AccentBlue, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, isXbox ? "RT" : (isSwitch ? "ZR" : "R2"), fWave, rBadge, Theme.Purple, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string trigHeader;
            if (_hoverCellIdx >= 0 && _hoverCellIdx < _lastPaintedTotal)
            {
                var hItem = _items[_hoverCellIdx];
                string hName = isSwitch ? hItem.SwitchLabel : (isXbox ? hItem.XboxLabel : hItem.PsLabel);
                trigHeader = string.Format("{0}: {1} clicks | Bounce {2:0.0}ms | Chatters {3}",
                    hName, hItem.Clicks, hItem.LastBounceMs, hItem.ChatterCount);
            }
            else
            {
                trigHeader = string.Format("Peak {0}/255 ({1:0}%)  |  {2}/255 ({3:0}%)", _maxL2, _maxL2 * 100f / 255f, _maxR2, _maxR2 * 100f / 255f);
            }
            TextRenderer.DrawText(g, trigHeader, fWave,
                    new Rectangle(rBadge.Right + 8, curveRect.Y + 2, Math.Max(40, curveRect.Right - rBadge.Right - 14), 18),
                    (_hoverCellIdx >= 0 && _hoverCellIdx < _lastPaintedTotal) ? Theme.AccentBlue : Theme.TextSecondary, waveBg,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        }

        private void DrawTriggerWave(Graphics g, Rectangle rect, float[] hist, Color color, Pen cachedLinePen)
        {
            if (rect.Width < 20 || rect.Height < 20) return;
            float plotTop = rect.Y + 20f;
            float plotBot = rect.Bottom - 2f;
            float plotH = Math.Max(8f, plotBot - plotTop);
            float plotLeft = rect.X + 34f;
            float plotW = Math.Max(12f, rect.Right - 4f - plotLeft);
            for (int i = 0; i < TriggerHistoryLen; i++)
            {
                int idx = (_histIdx + i) % TriggerHistoryLen;
                float x = plotLeft + (i / (float)(TriggerHistoryLen - 1)) * plotW;
                float y = plotTop + (1f - hist[idx]) * plotH;
                _wavePtsScratch[i] = new PointF(x, y);
                _wavePolyScratch[i] = _wavePtsScratch[i];
            }
            _wavePolyScratch[TriggerHistoryLen] = new PointF(_wavePtsScratch[TriggerHistoryLen - 1].X, plotBot);
            _wavePolyScratch[TriggerHistoryLen + 1] = new PointF(_wavePtsScratch[0].X, plotBot);

            using (var fillBr = new LinearGradientBrush(new RectangleF(rect.X, plotTop, rect.Width, plotH),
                Color.FromArgb(85, color), Color.FromArgb(6, color), LinearGradientMode.Vertical))
                g.FillPolygon(fillBr, _wavePolyScratch);
            g.DrawLines(cachedLinePen, _wavePtsScratch);
        }

        private bool TryDrawVectorCellGlyph(Graphics g, Rectangle cell, string lbl, Color col, string badge, Font badgeFont)
        {
            bool isArrow = (lbl == "▲" || lbl == "▼" || lbl == "◄" || lbl == "►");
            bool isPsShape = (lbl == "△" || lbl == "○" || lbl == "✕" || lbl == "□");
            if (!isArrow && !isPsShape) return false;

            int badgeW = string.IsNullOrEmpty(badge) ? 0 : Math.Min(cell.Width / 2, TextRenderer.MeasureText(badge, badgeFont).Width + 2);
            float cx = cell.X + (cell.Width - badgeW) * 0.5f;
            float cy = cell.Y + cell.Height * 0.5f;
            float r = Math.Max(3.6f, Math.Min(cell.Height * 0.27f, 5.2f));

            if (isArrow)
            {
                PointF[] tri;
                if (lbl == "▲")
                    tri = new[] { new PointF(cx, cy - r), new PointF(cx + r, cy + r * 0.75f), new PointF(cx - r, cy + r * 0.75f) };
                else if (lbl == "▼")
                    tri = new[] { new PointF(cx, cy + r), new PointF(cx + r, cy - r * 0.75f), new PointF(cx - r, cy - r * 0.75f) };
                else if (lbl == "◄")
                    tri = new[] { new PointF(cx - r, cy), new PointF(cx + r * 0.75f, cy - r), new PointF(cx + r * 0.75f, cy + r) };
                else
                    tri = new[] { new PointF(cx + r, cy), new PointF(cx - r * 0.75f, cy - r), new PointF(cx - r * 0.75f, cy + r) };

                g.FillPolygon(Theme.CachedBrush(col), tri);
            }
            else
            {
                Pen pen = GetGlyphPen(col);
                if (lbl == "△")
                    g.DrawPolygon(pen, new[] { new PointF(cx, cy - r), new PointF(cx + r, cy + r * 0.85f), new PointF(cx - r, cy + r * 0.85f) });
                else if (lbl == "○")
                    g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
                else if (lbl == "✕")
                {
                    g.DrawLine(pen, cx - r * 0.82f, cy - r * 0.82f, cx + r * 0.82f, cy + r * 0.82f);
                    g.DrawLine(pen, cx + r * 0.82f, cy - r * 0.82f, cx - r * 0.82f, cy + r * 0.82f);
                }
                else
                    g.DrawRectangle(pen, cx - r * 0.85f, cy - r * 0.85f, r * 1.7f, r * 1.7f);
            }

            if (!string.IsNullOrEmpty(badge))
            {
                Rectangle bRect = new Rectangle((int)(cx + r + 3f), cell.Y, Math.Max(14, cell.Right - (int)(cx + r + 3f)), cell.Height);
                TextRenderer.DrawText(g, badge, badgeFont, bRect, col,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            return true;
        }

        private Pen GetGlyphPen(Color col)
        {
            int key = col.ToArgb();
            Pen pen;
            if (!_glyphPenCache.TryGetValue(key, out pen))
            {
                if (_glyphPenCache.Count >= 16)
                {
                    foreach (var kv in _glyphPenCache) { try { kv.Value.Dispose(); } catch { } }
                    _glyphPenCache.Clear();
                }
                pen = new Pen(col, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                _glyphPenCache[key] = pen;
            }
            return pen;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var kv in _glyphPenCache) { try { kv.Value.Dispose(); } catch { } }
                _glyphPenCache.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
