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
    }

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
        public long LifetimeSales { get; set; }
        /// <summary>Fracción de venta automática acumulada (las ventas/s no son enteras).</summary>
        public double SalesProgress { get; set; }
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
        public double SalaryPerDay { get; set; }
    }
}
