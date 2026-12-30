using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;

namespace GamepadTesterOffline.UI
{
    public static partial class Theme
    {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, [In] ref uint pcFonts);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("gdi32.dll")]
        private static extern bool RemoveFontMemResourceEx(IntPtr fh);

        private static PrivateFontCollection _persianFonts;
        private static PrivateFontCollection _englishFonts;
        private static PrivateFontCollection _monoFonts;
        private static FontFamily _embeddedVazirFamily;
        private static FontFamily _embeddedEnglishFamily;
        private static FontFamily _embeddedMonoFamily;
        private static readonly List<IntPtr> _gdiHandles = new List<IntPtr>();
        private static readonly List<IntPtr> _fontMemoryBlocks = new List<IntPtr>();
        private static bool _fontsInitialized = false;

        public static string PersianFontFamily
        {
            get
            {
                InitializeFonts();
                return _embeddedVazirFamily != null ? _embeddedVazirFamily.Name : "Vazir";
            }
        }

        public static string EnglishFontFamily
        {
            get
            {
                InitializeFonts();
                return _embeddedEnglishFamily != null ? _embeddedEnglishFamily.Name : "Segoe UI";
            }
        }

        public static void InitializeFonts()
        {
            if (_fontsInitialized) return;
            _fontsInitialized = true;

            _persianFonts = new PrivateFontCollection();
            _englishFonts = new PrivateFontCollection();
            _monoFonts = new PrivateFontCollection();

            LoadEmbeddedFont("GamepadTesterOffline.Fonts.Vazir.ttf", _persianFonts);
            if (_persianFonts.Families.Length > 0)
                _embeddedVazirFamily = _persianFonts.Families[0];

            LoadEmbeddedFont("GamepadTesterOffline.Fonts.Alexandria-Regular.ttf", _englishFonts);
            LoadEmbeddedFont("GamepadTesterOffline.Fonts.Alexandria-Bold.ttf", _englishFonts);
            if (_englishFonts.Families.Length > 0)
                _embeddedEnglishFamily = _englishFonts.Families[0];

            LoadEmbeddedFont("GamepadTesterOffline.Fonts.SourceCodePro-Regular.ttf", _monoFonts);
            if (_monoFonts.Families.Length > 0)
                _embeddedMonoFamily = _monoFonts.Families[0];
        }

        private static void LoadEmbeddedFont(string resourceName, PrivateFontCollection target)
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream(resourceName))
                {
                    if (stream == null) return;
                    byte[] data = ReadDecompressedStream(stream);
                    if (data.Length == 0) return;

                    IntPtr ptr = Marshal.AllocCoTaskMem(data.Length);
                    Marshal.Copy(data, 0, ptr, data.Length);
                    // PrivateFontCollection retains a raw pointer to `ptr` for its entire lifetime; never free while active.
                    _fontMemoryBlocks.Add(ptr);
                    target.AddMemoryFont(ptr, data.Length);

                    uint fontCount = 0;
                    IntPtr h = AddFontMemResourceEx(ptr, (uint)data.Length, IntPtr.Zero, ref fontCount);
                    if (h != IntPtr.Zero)
                        _gdiHandles.Add(h);
                }
            }
            catch { }
        }

        private static byte[] ReadDecompressedStream(Stream stream)
        {
            using (var rawMs = new MemoryStream())
            {
                stream.CopyTo(rawMs);
                byte[] raw = rawMs.ToArray();
                if (raw.Length >= 2 && raw[0] == 0x1F && raw[1] == 0x8B)
                {
                    using (var cmpMs = new MemoryStream(raw))
                    using (var gz = new GZipStream(cmpMs, CompressionMode.Decompress))
                    using (var outMs = new MemoryStream())
                    {
                        gz.CopyTo(outMs);
                        return outMs.ToArray();
                    }
                }
                return raw;
            }
        }

        public static Font LatinFont(float size, FontStyle style = FontStyle.Regular)
        {
            InitializeFonts();
            if (_embeddedEnglishFamily != null)
            {
                FontStyle safeStyle = _embeddedEnglishFamily.IsStyleAvailable(style) ? style : FontStyle.Regular;
                return new Font(_embeddedEnglishFamily, size, safeStyle);
            }
            return new Font("Segoe UI", size, style);
        }

        public static Font MonoFont(float size, FontStyle style = FontStyle.Regular)
        {
            InitializeFonts();
            if (_embeddedMonoFamily != null)
            {
                FontStyle safeStyle = _embeddedMonoFamily.IsStyleAvailable(style) ? style : FontStyle.Regular;
                return new Font(_embeddedMonoFamily, size, safeStyle);
            }
            return new Font("Consolas", size, style);
        }

        public static Font CachedLatinFont(float size, FontStyle style = FontStyle.Regular)
        {
            string key = "L:" + size.ToString("0.##") + ":" + (int)style;
            lock (_gdiCacheLock)
            {
                Font f;
                if (!_fontCache.TryGetValue(key, out f))
                {
                    f = LatinFont(size, style);
                    _fontCache[key] = f;
                }
                return f;
            }
        }

        public static Font CachedMonoFont(float size, FontStyle style = FontStyle.Regular)
        {
            string key = "M:" + size.ToString("0.##") + ":" + (int)style;
            lock (_gdiCacheLock)
            {
                Font f;
                if (!_fontCache.TryGetValue(key, out f))
                {
                    f = MonoFont(size, style);
                    _fontCache[key] = f;
                }
                return f;
            }
        }

        public static Font CachedUiFont(float size, FontStyle style = FontStyle.Regular)
        {
            string key = (IsPersian ? "F:" : "E:") + size.ToString("0.##") + ":" + (int)style;
            lock (_gdiCacheLock)
            {
                Font f;
                if (!_fontCache.TryGetValue(key, out f))
                {
                    f = UiFont(size, style);
                    _fontCache[key] = f;
                }
                return f;
            }
        }

        public static Font CachedPersianFont(float size, FontStyle style = FontStyle.Regular)
        {
            string key = "F:" + size.ToString("0.##") + ":" + (int)style;
            lock (_gdiCacheLock)
            {
                Font f;
                if (!_fontCache.TryGetValue(key, out f))
                {
                    InitializeFonts();
                    if (_embeddedVazirFamily != null)
                        f = new Font(_embeddedVazirFamily, size, FontStyle.Regular);
                    else
                        f = new Font("Tahoma", size, style);
                    _fontCache[key] = f;
                }
                return f;
            }
        }

        public static Font UiFont(float size, FontStyle style = FontStyle.Regular)
        {
            InitializeFonts();
            if (IsPersian)
            {
                float faSize = style == FontStyle.Bold ? size + 0.8f : size + 0.5f;
                if (_embeddedVazirFamily != null)
                {
                    return new Font(_embeddedVazirFamily, faSize, FontStyle.Regular);
                }
                return new Font("Vazir", faSize, FontStyle.Regular);
            }
            return LatinFont(size, style);
        }

        private static void ShutdownFonts()
        {
            if (_persianFonts != null) { try { _persianFonts.Dispose(); } catch { } _persianFonts = null; }
            if (_englishFonts != null) { try { _englishFonts.Dispose(); } catch { } _englishFonts = null; }
            if (_monoFonts != null) { try { _monoFonts.Dispose(); } catch { } _monoFonts = null; }
            _embeddedVazirFamily = null;
            _embeddedEnglishFamily = null;
            _embeddedMonoFamily = null;
            _fontsInitialized = false;

            foreach (var h in _gdiHandles)
            {
                try { if (h != IntPtr.Zero) RemoveFontMemResourceEx(h); } catch { }
            }
            _gdiHandles.Clear();

            foreach (var ptr in _fontMemoryBlocks)
            {
                try { if (ptr != IntPtr.Zero) Marshal.FreeCoTaskMem(ptr); } catch { }
            }
            _fontMemoryBlocks.Clear();
        }
    }
}
