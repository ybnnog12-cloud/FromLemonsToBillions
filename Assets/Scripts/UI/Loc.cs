using System;
using System.Globalization;
using Lemons.Core.Format;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Lemons.UI
{
    /// <summary>
    /// Textos visibles: siempre desde la tabla "UI" de Unity Localization (regla 8).
    /// Cambiar de idioma pasa por LocalizationSettings.SelectedLocale; aquí solo se lee.
    /// </summary>
    public static class Loc
    {
        public const string Table = "UI";

        /// <summary>Se dispara al cambiar de idioma, para refrescar textos fijos.</summary>
        public static event Action Changed;

        private static bool hooked;

        public static Language Current
        {
            get
            {
                var locale = LocalizationSettings.SelectedLocale;
                return locale != null && locale.Identifier.Code == "es" ? Language.Spanish : Language.English;
            }
        }

        public static void EnsureReady()
        {
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            if (hooked) return;
            hooked = true;
            LocalizationSettings.SelectedLocaleChanged += _ => Changed?.Invoke();
        }

        public static void SetLanguage(Language lang)
        {
            EnsureReady();
            string code = lang == Language.Spanish ? "es" : "en";
            Locale target = LocalizationSettings.AvailableLocales.GetLocale(code);
            if (target != null && LocalizationSettings.SelectedLocale != target) LocalizationSettings.SelectedLocale = target;
        }

        /// <summary>Texto de la clave, con {0}, {1}... rellenados.</summary>
        public static string T(string key, params object[] args)
        {
            string raw = LocalizationSettings.StringDatabase.GetLocalizedString(Table, key);
            if (args == null || args.Length == 0) return raw;
            var culture = Current == Language.Spanish ? CultureInfo.GetCultureInfo("es-ES") : CultureInfo.InvariantCulture;
            return string.Format(culture, raw, args);
        }

        public static string Money(double value) => NumberFormatter.Money(value, Current);

        /// <summary>Número con la coma o el punto decimal del idioma actual.</summary>
        public static string Num(double value, string format) =>
            value.ToString(format, Current == Language.Spanish ? CultureInfo.GetCultureInfo("es-ES") : CultureInfo.InvariantCulture);
    }
}
