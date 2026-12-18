using System;
using System.Globalization;

namespace Lemons.Core.Format
{
    public enum Language { English, Spanish }

    /// <summary>Formato abreviado de números grandes por idioma (§6.1).</summary>
    public static class NumberFormatter
    {
        private static readonly string[] EnSuffixes = { "", "K", "M", "B", "T" };
        private static readonly string[] EsSuffixes = { "", " mil", " M", " mil M", " B" };
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;
        private static readonly NumberFormatInfo Es = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

        public static string Format(double value, Language lang, bool scientific = false)
        {
            if (double.IsNaN(value)) return "—";
            if (double.IsInfinity(value)) return value > 0 ? "∞" : "-∞";
            string sign = value < 0 ? "-" : "";
            double abs = Math.Abs(value);
            var nfi = lang == Language.Spanish ? Es : En.NumberFormat;

            if (abs < 1000) return sign + abs.ToString(abs < 100 && abs != Math.Floor(abs) ? "0.##" : "0", nfi);

            if (scientific)
            {
                int exp = (int)Math.Floor(Math.Log10(abs));
                double mant = Math.Floor(abs / Math.Pow(10, exp) * 100 + 1e-9) / 100;
                return sign + mant.ToString("0.##", nfi) + "e" + exp;
            }

            int tier = (int)Math.Floor(Math.Log10(abs) / 3);
            double scaled = abs / Math.Pow(1000, tier);
            // Trunca a 1 decimal para no mostrar más dinero del que hay.
            scaled = Math.Floor(scaled * 10 + 1e-9) / 10;
            string suffix = tier < EnSuffixes.Length
                ? (lang == Language.Spanish ? EsSuffixes[tier] : EnSuffixes[tier])
                : (lang == Language.Spanish ? " " : "") + LetterSuffix(tier - EnSuffixes.Length);
            return sign + scaled.ToString("0.#", nfi) + suffix;
        }

        /// <summary>Dinero: "$1.5K" en inglés, "1,5 mil $" en español (§6.1). Con céntimos por debajo de 100.</summary>
        public static string Money(double value, Language lang, bool scientific = false)
        {
            double abs = Math.Abs(value);
            string n = abs < 100 && abs != Math.Floor(abs)
                ? abs.ToString("0.00", lang == Language.Spanish ? Es : En.NumberFormat)
                : Format(abs, lang, scientific);
            string sign = value < 0 ? "-" : "";
            return lang == Language.Spanish ? sign + n + " $" : sign + "$" + n;
        }

        /// <summary>Formato con separador de miles completo: 1.000 (ES) / 1,000 (EN).</summary>
        public static string FormatFull(double value, Language lang)
        {
            var nfi = lang == Language.Spanish ? Es : En.NumberFormat;
            return Math.Round(value).ToString("#,0", nfi);
        }

        /// <summary>aa, ab, … az, ba, …</summary>
        public static string LetterSuffix(int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            char first = (char)('a' + index / 26 % 26);
            char second = (char)('a' + index % 26);
            return new string(new[] { first, second });
        }
    }
}
