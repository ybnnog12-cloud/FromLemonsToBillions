using System;
using System.IO;
using Lemons.Core.Settings;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Lemons.Platform
{
    /// <summary>
    /// Guarda los ajustes en un JSON propio con escritura atómica (archivo temporal + renombrado, §20.3).
    /// Si el archivo está roto, se vuelve a los valores por defecto sin romper el arranque.
    /// </summary>
    public sealed class SettingsStore
    {
        private static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            Converters = { new StringEnumConverter() },
        };

        public string Path { get; }

        public SettingsStore(string directory)
        {
            Path = System.IO.Path.Combine(directory, "settings.json");
        }

        public GameSettings Load()
        {
            try
            {
                if (!File.Exists(Path)) return new GameSettings();
                var s = JsonConvert.DeserializeObject<GameSettings>(File.ReadAllText(Path), Json);
                return (s ?? new GameSettings()).Sanitize();
            }
            catch (Exception)
            {
                return new GameSettings();
            }
        }

        public void Save(GameSettings settings)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            string tmp = Path + ".tmp";
            File.WriteAllText(tmp, JsonConvert.SerializeObject(settings.Clone().Sanitize(), Json));
            if (File.Exists(Path)) File.Replace(tmp, Path, null);
            else File.Move(tmp, Path);
        }
    }
}
