using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GamepadTesterOffline.Backends
{
    public sealed class ControllerCalibrationProfile
    {
        public string Mac { get; set; }
        public int DeadzonePercent { get; set; }
    }

    public sealed class AppSettings
    {
        private const int MaxMacProfiles = 200;

        public bool IsPersian { get; set; }
        public int ColorThemeIndex { get; set; }
        public int DeadzonePercent { get; set; }
        public bool CircularityEnabled { get; set; }
        public int ActiveTab { get; set; }
        public string LastDeviceName { get; set; }
        public List<ControllerCalibrationProfile> MacProfiles { get; set; }

        public AppSettings()
        {
            IsPersian = false;
            ColorThemeIndex = 3;
            DeadzonePercent = 8;
            CircularityEnabled = true;
            ActiveTab = 0;
            LastDeviceName = "";
            MacProfiles = new List<ControllerCalibrationProfile>();
        }

        public static string GetSettingsPath()
        {
            return Core.AppPaths.GetDataFilePath("settings.json");
        }

        public static AppSettings Load()
        {
            try
            {
                string path = GetSettingsPath();
                if (!File.Exists(path))
                    return new AppSettings();

                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrEmpty(json))
                    return new AppSettings();

                var obj = ParseSettingsJson(json);
                if (obj != null)
                {
                    if (obj.DeadzonePercent < 0 || obj.DeadzonePercent > 30) obj.DeadzonePercent = 8;
                    if (obj.ActiveTab < 0 || obj.ActiveTab > 3) obj.ActiveTab = 0;
                    if (obj.MacProfiles == null) obj.MacProfiles = new List<ControllerCalibrationProfile>();
                    return obj;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("AppSettings.Load", ex);
            }
            return new AppSettings();
        }

        public bool GetDeadzoneForMac(string mac, out int deadzone)
        {
            deadzone = DeadzonePercent;
            if (string.IsNullOrEmpty(mac) || MacProfiles == null) return false;
            string norm = mac.Trim().ToUpperInvariant();
            if (norm == "--" || norm == "N/A") return false;
            for (int i = 0; i < MacProfiles.Count; i++)
            {
                var p = MacProfiles[i];
                if (p != null && string.Equals(p.Mac, norm, StringComparison.OrdinalIgnoreCase))
                {
                    deadzone = Math.Max(0, Math.Min(25, p.DeadzonePercent));
                    return true;
                }
            }
            return false;
        }

        public void SetDeadzoneForMac(string mac, int deadzone)
        {
            if (string.IsNullOrEmpty(mac)) return;
            string norm = mac.Trim().ToUpperInvariant();
            if (norm == "--" || norm == "N/A") return;
            if (MacProfiles == null) MacProfiles = new List<ControllerCalibrationProfile>();
            int dz = Math.Max(0, Math.Min(25, deadzone));
            for (int i = 0; i < MacProfiles.Count; i++)
            {
                var p = MacProfiles[i];
                if (p != null && string.Equals(p.Mac, norm, StringComparison.OrdinalIgnoreCase))
                {
                    p.DeadzonePercent = dz;
                    return;
                }
            }
            if (MacProfiles.Count >= MaxMacProfiles)
                MacProfiles.RemoveAt(0);
            MacProfiles.Add(new ControllerCalibrationProfile { Mac = norm, DeadzonePercent = dz });
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsPath();
                string json = SerializeJson();
                Core.AtomicFile.WriteAllText(path, json, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                AppLogger.Error("AppSettings.Save", ex);
            }
        }

        internal string SerializeJson()
        {
            var sb = new StringBuilder(512);
            sb.Append('{');
            sb.Append("\"IsPersian\":").Append(IsPersian ? "true" : "false");
            sb.Append(",\"ColorThemeIndex\":").Append(ColorThemeIndex.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"DeadzonePercent\":").Append(DeadzonePercent.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"CircularityEnabled\":").Append(CircularityEnabled ? "true" : "false");
            sb.Append(",\"ActiveTab\":").Append(ActiveTab.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"LastDeviceName\":");
            AppendJsonString(sb, LastDeviceName ?? "");
            sb.Append(",\"MacProfiles\":[");
            if (MacProfiles != null)
            {
                bool first = true;
                for (int i = 0; i < MacProfiles.Count; i++)
                {
                    var p = MacProfiles[i];
                    if (p == null) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"Mac\":");
                    AppendJsonString(sb, p.Mac ?? "");
                    sb.Append(",\"DeadzonePercent\":").Append(p.DeadzonePercent.ToString(CultureInfo.InvariantCulture)).Append('}');
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static void AppendJsonString(StringBuilder sb, string s)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(s))
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < ' ')
                                sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else
                                sb.Append(c);
                            break;
                    }
                }
            }
            sb.Append('"');
        }

        internal static AppSettings ParseSettingsJson(string json)
        {
            var r = new MiniJsonReader(json);
            var root = r.ReadValue() as Dictionary<string, object>;
            if (root == null) return null;

            var s = new AppSettings();
            s.IsPersian = GetBool(root, "IsPersian", false);
            s.ColorThemeIndex = GetInt(root, "ColorThemeIndex", 3);
            s.DeadzonePercent = GetInt(root, "DeadzonePercent", 8);
            s.CircularityEnabled = GetBool(root, "CircularityEnabled", true);
            s.ActiveTab = GetInt(root, "ActiveTab", 0);
            s.LastDeviceName = GetStr(root, "LastDeviceName", "");

            object profilesObj;
            if (root.TryGetValue("MacProfiles", out profilesObj))
            {
                var arr = profilesObj as List<object>;
                if (arr != null)
                {
                    for (int i = 0; i < arr.Count; i++)
                    {
                        var item = arr[i] as Dictionary<string, object>;
                        if (item == null) continue;
                        string mac = GetStr(item, "Mac", null);
                        if (string.IsNullOrEmpty(mac)) continue;
                        s.SetDeadzoneForMac(mac, GetInt(item, "DeadzonePercent", s.DeadzonePercent));
                    }
                }
            }
            return s;
        }

        private static bool GetBool(Dictionary<string, object> d, string k, bool def)
        {
            object v;
            if (d.TryGetValue(k, out v) && v is bool) return (bool)v;
            return def;
        }

        private static int GetInt(Dictionary<string, object> d, string k, int def)
        {
            object v;
            if (d.TryGetValue(k, out v) && v is double) return (int)(double)v;
            return def;
        }

        private static string GetStr(Dictionary<string, object> d, string k, string def)
        {
            object v;
            if (d.TryGetValue(k, out v) && v is string) return (string)v;
            return def;
        }

        private sealed class MiniJsonReader
        {
            private readonly string _s;
            private int _pos;

            public MiniJsonReader(string s) { _s = s ?? ""; }

            private void SkipWs()
            {
                while (_pos < _s.Length && char.IsWhiteSpace(_s[_pos])) _pos++;
            }

            public object ReadValue()
            {
                SkipWs();
                if (_pos >= _s.Length) return null;
                char c = _s[_pos];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't' || c == 'f') return ReadBool();
                if (c == 'n') return ReadNull();
                return ReadNumber();
            }

            private Dictionary<string, object> ReadObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                _pos++; // '{'
                while (_pos < _s.Length)
                {
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == '}') { _pos++; return dict; }
                    string key = ReadString();
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == ':') _pos++;
                    object val = ReadValue();
                    if (key != null) dict[key] = val;
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == ',') _pos++;
                }
                return dict;
            }

            private List<object> ReadArray()
            {
                var list = new List<object>();
                _pos++; // '['
                while (_pos < _s.Length)
                {
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == ']') { _pos++; return list; }
                    list.Add(ReadValue());
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == ',') _pos++;
                }
                return list;
            }

            private string ReadString()
            {
                if (_pos >= _s.Length || _s[_pos] != '"') return null;
                _pos++;
                var sb = new StringBuilder();
                while (_pos < _s.Length)
                {
                    char c = _s[_pos++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && _pos < _s.Length)
                    {
                        char esc = _s[_pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_pos + 4 <= _s.Length)
                                {
                                    int code;
                                    if (int.TryParse(_s.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                        sb.Append((char)code);
                                    _pos += 4;
                                }
                                break;
                            default: sb.Append(esc); break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            private object ReadBool()
            {
                if (string.Compare(_s, _pos, "true", 0, 4, StringComparison.Ordinal) == 0) { _pos += 4; return true; }
                if (string.Compare(_s, _pos, "false", 0, 5, StringComparison.Ordinal) == 0) { _pos += 5; return false; }
                _pos++;
                return false;
            }

            private object ReadNull()
            {
                if (string.Compare(_s, _pos, "null", 0, 4, StringComparison.Ordinal) == 0) _pos += 4;
                else _pos++;
                return null;
            }

            private object ReadNumber()
            {
                int start = _pos;
                while (_pos < _s.Length)
                {
                    char c = _s[_pos];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                        _pos++;
                    else
                        break;
                }
                double d;
                if (double.TryParse(_s.Substring(start, _pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    return d;
                return 0.0;
            }
        }
    }
}
