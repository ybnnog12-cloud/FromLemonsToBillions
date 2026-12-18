using Lemons.Core.Simulation;

namespace Lemons.Core.Save
{
    /// <summary>Lo que se escribe en disco por ranura (§20.3): versión, cuándo se guardó, tiempo jugado, la partida y su suma de control.</summary>
    public sealed class SaveData
    {
        public int Version { get; set; } = GameInfo.SaveVersion;
        /// <summary>Hora real (UTC, segundos Unix) del guardado: base del progreso offline.</summary>
        public long SavedAtUnix { get; set; }
        /// <summary>Segundos reales jugados en total.</summary>
        public double PlaySeconds { get; set; }
        public GameState State { get; set; }
        /// <summary>FNV-1a de 64 bits del estado en JSON compacto, en hexadecimal.</summary>
        public string Checksum { get; set; }
    }
}
