using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;
using GamepadTesterOffline.UI;

namespace GamepadTesterOffline
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            HardenDllSearchPath();
            Core.SystemCaps.ConfigureBestDpiAwareness();
            Core.SystemCaps.Initialize();

            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                AppLogger.Error("UI ThreadException", e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                AppLogger.Error("UnhandledException", e.ExceptionObject as Exception);
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool createdNew;
            using (var instanceGuard = new Mutex(true, @"Local\GamepadTesterOffline_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    ActivateExistingInstance();
                    return;
                }

                Theme.InitializeDpi();
                Theme.InitializeFonts();
                try { Core.AppPaths.CleanupStaleTempFiles(); } catch { }
                AppLogger.Info("GamepadTester starting: " + Core.SystemCaps.OsSummary + (Core.AppPaths.IsPortableMode ? " [Portable]" : ""));
                try
                {
                    Application.Run(new MainForm());
                }
                finally
                {
                    Theme.Shutdown();
                }
            }
        }
        private static void ActivateExistingInstance()
        {
            try
            {
                Process cur = Process.GetCurrentProcess();
                Process[] peers = Process.GetProcessesByName(cur.ProcessName);
                for (int i = 0; i < peers.Length; i++)
                {
                    Process p = peers[i];
                    try
                    {
                        if (p.Id == cur.Id) continue;
                        IntPtr hwnd = p.MainWindowHandle;
                        if (hwnd != IntPtr.Zero)
                        {
                            NativeMethods.ShowWindow(hwnd, 9); // SW_RESTORE
                            NativeMethods.SetForegroundWindow(hwnd);
                            return;
                        }
                    }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch { }

            IntPtr existing = NativeMethods.FindWindow(null, "PlayStation & Xbox Gamepad Tester");
            if (existing != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(existing, 9);
                NativeMethods.SetForegroundWindow(existing);
            }
        }

        private static void HardenDllSearchPath()
        {
            NativeMethods.TryHardenDllSearchPath();
        }
    }
}
