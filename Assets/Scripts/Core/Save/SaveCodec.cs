using System;
using System.IO;
using Lemons.Core.Simulation;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace Lemons.Core.Save
{
    /// <summary>
    /// Pasa partidas a JSON y de vuelta (§20.3): versionado, migraciones y suma de control para detectar archivos rotos o tocados.
    /// Nunca lanza al leer: devuelve false con el motivo.
    /// </summary>
    public static class SaveCodec
    {
        private static readonly JsonSerializerSettings Indented = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            Converters = { new StringEnumConverter() },
            FloatFormatHandling = FloatFormatHandling.String,
        };

        private static readonly JsonSerializerSettings Compact = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            Converters = { new StringEnumConverter() },
            FloatFormatHandling = FloatFormatHandling.String,
        };

        private static readonly JsonSerializer Reader = JsonSerializer.Create(new JsonSerializerSettings
        {
            Converters = { new StringEnumConverter() },
            FloatParseHandling = FloatParseHandling.Double,
        });

        public static string Serialize(GameState state, long nowUnix, double playSeconds)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            state.Version = GameInfo.SaveVersion;
            var data = new SaveData
            {
                Version = GameInfo.SaveVersion,
                SavedAtUnix = nowUnix,
                PlaySeconds = playSeconds,
                State = state,
                Checksum = Checksum(state),
            };
            return JsonConvert.SerializeObject(data, Indented);
        }

        /// <summary>Suma de control del estado: FNV-1a de 64 bits del JSON compacto.</summary>
        public static string Checksum(GameState state)
        {
            string json = JsonConvert.SerializeObject(state, Compact);
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < json.Length; i++)
            {
                h ^= json[i];
                h *= 1099511628211UL;
            }
            return h.ToString("x16");
        }

        public static bool TryDeserialize(string json, out SaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(json)) { error = "empty"; return false; }
                JObject root;
                using (var reader = new JsonTextReader(new StringReader(json)) { FloatParseHandling = FloatParseHandling.Double })
                {
                    root = JToken.ReadFrom(reader) as JObject;
                    // Algo detrás del objeto (archivo pegado a otro) también es un archivo roto.
                    if (reader.Read() && reader.TokenType != JsonToken.Comment) { error = "trailing"; return false; }
                }
                if (root == null) { error = "format"; return false; }
                int original = SaveMigrations.DetectVersion(root);
                if (original > GameInfo.SaveVersion) { error = "version"; return false; }
                root = SaveMigrations.Migrate(root);
                if (root == null) { error = "version"; return false; }

                var parsed = root.ToObject<SaveData>(Reader);
                if (parsed?.State == null) { error = "format"; return false; }
                // Los archivos de la versión 1 no tenían suma de control; desde la 2 es obligatoria.
                if (original == GameInfo.SaveVersion && !string.Equals(parsed.Checksum, Checksum(parsed.State), StringComparison.Ordinal))
                {
                    error = "checksum";
                    return false;
                }
                if (original >= 2 && original < GameInfo.SaveVersion && (string.IsNullOrEmpty(parsed.Checksum) || parsed.Checksum.Length != 16))
                {
                    error = "checksum";
                    return false;
                }
                if (!Sane(parsed)) { error = "values"; return false; }
                parsed.Version = GameInfo.SaveVersion;
                parsed.Checksum = Checksum(parsed.State);
                data = parsed;
                return true;
            }
            catch (Exception)
            {
                // Cualquier fallo al leer es un archivo roto: quien llama prueba con la copia anterior.
                error = "format";
                return false;
            }
        }

        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>Valores imposibles (NaN, infinito, tiempo negativo, negocios vacíos): el archivo no vale.</summary>
        private static bool Sane(SaveData d)
        {
            var s = d.State;
            if (!Finite(s.Money) || !Finite(s.Time) || s.Time < 0 || !Finite(s.TotalEarned) || !Finite(d.PlaySeconds) || d.PlaySeconds < 0) return false;
            if (s.Businesses == null || s.Districts == null || s.Vehicles == null || s.OwnedItems == null) return false;
            if (s.Plots == null || s.Flags == null || s.ShownEvents == null || s.Modifiers == null || s.Headlines == null) return false;
            foreach (var kv in s.Businesses)
            {
                var b = kv.Value;
                if (b == null || b.Stations == null || !Finite(b.Price)) return false;
                foreach (var st in b.Stations)
                    if (st == null || st.Level < 1 || st.Workers == null) return false;
            }
            return true;
        }
    }
}
