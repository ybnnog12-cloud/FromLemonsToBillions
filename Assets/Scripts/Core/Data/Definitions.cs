using System.Collections.Generic;

namespace Lemons.Core.Data
{
    /// <summary>Datos de balance cargados desde Assets/Data/*.json. Ningún número de economía vive en el código.</summary>
    public sealed class EconomyConfig
    {
        public double TaxRate { get; set; }
        public double SecondsPerGameDay { get; set; }
        public double PriceMin { get; set; }
        public double PriceMax { get; set; }
        public double MoraleMultAtZero { get; set; }
        public double MoraleMultAtHundred { get; set; }
        public double MaxRivalShare { get; set; }
        public double BossTouchBonus { get; set; }
        public double BossTouchSecondsPerUse { get; set; }
        public double BossTouchMaxSeconds { get; set; }
        /// <summary>Propina extra de una venta manual según la calidad: [Saltado, Bien, Genial, Perfecto].</summary>
        public List<double> ManualQualityTips { get; set; } = new List<double>();
        public double StartingMoney { get; set; }
        /// <summary>Multiplicador de clientes por hora del día (24 valores, índice = hora).</summary>
        public List<double> HourCurve { get; set; } = new List<double>();
        public List<LevelMilestone> LevelMilestones { get; set; } = new List<LevelMilestone>();
        public List<ReputationTier> ReputationTiers { get; set; } = new List<ReputationTier>();
    }

    public sealed class LevelMilestone
    {
        public int Level { get; set; }
        /// <summary>"speed" o "ticket".</summary>
        public string Kind { get; set; }
        public double Multiplier { get; set; }
    }

    public sealed class ReputationTier
    {
        public string Id { get; set; }
        public int Min { get; set; }
        public int Max { get; set; }
        public double CustomerMult { get; set; }
    }

    public sealed class BusinessDef
    {
        public string Id { get; set; }
        public int Order { get; set; }
        public double UnlockCost { get; set; }
        public double TicketBase { get; set; }
        public double CostRate { get; set; }
        public double Elasticity { get; set; }
        public double BaseCustomersPerSecond { get; set; }
        public double OpenHour { get; set; }
        public double CloseHour { get; set; }
        public List<StationDef> Stations { get; set; } = new List<StationDef>();
        /// <summary>Velocidad (ventas/s) de la persona trabajando a mano en una estación.</summary>
        public double ManualSpeed { get; set; }
    }

    public sealed class StationDef
    {
        public string Id { get; set; }
        public double BaseTime { get; set; }
        public double LevelCostBase { get; set; }
        /// <summary>Multiplicador de velocidad que aporta cada nivel por encima de 1 (lineal).</summary>
        public double SpeedPerLevel { get; set; }
        public double WorkerSalaryPerDay { get; set; }
        public double MachineCost { get; set; }
        public double MachineMult { get; set; }
        public double MachineUpkeepPerDay { get; set; }
    }

    public sealed class WeatherDef
    {
        public string Id { get; set; }
        public Dictionary<string, double> DemandByBusiness { get; set; } = new Dictionary<string, double>();
    }

    public sealed class GameData
    {
        public EconomyConfig Economy { get; set; }
        public List<BusinessDef> Businesses { get; set; } = new List<BusinessDef>();
        public List<WeatherDef> Weather { get; set; } = new List<WeatherDef>();
        /// <summary>Ajustes de minijuegos, clientes y tutorial (minigames.json). Puede faltar en datos de prueba.</summary>
        public MinigameData Minigames { get; set; }
        /// <summary>Empleados, moral, huelga y gerentes (employees.json). Puede faltar en datos de prueba.</summary>
        public StaffData Staff { get; set; }

        public BusinessDef Business(string id) => Businesses.Find(b => b.Id == id);
        public WeatherDef WeatherById(string id) => Weather.Find(w => w.Id == id);
    }

    public sealed class MinigameData
    {
        public LemonadeMinigameConfig Lemonade { get; set; }
        public CustomersConfig Customers { get; set; }
        public TutorialConfig Tutorial { get; set; }
    }

    /// <summary>Minijuego de limonada (§7.1). Las cantidades son fracciones de vaso/azúcar (0-1).</summary>
    public sealed class LemonadeMinigameConfig
    {
        public double JuiceFillPerSecond { get; set; }
        /// <summary>Jugo mínimo para pasar a endulzar al soltar.</summary>
        public double JuiceMinToContinue { get; set; }
        public double JuiceGreat { get; set; }
        public double JuicePerfect { get; set; }
        /// <summary>Por encima de esto el vaso rebosa (derrame).</summary>
        public double JuiceSpill { get; set; }
        public double SugarPerNotch { get; set; }
        public double SugarZoneMin { get; set; }
        public double SugarZoneMax { get; set; }
        /// <summary>Margen fuera de la zona verde que aún cuenta como "Genial".</summary>
        public double SugarNearMargin { get; set; }
        /// <summary>Tope del acelerón que dan los niveles de estación a cada fase.</summary>
        public double MaxPhaseSpeedMult { get; set; }
        /// <summary>Si se agota, se sirve lo que haya.</summary>
        public double MaxSeconds { get; set; }
    }

    public sealed class CustomersConfig
    {
        public int MaxQueue { get; set; }
    }

    public sealed class TutorialConfig
    {
        /// <summary>Meta de ahorro que aparece al terminar el tutorial (§15).</summary>
        public double SaveGoal { get; set; }
    }
}
