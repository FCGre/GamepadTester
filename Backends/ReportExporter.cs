using System;
using System.IO;
using System.Text;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Backends
{
    public sealed class ReportExportData
    {
        public ControllerSnapshot Snapshot;
        public string AuthenticityVerdict;
        public string ChatterSummary;
        public double LeftCircularityErr;
        public int LeftCoveragePct;
        public float LeftRestDrift;
        public float LeftRestJitter;
        public double RightCircularityErr;
        public int RightCoveragePct;
        public float RightRestDrift;
        public float RightRestJitter;
        public byte MaxL2;
        public byte MaxR2;
        public int ButtonsTested;
        public int ButtonsTotal;
        public int HealthScore;
        public float[] LeftStickSectors;
        public float[] RightStickSectors;
    }

    public static class ReportExporter
    {
        private static string HtmlEncode(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("&", "&amp;")
                       .Replace("<", "&lt;")
                       .Replace(">", "&gt;")
                       .Replace("\"", "&quot;")
                       .Replace("'", "&#39;");
        }

        public static string BuildStickSvg(float[] sectors, string label)
        {
            var sb = new StringBuilder();
            sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                @"<svg xmlns=""http://www.w3.org/2000/svg"" width=""128"" height=""142"" viewBox=""0 0 110 122"" style=""background:#0b101b;border:1px solid #334155;border-radius:6px;margin-right:10px;"">");
            sb.Append(@"<circle cx=""55"" cy=""55"" r=""42"" fill=""none"" stroke=""#475569"" stroke-width=""1.2"" stroke-dasharray=""3,2""/>");
            sb.Append(@"<circle cx=""55"" cy=""55"" r=""21"" fill=""none"" stroke=""#1e293b"" stroke-width=""1""/>");
            sb.Append(@"<line x1=""11"" y1=""55"" x2=""99"" y2=""55"" stroke=""#1e293b"" stroke-width=""1""/>");
            sb.Append(@"<line x1=""55"" y1=""11"" x2=""55"" y2=""99"" stroke=""#1e293b"" stroke-width=""1""/>");

            if (sectors != null && sectors.Length > 0)
            {
                var pts = new StringBuilder();
                int count = 0;
                double errSum = 0.0;
                for (int i = 0; i < sectors.Length; i++)
                {
                    float r = sectors[i];
                    if (r <= 0.01f) continue;
                    double ang = i * (Math.PI * 2.0 / sectors.Length);
                    double px = 55.0 + Math.Cos(ang) * Math.Min(1.22, r) * 42.0;
                    double py = 55.0 + Math.Sin(ang) * Math.Min(1.22, r) * 42.0;
                    pts.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0},{1:0.0} ", px, py);
                    errSum += Math.Abs(r - 1.0) * 100.0;
                    count++;
                }
                if (count >= 3)
                {
                    double avg = errSum / count;
                    string col = avg <= 7.0 ? "#22c55e" : (avg <= 12.5 ? "#f59e0b" : "#ef4444");
                    sb.AppendFormat(@"<polygon points=""{0}"" fill=""{1}"" fill-opacity=""0.28"" stroke=""{1}"" stroke-width=""1.8""/>", pts.ToString().Trim(), col);
                }
            }
            sb.AppendFormat(@"<text x=""55"" y=""115"" text-anchor=""middle"" font-family=""Consolas,monospace"" font-size=""10"" fill=""#94a3b8"">{0}</text></svg>",
                HtmlEncode(label ?? "Stick"));
            return sb.ToString();
        }

        public static string BuildHtmlReport(ReportExportData d)
        {
            var s = d.Snapshot ?? new ControllerSnapshot();
            var hw = s.HardwareInfo ?? new ControllerHardwareInfo();
            string svgBlock = "<div style=\"display:flex;gap:12px;margin-top:10px;\">"
                + BuildStickSvg(d.LeftStickSectors, "L3 Circularity")
                + BuildStickSvg(d.RightStickSectors, "R3 Circularity")
                + "</div>";
            return string.Format(
@"<!DOCTYPE html><html lang=""en""><head><meta charset=""utf-8""><title>Gamepad Health Report</title>
<style>body{{font-family:Segoe UI,Tahoma,sans-serif;background:#0f1117;color:#f1f5f9;padding:24px;}}
.card{{background:#181c24;border:1px solid #343c4e;border-radius:8px;padding:16px;margin-bottom:14px;}}
h1{{color:#38bdf8;margin-top:0;}} table{{width:100%;border-collapse:collapse;}} td{{padding:6px 8px;border-bottom:1px solid #262c3a;}}</style></head><body>
<h1>Controller Health &amp; Diagnostics Report</h1>
<div class=""card""><table>
<tr><td>Generated</td><td>{0:yyyy-MM-dd HH:mm:ss}</td></tr>
<tr><td>Controller</td><td>{1} ({2})</td></tr>
<tr><td>VID / PID</td><td>0x{3:X4} / 0x{4:X4}</td></tr>
<tr><td>Transport / Rate</td><td>{5} | {6:0.0} Hz ({7:0.0} ms)</td></tr>
<tr><td>Battery</td><td>{8}</td></tr>
<tr><td>Firmware / Build</td><td>{9} | {10}</td></tr>
<tr><td>Board / BT MAC</td><td>{11} ({12}) | {13}</td></tr>
<tr><td>Health Score / Auth</td><td><b>{30}/100 ({31})</b> | {14}</td></tr>
</table></div>
<div class=""card""><table>
<tr><td>Left Stick Circularity</td><td>{15:0.00}% avg error ({16}% coverage) | Rest Drift: {17:0.000} | Jitter: {18:0.000}</td></tr>
<tr><td>Right Stick Circularity</td><td>{19:0.00}% avg error ({20}% coverage) | Rest Drift: {21:0.000} | Jitter: {22:0.000}</td></tr>
<tr><td>Triggers Peak (L2 / R2)</td><td>{23}/255 ({24:0}%) / {25}/255 ({26:0}%)</td></tr>
<tr><td>Buttons Tested</td><td>{27} / {28} | Double-Click/Chatter: {29}</td></tr>
</table>{32}</div></body></html>",
                DateTime.Now, HtmlEncode(s.DeviceName), s.Kind, s.VendorId, s.ProductId,
                s.Transport, s.PollingRateHz, s.IntervalMs,
                s.HasBattery ? (s.BatteryPercent + "%" + (s.IsCharging ? " (Charging)" : "")) : "N/A",
                HtmlEncode(hw.FirmwareVersion), HtmlEncode(hw.BuildDate), HtmlEncode(hw.BoardGuess), HtmlEncode(hw.HardwareInfo), HtmlEncode(hw.MacAddress), HtmlEncode(d.AuthenticityVerdict ?? "--"),
                d.LeftCircularityErr, d.LeftCoveragePct, d.LeftRestDrift, d.LeftRestJitter,
                d.RightCircularityErr, d.RightCoveragePct, d.RightRestDrift, d.RightRestJitter,
                d.MaxL2, d.MaxL2 * 100f / 255f,
                d.MaxR2, d.MaxR2 * 100f / 255f,
                d.ButtonsTested, d.ButtonsTotal, HtmlEncode(d.ChatterSummary ?? "None"),
                d.HealthScore, GamepadTesterOffline.Core.ControllerHealthScorer.GetGradeLabel(d.HealthScore), svgBlock);
        }

        public static string BuildTextReport(ReportExportData d)
        {
            var s = d.Snapshot ?? new ControllerSnapshot();
            var hw = s.HardwareInfo ?? new ControllerHardwareInfo();
            var sb = new StringBuilder();
            sb.AppendLine("=== Gamepad Tester - Diagnostic Report ===");
            sb.AppendLine("Generated:       " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Controller:      " + (s.Connected ? s.DeviceName : "Disconnected") + " (" + s.Kind + ")");
            sb.AppendLine(string.Format("VID / PID:       0x{0:X4} / 0x{1:X4}", s.VendorId, s.ProductId));
            sb.AppendLine(string.Format("Transport:       {0} | {1:0.0} Hz ({2:0.0} ms)", s.Transport, s.PollingRateHz, s.IntervalMs));
            sb.AppendLine("Battery:         " + (s.HasBattery ? (s.BatteryPercent + "%" + (s.IsCharging ? " Charging" : "")) : "N/A"));
            sb.AppendLine("Firmware:        " + hw.FirmwareVersion + " (" + hw.BuildDate + ")");
            sb.AppendLine("Board / HW:      " + hw.BoardGuess + " (" + hw.HardwareInfo + ")");
            sb.AppendLine("Bluetooth MAC:   " + hw.MacAddress);
            sb.AppendLine("Authenticity:    " + (d.AuthenticityVerdict ?? "--"));
            sb.AppendLine("-------------------------------------------------");
            sb.AppendLine(string.Format("Left Stick:      Err={0:0.00}% (Cov={1}%) | RestDrift={2:0.000} | Jitter={3:0.000}",
                d.LeftCircularityErr, d.LeftCoveragePct, d.LeftRestDrift, d.LeftRestJitter));
            sb.AppendLine(string.Format("Right Stick:     Err={0:0.00}% (Cov={1}%) | RestDrift={2:0.000} | Jitter={3:0.000}",
                d.RightCircularityErr, d.RightCoveragePct, d.RightRestDrift, d.RightRestJitter));
            sb.AppendLine(string.Format("Triggers Peak:   L2={0}/255 ({1:0}%) | R2={2}/255 ({3:0}%)",
                d.MaxL2, d.MaxL2 * 100f / 255f, d.MaxR2, d.MaxR2 * 100f / 255f));
            sb.AppendLine(string.Format("Buttons Tested:  {0}/{1} | Chatter/Bounce: {2}",
                d.ButtonsTested, d.ButtonsTotal, d.ChatterSummary ?? "None"));
            return sb.ToString();
        }

        public static string BuildThermalReceiptHtml(ReportExportData d, ShopHistoryEntry previousVisit = null)
        {
            var s = d.Snapshot ?? new ControllerSnapshot();
            var hw = s.HardwareInfo ?? new ControllerHardwareInfo();
            string dir = Core.LocalizationStrings.IsPersian ? "rtl" : "ltr";
            string prevRow = previousVisit != null
                ? string.Format("<tr><td>Previous Visit ({0})</td><td>L:{1} / R:{2} [{3}]</td></tr>",
                    HtmlEncode(previousVisit.Timestamp), HtmlEncode(previousVisit.LeftErr), HtmlEncode(previousVisit.RightErr), HtmlEncode(previousVisit.Status))
                : "";
            string receiptSvgs = "<div style=\"display:flex;justify-content:center;gap:8px;margin:8px 0;\">"
                + BuildStickSvg(d.LeftStickSectors, "L3")
                + BuildStickSvg(d.RightStickSectors, "R3")
                + "</div>";
            return string.Format(
@"<!DOCTYPE html><html dir=""{0}""><head><meta charset=""utf-8""><title>Shop Test Receipt</title>
<style>@media print {{ .noprint{{display:none;}} @page{{size:80mm auto;margin:4mm;}} }}
body{{font-family:Consolas,Tahoma,sans-serif;max-width:340px;margin:14px auto;padding:12px;border:1px dashed #334155;color:#0f172a;background:#fff;font-size:12px;}}
h2{{margin:0 0 6px;font-size:15px;text-align:center;border-bottom:2px solid #0f172a;padding-bottom:6px;}}
table{{width:100%;border-collapse:collapse;margin:6px 0;}} td{{padding:3px 2px;border-bottom:1px dotted #cbd5e1;}}
.verdict{{text-align:center;font-weight:bold;padding:6px;border:1.5px solid #0f172a;margin-top:8px;}}
.noprint{{display:block;width:100%;margin-top:10px;padding:7px;background:#0284c7;color:#fff;border:none;border-radius:4px;cursor:pointer;font-weight:bold;}}</style></head><body>
<h2>GAMEPAD SERVICE RECEIPT</h2>
<table>
<tr><td>Date</td><td>{1:yyyy-MM-dd HH:mm}</td></tr>
<tr><td>Model</td><td>{2} ({3})</td></tr>
<tr><td>BT MAC</td><td>{4}</td></tr>
<tr><td>Firmware</td><td>{5} | {6}</td></tr>
<tr><td>Left Stick</td><td>Err {7:0.0}% | Drift {8:0.000}</td></tr>
<tr><td>Right Stick</td><td>Err {9:0.0}% | Drift {10:0.000}</td></tr>
<tr><td>Triggers</td><td>L2 {11}/255 | R2 {12}/255</td></tr>
<tr><td>Buttons</td><td>{13}/{14} | Chatter: {15}</td></tr>
{16}
</table>
{18}
<div class=""verdict"">Score {19}/100 ({20}) | {17}</div>
<button class=""noprint"" onclick=""window.print()"">Print Receipt / چاپ قبض</button>
</body></html>",
                dir, DateTime.Now, HtmlEncode(s.DeviceName), s.Kind, HtmlEncode(hw.MacAddress), HtmlEncode(hw.FirmwareVersion), HtmlEncode(hw.BoardGuess),
                d.LeftCircularityErr, d.LeftRestDrift, d.RightCircularityErr, d.RightRestDrift,
                d.MaxL2, d.MaxR2, d.ButtonsTested, d.ButtonsTotal, HtmlEncode(d.ChatterSummary ?? "0"),
                prevRow, HtmlEncode(d.AuthenticityVerdict ?? "Checked"), receiptSvgs,
                d.HealthScore, GamepadTesterOffline.Core.ControllerHealthScorer.GetGradeLabel(d.HealthScore));
        }

        public static void WriteReportToPath(string filePath, ReportExportData data)
        {
            if (string.IsNullOrEmpty(filePath) || data == null) return;
            string content;
            if (filePath.EndsWith(".receipt.html", StringComparison.OrdinalIgnoreCase))
            {
                var mac = data.Snapshot != null && data.Snapshot.HardwareInfo != null ? data.Snapshot.HardwareInfo.MacAddress : null;
                content = BuildThermalReceiptHtml(data, ShopHistoryLogger.FindLatestByMac(mac));
            }
            else if (filePath.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
                content = BuildHtmlReport(data);
            else
                content = BuildTextReport(data);

            File.WriteAllText(filePath, content, Encoding.UTF8);
            AppLogger.Info("Exported health report to " + filePath);
        }
    }
}
