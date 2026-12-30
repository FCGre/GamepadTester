using System;
using System.IO;

namespace GamepadTesterOffline.Core
{
    /// <summary>
    /// Centralized storage path resolver supporting both installed (%AppData%)
    /// and zero-footprint Portable USB mode (triggered by portable.flag or local settings.json).
    /// </summary>
    public static class AppPaths
    {
        private static string _cachedDataDir;
        private static bool? _cachedPortable;

        public static bool IsPortableMode
        {
            get
            {
                if (!_cachedPortable.HasValue)
                    GetDataDirectory();
                return _cachedPortable.GetValueOrDefault(false);
            }
        }

        public static string GetDataDirectory()
        {
            if (!string.IsNullOrEmpty(_cachedDataDir))
                return _cachedDataDir;

            bool portable;
            string resolved = ResolveDataDirectory(
                AppDomain.CurrentDomain.BaseDirectory,
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                out portable);

            _cachedDataDir = resolved;
            _cachedPortable = portable;
            return resolved;
        }

        public static string ResolveDataDirectory(string baseDir, string appDataRoot, out bool isPortable)
        {
            if (!string.IsNullOrEmpty(baseDir))
            {
                try
                {
                    bool markerExists = File.Exists(Path.Combine(baseDir, "portable.flag"))
                                     || File.Exists(Path.Combine(baseDir, "settings.json"));
                    if (markerExists && IsDirectoryWritable(baseDir))
                    {
                        isPortable = true;
                        return baseDir;
                    }
                }
                catch { }
            }

            isPortable = false;
            string root = string.IsNullOrEmpty(appDataRoot)
                ? (string.IsNullOrEmpty(baseDir) ? "." : baseDir)
                : appDataRoot;
            string dir = Path.Combine(root, "GamepadTesterOffline");
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            return dir;
        }

        public static string GetDataFilePath(string fileName)
        {
            return Path.Combine(GetDataDirectory(), fileName);
        }

        public static int CleanupStaleTempFiles()
        {
            return CleanupStaleTempFiles(GetDataDirectory());
        }

        /// <summary>
        /// Removes orphaned temporary (*.tmp) and interrupted atomic-replace backup (*.bak) files
        /// left behind after crashes or unexpected power/USB events without touching valid user data.
        /// </summary>
        public static int CleanupStaleTempFiles(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return 0;

            int removed = 0;
            string[] patterns = new[] { "*.tmp", "*.bak" };
            for (int p = 0; p < patterns.Length; p++)
            {
                string[] files;
                try { files = Directory.GetFiles(dir, patterns[p]); }
                catch { continue; }

                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        File.Delete(files[i]);
                        removed++;
                    }
                    catch { }
                }
            }
            return removed;
        }

        private static bool IsDirectoryWritable(string dir)
        {
            string probe = Path.Combine(dir, ".write_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var fs = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    fs.WriteByte(0);
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
