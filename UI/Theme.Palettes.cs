using System.Drawing;

namespace GamepadTesterOffline.UI
{
    public static partial class Theme
    {
        private sealed class ThemePalette
        {
            public bool IsLight;
            public Color BgWindow, BgCard, BgCardAlt, BgControl, Border;
            public Color HudTop, HudBot, TopBarTop, TopBarBot, TabStripTop, TabStripBot, TitleBarTop, TitleBarBot;
            public Color RadarWell, WaveBg;
            public Color TextPrimary, TextSecondary, TextMuted;
            public Color AccentBlue, AccentIndigo;
        }

        // Authentic Windows 11 / WinUI 3 Fluent 2 layered Mica surface tokens
        private static readonly ThemePalette[] _palettes = new ThemePalette[]
        {
            new ThemePalette // 0: WinUI 3 Fluent Dark
            {
                IsLight = false,
                BgWindow = Color.FromArgb(32, 32, 32), BgCard = Color.FromArgb(43, 43, 43),
                BgCardAlt = Color.FromArgb(50, 50, 50), BgControl = Color.FromArgb(58, 58, 58),
                Border = Color.FromArgb(66, 66, 66),
                HudTop = Color.FromArgb(46, 46, 48), HudBot = Color.FromArgb(39, 39, 41),
                TopBarTop = Color.FromArgb(39, 39, 41), TopBarBot = Color.FromArgb(33, 33, 35),
                TabStripTop = Color.FromArgb(30, 30, 32), TabStripBot = Color.FromArgb(36, 36, 38),
                TitleBarTop = Color.FromArgb(32, 32, 34), TitleBarBot = Color.FromArgb(29, 29, 31),
                RadarWell = Color.FromArgb(30, 31, 34), WaveBg = Color.FromArgb(28, 29, 32),
                TextPrimary = Color.FromArgb(255, 255, 255), TextSecondary = Color.FromArgb(196, 198, 204),
                TextMuted = Color.FromArgb(142, 146, 154),
                AccentBlue = Color.FromArgb(96, 205, 255), AccentIndigo = Color.FromArgb(0, 120, 212)
            },
            new ThemePalette // 1: Fluent Emerald
            {
                IsLight = false,
                BgWindow = Color.FromArgb(24, 30, 28), BgCard = Color.FromArgb(33, 42, 39),
                BgCardAlt = Color.FromArgb(39, 50, 46), BgControl = Color.FromArgb(47, 60, 55),
                Border = Color.FromArgb(60, 79, 72),
                HudTop = Color.FromArgb(36, 46, 42), HudBot = Color.FromArgb(30, 38, 35),
                TopBarTop = Color.FromArgb(31, 40, 37), TopBarBot = Color.FromArgb(25, 32, 30),
                TabStripTop = Color.FromArgb(23, 29, 27), TabStripBot = Color.FromArgb(29, 37, 34),
                TitleBarTop = Color.FromArgb(25, 32, 29), TitleBarBot = Color.FromArgb(22, 28, 26),
                RadarWell = Color.FromArgb(22, 29, 27), WaveBg = Color.FromArgb(20, 26, 24),
                TextPrimary = Color.FromArgb(250, 253, 252), TextSecondary = Color.FromArgb(182, 200, 194),
                TextMuted = Color.FromArgb(128, 148, 142),
                AccentBlue = Color.FromArgb(74, 222, 158), AccentIndigo = Color.FromArgb(5, 150, 105)
            },
            new ThemePalette // 2: Fluent Crimson
            {
                IsLight = false,
                BgWindow = Color.FromArgb(32, 25, 28), BgCard = Color.FromArgb(44, 35, 39),
                BgCardAlt = Color.FromArgb(52, 41, 46), BgControl = Color.FromArgb(62, 49, 55),
                Border = Color.FromArgb(84, 66, 74),
                HudTop = Color.FromArgb(48, 38, 42), HudBot = Color.FromArgb(39, 31, 35),
                TopBarTop = Color.FromArgb(40, 32, 36), TopBarBot = Color.FromArgb(33, 26, 29),
                TabStripTop = Color.FromArgb(30, 24, 27), TabStripBot = Color.FromArgb(38, 30, 34),
                TitleBarTop = Color.FromArgb(33, 26, 29), TitleBarBot = Color.FromArgb(29, 23, 26),
                RadarWell = Color.FromArgb(28, 22, 25), WaveBg = Color.FromArgb(25, 20, 23),
                TextPrimary = Color.FromArgb(255, 250, 251), TextSecondary = Color.FromArgb(204, 184, 192),
                TextMuted = Color.FromArgb(148, 128, 136),
                AccentBlue = Color.FromArgb(255, 138, 156), AccentIndigo = Color.FromArgb(215, 38, 76)
            },
            new ThemePalette // 3: Fluent Cobalt (PS5 Studio)
            {
                IsLight = false,
                BgWindow = Color.FromArgb(24, 28, 36), BgCard = Color.FromArgb(34, 40, 52),
                BgCardAlt = Color.FromArgb(41, 48, 62), BgControl = Color.FromArgb(49, 58, 74),
                Border = Color.FromArgb(66, 78, 98),
                HudTop = Color.FromArgb(37, 44, 57), HudBot = Color.FromArgb(31, 37, 48),
                TopBarTop = Color.FromArgb(31, 37, 48), TopBarBot = Color.FromArgb(25, 30, 39),
                TabStripTop = Color.FromArgb(23, 27, 35), TabStripBot = Color.FromArgb(29, 35, 45),
                TitleBarTop = Color.FromArgb(25, 30, 39), TitleBarBot = Color.FromArgb(22, 26, 34),
                RadarWell = Color.FromArgb(22, 26, 34), WaveBg = Color.FromArgb(20, 24, 31),
                TextPrimary = Color.FromArgb(250, 252, 255), TextSecondary = Color.FromArgb(186, 198, 218),
                TextMuted = Color.FromArgb(130, 144, 168),
                AccentBlue = Color.FromArgb(116, 185, 255), AccentIndigo = Color.FromArgb(59, 98, 224)
            },
            new ThemePalette // 4: WinUI 3 Fluent Light (Mica Light)
            {
                IsLight = true,
                BgWindow = Color.FromArgb(243, 243, 243), BgCard = Color.FromArgb(255, 255, 255),
                BgCardAlt = Color.FromArgb(249, 249, 249), BgControl = Color.FromArgb(247, 247, 247),
                Border = Color.FromArgb(224, 224, 224),
                HudTop = Color.FromArgb(255, 255, 255), HudBot = Color.FromArgb(250, 250, 251),
                TopBarTop = Color.FromArgb(248, 248, 248), TopBarBot = Color.FromArgb(241, 241, 243),
                TabStripTop = Color.FromArgb(239, 239, 241), TabStripBot = Color.FromArgb(246, 246, 248),
                TitleBarTop = Color.FromArgb(243, 243, 243), TitleBarBot = Color.FromArgb(239, 239, 239),
                RadarWell = Color.FromArgb(240, 243, 248), WaveBg = Color.FromArgb(242, 244, 247),
                TextPrimary = Color.FromArgb(24, 24, 27), TextSecondary = Color.FromArgb(90, 94, 102),
                TextMuted = Color.FromArgb(128, 132, 140),
                AccentBlue = Color.FromArgb(0, 103, 192), AccentIndigo = Color.FromArgb(0, 95, 184)
            }
        };

        public static void ApplyColorTheme(int index)
        {
            ColorThemeIndex = ((index % 5) + 5) % 5;
            ThemePalette p = _palettes[ColorThemeIndex];
            IsLightTheme = p.IsLight;
            BgWindow = p.BgWindow;
            BgCard = p.BgCard;
            BgCardAlt = p.BgCardAlt;
            BgControl = p.BgControl;
            Border = p.Border;
            HudTop = p.HudTop;
            HudBot = p.HudBot;
            TopBarTop = p.TopBarTop;
            TopBarBot = p.TopBarBot;
            TabStripTop = p.TabStripTop;
            TabStripBot = p.TabStripBot;
            TitleBarTop = p.TitleBarTop;
            TitleBarBot = p.TitleBarBot;
            RadarWell = p.RadarWell;
            WaveBg = p.WaveBg;
            TextPrimary = p.TextPrimary;
            TextSecondary = p.TextSecondary;
            TextMuted = p.TextMuted;
            AccentBlue = p.AccentBlue;
            BorderGlow = p.AccentBlue;
            AccentIndigo = p.AccentIndigo;
        }

        public static void CycleColorTheme()
        {
            ApplyColorTheme((ColorThemeIndex + 1) % 5);
        }

        public static string GetThemeName()
        {
            if (IsPersian)
            {
                switch (ColorThemeIndex)
                {
                    case 1: return "زمردی";
                    case 2: return "یاقوتی";
                    case 3: return "کبالت";
                    case 4: return "روشن";
                    default: return "فلوئنت تیره";
                }
            }
            switch (ColorThemeIndex)
            {
                case 1: return "Emerald";
                case 2: return "Crimson";
                case 3: return "Cobalt";
                case 4: return "Fluent Light";
                default: return "Fluent Dark";
            }
        }
    }
}
