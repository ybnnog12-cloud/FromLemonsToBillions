using System.Collections.Generic;

namespace Lemons.Core.Simulation
{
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
    }

    /// <summary>Situación laboral de un negocio (§8.3).</summary>
    public enum StrikeStatus { None = 0, Warning = 1, Striking = 2 }

    public sealed class BusinessState
    {
        public string Id { get; set; }
        public double Price { get; set; } = 1.0;
        /// <summary>Cuota del rival en el barrio del negocio (0-1). Se rellena en M6.</summary>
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
        /// <summary>Sueldos respecto al mercado (1 = sueldo de mercado).</summary>
        public double WageMult { get; set; } = 1.0;
        public bool Overtime { get; set; }
        /// <summary>"Cultura de empresa": mesa de pimpón y fruta los lunes.</summary>
        public bool CulturePerk { get; set; }
        public StrikeStatus Strike { get; set; }
        /// <summary>Segundos seguidos con la moral media por debajo del umbral de huelga.</summary>
        public double LowMoraleSeconds { get; set; }
        public List<WorkerState> Candidates { get; set; } = new List<WorkerState>();
        /// <summary>Gerente del negocio (§3.1 paso 4); null si no hay.</summary>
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
        /// <summary>1-5.</summary>
        public int Speed { get; set; } = 3;
        /// <summary>0-100.</summary>
        public double Morale { get; set; } = 70;
        /// <summary>Sueldo pedido al contratar (antes de la política de sueldos y los rasgos).</summary>
        public double SalaryPerDay { get; set; }
        public string Name { get; set; }
        /// <summary>1-5: propinas y satisfacción.</summary>
        public int Kindness { get; set; } = 3;
        /// <summary>1-5: cuanto más baja, más "pérdidas de caja".</summary>
        public int Honesty { get; set; } = 3;
        public string TraitId { get; set; }
        /// <summary>Semilla de su aspecto (cara, pelo, ropa).</summary>
        public int Look { get; set; }
        /// <summary>El primo del tutorial.</summary>
        public bool IsCousin { get; set; }
    }
}
