using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Forms;
using GamepadTesterOffline.Backends;
using GamepadTesterOffline.Models;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Hosts the offline Three.js WebGL 3D controller viewer (exact DualSense & Xbox Elite GLB/GLTF rigs
    /// from KevzPeter/Online-Controller-Tester) inside a WinForms WebView2 control.
    /// Gracefully degrades on systems without WebView2 Runtime (e.g. older Win7/Win8).
    /// </summary>
    internal sealed class Controller3DHost : IDisposable
    {
        private WebView2 _webView;
        private bool _initStarted;
        private bool _ready;
        private bool _disposed;
        private readonly StringBuilder _sb = new StringBuilder(384);
        private long _lastPushTicks;
        private readonly long _minPushIntervalTicks;
        private readonly Control _parent;
        private readonly Action _onSwitch2D;
        private readonly Action _onReady;

        public bool IsReady { get { return _ready; } }
        public Control ViewControl { get { return _webView; } }

        public Controller3DHost(Control parent, Action onSwitch2D, Action onReady)
        {
            _parent = parent;
            _onSwitch2D = onSwitch2D;
            _onReady = onReady;
            _minPushIntervalTicks = System.Diagnostics.Stopwatch.Frequency / 60; // ~60 Hz bridge
        }

        public static string GetAssets3DDirectory()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string p1 = Path.Combine(baseDir, "Assets3D");
            if (Directory.Exists(p1) && File.Exists(Path.Combine(p1, "viewer.html")))
                return p1;
            try
            {
                string asmDir = Path.GetDirectoryName(typeof(Controller3DHost).Assembly.Location);
                if (!string.IsNullOrEmpty(asmDir))
                {
                    string p2 = Path.Combine(asmDir, "Assets3D");
                    if (Directory.Exists(p2) && File.Exists(Path.Combine(p2, "viewer.html")))
                        return p2;
                }
            }
            catch { }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool IsRuntimeAvailable()
        {
            try
            {
                if (GetAssets3DDirectory() == null)
                    return false;
                string ver = CoreWebView2Environment.GetAvailableBrowserVersionString();
                return !string.IsNullOrEmpty(ver);
            }
            catch
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void EnsureInitialized()
        {
            if (_initStarted || _disposed || _parent == null || _parent.IsDisposed)
                return;
            _initStarted = true;

            string assetsDir = GetAssets3DDirectory();
            if (assetsDir == null) return;

            try
            {
                _webView = new WebView2
                {
                    Dock = DockStyle.Fill,
                    DefaultBackgroundColor = Theme.BgCard
                };
                _parent.Controls.Add(_webView);
                _webView.BringToFront();
                InitializeCoreAsync(assetsDir);
            }
            catch (Exception ex)
            {
                AppLogger.Error("Controller3DHost.EnsureInitialized", ex);
                DisposeView();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private async void InitializeCoreAsync(string assetsDir)
        {
            try
            {
                string userDataDir = Path.Combine(
                    Core.AppPaths.GetDataDirectory(),
                    "WebView2_3D");
                Directory.CreateDirectory(userDataDir);

                var opts = new CoreWebView2EnvironmentOptions("--disable-gpu-vsync=false --enable-webgl --ignore-gpu-blocklist --autoplay-policy=no-user-gesture-required");
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userDataDir, opts);
                if (_disposed || _webView == null || _webView.IsDisposed) return;

                await _webView.EnsureCoreWebView2Async(env);
                if (_disposed || _webView == null || _webView.IsDisposed) return;

                var core = _webView.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;

                core.SetVirtualHostNameToFolderMapping(
                    "controller3d.local",
                    assetsDir,
                    CoreWebView2HostResourceAccessKind.Allow);

                core.WebMessageReceived += OnWebMessageReceived;
                core.ProcessFailed += OnProcessFailed;
                core.Navigate("https://controller3d.local/viewer.html?v=13");
            }
            catch (Exception ex)
            {
                AppLogger.Error("Controller3DHost.InitializeCoreAsync", ex);
                if (_onSwitch2D != null && !_disposed)
                    _onSwitch2D();
            }
        }

        private void OnProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            try
            {
                AppLogger.Info("Controller3DHost.ProcessFailed: " + e.ProcessFailedKind);
                _ready = false;
                if (_onSwitch2D != null && !_disposed)
                    _onSwitch2D();
            }
            catch { }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string msg = e.WebMessageAsJson;
                if (string.IsNullOrEmpty(msg)) return;
                if (msg.Contains("\"ready\""))
                {
                    _ready = true;
                    PushTheme();
                    if (_onReady != null) _onReady();
                }
                else if (msg.Contains("\"switch2d\""))
                {
                    if (_onSwitch2D != null) _onSwitch2D();
                }
            }
            catch { }
        }

        public void SetVisible(bool visible)
        {
            if (_webView != null && !_webView.IsDisposed)
                _webView.Visible = visible;
            SetActive(visible);
        }

        public void SetActive(bool active)
        {
            if (!_ready || _webView == null || _webView.IsDisposed || _webView.CoreWebView2 == null)
                return;
            try
            {
                _webView.CoreWebView2.PostWebMessageAsJson(
                    active ? "{\"type\":\"setActive\",\"active\":true}" : "{\"type\":\"setActive\",\"active\":false}");
            }
            catch { }
        }

        public void Recenter()
        {
            if (!_ready || _webView == null || _webView.IsDisposed || _webView.CoreWebView2 == null)
                return;
            try
            {
                _webView.CoreWebView2.PostWebMessageAsJson("{\"type\":\"recenter\"}");
            }
            catch { }
        }

        public void PushTheme()
        {
            if (!_ready || _webView == null || _webView.IsDisposed || _webView.CoreWebView2 == null)
                return;
            try
            {
                _webView.DefaultBackgroundColor = Theme.BgCard;
                string accent = HexColor(Theme.AccentBlue);
                string themeStr = Theme.IsLightTheme ? "light" : "dark";
                string lang = Theme.IsPersian ? "fa" : "en";
                _webView.CoreWebView2.PostWebMessageAsJson(
                    "{\"type\":\"setTheme\",\"theme\":\"" + themeStr +
                    "\",\"accent\":\"" + accent +
                    "\",\"bgCard\":\"" + HexColor(Theme.BgCard) +
                    "\",\"bgCardAlt\":\"" + HexColor(Theme.BgCardAlt) +
                    "\",\"border\":\"" + HexColor(Theme.Border) +
                    "\",\"lang\":\"" + lang + "\"}");
            }
            catch { }
        }

        public void PushState(ControllerSnapshot s, Color lightbarColor, bool force = false)
        {
            if (!_ready || _webView == null || _webView.IsDisposed || _webView.CoreWebView2 == null)
                return;

            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!force && (now - _lastPushTicks) < _minPushIntervalTicks)
                return;
            _lastPushTicks = now;

            if (s == null) s = new ControllerSnapshot();
            string model = s.IsXboxLayout || s.IsSwitchLayout
                ? "xbox"
                : (s.Kind == ControllerKind.DualShock4 ? "ds4" : "dualsense");

            bool hasGyro = s.Connected && s.HasIMU &&
                (s.Kind == ControllerKind.DualSense || s.Kind == ControllerKind.DualSenseEdge || s.Kind == ControllerKind.DualShock4);

            Color dotColor = s.IsXboxLayout ? Theme.Green : (s.IsSwitchLayout ? Theme.Amber : lightbarColor);
            var inv = CultureInfo.InvariantCulture;
            _sb.Clear();
            _sb.Append("{\"type\":\"state\",\"connected\":").Append(s.Connected ? "true" : "false");
            _sb.Append(",\"model\":\"").Append(model).Append('"');
            _sb.Append(",\"theme\":\"").Append(Theme.IsLightTheme ? "light" : "dark").Append('"');
            _sb.Append(",\"lang\":\"").Append(Theme.IsPersian ? "fa" : "en").Append('"');
            _sb.Append(",\"accent\":\"").Append(HexColor(Theme.AccentBlue)).Append('"');
            _sb.Append(",\"bgCard\":\"").Append(HexColor(Theme.BgCard)).Append('"');
            _sb.Append(",\"bgCardAlt\":\"").Append(HexColor(Theme.BgCardAlt)).Append('"');
            _sb.Append(",\"border\":\"").Append(HexColor(Theme.Border)).Append('"');
            _sb.Append(",\"dot\":\"").Append(HexColor(dotColor)).Append('"');
            _sb.Append(",\"lightbar\":\"").Append(HexColor(lightbarColor)).Append('"');
            _sb.Append(",\"lx\":").Append(s.LeftStickX.ToString("0.###", inv));
            _sb.Append(",\"ly\":").Append(s.LeftStickY.ToString("0.###", inv));
            _sb.Append(",\"rx\":").Append(s.RightStickX.ToString("0.###", inv));
            _sb.Append(",\"ry\":").Append(s.RightStickY.ToString("0.###", inv));
            _sb.Append(",\"l2\":").Append(s.L2.ToString("0.###", inv));
            _sb.Append(",\"r2\":").Append(s.R2.ToString("0.###", inv));
            _sb.Append(",\"hasGyro\":").Append(hasGyro ? "true" : "false");
            _sb.Append(",\"gyro\":[").Append((s.GyroX / 16.384f).ToString("0.##", inv)).Append(',')
               .Append((s.GyroY / 16.384f).ToString("0.##", inv)).Append(',')
               .Append((s.GyroZ / 16.384f).ToString("0.##", inv)).Append(']');
            _sb.Append(",\"accel\":[").Append((s.AccelX / 8192f).ToString("0.###", inv)).Append(',')
               .Append((s.AccelY / 8192f).ToString("0.###", inv)).Append(',')
               .Append((s.AccelZ / 8192f).ToString("0.###", inv)).Append(']');
            _sb.Append(",\"ts\":").Append((now * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.##", inv));

            var b = s.Buttons;
            _sb.Append(",\"btns\":[")
               .Append(b.Cross ? 1 : 0).Append(',')
               .Append(b.Circle ? 1 : 0).Append(',')
               .Append(b.Square ? 1 : 0).Append(',')
               .Append(b.Triangle ? 1 : 0).Append(',')
               .Append(b.L1 ? 1 : 0).Append(',')
               .Append(b.R1 ? 1 : 0).Append(',')
               .Append((b.L2Digital || s.L2 > 0.25f) ? 1 : 0).Append(',')
               .Append((b.R2Digital || s.R2 > 0.25f) ? 1 : 0).Append(',')
               .Append(b.Share ? 1 : 0).Append(',')
               .Append(b.Options ? 1 : 0).Append(',')
               .Append(b.L3 ? 1 : 0).Append(',')
               .Append(b.R3 ? 1 : 0).Append(',')
               .Append(b.DPadUp ? 1 : 0).Append(',')
               .Append(b.DPadDown ? 1 : 0).Append(',')
               .Append(b.DPadLeft ? 1 : 0).Append(',')
               .Append(b.DPadRight ? 1 : 0).Append(',')
               .Append(b.PS ? 1 : 0).Append(',')
               .Append(b.TouchpadClick ? 1 : 0).Append("]}");

            try
            {
                _webView.CoreWebView2.PostWebMessageAsJson(_sb.ToString());
            }
            catch { }
        }

        private static string HexColor(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private void DisposeView()
        {
            _ready = false;
            if (_webView != null)
            {
                try
                {
                    if (_parent != null && _parent.Controls.Contains(_webView))
                        _parent.Controls.Remove(_webView);
                    _webView.Dispose();
                }
                catch { }
                _webView = null;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            DisposeView();
        }
    }
}
