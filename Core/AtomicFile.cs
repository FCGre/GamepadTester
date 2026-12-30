using System;
using System.IO;
using System.Text;

namespace GamepadTesterOffline.Core
{
    /// <summary>
    /// Crash-safe file persistence helper using temp-write + flush + atomic replace,
    /// with graceful fallback on FAT32 USB drives in Portable Mode.
    /// </summary>
    public static class AtomicFile
    {
        public static void WriteAllBytes(string path, byte[] data)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            if (data == null) data = new byte[0];

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string tmp = path + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 8192, FileOptions.WriteThrough))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush();
            }

            try
            {
                if (File.Exists(path))
                {
                    string bak = path + ".bak";
                    File.Replace(tmp, path, bak, true);
                    try { if (File.Exists(bak)) File.Delete(bak); } catch { }
                }
                else
                {
                    File.Move(tmp, path);
                }
            }
            catch
            {
                // Fallback for FAT32 / restricted USB filesystems where File.Replace may fail
                File.Copy(tmp, path, true);
                try { File.Delete(tmp); } catch { }
            }
        }

        public static void WriteAllText(string path, string content, Encoding encoding)
        {
            byte[] bytes = (encoding ?? Encoding.UTF8).GetBytes(content ?? "");
            if (encoding != null)
            {
                byte[] preamble = encoding.GetPreamble();
                if (preamble != null && preamble.Length > 0)
                {
                    byte[] full = new byte[preamble.Length + bytes.Length];
                    Buffer.BlockCopy(preamble, 0, full, 0, preamble.Length);
                    Buffer.BlockCopy(bytes, 0, full, preamble.Length, bytes.Length);
                    bytes = full;
                }
            }
            WriteAllBytes(path, bytes);
        }
    }
}
