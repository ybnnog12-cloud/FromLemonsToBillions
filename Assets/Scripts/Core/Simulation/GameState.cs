using System.Collections.Generic;

namespace Lemons.Core.Simulation
{
    public enum PlotOwner { Free = 0, Player = 1, Rival = 2 }

    public sealed class TimedModifier
    {
        public string SourceId { get; set; }
        /// <summary>Vacío o null = afecta a todos los negocios.</summary>
        public string BusinessId { get; set; }
        public double DemandMult { get; set; } = 1.0;
        public double RemainingSeconds { get; set; }
    }

    public sealed class PendingDilemma
    {
        public string EventId { get; set; }
        public bool IsSabotage { get; set; }
        public double CreatedAt { get; set; }
    }

    public sealed class NewspaperEntry
    {
        public int Day { get; set; }
        public string Key { get; set; }
        public string Arg { get; set; }
    }

    /// <summary>Estado completo y serializable de una partida (§20.3).</summary>
    public sealed class GameState
    {
        public int Version { get; set; } = GameInfo.SaveVersion;
        public ulong Seed { get; set; }
        public double Money { get; set; }
        /// <summary>Segundos de juego transcurridos desde el inicio.</summary>
        public double Time { get; set; }
        public int Reputation { get; set; }
        public string WeatherId { get; set; } = "sunny";
        public double GlobalIncomeMult { get; set; } = 1.0;
        public Dictionary<string, BusinessState> Businesses { get; set; } = new Dictionary<string, BusinessState>();
        /// <summary>Beneficio acumulado en el día en curso (base de impuestos).</summary>
        public double DayProfit { get; set; }
        public int LastTaxedDay { get; set; }
        public double TotalEarned { get; set; }
        public double TaxesPaid { get; set; }
        /// <summary>Paso del tutorial (Lemons.Core.Tutorial.TutorialStep).</summary>
        public int TutorialStep { get; set; }
        /// <summary>Estado del azar con semilla (Lemons.Core.Random.SeededRng).</summary>
        public ulong RngState { get; set; }
        /// <summary>Contador para dar a cada empleado un identificador único.</summary>
        public int NextWorkerId { get; set; } = 1;
        /// <summary>Último día en el que se renovaron candidatos y se aplicaron efectos diarios de la plantilla.</summary>
        public int LastStaffDay { get; set; }
        /// <summary>Barrios con permiso municipal (§5.1). El de inicio viene abierto.</summary>
        public List<string> Districts { get; set; } = new List<string>();
        public List<string> Vehicles { get; set; } = new List<string>();
        /// <summary>Artículos comprados en el Bazar El Chollo (§11.3).</summary>
        public List<string> OwnedItems { get; set; } = new List<string>();
        /// <summary>Último día al que se le sorteó el clima.</summary>
        public int WeatherDay { get; set; }

        // --- M6: Reputación, eventos, periódico, rival y LemonPhone (§9-§10, §14.3) ---
        public Dictionary<string, PlotOwner> Plots { get; set; } = new Dictionary<string, PlotOwner>();
        public List<string> Flags { get; set; } = new List<string>();
        public List<string> ShownEvents { get; set; } = new List<string>();
        public List<TimedModifier> Modifiers { get; set; } = new List<TimedModifier>();
        public List<NewspaperEntry> Headlines { get; set; } = new List<NewspaperEntry>();
        public PendingDilemma Pending { get; set; }
        public bool PhoneUnlocked { get; set; }
        public bool RivalArrived { get; set; }
        public int LastNewspaperDay { get; set; }
        public double NextEventAt { get; set; }
        public double NextSabotageAt { get; set; }
        public double NextRivalPlotAt { get; set; }
        public int RivalBuyouts { get; set; }
    }

    /// <summary>Situación laboral de un negocio (§8.3).</summary>
    public enum StrikeStatus { None = 0, Warning = 1, Striking = 2 }

    public sealed class BusinessState
    {
        public string Id { get; set; }
        public double Price { get; set; } = 1.0;
        /// <summary>Cuota del rival en el barrio del negocio (0-1).</summary>
        public double RivalShare { get; set; }
        public double NeighbourhoodMult { get; set; } = 1.0;
        /// <summary>Segundos restantes de "Toque del Jefe" (§3.1).</summary>
        public double BossTouch { get; set; }
        public List<StationState> Stations { get; set; } = new List<StationState>();
        public double LifetimeRevenue { get; set; }
        /// <summary>Dinero metido en el negocio (apertura, niveles y máquinas): base de su valor en el patrimonio.</summary>
        public double Invested { get; set; }
        public long LifetimeSales { get; set; }
        /// <summary>Fracción de venta automática acumulada (las ventas/s no son enteras).</summary>
        public double SalesProgress { get; set; }

        // --- Plantilla (§8) ---
        public double WageMult { get; set; } = 1.0;
        public bool Overtime { get; set; }
        public bool CulturePerk { get; set; }
        public StrikeStatus Strike { get; set; }
        public double LowMoraleSeconds { get; set; }
        public List<WorkerState> Candidates { get; set; } = new List<WorkerState>();
        public WorkerState Manager { get; set; }

        public IEnumerable<WorkerState> AllWorkers()
        {
            foreach (var s in Stations) foreach (var w in s.Workers) yield return w;
        }

        public int CountWorkers()
        {
            int n = 0;
            foreach (var s in Stations) n += s.Workers.Count;
            return n;
        }
    }

    public sealed class StationState
    {
        public string Id { get; set; }
        public int Level { get; set; } = 1;
        public bool HasMachine { get; set; }
        public List<WorkerState> Workers { get; set; } = new List<WorkerState>();
    }

    public sealed class WorkerState
    {
        public string Id { get; set; }
        public int Speed { get; set; } = 3;
        public double Morale { get; set; } = 70;
        public double SalaryPerDay { get; set; }
        public string Name { get; set; }
        public int Kindness { get; set; } = 3;
        public int Honesty { get; set; } = 3;
        public string TraitId { get; set; }
        public int Look { get; set; }
        public bool IsCousin { get; set; }
    }
}
