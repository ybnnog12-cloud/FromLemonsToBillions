using System.Collections.Generic;

namespace Lemons.Core.Data
{
    /// <summary>Datos de balance cargados desde Assets/Data/*.json. Ningún número de economía vive en el código.</summary>
    public sealed class EconomyConfig
    {
        public double TaxRate { get; set; }
        /// <summary>Descuento fiscal con la bandera "tax_haven" (§6.4, §9.2).</summary>
        public double TaxHavenDiscount { get; set; } = 0.05;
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
        /// <summary>Parte de lo invertido en un negocio que cuenta como su valor en el patrimonio (§6.1).</summary>
        public double BusinessBookValue { get; set; } = 0.5;
        /// <summary>Multiplicador de clientes por hora del día (24 valores, índice = hora).</summary>
        public List<double> HourCurve { get; set; } = new List<double>();
        public List<LevelMilestone> LevelMilestones { get; set; } = new List<LevelMilestone>();
        public List<ReputationTier> ReputationTiers { get; set; } = new List<ReputationTier>();
        /// <summary>Máximo de horas que cuentan para el progreso offline (§13).</summary>
        public double OfflineCapHours { get; set; } = 8;
        /// <summary>Por debajo de estos segundos fuera no hay informe del contable.</summary>
        public double OfflineMinSeconds { get; set; } = 120;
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
        /// <summary>Descuento en permisos municipales (p. ej. 0,75 para tiburón, §9.1).</summary>
        public double PermitCostMult { get; set; } = 1.0;
        /// <summary>Descuento en parcelas (§9.1).</summary>
        public double PlotCostMult { get; set; } = 1.0;
        /// <summary>Multiplicador de probabilidad de inspecciones.</summary>
        public double InspectionMult { get; set; } = 1.0;
        /// <summary>Multiplicador del intervalo entre sabotajes del rival (> 1 = ataca menos).</summary>
        public double RivalAttackMult { get; set; } = 1.0;
        /// <summary>Subvención municipal diaria como fracción del beneficio del día (§9.1).</summary>
        public double DailyGrantFraction { get; set; }
        /// <summary>False para "Empresario ejemplar": sin atajos turbios ni sobornos.</summary>
        public bool AllowShady { get; set; } = true;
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
        /// <summary>Ingredientes que gasta cada venta ($). El margen real es precio − coste (§6.5 revisado).</summary>
        public double UnitCost { get; set; }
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
        /// <summary>Peso para el sorteo del clima de cada día (0 = solo aparece como consecuencia de otro).</summary>
        public double Weight { get; set; } = 1;
        /// <summary>Clima obligado del día siguiente (la lluvia deja "después de la lluvia").</summary>
        public string Next { get; set; }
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
        /// <summary>Ciudad actual (cities/city_XX.json). Puede faltar en datos de prueba: entonces no hay barrios.</summary>
        public CityDef City { get; set; }
        public List<VehicleDef> Vehicles { get; set; } = new List<VehicleDef>();
        /// <summary>Bazar El Chollo (shop.json, §11.3). Puede faltar en datos de prueba.</summary>
        public ShopData Shop { get; set; }
        /// <summary>Eventos de la ciudad actual (events/*.json, §9.2). Puede faltar en datos de prueba.</summary>
        public EventsData Events { get; set; }
        /// <summary>El rival Max Profitt (rival.json, §10). Puede faltar en datos de prueba.</summary>
        public RivalData Rival { get; set; }

        public VehicleDef Vehicle(string id)
        {
            for (int i = 0; i < Vehicles.Count; i++) if (Vehicles[i].Id == id) return Vehicles[i];
            return null;
        }

        // Búsquedas con bucle simple: se llaman en cada tick y una lambda crearía basura (lento en el Mono de Unity).
        public BusinessDef Business(string id)
        {
            for (int i = 0; i < Businesses.Count; i++) if (Businesses[i].Id == id) return Businesses[i];
            return null;
        }

        public WeatherDef WeatherById(string id)
        {
            for (int i = 0; i < Weather.Count; i++) if (Weather[i].Id == id) return Weather[i];
            return null;
        }
    }

    public sealed class MinigameData
    {
        public LemonadeMinigameConfig Lemonade { get; set; }
        public CustomersConfig Customers { get; set; }
        public TutorialConfig Tutorial { get; set; }
        public TacosConfig Tacos { get; set; }
        public CarWashConfig CarWash { get; set; }
        public LatteConfig Latte { get; set; }
        public GymConfig Gym { get; set; }
        public HotelConfig Hotel { get; set; }
    }

    public sealed class TacosConfig
    {
        public List<string> Ingredients { get; set; } = new List<string>();
        public int OrderMin { get; set; }
        public int OrderMax { get; set; }
        public double PerfectSeconds { get; set; }
        public double GreatSeconds { get; set; }
        public int GreatMaxMistakes { get; set; }
        public double MaxSeconds { get; set; }
        public int ComboMax { get; set; }
        public double ComboTipPerStep { get; set; }
    }

    public sealed class CarWashConfig
    {
        public int GridSize { get; set; }
        public int Blobs { get; set; }
        public double BlobRadius { get; set; }
        public double BrushRadius { get; set; }
        public double DoneThreshold { get; set; }
        public double PerfectSeconds { get; set; }
        public double GreatSeconds { get; set; }
        public double MaxSeconds { get; set; }
    }

    public sealed class LatteConfig
    {
        public double Tolerance { get; set; }
        public double MinPointSpacing { get; set; }
        public double PerfectScore { get; set; }
        public double GreatScore { get; set; }
        public double GoodScore { get; set; }
        public double MaxSeconds { get; set; }
    }

    public sealed class GymConfig
    {
        public int Attempts { get; set; }
        public double SpinsPerSecond { get; set; }
        public double SpeedUpPerAttempt { get; set; }
        public double SegmentWidth { get; set; }
        public int Excuses { get; set; }
        public int ReputationPerPerfect { get; set; }
        public int ReputationFloor { get; set; }
        public double MaxSeconds { get; set; }
    }

    public sealed class HotelConfig
    {
        public double PerfectCornerSeconds { get; set; }
        public double GreatCornerSeconds { get; set; }
        public double ChocolateSwingSpeed { get; set; }
        public double PerfectAccuracy { get; set; }
        public double GreatAccuracy { get; set; }
        public double MaxSeconds { get; set; }
    }

    public sealed class LemonadeMinigameConfig
    {
        public double JuiceFillPerSecond { get; set; }
        public double JuiceMinToContinue { get; set; }
        public double JuiceGreat { get; set; }
        public double JuicePerfect { get; set; }
        public double JuiceSpill { get; set; }
        public double SugarPerNotch { get; set; }
        public double SugarZoneMin { get; set; }
        public double SugarZoneMax { get; set; }
        public double SugarNearMargin { get; set; }
        public double MaxPhaseSpeedMult { get; set; }
        public double MaxSeconds { get; set; }
    }

    public sealed class CustomersConfig
    {
        public int MaxQueue { get; set; }
        public double PatienceSeconds { get; set; }
    }

    public sealed class TutorialConfig
    {
        public double SaveGoal { get; set; }
        public int UpgradesBeforeCousin { get; set; } = 1;
    }
}
