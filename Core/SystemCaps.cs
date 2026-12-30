using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;

namespace GamepadTesterOffline.Core
{
    /// <summary>
    /// Detects OS capabilities, power state, CPU cores, and display refresh rate
    /// so UI cadence, DPI, and XInput/HID backends adapt smoothly from Windows 7/8 x86 to Windows 11.
    /// </summary>
    public static class SystemCaps
    {
        private static bool _initialized;
        private static bool _timerPeriodAcquired;

        public static string OsSummary { get; private set; }
        public static string DpiTier { get; private set; }
        public static int ProcessorCount { get; private set; }
        public static int MonitorHz { get; private set; }
        public static bool Is64BitOs { get; private set; }
        public static int OsMajor { get; private set; }
        public static int OsMinor { get; private set; }
        public static int OsBuild { get; private set; }
        public static bool IsWindows10OrNewer { get { return OsMajor >= 10; } }
        public static bool IsRemoteSession
        {
            get
            {
                try { return SystemInformation.TerminalServerSession; }
                catch { return false; }
            }
        }
        public static bool IsLowPowerOrRdp { get { return !_initialized ? false : (!IsAcPower || ProcessorCount <= 2 || IsRemoteSession); } }

        public static bool IsAcPower
        {
            get
            {
                try
                {
                    return SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline;
                }
                catch
                {
                    return true;
                }
            }
        }

        private static void QueryTrueOsVersion(out int major, out int minor, out int build)
        {
            try
            {
                var info = new NativeMethods.RTL_OSVERSIONINFOEXW();
                info.dwOSVersionInfoSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.RTL_OSVERSIONINFOEXW));
                if (NativeMethods.RtlGetVersion(ref info) == 0 && info.dwMajorVersion >= 5)
                {
                    major = (int)info.dwMajorVersion;
                    minor = (int)info.dwMinorVersion;
                    build = (int)info.dwBuildNumber;
                    return;
                }
            }
            catch { }

            var ver = Environment.OSVersion.Version;
            major = ver.Major;
            minor = ver.Minor;
            build = ver.Build;
        }

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            ProcessorCount = Math.Max(1, Environment.ProcessorCount);
            Is64BitOs = Environment.Is64BitOperatingSystem;
            MonitorHz = QueryPrimaryMonitorHz();

            int major, minor, build;
            QueryTrueOsVersion(out major, out minor, out build);
            OsMajor = major;
            OsMinor = minor;
            OsBuild = build;
            RebuildOsSummary();
        }

        private static void RebuildOsSummary()
        {
            string winName = "Windows " + OsMajor + "." + OsMinor + "." + OsBuild;
            if (OsMajor == 6 && OsMinor == 1) winName = "Windows 7";
            else if (OsMajor == 6 && OsMinor == 2) winName = "Windows 8";
            else if (OsMajor == 6 && OsMinor == 3) winName = "Windows 8.1";
            else if (OsMajor >= 10 && OsBuild >= 22000) winName = "Windows 11";
            else if (OsMajor >= 10) winName = "Windows 10";

            OsSummary = string.Format("{0} ({1}, {2} cores, {3} Hz, {4})",
                winName,
                Is64BitOs ? "64-bit OS" : "32-bit OS",
                ProcessorCount,
                MonitorHz,
                DpiTier ?? "System");
        }

        public static void RefreshDisplayMetrics()
        {
            if (!_initialized) { Initialize(); return; }
            MonitorHz = QueryPrimaryMonitorHz();
            RebuildOsSummary();
        }

        public static void SyncPowerProfile()
        {
            if (!_initialized) Initialize();
            bool wantHighRes = (ProcessorCount >= 2 && IsAcPower && !IsRemoteSession);
            if (wantHighRes && !_timerPeriodAcquired)
                AcquireTimerResolution();
            else if (!wantHighRes && _timerPeriodAcquired)
                ReleaseTimerResolution();
        }

        public static void ConfigureBestDpiAwareness()
        {
            if (OsMajor == 0)
            {
                int major, minor, build;
                QueryTrueOsVersion(out major, out minor, out build);
                OsMajor = major;
                OsMinor = minor;
                OsBuild = build;
            }

            // Isolated NoInlining calls ensure Win7/Win8 CLR JIT never eagerly resolves Win10/Win8.1 DLL imports.
            if (OsMajor >= 10 && TryWin10DpiAwareness())
                return;

            if ((OsMajor > 6 || (OsMajor == 6 && OsMinor >= 3)) && TryWin81DpiAwareness())
                return;

            if (TryWin7DpiAwareness())
                return;

            DpiTier = "Unaware";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryWin10DpiAwareness()
        {
            try
            {
                if (NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-4)))
                {
                    DpiTier = "PMv2";
                    return true;
                }
                if (NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-2)))
                {
                    DpiTier = "PMv1";
                    return true;
                }
            }
            catch { }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryWin81DpiAwareness()
        {
            try
            {
                if (NativeMethods.SetProcessDpiAwareness(2) == 0)
                {
                    DpiTier = "Win8.1-PM";
                    return true;
                }
            }
            catch { }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryWin7DpiAwareness()
        {
            try
            {
                if (NativeMethods.SetProcessDPIAware())
                {
                    DpiTier = "LegacySystem";
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static void AcquireTimerResolution()
        {
            Initialize();
            if (_timerPeriodAcquired) return;
            // On Win7/Win8, default 15.6ms OS tick limits 60/120Hz cadence; bump to 1ms only on AC & multi-core.
            if (ProcessorCount >= 2 && IsAcPower)
            {
                try
                {
                    if (NativeMethods.timeBeginPeriod(1) == 0)
                        _timerPeriodAcquired = true;
                }
                catch { }
            }
        }

        public static void ReleaseTimerResolution()
        {
            if (!_timerPeriodAcquired) return;
            _timerPeriodAcquired = false;
            try
            {
                NativeMethods.timeEndPeriod(1);
            }
            catch { }
        }

        public static int GetRecommendedUiIntervalMs(bool minimized, bool controllerConnected)
        {
            if (!_initialized) Initialize();

            if (minimized)
                return 250; // 4 Hz keepalive when hidden

            if (!controllerConnected)
                return 120; // ~8 Hz idle discovery poll without burning CPU/battery

            if (!IsAcPower || ProcessorCount <= 2)
                return 20; // 50 Hz budget-friendly cadence on laptops/netbooks/tablets

            if (MonitorHz >= 110 && ProcessorCount >= 4)
                return 10; // ~100 Hz responsive UI on high-refresh gaming displays

            return 16; // Standard ~60 Hz
        }

        public static int QueryPrimaryMonitorHz()
        {
            try
            {
                var dm = new NativeMethods.DEVMODE();
                dm.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.DEVMODE));
                if (NativeMethods.EnumDisplaySettings(null, -1, ref dm))
                {
                    int hz = dm.dmDisplayFrequency;
                    if (hz >= 30 && hz <= 360)
                        return hz;
                }
            }
            catch { }
            return 60;
        }
    }
}
