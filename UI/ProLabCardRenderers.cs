using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;
using GamepadTesterOffline.Core;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Stateless GDI+ card renderers for ProLabControl (polling waveform, stick resolution/snap,
    /// audio VU meter + 85% CLIP threshold marker, and persistent shop history table).
    /// </summary>
    internal static class ProLabCardRenderers
    {
        private static readonly Pen _baselineDashPen = new Pen(Color.FromArgb(85, 16, 185, 129), 1f) { DashStyle = DashStyle.Dash };

        public static void DrawPollingCard(Graphics g, Rectangle r, PollingMetricsEngine polling, double[] plotSamples, ref PointF[] ptsScratch, ref PointF[] polyScratch)
        {
            if (r.Width < 20 || r.Height < 20) return;
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X, r.Y);
            Theme.DrawHudPanelChrome(g, r.Width, r.Height, true);
            g.Restore(st);

            Font titleFont = Theme.CachedUiFont(8f, FontStyle.Bold);
            Font mono = Theme.CachedMonoFont(7.6f);

            string title = LocalizationStrings.Get("pro.polling_title");
            Rectangle titleRect = Theme.IsPersian
                ? new Rectangle(r.X + 114, r.Y + 4, Math.Max(40, r.Width - 122), 16)
                : new Rectangle(r.X + 7, r.Y + 4, Math.Max(40, r.Width - 122), 16);
            Theme.DrawClearTypeText(g, title, titleFont, titleRect, Theme.AccentBlue, Theme.BgCard,
                (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);

            string hzSummary = polling.SampleCount > 0 ? string.Format("{0:0} Hz | Drop {1}", polling.AvgHz, polling.DropCount) : "-- Hz";
            Color hzColor = polling.DropCount > 3 ? Theme.Amber : Theme.Green;
            Rectangle hzRect = Theme.IsPersian
                ? new Rectangle(r.X + 7, r.Y + 4, 108, 16)
                : new Rectangle(r.Right - 115, r.Y + 4, 108, 16);
            TextRenderer.DrawText(g, hzSummary, mono, hzRect, hzColor, Theme.BgCard,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | (Theme.IsPersian ? TextFormatFlags.Left : TextFormatFlags.Right));

            Rectangle plot = new Rectangle(r.X + 8, r.Y + 22, r.Width - 16, r.Height - 40);
            if (plot.Width > 20 && plot.Height > 16)
            {
                using (var pPath = Theme.CreateRoundedRect(plot, 5))
                    g.FillPath(Theme.CachedBrush(Theme.WaveBg), pPath);

                Pen gridPen = Theme.CachedPen(Color.FromArgb(24, 148, 163, 184), 1f);
                for (int gIdx = 1; gIdx <= 3; gIdx++)
                {
                    int gy = plot.Y + (plot.Height * gIdx) / 4;
                    g.DrawLine(gridPen, plot.X + 2, gy, plot.Right - 2, gy);
                }

                int sampleCount = polling.CopyOrderedSamples(plotSamples);
                if (sampleCount >= 2)
                {
                    double med = polling.ComputeMedianInterval();
                    double maxScale = Math.Max(med * 2.5, 16.0);
                    if (ptsScratch == null || ptsScratch.Length != sampleCount)
                    {
                        ptsScratch = new PointF[sampleCount];
                        polyScratch = new PointF[sampleCount + 2];
                    }
                    PointF[] pts = ptsScratch;
                    PointF[] poly = polyScratch;
                    for (int i = 0; i < sampleCount; i++)
                    {
                        double val = plotSamples[i];
                        float px = plot.X + 2 + (i * (plot.Width - 4f) / Math.Max(1, sampleCount - 1));
                        float norm = (float)Math.Min(1.0, val / maxScale);
                        float py = plot.Bottom - 2 - norm * (plot.Height - 4f);
                        pts[i] = new PointF(px, py);
                        poly[i] = pts[i];
                    }
                    poly[sampleCount] = new PointF(pts[sampleCount - 1].X, plot.Bottom - 1);
                    poly[sampleCount + 1] = new PointF(pts[0].X, plot.Bottom - 1);

                    using (var areaGrad = new LinearGradientBrush(plot,
                        Color.FromArgb(95, Theme.AccentBlue), Color.FromArgb(8, Theme.AccentBlue), LinearGradientMode.Vertical))
                    {
                        g.FillPolygon(areaGrad, poly);
                    }

                    // Nominal baseline dashed line (static cached Pen)
                    float medY = plot.Bottom - 2 - (float)Math.Min(1.0, med / maxScale) * (plot.Height - 4f);
                    g.DrawLine(_baselineDashPen, plot.X + 1, medY, plot.Right - 1, medY);

                    g.DrawLines(Theme.CachedPen(Theme.AccentBlue, 1.7f), pts);

                    SolidBrush redHalo = Theme.CachedBrush(Color.FromArgb(75, Theme.Red));
                    SolidBrush redDot = Theme.CachedBrush(Theme.Red);
                    for (int i = 0; i < sampleCount; i++)
                    {
                        double val = plotSamples[i];
                        if (med > 0.3 && val > Math.Max(med * 2.4, 12.0))
                        {
                            g.FillEllipse(redHalo, pts[i].X - 4.5f, pts[i].Y - 4.5f, 9f, 9f);
                            g.FillEllipse(redDot, pts[i].X - 2.3f, pts[i].Y - 2.3f, 4.6f, 4.6f);
                        }
                    }
                }
                else
                {
                    Theme.DrawClearTypeText(g, LocalizationStrings.Get("pro.waiting"), mono, plot, Theme.TextMuted, Theme.WaveBg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }

                using (var pPath = Theme.CreateRoundedRect(plot, 5))
                    g.DrawPath(Theme.CachedPen(Theme.Border, 1f), pPath);
            }

            int rangeW = Math.Max(40, (int)((r.Width - 16) * 0.46));
            string rangeText = polling.SampleCount > 0
                ? string.Format("{0:0}-{1:0} Hz", polling.MinHz, polling.MaxHz)
                : "Min --  Max --";
            TextRenderer.DrawText(g, rangeText, mono, new Rectangle(r.X + 8, r.Bottom - 16, rangeW, 14), Theme.TextSecondary, Theme.BgCard,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Left);

            if (polling.SampleCount > 0)
            {
                string histText = string.Format("<5ms:{0}% >10:{1}%",
                    polling.PctUnder5ms, polling.Pct10To20ms + polling.PctOver20ms);
                Color histCol = polling.PctUnder5ms >= 80 ? Theme.Green : (polling.PctOver20ms > 10 ? Theme.Amber : Theme.TextSecondary);
                TextRenderer.DrawText(g, histText, mono, new Rectangle(r.X + 8 + rangeW, r.Bottom - 16, Math.Max(40, r.Width - 16 - rangeW), 14), histCol, Theme.BgCard,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Right);
            }
        }

        public static void DrawResolutionCard(Graphics g, Rectangle r, int healthScore, int lSteps, double lAxial, int rSteps, double rAxial)
        {
            if (r.Width < 20 || r.Height < 20) return;
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X, r.Y);
            Theme.DrawHudPanelChrome(g, r.Width, r.Height, true);
            g.Restore(st);

            Font titleFont = Theme.CachedUiFont(8f, FontStyle.Bold);
            Font mono = Theme.CachedMonoFont(7.6f);
            Font small = Theme.CachedUiFont(7.4f);

            Rectangle titleRect = Theme.IsPersian
                ? new Rectangle(r.X + 50, r.Y + 4, Math.Max(40, r.Width - 58), 16)
                : new Rectangle(r.X + 7, r.Y + 4, Math.Max(40, r.Width - 58), 16);
            Theme.DrawClearTypeText(g, LocalizationStrings.Get("pro.stick_steps"), titleFont, titleRect, Theme.AccentBlue, Theme.BgCard,
                (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);

            string grade = ControllerHealthScorer.GetGradeLabel(healthScore);
            string scoreTxt = string.Format("{0} {1}", healthScore, grade);
            Color scoreCol = healthScore >= 85 ? Theme.Green : (healthScore >= 65 ? Theme.Amber : Theme.Red);
            Rectangle scoreRect = Theme.IsPersian
                ? new Rectangle(r.X + 6, r.Y + 4, 46, 16)
                : new Rectangle(r.Right - 52, r.Y + 4, 46, 16);
            TextRenderer.DrawText(g, scoreTxt, mono, scoreRect, scoreCol, Theme.BgCard,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | (Theme.IsPersian ? TextFormatFlags.Left : TextFormatFlags.Right));

            int padX = 7;
            int gap = 5;
            int boxY = r.Y + 22;
            int boxH = Math.Max(34, r.Height - 28);
            int boxW = Math.Max(48, (r.Width - padX * 2 - gap) / 2);

            DrawStickSubCard(g, new Rectangle(r.X + padX, boxY, boxW, boxH), "L3", lSteps, lAxial, small);
            DrawStickSubCard(g, new Rectangle(r.X + padX + boxW + gap, boxY, r.Width - padX * 2 - boxW - gap, boxH), "R3", rSteps, rAxial, small);
        }

        private static void DrawStickSubCard(Graphics g, Rectangle box, string tag, int steps, double axial, Font lblFont)
        {
            if (box.Width < 30 || box.Height < 24) return;
            Color subBg = Theme.IsLightTheme ? Theme.BgCardAlt : Theme.BgWindow;
            using (var p = Theme.CreateRoundedRect(box, 5))
            {
                g.FillPath(Theme.CachedBrush(subBg), p);
                g.DrawPath(Theme.CachedPen(Theme.Border, 1f), p);
            }

            int x = box.X + 4;
            int w = box.Width - 8;
            Font mini = Theme.CachedMonoFont(7.1f);
            TextRenderer.DrawText(g, tag, mini, new Rectangle(x, box.Y + 3, 20, 14), Theme.AccentBlue, subBg,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, string.Format("{0}/256", steps), mini, new Rectangle(x + 17, box.Y + 3, Math.Max(20, w - 17), 14), Theme.TextPrimary, subBg,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Right);

            int barY = box.Y + (box.Height >= 52 ? 22 : 19);
            Rectangle bar = new Rectangle(x, barY, w, 5);
            g.FillRectangle(Theme.CachedBrush(Theme.IsLightTheme ? Theme.Border : Theme.RadarWell), bar);
            float pct = Math.Max(0f, Math.Min(1f, steps / 256f));
            int fw = (int)(w * pct);
            if (fw > 0)
            {
                using (var fill = new LinearGradientBrush(bar, Theme.AccentIndigo, Theme.AccentBlue, LinearGradientMode.Horizontal))
                    g.FillRectangle(fill, x, barY, fw, 5);
            }

            int snapY = box.Bottom - 16;
            Color snapCol = axial > 18 ? Theme.Amber : Theme.Green;
            string snapLbl = LocalizationStrings.Get("pro.snap");
            int half = Math.Max(26, (int)(w * 0.48f));
            if (Theme.IsPersian)
            {
                TextRenderer.DrawText(g, string.Format("{0:0.0}%", axial), mini, new Rectangle(x, snapY, w - half, 14), snapCol, subBg,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Left);
                Theme.DrawClearTypeText(g, snapLbl, lblFont, new Rectangle(x + (w - half), snapY, half, 14), Theme.TextSecondary, subBg,
                    TextFormatFlags.Left);
            }
            else
            {
                Theme.DrawClearTypeText(g, snapLbl, lblFont, new Rectangle(x, snapY, half, 14), Theme.TextSecondary, subBg,
                    TextFormatFlags.Left);
                TextRenderer.DrawText(g, string.Format("{0:0.0}%", axial), mini, new Rectangle(x + half, snapY, w - half, 14), snapCol, subBg,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.Right);
            }
        }

        public static void DrawAudioCard(Graphics g, Rectangle r, Rectangle rectVuBar, string audioStatusNote, bool ctrlSpkTesting, bool isMicActive, float micPeakSmoothed, float micPeakHold)
        {
            if (r.Width < 20 || r.Height < 20) return;
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X, r.Y);
            Theme.DrawHudPanelChrome(g, r.Width, r.Height, false);
            g.Restore(st);

            Font titleFont = Theme.CachedUiFont(Theme.IsPersian ? 7.6f : 8f, FontStyle.Bold);
            Font mono = Theme.CachedMonoFont(7.3f);

            Rectangle aTitle = Theme.IsPersian
                ? new Rectangle(r.X + 90, r.Y + 4, Math.Max(40, r.Width - 96), 17)
                : new Rectangle(r.X + 7, r.Y + 4, Math.Max(40, r.Width - 96), 17);
            Theme.DrawClearTypeText(g, LocalizationStrings.Get("pro.audio_title"), titleFont, aTitle, Theme.AccentBlue, Theme.BgCard,
                (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);

            bool isClipping = string.IsNullOrEmpty(audioStatusNote) && isMicActive && micPeakSmoothed >= 0.85f;
            double dbfs = micPeakSmoothed > 0.002f ? Math.Max(-60.0, 20.0 * Math.Log10(micPeakSmoothed)) : -60.0;
            string peakTxt = !string.IsNullOrEmpty(audioStatusNote)
                ? audioStatusNote
                : (isMicActive ? string.Format("{0:0}% {1:0}dB{2}", micPeakSmoothed * 100f, dbfs, isClipping ? " CLIP" : "") : "IDLE");
            Color peakCol = !string.IsNullOrEmpty(audioStatusNote)
                ? (ctrlSpkTesting ? Theme.Green : Theme.Amber)
                : (isClipping ? Theme.Red : (isMicActive ? Theme.Green : Theme.TextMuted));
            Rectangle pRect = Theme.IsPersian
                ? new Rectangle(r.X + 7, r.Y + 4, 82, 16)
                : new Rectangle(r.Right - 89, r.Y + 4, 82, 16);
            TextRenderer.DrawText(g, peakTxt, mono, pRect, peakCol, Theme.BgCard,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | (Theme.IsPersian ? TextFormatFlags.Left : TextFormatFlags.Right));

            // 16-segment LED VU Meter bar + Peak Hold + 85% CLIP threshold marker
            if (rectVuBar.Width > 32)
            {
                const int segCount = 16;
                int segGap = 2;
                float segW = (rectVuBar.Width - segGap * (segCount - 1)) / (float)segCount;
                int litSegs = (int)Math.Round(micPeakSmoothed * segCount);
                int holdSeg = micPeakHold > 0.03f ? Math.Min(segCount - 1, (int)Math.Floor(micPeakHold * segCount)) : -1;

                for (int i = 0; i < segCount; i++)
                {
                    float sx = rectVuBar.X + i * (segW + segGap);
                    Color segColor = i >= 13 ? Theme.Red : (i >= 10 ? Theme.Amber : Theme.Green);
                    bool isLit = i < litSegs || i == holdSeg;
                    Color fill = isLit ? segColor : Theme.RadarWell;
                    g.FillRectangle(Theme.CachedBrush(fill), sx, rectVuBar.Y, Math.Max(2f, segW), rectVuBar.Height);
                }

                // Crisp 85% CLIP threshold vertical tick line across the VU bar
                float clipX = rectVuBar.X + rectVuBar.Width * 0.85f;
                g.DrawLine(Theme.CachedPen(Color.FromArgb(isClipping ? 245 : 165, Theme.Red), 1.4f),
                    clipX, rectVuBar.Y - 1.5f, clipX, rectVuBar.Bottom + 1.5f);
            }
        }

        public static void DrawHistoryCard(Graphics g, Rectangle r, Rectangle btnStatusRect, ShopHistoryEntry prevMacVisit, List<ShopHistoryEntry> history, ref int scrollOffset)
        {
            if (r.Width < 20 || r.Height < 20) return;
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X, r.Y);
            Theme.DrawHudPanelChrome(g, r.Width, r.Height, false);
            g.Restore(st);

            Font titleFont = Theme.CachedUiFont(8f, FontStyle.Bold);
            Font mono = Theme.CachedMonoFont(7.4f);

            Rectangle histTitleRect = Theme.IsPersian
                ? new Rectangle(btnStatusRect.Right + 6, r.Y + 5, Math.Max(48, r.Right - btnStatusRect.Right - 13), 18)
                : new Rectangle(r.X + 7, r.Y + 5, Math.Max(48, btnStatusRect.Left - r.X - 10), 18);
            Theme.DrawClearTypeText(g, LocalizationStrings.Get("pro.history_title"), titleFont, histTitleRect, Theme.AccentBlue, Theme.BgCard,
                (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);

            int y = r.Y + 27;
            int rowH = 17;
            int maxBot = r.Bottom - 27;
            if (prevMacVisit != null && y + 15 <= maxBot)
            {
                bool prevFail = string.Equals(prevMacVisit.Status, "FAIL", StringComparison.OrdinalIgnoreCase);
                Color pBg, pFg;
                GetHistoryBadgeColors(prevFail, out pBg, out pFg);
                Rectangle pBadgeR = new Rectangle(r.X + 7, y + 1, 32, 13);
                using (var pPath = Theme.CreateRoundedRect(pBadgeR, 3))
                    g.FillPath(Theme.CachedBrush(pBg), pPath);
                TextRenderer.DrawText(g, prevFail ? "FAIL" : "PASS", mono, pBadgeR, pFg, pBg,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                string prevMetrics = Theme.IsPersian
                    ? string.Format("سابقه قبلی  {0} / {1}", prevMacVisit.LeftErr, prevMacVisit.RightErr)
                    : string.Format("Prev MAC  {0} / {1}", prevMacVisit.LeftErr, prevMacVisit.RightErr);
                Theme.DrawClearTypeText(g, prevMetrics, Theme.IsPersian ? Theme.CachedUiFont(7.6f) : mono,
                    new Rectangle(r.X + 43, y, Math.Max(30, r.Width - 50), 15),
                    Theme.AccentBlue, Theme.BgCard,
                    (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);
                y += 16;
            }
            if (history.Count == 0)
            {
                scrollOffset = 0;
                Theme.DrawClearTypeText(g, LocalizationStrings.Get("pro.no_history"), Theme.CachedUiFont(7.8f),
                    new Rectangle(r.X + 8, y + 4, r.Width - 16, 18), Theme.TextMuted, Theme.BgCard,
                    (Theme.IsPersian ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter);
                return;
            }

            int capacity = Math.Max(1, (maxBot - y) / rowH);
            int maxStart = Math.Max(0, history.Count - capacity);
            if (scrollOffset > maxStart) scrollOffset = maxStart;
            if (scrollOffset < 0) scrollOffset = 0;

            bool willOverflow = (scrollOffset + capacity) < history.Count;
            SolidBrush rowStripe = Theme.CachedBrush(Theme.IsLightTheme ? Color.FromArgb(12, 0, 0, 0) : Color.FromArgb(14, 255, 255, 255));
            int rendered = 0;
            int lastRowY = y;
            for (int i = scrollOffset; i < history.Count; i++)
            {
                if (y + rowH > maxBot) break;
                var item = history[i];
                if ((rendered & 1) == 0)
                    g.FillRectangle(rowStripe, r.X + 6, y, r.Width - 12, rowH);

                bool isFail = string.Equals(item.Status, "FAIL", StringComparison.OrdinalIgnoreCase);
                Color badgeBg, badgeFg;
                GetHistoryBadgeColors(isFail, out badgeBg, out badgeFg);
                string tag = isFail ? "FAIL" : "PASS";
                Rectangle badgeRect = new Rectangle(r.X + 8, y + 2, 30, rowH - 4);
                using (var bp = Theme.CreateRoundedRect(badgeRect, 3))
                    g.FillPath(Theme.CachedBrush(badgeBg), bp);
                TextRenderer.DrawText(g, tag, mono, badgeRect, badgeFg, badgeBg,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                bool isLastVisibleRow = willOverflow && (y + rowH * 2 > maxBot);
                int lineW = Math.Max(30, r.Width - (isLastVisibleRow ? 82 : 49));
                string shortMac = (!string.IsNullOrEmpty(item.Mac) && item.Mac.Length >= 8) ? item.Mac.Substring(Math.Max(0, item.Mac.Length - 8)) : item.Mac;
                string shortTime = (!string.IsNullOrEmpty(item.Timestamp) && item.Timestamp.Length >= 16) ? item.Timestamp.Substring(11, 5) : item.Timestamp;
                string line = string.Format("{0} {1} {2} {3}/{4}", shortTime, item.Model, shortMac, item.LeftErr, item.RightErr);
                TextRenderer.DrawText(g, line, mono, new Rectangle(r.X + 42, y, lineW, rowH), Theme.TextSecondary, Theme.BgCard,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
                lastRowY = y;
                y += rowH;
                rendered++;
            }

            int hiddenBelow = Math.Max(0, history.Count - (scrollOffset + rendered));
            if (hiddenBelow > 0 && rendered > 0)
            {
                string moreTxt = "+" + hiddenBelow;
                Rectangle moreRect = new Rectangle(r.Right - 36, lastRowY + 2, 28, rowH - 4);
                using (var mp = Theme.CreateRoundedRect(moreRect, 3))
                    g.FillPath(Theme.CachedBrush(Theme.BgControl), mp);
                TextRenderer.DrawText(g, moreTxt, Theme.CachedMonoFont(6.8f, FontStyle.Bold), moreRect, Theme.AccentBlue, Theme.BgControl,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private static void GetHistoryBadgeColors(bool isFail, out Color bg, out Color fg)
        {
            if (isFail)
            {
                bg = Theme.IsLightTheme ? Color.FromArgb(250, 218, 224) : Color.FromArgb(120, 24, 42);
                fg = Theme.Red;
            }
            else
            {
                bg = Theme.IsLightTheme ? Color.FromArgb(208, 244, 228) : Color.FromArgb(16, 78, 52);
                fg = Theme.IsLightTheme ? Color.FromArgb(5, 130, 90) : Theme.Green;
            }
        }
    }
}
