using System;
using System.IO;
using Lemons.Core.Save;

namespace Lemons.Platform
{
    /// <summary>Resumen de una ranura para la pantalla de partidas.</summary>
    public sealed class SlotInfo
    {
        public int Slot { get; set; }
        public bool Exists { get; set; }
        /// <summary>Hay archivo pero ninguna copia se puede leer.</summary>
        public bool Corrupt { get; set; }
        public long SavedAtUnix { get; set; }
        public double Money { get; set; }
        /// <summary>Día de juego (desde 0); -1 si no se sabe.</summary>
        public int Day { get; set; } = -1;
        public double PlaySeconds { get; set; }
    }

    /// <summary>
    /// Guardado en disco (§20.3): 3 ranuras, cada una con el archivo principal y 2 copias rotativas.
    /// Escritura atómica (temporal + renombrado). Un archivo roto se salta y se usa la copia anterior.
    /// </summary>
    public sealed class SaveStore
    {
        public const int SlotCount = 3;
        public string Directory { get; }
        private readonly double secondsPerGameDay;

        /// <param name="secondsPerGameDay">Para calcular el día de cada ranura (0 = no mostrar día).</param>
        public SaveStore(string directory, double secondsPerGameDay = 0)
        {
            Directory = Path.Combine(directory, "saves");
            this.secondsPerGameDay = secondsPerGameDay;
        }

        public string MainPath(int slot) => Path.Combine(Directory, $"slot{slot}.json");
        public string BackupPath(int slot, int n) => Path.Combine(Directory, $"slot{slot}.bak{n}.json");
        private string TempPath(int slot) => Path.Combine(Directory, $"slot{slot}.json.tmp");

        private string[] Candidates(int slot) => new[] { MainPath(slot), BackupPath(slot, 1), BackupPath(slot, 2) };

        private static void Check(int slot)
        {
            if (slot < 0 || slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
        }

        public SlotInfo[] ListSlots()
        {
            var list = new SlotInfo[SlotCount];
            for (int i = 0; i < SlotCount; i++)
            {
                var info = new SlotInfo { Slot = i };
                bool any = false;
                foreach (var p in Candidates(i)) any |= File.Exists(p);
                if (any)
                {
                    info.Exists = true;
                    if (TryLoad(i, out var data, out _))
                    {
                        info.SavedAtUnix = data.SavedAtUnix;
                        info.Money = data.State.Money;
                        info.PlaySeconds = data.PlaySeconds;
                        if (secondsPerGameDay > 0) info.Day = (int)Math.Floor(data.State.Time / secondsPerGameDay);
                    }
                    else info.Corrupt = true;
                }
                list[i] = info;
            }
            return list;
        }

        /// <summary>Lee la ranura: el principal y, si está roto, las copias. Nunca lanza.</summary>
        public bool TryLoad(int slot, out SaveData data, out bool recovered)
        {
            data = null;
            recovered = false;
            if (slot < 0 || slot >= SlotCount) return false;
            var paths = Candidates(slot);
            for (int i = 0; i < paths.Length; i++)
            {
                string json;
                try
                {
                    if (!File.Exists(paths[i])) continue;
                    json = File.ReadAllText(paths[i]);
                }
                catch (Exception) { continue; }
                if (SaveCodec.TryDeserialize(json, out data, out _))
                {
                    recovered = i > 0;
                    return true;
                }
            }
            data = null;
            return false;
        }

        /// <summary>Escribe la ranura de forma atómica y rota las copias (principal → bak1 → bak2). Puede lanzar errores de disco.</summary>
        public void Save(int slot, string json)
        {
            Check(slot);
            System.IO.Directory.CreateDirectory(Directory);
            string tmp = TempPath(slot), main = MainPath(slot), bak1 = BackupPath(slot, 1), bak2 = BackupPath(slot, 2);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var w = new StreamWriter(fs, new System.Text.UTF8Encoding(false)))
            {
                w.Write(json);
                w.Flush();
                fs.Flush(true);
            }
            // Solo se rota si el principal actual se puede leer: un principal roto no debe desplazar a una copia buena.
            if (File.Exists(main) && Readable(main))
            {
                if (File.Exists(bak1)) Replace(bak1, bak2);
                File.Copy(main, bak1, true);
            }
            Replace(tmp, main);
        }

        private static bool Readable(string path)
        {
            try { return SaveCodec.TryDeserialize(File.ReadAllText(path), out _, out _); }
            catch (Exception) { return false; }
        }

        /// <summary>Mueve origen a destino sustituyéndolo de forma atómica si ya existe.</summary>
        private static void Replace(string from, string to)
        {
            if (File.Exists(to)) File.Replace(from, to, null);
            else File.Move(from, to);
        }

        public void Delete(int slot)
        {
            Check(slot);
            foreach (var p in Candidates(slot)) if (File.Exists(p)) File.Delete(p);
            if (File.Exists(TempPath(slot))) File.Delete(TempPath(slot));
        }
    }
}
