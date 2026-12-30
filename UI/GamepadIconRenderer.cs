using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Renders realistic miniature vector controller silhouettes (DualSense / DualShock 4 / Xbox / Switch Pro / Generic)
    /// scaled cleanly for titlebars, device selectors, popups, and HUD badges.
    /// </summary>
    internal static class GamepadIconRenderer
    {
        private static readonly GraphicsPath _psShell = CreatePsShell();
        private static readonly GraphicsPath _xboxShell = CreateXboxShell();
        private static readonly GraphicsPath _switchShell = CreateSwitchShell();

        private static GraphicsPath CreatePsShell()
        {
            // Symmetrical PlayStation silhouette in 24x16 virtual space
            var p = new GraphicsPath();
            p.AddArc(2.0f, 1.5f, 5.0f, 4.0f, 180, 90);
            p.AddLine(4.5f, 1.5f, 19.5f, 1.5f);
            p.AddArc(17.0f, 1.5f, 5.0f, 4.0f, 270, 90);
            p.AddBezier(22.0f, 3.5f, 23.2f, 8.2f, 23.4f, 13.0f, 21.0f, 14.4f);
            p.AddBezier(21.0f, 14.4f, 19.4f, 15.2f, 17.8f, 13.0f, 16.5f, 11.2f);
            p.AddLine(16.5f, 11.2f, 7.5f, 11.2f);
            p.AddBezier(7.5f, 11.2f, 6.2f, 13.0f, 4.6f, 15.2f, 3.0f, 14.4f);
            p.AddBezier(3.0f, 14.4f, 0.6f, 13.0f, 0.8f, 8.2f, 2.0f, 3.5f);
            p.CloseFigure();
            return p;
        }

        private static GraphicsPath CreateXboxShell()
        {
            // Ergonomic flared Xbox silhouette in 24x16 virtual space
            var p = new GraphicsPath();
            p.AddArc(2.2f, 1.8f, 5.4f, 4.2f, 180, 90);
            p.AddBezier(4.9f, 1.8f, 9.0f, 1.2f, 15.0f, 1.2f, 19.1f, 1.8f);
            p.AddArc(16.4f, 1.8f, 5.4f, 4.2f, 270, 90);
            p.AddBezier(21.8f, 3.9f, 23.0f, 8.0f, 23.2f, 12.6f, 20.8f, 14.4f);
            p.AddBezier(20.8f, 14.4f, 19.0f, 15.3f, 17.4f, 13.2f, 16.2f, 11.2f);
            p.AddBezier(16.2f, 11.2f, 13.5f, 10.6f, 10.5f, 10.6f, 7.8f, 11.2f);
            p.AddBezier(7.8f, 11.2f, 6.6f, 13.2f, 5.0f, 15.3f, 3.2f, 14.4f);
            p.AddBezier(3.2f, 14.4f, 0.8f, 12.6f, 1.0f, 8.0f, 2.2f, 3.9f);
            p.CloseFigure();
            return p;
        }

        private static GraphicsPath CreateSwitchShell()
        {
            // Compact rounded Switch Pro silhouette in 24x16 virtual space
            var p = new GraphicsPath();
            p.AddArc(2.6f, 2.0f, 5.0f, 4.0f, 180, 90);
            p.AddLine(5.1f, 2.0f, 18.9f, 2.0f);
            p.AddArc(16.4f, 2.0f, 5.0f, 4.0f, 270, 90);
            p.AddBezier(21.4f, 4.0f, 22.5f, 8.0f, 22.4f, 12.4f, 20.2f, 14.0f);
            p.AddBezier(20.2f, 14.0f, 18.6f, 14.8f, 17.2f, 12.8f, 16.0f, 11.0f);
            p.AddLine(16.0f, 11.0f, 8.0f, 11.0f);
            p.AddBezier(8.0f, 11.0f, 6.8f, 12.8f, 5.4f, 14.8f, 3.8f, 14.0f);
            p.AddBezier(3.8f, 14.0f, 1.6f, 12.4f, 1.5f, 8.0f, 2.6f, 4.0f);
            p.CloseFigure();
            return p;
        }

        public static ControllerKind InferKind(object item)
        {
            var dev = item as DetectedDeviceInfo;
            if (dev != null) return dev.Kind;
            string s = item != null ? item.ToString() : "";
            if (string.IsNullOrEmpty(s)) return ControllerKind.None;
            if (s.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("PS5", StringComparison.OrdinalIgnoreCase) >= 0)
                return ControllerKind.DualSense;
            if (s.IndexOf("DualShock", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("DS4", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("PS4", StringComparison.OrdinalIgnoreCase) >= 0)
                return ControllerKind.DualShock4;
            if (s.IndexOf("Switch", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("Pro Controller", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("8BitDo", StringComparison.OrdinalIgnoreCase) >= 0)
                return ControllerKind.SwitchPro;
            if (s.IndexOf("Xbox", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("XInput", StringComparison.OrdinalIgnoreCase) >= 0)
                return ControllerKind.XInput;
            if (s.IndexOf("HID", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("WinMM", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("Controller", StringComparison.OrdinalIgnoreCase) >= 0)
                return ControllerKind.GenericHid;
            return ControllerKind.None;
        }

        public static void DrawAppLogoGamepad(Graphics g, RectangleF bounds)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(bounds.Width / 24f, bounds.Height / 16f);

            using (var br = new LinearGradientBrush(new RectangleF(0, 0, 24, 16), Theme.AccentBlue, Theme.AccentIndigo, LinearGradientMode.ForwardDiagonal))
                g.FillPath(br, _psShell);
            g.DrawPath(Theme.CachedPen(Color.FromArgb(200, 255, 255, 255), 0.85f), _psShell);

            // Touchpad accent
            g.FillRectangle(Theme.CachedBrush(Color.FromArgb(145, 12, 18, 32)), 8.2f, 2.3f, 7.6f, 4.0f);
            // Symmetrical sticks
            SolidBrush darkWell = Theme.CachedBrush(Color.FromArgb(215, 14, 20, 34));
            g.FillEllipse(darkWell, 7.4f, 7.5f, 3.3f, 3.3f);
            g.FillEllipse(darkWell, 13.3f, 7.5f, 3.3f, 3.3f);
            // D-Pad + face dots
            SolidBrush whiteBr = Theme.CachedBrush(Color.FromArgb(235, 255, 255, 255));
            g.FillRectangle(whiteBr, 3.6f, 5.4f, 3.0f, 1.0f);
            g.FillRectangle(whiteBr, 4.6f, 4.4f, 1.0f, 3.0f);
            g.FillEllipse(whiteBr, 18.4f, 4.1f, 1.2f, 1.2f);
            g.FillEllipse(whiteBr, 19.6f, 5.3f, 1.2f, 1.2f);
            g.FillEllipse(whiteBr, 17.2f, 5.3f, 1.2f, 1.2f);
            g.FillEllipse(whiteBr, 18.4f, 6.5f, 1.2f, 1.2f);

            g.Restore(st);
        }

        public static void DrawMiniGamepad(Graphics g, RectangleF bounds, ControllerKind kind, Color accent, bool darkBackdrop)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(bounds.Width / 24f, bounds.Height / 16f);

            bool isPs = (kind == ControllerKind.DualSense || kind == ControllerKind.DualSenseEdge || kind == ControllerKind.DualShock4);
            bool isSwitch = (kind == ControllerKind.SwitchPro);
            GraphicsPath shell = isPs ? _psShell : (isSwitch ? _switchShell : _xboxShell);

            Color bodyFill = isPs
                ? (kind == ControllerKind.DualShock4 ? Color.FromArgb(60, 72, 92) : (darkBackdrop ? Color.FromArgb(214, 224, 238) : Color.FromArgb(232, 239, 248)))
                : (isSwitch ? Color.FromArgb(58, 66, 80) : Color.FromArgb(46, 56, 72));
            Color outline = accent;

            g.FillPath(Theme.CachedBrush(bodyFill), shell);
            g.DrawPath(Theme.CachedPen(outline, 1.25f), shell);

            if (isPs)
            {
                // Touchpad + symmetrical sticks + D-Pad/face
                g.FillRectangle(Theme.CachedBrush(Color.FromArgb(28, 34, 48)), 8.4f, 2.3f, 7.2f, 3.8f);
                g.DrawLine(Theme.CachedPen(accent, 0.9f), 8.2f, 2.4f, 8.2f, 6.0f);
                g.DrawLine(Theme.CachedPen(accent, 0.9f), 15.8f, 2.4f, 15.8f, 6.0f);
                SolidBrush stickBr = Theme.CachedBrush(Color.FromArgb(30, 38, 52));
                g.FillEllipse(stickBr, 7.5f, 7.6f, 3.1f, 3.1f);
                g.FillEllipse(stickBr, 13.4f, 7.6f, 3.1f, 3.1f);
            }
            else if (isSwitch)
            {
                // Switch staggered sticks + red/amber home accents
                SolidBrush stickBr = Theme.CachedBrush(Color.FromArgb(22, 26, 36));
                g.FillEllipse(stickBr, 4.2f, 4.2f, 3.2f, 3.2f);
                g.FillEllipse(stickBr, 13.2f, 7.4f, 3.2f, 3.2f);
                g.FillEllipse(Theme.CachedBrush(accent), 17.5f, 4.5f, 2.1f, 2.1f);
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb(200, 220, 240)), 7.6f, 7.6f, 2.3f, 2.3f);
            }
            else
            {
                // Xbox staggered sticks + central X jewel + face buttons
                SolidBrush stickBr = Theme.CachedBrush(Color.FromArgb(20, 24, 34));
                g.FillEllipse(stickBr, 4.3f, 4.2f, 3.3f, 3.3f);
                g.FillEllipse(stickBr, 13.2f, 7.3f, 3.3f, 3.3f);
                g.FillEllipse(Theme.CachedBrush(accent), 10.9f, 2.6f, 2.2f, 2.2f);
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb(210, 228, 248)), 17.8f, 4.7f, 2.2f, 2.2f);
            }

            g.Restore(st);
        }
    }
}
