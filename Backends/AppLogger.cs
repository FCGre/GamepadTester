using System;
using System.IO;
using System.Text;

namespace GamepadTesterOffline.Backends
{
    public static class AppLogger
    {
        private static readonly object _lock = new object();
        private const long MaxLogBytes = 512 * 1024;

        public static string GetLogPath()
        {
            return Core.AppPaths.GetDataFilePath("app.log");
        }

        public static void Info(string message)
        {
            Write("INFO", message, null);
        }

        public static void Warn(string message)
        {
            Write("WARN", message, null);
        }

        public static void Error(string context, Exception ex)
        {
            Write("ERROR", context, ex);
        }

        private static void Write(string level, string message, Exception ex)
        {
            lock (_lock)
            {
                try
                {
                    string path = GetLogPath();
                    if (File.Exists(path))
                    {
                        var fi = new FileInfo(path);
                        if (fi.Length > MaxLogBytes)
                        {
                            string bak = path + ".old";
                            if (File.Exists(bak)) File.Delete(bak);
                            File.Move(path, bak);
                        }
                    }

                    var sb = new StringBuilder();
                    sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                    sb.Append(" [").Append(level).Append("] ");
                    sb.Append(message ?? "");
                    if (ex != null)
                    {
                        sb.Append(" | ").Append(ex.GetType().Name).Append(": ").Append(ex.Message);
                        if (!string.IsNullOrEmpty(ex.StackTrace))
                            sb.Append(Environment.NewLine).Append(ex.StackTrace);
                    }
                    sb.Append(Environment.NewLine);
                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                }
                catch { }
            }
        }
    }
}
