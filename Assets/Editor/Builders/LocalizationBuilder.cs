using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Lemons.Editor.Builders
{
    /// <summary>
    /// Genera los ajustes de Unity Localization, los idiomas EN/ES y la tabla "UI" a partir de
    /// Assets/Localization/Source/strings.json (regla 8: ningún texto visible en el código).
    /// </summary>
    public static class LocalizationBuilder
    {
        public const string Root = "Assets/Localization";
        public const string SourcePath = Root + "/Source/strings.json";
        public const string TableName = "UI";
        private static readonly string[] Codes = { "en", "es" };

        [Serializable] private class Entry { public string key, en, es; }
        [Serializable] private class Source { public List<Entry> entries; }

        [MenuItem("Lemons/Build/Textos (EN y ES)")]
        public static void Build()
        {
            var settings = EnsureSettings();
            var locales = Codes.Select(EnsureLocale).ToList();
            ConfigureStartup(settings, locales.First(l => l.Identifier.Code == "en"));

            var collection = LocalizationEditorSettings.GetStringTableCollection(TableName)
                             ?? LocalizationEditorSettings.CreateStringTableCollection(TableName, Root + "/Tables");
            foreach (var locale in locales)
                if (collection.GetTable(locale.Identifier) == null) collection.AddNewTable(locale.Identifier);

            var src = JsonUtility.FromJson<Source>(File.ReadAllText(SourcePath));
            var wanted = new HashSet<string>(src.entries.Select(e => e.key));
            // Quita claves que ya no están en la fuente, para que la tabla sea idéntica a ella.
            foreach (var old in collection.SharedData.Entries.Select(e => e.Key).ToList())
                if (!wanted.Contains(old)) collection.RemoveEntry(old);

            foreach (var e in src.entries)
            {
                foreach (var code in Codes)
                {
                    var table = (StringTable)collection.GetTable(code);
                    string value = code == "es" ? e.es : e.en;
                    if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException($"Falta el texto '{code}' de '{e.key}'");
                    table.AddEntry(e.key, value);
                    EditorUtility.SetDirty(table);
                }
            }
            EditorUtility.SetDirty(collection);
            EditorUtility.SetDirty(collection.SharedData);
            LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(null, collection);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Lemons] Textos generados: {src.entries.Count} claves en {string.Join(", ", Codes)}");
        }

        private static LocalizationSettings EnsureSettings()
        {
            Directory.CreateDirectory(Root);
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings == null)
            {
                var guid = AssetDatabase.FindAssets("t:LocalizationSettings", new[] { Root }).FirstOrDefault();
                settings = guid != null ? AssetDatabase.LoadAssetAtPath<LocalizationSettings>(AssetDatabase.GUIDToAssetPath(guid)) : null;
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                    AssetDatabase.CreateAsset(settings, Root + "/LocalizationSettings.asset");
                }
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            return settings;
        }

        private static Locale EnsureLocale(string code)
        {
            var existing = LocalizationEditorSettings.GetLocale(code);
            if (existing != null) return existing;
            Directory.CreateDirectory(Root + "/Locales");
            var locale = Locale.CreateLocale(code);
            AssetDatabase.CreateAsset(locale, $"{Root}/Locales/{code}.asset");
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }

        /// <summary>Arranque: línea de comandos, luego idioma del sistema, si no inglés. El juego lo sobrescribe con el ajuste guardado.</summary>
        private static void ConfigureStartup(LocalizationSettings settings, Locale fallback)
        {
            var selectors = settings.GetStartupLocaleSelectors();
            selectors.Clear();
            selectors.Add(new CommandLineLocaleSelector());
            selectors.Add(new SystemLocaleSelector());
            selectors.Add(new SpecificLocaleSelector { LocaleId = fallback.Identifier });
            LocalizationSettings.InitializeSynchronously = true;
            EditorUtility.SetDirty(settings);
        }
    }
}
