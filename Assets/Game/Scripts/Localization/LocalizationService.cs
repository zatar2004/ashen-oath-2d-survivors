using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Localization
{
    /// <summary>
    /// String tables per locale (JSON files: {"locale": "ar", "name": "العربية", "rtl": true,
    /// "strings": {"key": "value"}}). Strings are stored in logical order; shaping and bidirectional
    /// layout are done by the UI Toolkit advanced text generator, never by reversing strings.
    /// Changing the locale raises Changed so open screens can refresh.
    /// </summary>
    public sealed class LocalizationService
    {
        public sealed class LocaleInfo
        {
            public string Code;
            public string DisplayName;
            public bool RightToLeft;
            public Dictionary<string, string> Strings;
        }

        readonly Dictionary<string, LocaleInfo> _locales = new Dictionary<string, LocaleInfo>();
        readonly List<LocaleInfo> _ordered = new List<LocaleInfo>();
        readonly HashSet<string> _reportedMissing = new HashSet<string>();
        LocaleInfo _current;
        LocaleInfo _fallback;

        public event Action Changed;
        public string Locale => _current?.Code ?? "en";
        public bool IsRightToLeft => _current != null && _current.RightToLeft;
        public IReadOnlyList<LocaleInfo> Locales => _ordered;
        public int MissingKeyCount => _reportedMissing.Count;

        public void Initialize(LocalizationCatalog catalog, string preferred)
        {
            _locales.Clear();
            _ordered.Clear();
            if (catalog?.tables != null)
            {
                foreach (var asset in catalog.tables)
                {
                    if (asset == null) continue;
                    var info = Parse(asset.text, asset.name);
                    if (info == null) continue;
                    if (_locales.TryGetValue(info.Code, out var existing))
                    {
                        // Several files may share a locale (en.json, en.loot.json, ...): merge them.
                        foreach (var kv in info.Strings) existing.Strings[kv.Key] = kv.Value;
                        if (string.IsNullOrEmpty(existing.DisplayName) || existing.DisplayName == existing.Code) existing.DisplayName = info.DisplayName;
                        existing.RightToLeft |= info.RightToLeft;
                        continue;
                    }
                    _locales[info.Code] = info;
                    _ordered.Add(info);
                }
            }
            string fallbackCode = catalog != null && !string.IsNullOrEmpty(catalog.fallbackLocale) ? catalog.fallbackLocale : "en";
            _locales.TryGetValue(fallbackCode, out _fallback);
            string code = !string.IsNullOrEmpty(preferred) && _locales.ContainsKey(preferred) ? preferred : DetectSystemLocale();
            if (!_locales.ContainsKey(code)) code = fallbackCode;
            _locales.TryGetValue(code, out _current);
            _current ??= _fallback;
        }

        public void SetLocale(string code)
        {
            if (!_locales.TryGetValue(code, out var info) || info == _current) return;
            _current = info;
            Changed?.Invoke();
        }

        public bool Has(string key) => key != null && ((_current?.Strings.ContainsKey(key) ?? false) || (_fallback?.Strings.ContainsKey(key) ?? false));

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (_current != null && _current.Strings.TryGetValue(key, out var v)) return v;
            if (_fallback != null && _fallback.Strings.TryGetValue(key, out v))
            {
                ReportMissing(key, _current?.Code);
                return v;
            }
            ReportMissing(key, "all");
            return "#" + key;
        }

        public string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            try { return string.Format(CultureInfo.InvariantCulture, pattern, args); }
            catch (FormatException) { return pattern; }
        }

        void ReportMissing(string key, string locale)
        {
            if (_reportedMissing.Add(key + "@" + locale))
                Debug.LogWarning($"[Localization] Missing key '{key}' for locale '{locale}'.");
        }

        public static string DetectSystemLocale()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Arabic: return "ar";
                case SystemLanguage.ChineseTraditional: return "zh-Hant";
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified: return "zh-Hans";
                default: return "en";
            }
        }

        // ------------------------------------------------------------------------------------
        // Minimal JSON reader for the table format (objects, strings, booleans, numbers).

        public static LocaleInfo Parse(string json, string assetName)
        {
            try
            {
                int i = 0;
                var root = ReadValue(json, ref i) as Dictionary<string, object>;
                if (root == null) throw new FormatException("root is not an object");
                var info = new LocaleInfo
                {
                    Code = root.TryGetValue("locale", out var c) ? c as string : assetName,
                    DisplayName = root.TryGetValue("name", out var n) ? n as string : assetName,
                    RightToLeft = root.TryGetValue("rtl", out var r) && r is bool b && b,
                    Strings = new Dictionary<string, string>(),
                };
                if (root.TryGetValue("strings", out var s) && s is Dictionary<string, object> map)
                    foreach (var kv in map) info.Strings[kv.Key] = kv.Value as string ?? string.Empty;
                return info;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Localization] Could not parse table '{assetName}': {e.Message}");
                return null;
            }
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static object ReadValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end");
            char ch = s[i];
            if (ch == '{') return ReadObject(s, ref i);
            if (ch == '"') return ReadString(s, ref i);
            if (ch == '[') return ReadArray(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (start == i) throw new FormatException($"unexpected '{ch}' at {i}");
            return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
        }

        static Dictionary<string, object> ReadObject(string s, ref int i)
        {
            var result = new Dictionary<string, object>();
            i++; // {
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return result; }
            while (true)
            {
                SkipWs(s, ref i);
                string key = ReadString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException($"expected ':' at {i}");
                i++;
                result[key] = ReadValue(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return result; }
                throw new FormatException($"expected ',' or '}}' at {i}");
            }
        }

        static List<object> ReadArray(string s, ref int i)
        {
            var result = new List<object>();
            i++; // [
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return result; }
            while (true)
            {
                result.Add(ReadValue(s, ref i));
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return result; }
                throw new FormatException($"expected ',' or ']' at {i}");
            }
        }

        static string ReadString(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException($"expected string at {i}");
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char ch = s[i++];
                if (ch == '"') return sb.ToString();
                if (ch != '\\') { sb.Append(ch); continue; }
                char esc = s[i++];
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
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: throw new FormatException($"bad escape at {i}");
                }
            }
            throw new FormatException("unterminated string");
        }
    }
}
