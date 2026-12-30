using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    public sealed partial class ControllerCanvas
    {
        private static void DrawRumbleMotor(Graphics g, float cx, float cy, byte level, float angleDeg, Color color)
        {
            if (level <= 4) return;
            float norm = level / 255f;
            float r = 13f;
            g.FillEllipse(Theme.CachedBrush(Color.FromArgb((int)(55 * norm) + 15, color)), cx - r - 5, cy - r - 5, (r + 5) * 2, (r + 5) * 2);
            g.DrawEllipse(Theme.CachedPen(Color.FromArgb((int)(180 * norm) + 50, color), 1.6f), cx - r, cy - r, r * 2, r * 2);
            g.FillPie(Theme.CachedBrush(Color.FromArgb((int)(200 * norm) + 40, color)), cx - r + 2, cy - r + 2, (r - 2) * 2, (r - 2) * 2, angleDeg, 165f);
        }

        private static void RenderStaticShell(Graphics g, int shellKey)
        {
            if (shellKey == 0)
            {
                if (Theme.IsLightTheme)
                {
                    g.TranslateTransform(0f, 8f);
                    g.FillPath(Theme.CachedBrush(Color.FromArgb(34, 15, 23, 42)), _cachedDs5Body);
                    g.TranslateTransform(0f, -8f);
                }
                g.TranslateTransform(3f, 5f);
                g.FillPath(Theme.CachedBrush(Color.FromArgb(Theme.IsLightTheme ? 48 : 90, 0, 0, 0)), _cachedDs5Body);
                g.TranslateTransform(-3f, -5f);

                using (var br = new LinearGradientBrush(new RectangleF(32, 54, 456, 260),
                    Theme.IsLightTheme ? Color.FromArgb(236, 241, 248) : Color.FromArgb(228, 234, 244),
                    Theme.IsLightTheme ? Color.FromArgb(182, 194, 212) : Color.FromArgb(172, 184, 202),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(br, _cachedDs5Body);
                }
                g.DrawPath(Theme.CachedPen(Theme.IsLightTheme ? Color.FromArgb(118, 134, 158) : Color.FromArgb(145, 160, 180), Theme.IsLightTheme ? 1.85f : 1.6f), _cachedDs5Body);

                using (var br = new LinearGradientBrush(new RectangleF(120, 162, 280, 100),
                    Color.FromArgb(30, 35, 45), Color.FromArgb(18, 21, 28), LinearGradientMode.Vertical))
                {
                    g.FillPath(br, _cachedDs5Trim);
                }
                g.DrawPath(Theme.CachedPen(Color.FromArgb(62, 72, 92), 1.3f), _cachedDs5Trim);

                Pen seamPen = Theme.CachedPen(Color.FromArgb(120, 90, 102, 122), 1.3f);
                g.DrawBezier(seamPen, 110, 170, 96, 215, 76, 265, 62, 294);
                g.DrawBezier(seamPen, 410, 170, 424, 215, 444, 265, 458, 294);

                SolidBrush dotBr = Theme.CachedBrush(Color.FromArgb(80, 92, 112));
                for (int r = 0; r < 2; r++)
                    for (int c = 0; c < 5; c++)
                        g.FillEllipse(dotBr, 249 + c * 5, 166 + r * 5, 2.2f, 2.2f);
            }
            else if (shellKey == 1)
            {
                g.TranslateTransform(3f, 6f);
                g.FillPath(Theme.CachedBrush(Color.FromArgb(Theme.IsLightTheme ? 55 : 90, 0, 0, 0)), _cachedDs4Body);
                g.TranslateTransform(-3f, -6f);

                using (var br = new LinearGradientBrush(new RectangleF(42, 58, 436, 250),
                    Color.FromArgb(52, 58, 72), Color.FromArgb(24, 28, 36), LinearGradientMode.Vertical))
                {
                    g.FillPath(br, _cachedDs4Body);
                }
                g.DrawPath(Theme.CachedPen(Color.FromArgb(78, 88, 108), 1.7f), _cachedDs4Body);

                SolidBrush islBr = Theme.CachedBrush(Color.FromArgb(30, 34, 44));
                Pen islPen = Theme.CachedPen(Color.FromArgb(65, 74, 92), 1.2f);
                g.FillEllipse(islBr, 70, 88, 88, 88);
                g.DrawEllipse(islPen, 70, 88, 88, 88);
                g.FillEllipse(islBr, 362, 88, 88, 88);
                g.DrawEllipse(islPen, 362, 88, 88, 88);

                SolidBrush dotBr = Theme.CachedBrush(Color.FromArgb(75, 85, 102));
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 4; c++)
                        g.FillEllipse(dotBr, 250 + c * 6, 158 + r * 5, 2.2f, 2.2f);
            }
            else
            {
                bool isSwitch = (shellKey == 3);
                bool isThirdParty = (shellKey == 4);
                if (Theme.IsLightTheme)
                {
                    g.TranslateTransform(0f, 8f);
                    g.FillPath(Theme.CachedBrush(Color.FromArgb(32, 15, 23, 42)), _cachedXboxBody);
                    g.TranslateTransform(0f, -8f);
                }
                g.TranslateTransform(3f, 6f);
                g.FillPath(Theme.CachedBrush(Color.FromArgb(Theme.IsLightTheme ? 50 : 90, 0, 0, 0)), _cachedXboxBody);
                g.TranslateTransform(-3f, -6f);

                Color bodyTop = isSwitch ? Color.FromArgb(50, 56, 68)
                    : isThirdParty ? Color.FromArgb(44, 52, 70)
                    : Color.FromArgb(52, 58, 72);
                Color bodyBot = isSwitch ? Color.FromArgb(24, 28, 36)
                    : isThirdParty ? Color.FromArgb(22, 26, 38)
                    : Color.FromArgb(25, 29, 38);

                using (var br = new LinearGradientBrush(new RectangleF(46, 56, 428, 254), bodyTop, bodyBot, LinearGradientMode.Vertical))
                    g.FillPath(br, _cachedXboxBody);
                g.DrawPath(Theme.CachedPen(Theme.IsLightTheme ? Color.FromArgb(95, 108, 128) : Color.FromArgb(84, 96, 118), 1.8f), _cachedXboxBody);

                g.DrawBezier(Theme.CachedPen(Color.FromArgb(45, 255, 255, 255), 1.2f), 118, 60, 200, 55, 320, 55, 402, 60);

                Pen gripPen = Theme.CachedPen(Color.FromArgb(65, 110, 124, 148), 1.3f);
                g.DrawBezier(gripPen, 95, 196, 84, 232, 72, 268, 68, 294);
                g.DrawBezier(gripPen, 425, 196, 436, 232, 448, 268, 452, 294);

                SolidBrush texBr = Theme.CachedBrush(Color.FromArgb(35, 200, 214, 235));
                for (int r = 0; r < 4; r++)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        g.FillEllipse(texBr, 58 + c * 5f + r * 1.5f, 226 + r * 11f, 2f, 2f);
                        g.FillEllipse(texBr, 454 - c * 5f - r * 1.5f, 226 + r * 11f, 2f, 2f);
                    }
                }
            }
        }

        private void DrawDualSenseController(Graphics g, ControllerSnapshot s)
        {
            float pulse = 0.75f + 0.25f * (float)Math.Sin(_pulsePhase);
            Color glow = s.Connected ? _lightbarColor : Color.FromArgb(40, 80, 140);
            int glowAlpha = s.Connected ? Math.Min(255, (int)(220 * pulse)) : 60;
            Pen lbPen = Theme.CachedPen(Color.FromArgb(glowAlpha, glow), 4.2f);
            g.DrawLine(lbPen, 165, 64, 178, 153);
            g.DrawLine(lbPen, 355, 64, 342, 153);

            Color tpBase = s.Buttons.TouchpadClick ? Color.FromArgb(45, 75, 112) : Color.FromArgb(24, 28, 36);
            using (var br = new LinearGradientBrush(new RectangleF(168, 62, 184, 92),
                Color.FromArgb(tpBase.R + 18, tpBase.G + 18, tpBase.B + 22), tpBase, LinearGradientMode.Vertical))
            {
                g.FillPath(br, _cachedDs5Touchpad);
            }
            if (s.Connected)
            {
                using (var reflect = new LinearGradientBrush(new RectangleF(170, 62, 180, 90),
                    Color.FromArgb(28, glow), Color.FromArgb(0, glow), LinearGradientMode.Vertical))
                    g.FillPath(reflect, _cachedDs5Touchpad);
            }
            g.DrawPath(Theme.CachedPen(s.Buttons.TouchpadClick ? Theme.AccentBlue : Color.FromArgb(88, 102, 126), 1.4f), _cachedDs5Touchpad);

            RectangleF tpBounds = new RectangleF(176, 66, 168, 84);
            DrawTouchDot(g, tpBounds, s.Touch1, s.TouchpadMaxX, s.TouchpadMaxY, Theme.AccentBlue);
            DrawTouchDot(g, tpBounds, s.Touch2, s.TouchpadMaxX, s.TouchpadMaxY, Theme.Pink);

            DrawSmallPill(g, 146, 76, 12, 24, "CR", s.Buttons.Share, true);
            DrawSmallPill(g, 362, 76, 12, 24, "OPT", s.Buttons.Options, true);
            DrawPlayStationCenter(g, 260, 192, 13, s.Buttons.PS);
            DrawMuteBar(g, 245, 217, 30, 8, s.Buttons.Mute);

            DrawPlayStationDPad(g, 114, 132, s.Buttons, true);
            DrawPlayStationFace(g, 406, 132, s.Buttons, true);

            DrawAnalogThumbstick(g, 184, 210, 32, _animLX, _animLY, s.Buttons.L3, "L3");
            DrawAnalogThumbstick(g, 336, 210, 32, _animRX, _animRY, s.Buttons.R3, "R3");

            if (s.Kind == ControllerKind.DualSenseEdge)
            {
                DrawEdgeButton(g, 166, 260, 34, 16, "Fn1", s.Buttons.FnLeft);
                DrawEdgeButton(g, 320, 260, 34, 16, "Fn2", s.Buttons.FnRight);
                DrawEdgeButton(g, 118, 286, 40, 18, "L4", s.Buttons.PaddleLeft);
                DrawEdgeButton(g, 362, 286, 40, 18, "R4", s.Buttons.PaddleRight);
            }
        }

        private static void DrawEdgeButton(Graphics g, float x, float y, float w, float h, string label, bool pressed)
        {
            FillRoundedRect(g, Theme.CachedBrush(pressed ? Theme.AccentBlue : Theme.BgControl), x, y, w, h, 4);
            DrawRoundedRect(g, Theme.CachedPen(pressed ? Color.White : Theme.AccentBlue, 1.2f), x, y, w, h, 4);
            Font f = Theme.CachedLatinFont(7.2f, FontStyle.Bold);
            DrawCrispLabel(g, label, f, pressed ? Color.Black : Theme.TextPrimary, new RectangleF(x, y, w, h), !pressed, 0.5f);
        }

        private void DrawDualShock4Controller(Graphics g, ControllerSnapshot s)
        {
            RectangleF tpRect = new RectangleF(178, 62, 164, 86);
            if (s.Connected)
                g.DrawLine(Theme.CachedPen(Color.FromArgb(210, _lightbarColor), 4.5f), tpRect.X + 8, tpRect.Y - 2, tpRect.Right - 8, tpRect.Y - 2);
            FillRoundedRect(g, Theme.CachedBrush(s.Buttons.TouchpadClick ? Color.FromArgb(44, 70, 102) : Color.FromArgb(20, 23, 30)), tpRect.X, tpRect.Y, tpRect.Width, tpRect.Height, 7);
            DrawRoundedRect(g, Theme.CachedPen(s.Buttons.TouchpadClick ? Theme.AccentBlue : Color.FromArgb(74, 84, 104), 1.3f), tpRect.X, tpRect.Y, tpRect.Width, tpRect.Height, 7);

            DrawTouchDot(g, tpRect, s.Touch1, s.TouchpadMaxX, s.TouchpadMaxY, Theme.AccentBlue);
            DrawTouchDot(g, tpRect, s.Touch2, s.TouchpadMaxX, s.TouchpadMaxY, Theme.Pink);

            DrawSmallPill(g, 152, 74, 13, 24, "SH", s.Buttons.Share, false);
            DrawSmallPill(g, 355, 74, 13, 24, "OPT", s.Buttons.Options, false);
            DrawPlayStationCenter(g, 260, 198, 13, s.Buttons.PS);

            DrawPlayStationDPad(g, 114, 132, s.Buttons, false);
            DrawPlayStationFace(g, 406, 132, s.Buttons, false);

            DrawAnalogThumbstick(g, 184, 210, 32, _animLX, _animLY, s.Buttons.L3, "L3");
            DrawAnalogThumbstick(g, 336, 210, 32, _animRX, _animRY, s.Buttons.R3, "R3");
        }

        private void DrawXboxOrSwitchController(Graphics g, ControllerSnapshot s, bool isSwitch)
        {
            bool isThirdParty = s.IsThirdParty || s.Kind == ControllerKind.GenericHid || s.Kind == ControllerKind.GenericWinMM;
            Color jewelCol = isSwitch ? Theme.Red : (isThirdParty ? Theme.AccentBlue : Theme.Green);
            float pulse = 0.75f + 0.25f * (float)Math.Sin(_pulsePhase);
            Color jewelGlow = s.Buttons.PS ? jewelCol : Color.FromArgb((int)(190 * pulse), 220, 240, 225);
            g.FillEllipse(Theme.CachedBrush(Color.FromArgb(s.Buttons.PS ? 130 : 45, jewelCol)), 260 - 22, 102 - 22, 44, 44);
            g.FillEllipse(Theme.CachedBrush(s.Buttons.PS ? jewelCol : Color.FromArgb(28, 33, 42)), 260 - 15, 102 - 15, 30, 30);
            g.DrawEllipse(Theme.CachedPen(jewelGlow, 2f), 260 - 15, 102 - 15, 30, 30);
            Font fX = Theme.CachedLatinFont(isSwitch ? 8.6f : 10.6f, FontStyle.Bold);
            DrawCrispLabel(g, isSwitch ? "H" : "X", fX, s.Buttons.PS ? Color.Black : jewelGlow, new RectangleF(245, 87, 30, 30), !s.Buttons.PS, 0.5f);

            if (isSwitch)
            {
                DrawRoundSmallBtn(g, 214, 114, 10, "-", s.Buttons.Share);
                DrawRoundSmallBtn(g, 306, 114, 10, "+", s.Buttons.Options);
                DrawRoundSmallBtn(g, 260, 148, 10, "CAP", s.Buttons.TouchpadClick);
            }
            else
            {
                DrawRoundSmallBtn(g, 214, 146, 11, "VIEW", s.Buttons.Share);
                DrawRoundSmallBtn(g, 306, 146, 11, "MENU", s.Buttons.Options);
            }

            DrawAnalogThumbstick(g, 116, 130, 32, _animLX, _animLY, s.Buttons.L3, "LS");
            DrawXboxDPad(g, 180, 206, s.Buttons);
            DrawAnalogThumbstick(g, 336, 206, 32, _animRX, _animRY, s.Buttons.R3, "RS");

            if (isSwitch)
            {
                float d = 30f;
                DrawFaceButton(g, 406, 130 - d, 13.5f, "X", s.Buttons.Triangle, Theme.AccentBlue, false);
                DrawFaceButton(g, 406 + d, 130, 13.5f, "A", s.Buttons.Circle, Theme.Red, false);
                DrawFaceButton(g, 406, 130 + d, 13.5f, "B", s.Buttons.Cross, Theme.Amber, false);
                DrawFaceButton(g, 406 - d, 130, 13.5f, "Y", s.Buttons.Square, Theme.Green, false);
            }
            else
            {
                DrawXboxFaceButtons(g, 406, 130, s.Buttons);
            }
        }

        private static GraphicsPath CreateDs5TouchpadPath()
        {
            var p = new GraphicsPath();
            p.AddPolygon(new PointF[]
            {
                new PointF(168, 62),
                new PointF(352, 62),
                new PointF(340, 154),
                new PointF(180, 154)
            });
            return p;
        }

        private static GraphicsPath CreateDualSenseTrimPath()
        {
            var inner = new GraphicsPath();
            inner.AddBezier(138, 178, 178, 162, 342, 162, 382, 178);
            inner.AddBezier(382, 178, 405, 198, 398, 250, 370, 260);
            inner.AddLine(370, 260, 150, 260);
            inner.AddBezier(150, 260, 122, 250, 115, 198, 138, 178);
            inner.CloseFigure();
            return inner;
        }

        private static GraphicsPath CreateDualSenseBodyPath(float dx, float dy)
        {
            var p = new GraphicsPath();
            p.AddArc(48 + dx, 56 + dy, 106, 84, 180, 90);
            p.AddLine(101 + dx, 56 + dy, 419 + dx, 56 + dy);
            p.AddArc(366 + dx, 56 + dy, 106, 84, 270, 90);
            p.AddBezier(472 + dx, 98 + dy, 492 + dx, 188 + dy, 494 + dx, 272 + dy, 456 + dx, 304 + dy);
            p.AddBezier(456 + dx, 304 + dy, 428 + dx, 322 + dy, 396 + dx, 286 + dy, 370 + dx, 254 + dy);
            p.AddLine(370 + dx, 254 + dy, 150 + dx, 254 + dy);
            p.AddBezier(150 + dx, 254 + dy, 124 + dx, 286 + dy, 92 + dx, 322 + dy, 64 + dx, 304 + dy);
            p.AddBezier(64 + dx, 304 + dy, 26 + dx, 272 + dy, 28 + dx, 188 + dy, 48 + dx, 98 + dy);
            p.CloseFigure();
            return p;
        }

        private static GraphicsPath CreateDS4BodyPath(float dx, float dy)
        {
            var p = new GraphicsPath();
            p.AddArc(54 + dx, 60 + dy, 108, 84, 180, 90);
            p.AddLine(108 + dx, 60 + dy, 412 + dx, 60 + dy);
            p.AddArc(358 + dx, 60 + dy, 108, 84, 270, 90);
            p.AddBezier(466 + dx, 102 + dy, 486 + dx, 195 + dy, 484 + dx, 276 + dy, 444 + dx, 304 + dy);
            p.AddBezier(444 + dx, 304 + dy, 414 + dx, 316 + dy, 386 + dx, 280 + dy, 362 + dx, 246 + dy);
            p.AddLine(362 + dx, 246 + dy, 158 + dx, 246 + dy);
            p.AddBezier(158 + dx, 246 + dy, 134 + dx, 280 + dy, 106 + dx, 316 + dy, 76 + dx, 304 + dy);
            p.AddBezier(76 + dx, 304 + dy, 36 + dx, 276 + dy, 34 + dx, 195 + dy, 54 + dx, 102 + dy);
            p.CloseFigure();
            return p;
        }

        private static GraphicsPath CreateXboxBodyPath(float dx, float dy)
        {
            var p = new GraphicsPath();
            p.AddArc(54 + dx, 58 + dy, 114, 84, 180, 90);
            p.AddBezier(111 + dx, 58 + dy, 200 + dx, 52 + dy, 320 + dx, 52 + dy, 409 + dx, 58 + dy);
            p.AddArc(352 + dx, 58 + dy, 114, 84, 270, 90);
            p.AddBezier(466 + dx, 100 + dy, 484 + dx, 184 + dy, 488 + dx, 266 + dy, 450 + dx, 302 + dy);
            p.AddBezier(450 + dx, 302 + dy, 420 + dx, 318 + dy, 390 + dx, 282 + dy, 368 + dx, 250 + dy);
            p.AddBezier(368 + dx, 250 + dy, 310 + dx, 242 + dy, 210 + dx, 242 + dy, 152 + dx, 250 + dy);
            p.AddBezier(152 + dx, 250 + dy, 130 + dx, 282 + dy, 100 + dx, 318 + dy, 70 + dx, 302 + dy);
            p.AddBezier(70 + dx, 302 + dy, 32 + dx, 266 + dy, 36 + dx, 184 + dy, 54 + dx, 100 + dy);
            p.CloseFigure();
            return p;
        }

        private static void DrawTriggerGauge(Graphics g, float x, float y, float w, float h, string display, float val, bool dig, AdaptiveTriggerMode mode)
        {
            FillRoundedRect(g, Theme.CachedBrush(Color.FromArgb(18, 22, 30)), x, y, w, h, 6);

            const float threshold = 0.25f;
            float fillW = Math.Max(0f, Math.Min(w, w * val));
            if (fillW > 1f)
            {
                Color c1 = val >= threshold ? Color.FromArgb(56, 189, 248) : Color.FromArgb(34, 197, 94);
                Color c2 = val >= threshold ? Color.FromArgb(37, 99, 235) : Color.FromArgb(21, 128, 61);
                using (var fg = new LinearGradientBrush(new RectangleF(x, y, Math.Max(4f, fillW), h),
                    c1, c2, LinearGradientMode.Horizontal))
                {
                    FillRoundedRect(g, fg, x, y, fillW, h, 6);
                }
            }

            float threshX = x + w * threshold;
            bool engaged = val >= threshold || dig;
            g.DrawLine(Theme.CachedPen(Color.FromArgb(engaged ? 210 : 120, engaged ? Theme.Green : Theme.Amber), 1.3f),
                threshX, y + 3f, threshX, y + h - 3f);

            // Adaptive Trigger Stop Marker when active DualSense effect is engaged
            if (mode != AdaptiveTriggerMode.Off)
            {
                float stopFrac = mode == AdaptiveTriggerMode.Weapon ? 0.52f
                    : mode == AdaptiveTriggerMode.Bow ? 0.42f
                    : mode == AdaptiveTriggerMode.Feedback ? 0.35f : 0.48f;
                float stopX = x + w * stopFrac;
                g.DrawLine(Theme.CachedPen(Theme.Purple, 2.0f), stopX, y + 2f, stopX, y + h - 2f);
            }

            DrawRoundedRect(g, Theme.CachedPen(dig ? Theme.AccentBlue : (mode != AdaptiveTriggerMode.Off ? Theme.Purple : (engaged ? Color.FromArgb(170, Theme.AccentBlue) : Theme.Border)), 1.3f),
                x, y, w, h, 6);

            Font f = Theme.CachedLatinFont(8.2f, FontStyle.Bold);
            DrawCrispLabel(g, string.Format("{0} {1:0}%", display, val * 100f), f, Color.FromArgb(241, 245, 249),
                new RectangleF(x, y, w, h), true, 0.5f);
        }

        private static void DrawShoulderBumper(Graphics g, float x, float y, float w, float h, string text, bool pressed, bool isLeft)
        {
            using (var p = new GraphicsPath())
            {
                float curve = 7f;
                p.AddRoundedRectangleCompat(x, y, w, h, curve);
                using (var bg = new LinearGradientBrush(new RectangleF(x, y, w, h),
                    pressed ? Theme.AccentBlue : Color.FromArgb(52, 60, 76),
                    pressed ? Color.FromArgb(37, 99, 235) : Color.FromArgb(34, 40, 52), LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, p);
                }
                g.DrawPath(Theme.CachedPen(pressed ? Color.White : Theme.Border, 1.3f), p);
            }

            Font f = Theme.CachedLatinFont(8.3f, FontStyle.Bold);
            DrawCrispLabel(g, text, f, pressed ? Color.Black : Color.FromArgb(241, 245, 249), new RectangleF(x, y, w, h), !pressed, 0.5f);
        }

        private static void DrawSmallPill(Graphics g, float x, float y, float w, float h, string label, bool pressed, bool lightShell)
        {
            FillRoundedRect(g, Theme.CachedBrush(pressed ? Theme.AccentBlue : (lightShell ? Color.FromArgb(190, 198, 212) : Theme.BgControl)), x, y, w, h, w * 0.45f);
            DrawRoundedRect(g, Theme.CachedPen(pressed ? Color.White : Color.FromArgb(90, 102, 122), 1.1f), x, y, w, h, w * 0.45f);
            Font f = Theme.CachedLatinFont(6.5f, FontStyle.Bold);
            Color capCol = pressed ? Theme.AccentBlue : (lightShell ? Color.FromArgb(38, 46, 64) : Color.FromArgb(172, 184, 210));
            DrawMicroCaption(g, label, f, capCol, x + w * 0.5f, y + h + 2.5f, !lightShell);
        }

        private static void DrawRoundSmallBtn(Graphics g, float cx, float cy, float r, string label, bool pressed)
        {
            g.FillEllipse(Theme.CachedBrush(pressed ? Theme.AccentBlue : Theme.BgControl), cx - r, cy - r, r * 2, r * 2);
            g.DrawEllipse(Theme.CachedPen(pressed ? Color.White : Theme.Border, 1.2f), cx - r, cy - r, r * 2, r * 2);
            Font f = Theme.CachedLatinFont(6.4f, FontStyle.Bold);
            DrawMicroCaption(g, label, f, pressed ? Theme.AccentBlue : Color.FromArgb(172, 184, 210), cx, cy + r + 2.5f, true);
        }

        private static void DrawPlayStationCenter(Graphics g, float cx, float cy, float r, bool pressed)
        {
            g.FillEllipse(Theme.CachedBrush(pressed ? Theme.AccentBlue : Color.FromArgb(38, 44, 58)), cx - r, cy - r, r * 2, r * 2);
            g.DrawEllipse(Theme.CachedPen(pressed ? Color.White : Color.FromArgb(92, 104, 128), 1.4f), cx - r, cy - r, r * 2, r * 2);
            Font f = Theme.CachedLatinFont(7.4f, FontStyle.Bold);
            DrawCrispLabel(g, "PS", f, pressed ? Color.Black : Theme.TextPrimary,
                new RectangleF(cx - r, cy - r, r * 2, r * 2), !pressed, 0.6f);
        }

        private static void DrawMuteBar(Graphics g, float x, float y, float w, float h, bool pressed)
        {
            FillRoundedRect(g, Theme.CachedBrush(pressed ? Theme.Amber : Color.FromArgb(60, 68, 84)), x, y, w, h, 3);
            Font f = Theme.CachedLatinFont(6.3f, FontStyle.Bold);
            DrawMicroCaption(g, "MUTE", f, pressed ? Theme.Amber : Color.FromArgb(164, 176, 204), x + w * 0.5f, y + h + 2.5f, true);
        }

        private static void DrawPlayStationDPad(Graphics g, float cx, float cy, ButtonStates btn, bool lightShell)
        {
            Color padBase = lightShell ? Color.FromArgb(208, 216, 228) : Color.FromArgb(44, 50, 64);
            Color border = lightShell ? Color.FromArgb(145, 158, 178) : Theme.Border;
            Color glyphColor = lightShell ? Color.FromArgb(45, 52, 66) : Theme.TextSecondary;

            DrawDPadSegment(g, cx - 12, cy - 38, 24, 24, btn.DPadUp, "▲", padBase, border, glyphColor);
            DrawDPadSegment(g, cx - 12, cy + 14, 24, 24, btn.DPadDown, "▼", padBase, border, glyphColor);
            DrawDPadSegment(g, cx - 38, cy - 12, 24, 24, btn.DPadLeft, "◀", padBase, border, glyphColor);
            DrawDPadSegment(g, cx + 14, cy - 12, 24, 24, btn.DPadRight, "▶", padBase, border, glyphColor);
        }

        private static void DrawDPadSegment(Graphics g, float x, float y, float w, float h, bool pressed, string glyph, Color baseColor, Color border, Color glyphCol)
        {
            FillRoundedRect(g, Theme.CachedBrush(pressed ? Theme.AccentBlue : baseColor), x, y, w, h, 5);
            DrawRoundedRect(g, Theme.CachedPen(pressed ? Color.White : border, 1.2f), x, y, w, h, 5);

            Color arrowCol = pressed ? Color.Black : glyphCol;
            float cx = x + w * 0.5f;
            float cy = y + h * 0.5f;
            float s = Math.Min(w, h) * 0.21f;
            PointF[] pts;
            if (glyph == "▲")
                pts = new[] { new PointF(cx, cy - s), new PointF(cx + s, cy + s * 0.8f), new PointF(cx - s, cy + s * 0.8f) };
            else if (glyph == "▼")
                pts = new[] { new PointF(cx, cy + s), new PointF(cx + s, cy - s * 0.8f), new PointF(cx - s, cy - s * 0.8f) };
            else if (glyph == "◀")
                pts = new[] { new PointF(cx - s, cy), new PointF(cx + s * 0.8f, cy - s), new PointF(cx + s * 0.8f, cy + s) };
            else
                pts = new[] { new PointF(cx + s, cy), new PointF(cx - s * 0.8f, cy - s), new PointF(cx - s * 0.8f, cy + s) };

            g.FillPolygon(Theme.CachedBrush(arrowCol), pts);
        }

        private static void DrawXboxDPad(Graphics g, float cx, float cy, ButtonStates btn)
        {
            g.FillEllipse(Theme.CachedBrush(Color.FromArgb(22, 25, 32)), cx - 34, cy - 34, 68, 68);
            g.DrawEllipse(Theme.CachedPen(Theme.Border, 1.3f), cx - 34, cy - 34, 68, 68);

            DrawDPadSegment(g, cx - 10, cy - 30, 20, 20, btn.DPadUp, "▲", Theme.BgControl, Theme.Border, Theme.TextSecondary);
            DrawDPadSegment(g, cx - 10, cy + 10, 20, 20, btn.DPadDown, "▼", Theme.BgControl, Theme.Border, Theme.TextSecondary);
            DrawDPadSegment(g, cx - 30, cy - 10, 20, 20, btn.DPadLeft, "◀", Theme.BgControl, Theme.Border, Theme.TextSecondary);
            DrawDPadSegment(g, cx + 10, cy - 10, 20, 20, btn.DPadRight, "▶", Theme.BgControl, Theme.Border, Theme.TextSecondary);
            g.FillEllipse(Theme.CachedBrush(Theme.BgControl), cx - 9, cy - 9, 18, 18);
        }

        private static void DrawPlayStationFace(Graphics g, float cx, float cy, ButtonStates btn, bool crystalLook)
        {
            float d = 30f;
            DrawFaceButton(g, cx, cy - d, 13.5f, "△", btn.Triangle, Theme.Green, crystalLook);
            DrawFaceButton(g, cx + d, cy, 13.5f, "○", btn.Circle, Theme.Red, crystalLook);
            DrawFaceButton(g, cx, cy + d, 13.5f, "✕", btn.Cross, Theme.AccentBlue, crystalLook);
            DrawFaceButton(g, cx - d, cy, 13.5f, "□", btn.Square, Theme.Pink, crystalLook);
        }

        private static void DrawXboxFaceButtons(Graphics g, float cx, float cy, ButtonStates btn)
        {
            float d = 30f;
            DrawFaceButton(g, cx, cy - d, 13.5f, "Y", btn.Triangle, Theme.Amber, false);
            DrawFaceButton(g, cx + d, cy, 13.5f, "B", btn.Circle, Theme.Red, false);
            DrawFaceButton(g, cx, cy + d, 13.5f, "A", btn.Cross, Theme.Green, false);
            DrawFaceButton(g, cx - d, cy, 13.5f, "X", btn.Square, Theme.AccentBlue, false);
        }

        private static void DrawFaceButton(Graphics g, float cx, float cy, float r, string label, bool pressed, Color color, bool crystal)
        {
            float py = pressed ? cy + 1.4f : cy;
            if (!pressed)
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb(85, 0, 0, 0)), cx - r + 0.5f, py - r + 2.2f, r * 2, r * 2);
            if (pressed)
                g.FillEllipse(Theme.CachedBrush(Color.FromArgb(85, color)), cx - r - 4, py - r - 4, (r + 4) * 2, (r + 4) * 2);
            Color fill = pressed ? color : (crystal ? Color.FromArgb(224, 230, 240) : Color.FromArgb(30, 35, 47));
            using (var bg = new LinearGradientBrush(new RectangleF(cx - r, py - r, r * 2, r * 2),
                System.Windows.Forms.ControlPaint.Light(fill, 0.08f),
                System.Windows.Forms.ControlPaint.Dark(fill, 0.08f),
                LinearGradientMode.Vertical))
            {
                g.FillEllipse(bg, cx - r, py - r, r * 2, r * 2);
            }
            g.DrawEllipse(Theme.CachedPen(pressed ? Color.White : (crystal ? Color.FromArgb(140, 152, 172) : color), pressed ? 2f : 1.5f),
                cx - r, py - r, r * 2, r * 2);
            if (!pressed)
            {
                g.DrawArc(Theme.CachedPen(Color.FromArgb(crystal ? 110 : 50, 255, 255, 255), 1.1f),
                    cx - r + 2.5f, py - r + 2.0f, (r - 2.5f) * 2f, (r - 2.5f) * 2f, 210f, 120f);
            }

            Color symColor = pressed ? Color.Black : (crystal ? Color.FromArgb(46, 56, 74) : color);
            if (label == "△" || label == "○" || label == "✕" || label == "□")
            {
                DrawVectorPlayStationSymbol(g, label, cx, py, r * 0.44f, symColor, !pressed && !crystal);
            }
            else
            {
                Font f = Theme.CachedLatinFont(9.2f, FontStyle.Bold);
                DrawCrispLabel(g, label, f, symColor, new RectangleF(cx - r, py - r, r * 2, r * 2), !pressed && !crystal, 0.5f);
            }
        }

        private static void DrawVectorPlayStationSymbol(Graphics g, string sym, float cx, float cy, float sr, Color col, bool darkBackdrop)
        {
            Color shadowCol = darkBackdrop ? Color.FromArgb(130, 0, 0, 0) : Color.FromArgb(120, 255, 255, 255);
            for (int pass = 0; pass < 2; pass++)
            {
                float oy = pass == 0 ? 0.65f : 0f;
                Color pc = pass == 0 ? shadowCol : col;
                using (var p = new Pen(pc, 1.85f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    if (sym == "△")
                    {
                        float h = sr * 0.92f;
                        g.DrawPolygon(p, new[]
                        {
                            new PointF(cx, cy - h + oy),
                            new PointF(cx + sr * 0.96f, cy + h * 0.78f + oy),
                            new PointF(cx - sr * 0.96f, cy + h * 0.78f + oy)
                        });
                    }
                    else if (sym == "○")
                    {
                        g.DrawEllipse(p, cx - sr * 0.88f, cy - sr * 0.88f + oy, sr * 1.76f, sr * 1.76f);
                    }
                    else if (sym == "✕")
                    {
                        float d = sr * 0.74f;
                        g.DrawLine(p, cx - d, cy - d + oy, cx + d, cy + d + oy);
                        g.DrawLine(p, cx + d, cy - d + oy, cx - d, cy + d + oy);
                    }
                    else if (sym == "□")
                    {
                        float d = sr * 0.76f;
                        g.DrawRectangle(p, cx - d, cy - d + oy, d * 2f, d * 2f);
                    }
                }
            }
        }

        private static void DrawAnalogThumbstick(Graphics g, float cx, float cy, float wellR, float x, float y, bool clicked, string label)
        {
            using (var wellBg = new LinearGradientBrush(new RectangleF(cx - wellR, cy - wellR, wellR * 2, wellR * 2),
                Color.FromArgb(10, 13, 19), Color.FromArgb(24, 30, 42), LinearGradientMode.Vertical))
                g.FillEllipse(wellBg, cx - wellR, cy - wellR, wellR * 2, wellR * 2);
            g.DrawEllipse(Theme.CachedPen(clicked ? Theme.Green : Color.FromArgb(78, 90, 114), clicked ? 2.4f : 1.6f),
                cx - wellR, cy - wellR, wellR * 2, wellR * 2);

            float maxTravel = wellR * 0.56f;
            float sx = cx + x * maxTravel;
            float sy = cy + y * maxTravel;
            float capR = wellR * 0.58f;

            g.FillEllipse(Theme.CachedBrush(Color.FromArgb(110, 0, 0, 0)), sx - capR + 1f, sy - capR + 2.5f, capR * 2, capR * 2);

            using (var capBg = new LinearGradientBrush(new RectangleF(sx - capR, sy - capR, capR * 2, capR * 2),
                clicked ? Theme.Green : Color.FromArgb(84, 96, 120),
                clicked ? Color.FromArgb(22, 163, 74) : Color.FromArgb(34, 40, 52), LinearGradientMode.Vertical))
            {
                g.FillEllipse(capBg, sx - capR, sy - capR, capR * 2, capR * 2);
            }
            g.DrawEllipse(Theme.CachedPen(clicked ? Color.White : Theme.AccentBlue, 1.5f), sx - capR, sy - capR, capR * 2, capR * 2);

            float innerR = capR * 0.72f;
            g.DrawEllipse(Theme.CachedPen(Color.FromArgb(80, 255, 255, 255), 0.9f), sx - innerR, sy - innerR, innerR * 2, innerR * 2);

            Font f = Theme.CachedLatinFont(7.4f, FontStyle.Bold);
            DrawCrispLabel(g, label, f, clicked ? Color.Black : Theme.TextPrimary,
                new RectangleF(sx - capR, sy - capR, capR * 2, capR * 2), !clicked, 0.5f);
        }

        private static void DrawTouchDot(Graphics g, RectangleF pad, TouchPointState tp, int maxX, int maxY, Color c)
        {
            if (!tp.Active || maxX <= 0 || maxY <= 0) return;
            float nx = Math.Max(0f, Math.Min(1f, tp.X / (float)maxX));
            float ny = Math.Max(0f, Math.Min(1f, tp.Y / (float)maxY));
            float px = pad.X + nx * pad.Width;
            float py = pad.Y + ny * pad.Height;
            g.FillEllipse(Theme.CachedBrush(c), px - 5, py - 5, 10, 10);
            g.DrawEllipse(Theme.CachedPen(Color.White, 1.2f), px - 7, py - 7, 14, 14);
        }

        private static void FillRoundedRect(Graphics g, Brush b, float x, float y, float w, float h, float r)
        {
            using (var path = new GraphicsPath())
            {
                path.AddRoundedRectangleCompat(x, y, w, h, r);
                g.FillPath(b, path);
            }
        }

        private static void DrawRoundedRect(Graphics g, Pen p, float x, float y, float w, float h, float r)
        {
            using (var path = new GraphicsPath())
            {
                path.AddRoundedRectangleCompat(x, y, w, h, r);
                g.DrawPath(p, path);
            }
        }
    }

    internal static class GraphicsPathExtensions
    {
        public static void AddRoundedRectangleCompat(this GraphicsPath path, float x, float y, float w, float h, float r)
        {
            float d = r * 2f;
            if (d > w) d = w;
            if (d > h) d = h;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
        }
    }
}
