using System.Globalization;
using AshenOath.Data;
using AshenOath.Localization;
using UnityEngine;

namespace AshenOath.UI.LevelUp
{
    /// <summary>Formats ability statistics for upgrade cards (values are invariant-culture numbers).</summary>
    public static class StatText
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Value(float value, StatFormat format, LocalizationService loc)
        {
            switch (format)
            {
                case StatFormat.Percent:
                    return loc.Format("fmt.percent", (value * 100f).ToString("0.#", Inv));
                case StatFormat.Seconds:
                    return loc.Format("fmt.seconds", value.ToString("0.##", Inv));
                case StatFormat.Units:
                    return loc.Format("fmt.units", value.ToString("0.##", Inv));
                case StatFormat.Count:
                    return Mathf.RoundToInt(value).ToString(Inv);
                case StatFormat.PerSecond:
                    return loc.Format("fmt.per_second", value.ToString("0.##", Inv));
                default:
                    return value.ToString("0.##", Inv);
            }
        }

        /// <summary>"12" for a new statistic, "12 → 15" for a change.</summary>
        public static string Change(in StatChange change, LocalizationService loc)
        {
            string to = Value(change.to, change.format, loc);
            if (change.isNew) return to;
            return loc.Format("fmt.change", Value(change.from, change.format, loc), to);
        }

        /// <summary>Localized statistic name; falls back to a readable form of the key.</summary>
        public static string Label(string key, LocalizationService loc)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (loc.Has(key)) return loc.Get(key);
            int dot = key.LastIndexOf('.');
            string raw = dot >= 0 ? key.Substring(dot + 1) : key;
            raw = raw.Replace('_', ' ');
            return raw.Length > 0 ? char.ToUpperInvariant(raw[0]) + raw.Substring(1) : raw;
        }
    }
}
