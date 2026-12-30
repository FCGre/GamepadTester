using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GamepadTesterOffline.Backends
{
    public sealed class ShopHistoryEntry
    {
        public string Timestamp;
        public string Model;
        public string Mac;
        public string LeftErr;
        public string RightErr;
        public string LeftDrift;
        public string RightDrift;
        public string Buttons;
        public string Chatter;
        public string Status = "PASS";
        public string Notes = "";
    }

    public static class ShopHistoryLogger
    {
        private static readonly object _lock = new object();
        private const long MaxHistoryBytes = 1024 * 1024;

        public static string GetLogPath()
        {
            return Core.AppPaths.GetDataFilePath("history.tsv");
        }

        public static void AppendEntry(ShopHistoryEntry e)
        {
            lock (_lock)
            {
                try
                {
                    string path = GetLogPath();
                    if (File.Exists(path) && new FileInfo(path).Length > MaxHistoryBytes)
                    {
                        string bak = path + ".old";
                        if (File.Exists(bak)) File.Delete(bak);
                        File.Move(path, bak);
                    }
                    bool writeHeader = !File.Exists(path) || new FileInfo(path).Length == 0;
                    if (writeHeader)
                    {
                        File.AppendAllText(path,
                            "Timestamp\tModel\tMAC\tLeftErr\tRightErr\tLeftDrift\tRightDrift\tButtons\tChatter\tStatus\tNotes" + Environment.NewLine,
                            Encoding.UTF8);
                    }

                    string line = string.Join("\t", new[]
                    {
                        e.Timestamp ?? "",
                        CleanCell(e.Model),
                        CleanCell(e.Mac ?? "--"),
                        CleanCell(e.LeftErr ?? "--"),
                        CleanCell(e.RightErr ?? "--"),
                        CleanCell(e.LeftDrift ?? "--"),
                        CleanCell(e.RightDrift ?? "--"),
                        CleanCell(e.Buttons ?? "--"),
                        CleanCell(e.Chatter ?? "0"),
                        CleanCell(string.IsNullOrEmpty(e.Status) ? "PASS" : e.Status),
                        CleanCell(e.Notes ?? "")
                    });
                    File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    AppLogger.Error("ShopHistoryLogger.AppendEntry", ex);
                }
            }
        }

        private static string CleanCell(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        public static List<ShopHistoryEntry> LoadRecent(int maxCount = 20, string filterMac = null)
        {
            var results = new List<ShopHistoryEntry>();
            lock (_lock)
            {
                try
                {
                    string path = GetLogPath();
                    if (!File.Exists(path)) return results;
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    for (int i = lines.Length - 1; i >= 0 && results.Count < maxCount; i--)
                    {
                        if (string.IsNullOrEmpty(lines[i])) continue;
                        string[] p = lines[i].Split('\t');
                        if (p.Length < 9 || p[0] == "Timestamp") continue;
                        if (!string.IsNullOrEmpty(filterMac) && filterMac != "--" && !string.Equals(p[2], filterMac, StringComparison.OrdinalIgnoreCase))
                            continue;

                        results.Add(new ShopHistoryEntry
                        {
                            Timestamp = p[0],
                            Model = p[1],
                            Mac = p[2],
                            LeftErr = p[3],
                            RightErr = p[4],
                            LeftDrift = p[5],
                            RightDrift = p[6],
                            Buttons = p[7],
                            Chatter = p[8],
                            Status = p.Length >= 10 && !string.IsNullOrEmpty(p[9]) ? p[9] : "PASS",
                            Notes = p.Length >= 11 ? p[10] : ""
                        });
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("ShopHistoryLogger.LoadRecent", ex);
                }
            }
            return results;
        }

        public static ShopHistoryEntry FindLatestByMac(string mac)
        {
            if (string.IsNullOrEmpty(mac) || mac == "--")
                return null;
            var list = LoadRecent(1, mac);
            return list.Count > 0 ? list[0] : null;
        }

        public static void ClearAll()
        {
            lock (_lock)
            {
                try
                {
                    string path = GetLogPath();
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch (Exception ex)
                {
                    AppLogger.Error("ShopHistoryLogger.ClearAll", ex);
                }
            }
        }

        public static bool ExportCsv(string csvPath, string filterMac = null)
        {
            try
            {
                var items = LoadRecent(2000, filterMac);
                var sb = new StringBuilder();
                sb.AppendLine("Timestamp,Model,MAC,LeftErr,RightErr,LeftDrift,RightDrift,Buttons,Chatter,Status,Notes");
                foreach (var it in items)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        CsvEsc(it.Timestamp), CsvEsc(it.Model), CsvEsc(it.Mac),
                        CsvEsc(it.LeftErr), CsvEsc(it.RightErr),
                        CsvEsc(it.LeftDrift), CsvEsc(it.RightDrift),
                        CsvEsc(it.Buttons), CsvEsc(it.Chatter),
                        CsvEsc(it.Status), CsvEsc(it.Notes)
                    }));
                }
                Core.AtomicFile.WriteAllText(csvPath, sb.ToString(), new UTF8Encoding(true));
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("ShopHistoryLogger.ExportCsv", ex);
                return false;
            }
        }

        private static string CsvEsc(string v)
        {
            string s = v ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }
    }
}
