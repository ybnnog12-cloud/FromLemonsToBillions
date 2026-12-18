using System;
using System.Collections.Generic;

namespace Lemons.Core.Events
{
    /// <summary>Bus de eventos tipado (§20.3). Sin estado global: cada partida tiene el suyo en su GameContext.</summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, List<Delegate>> handlers = new Dictionary<Type, List<Delegate>>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (!handlers.TryGetValue(typeof(T), out var list)) handlers[typeof(T)] = list = new List<Delegate>();
            list.Add(handler);
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handlers.TryGetValue(typeof(T), out var list)) list.Remove(handler);
        }

        public void Publish<T>(T evt)
        {
            if (!handlers.TryGetValue(typeof(T), out var list)) return;
            // Copia: un suscriptor puede darse de baja mientras se reparte el evento.
            foreach (var h in list.ToArray()) ((Action<T>)h)(evt);
        }
    }

    /// <summary>Una venta: manual (minijuego) o automática (empleados).</summary>
    public readonly struct SaleEvent
    {
        public readonly string BusinessId;
        public readonly double Amount;
        public readonly bool Manual;
        public readonly Simulation.ManualQuality Quality;

        public SaleEvent(string businessId, double amount, bool manual, Simulation.ManualQuality quality)
        {
            BusinessId = businessId; Amount = amount; Manual = manual; Quality = quality;
        }
    }

    public readonly struct LevelBoughtEvent
    {
        public readonly string BusinessId;
        public readonly int Station;
        public readonly int NewLevel;
        public readonly double Cost;

        public LevelBoughtEvent(string businessId, int station, int newLevel, double cost)
        {
            BusinessId = businessId; Station = station; NewLevel = newLevel; Cost = cost;
        }
    }

    public readonly struct TutorialStepEvent
    {
        public readonly Tutorial.TutorialStep Step;
        public TutorialStepEvent(Tutorial.TutorialStep step) => Step = step;
    }

    public readonly struct WorkerHiredEvent
    {
        public readonly string BusinessId;
        public readonly string WorkerId;
        public readonly int Station;
        public readonly bool ByManager;

        public WorkerHiredEvent(string businessId, string workerId, int station, bool byManager)
        {
            BusinessId = businessId; WorkerId = workerId; Station = station; ByManager = byManager;
        }
    }

    public enum StaffEventKind
    {
        StrikeWarning, StrikeStarted, StrikeEnded, PizzaFailed, ReplacedByMachines,
        ManagerRaisedWages, ManagerPromoted, WorkerFired, CandidatesRefreshed, CousinArrived,
    }

    /// <summary>Algo ha pasado con la plantilla de un negocio (para avisos, sonidos y personajes).</summary>
    public readonly struct StaffEvent
    {
        public readonly string BusinessId;
        public readonly StaffEventKind Kind;
        public StaffEvent(string businessId, StaffEventKind kind) { BusinessId = businessId; Kind = kind; }
    }

    public readonly struct DistrictUnlockedEvent
    {
        public readonly string DistrictId;
        public readonly bool Bribed;
        public DistrictUnlockedEvent(string districtId, bool bribed) { DistrictId = districtId; Bribed = bribed; }
    }

    public readonly struct BusinessUnlockedEvent
    {
        public readonly string BusinessId;
        public BusinessUnlockedEvent(string businessId) { BusinessId = businessId; }
    }

    public readonly struct VehicleBoughtEvent
    {
        public readonly string VehicleId;
        public VehicleBoughtEvent(string vehicleId) { VehicleId = vehicleId; }
    }

    public readonly struct ShopItemBoughtEvent
    {
        public readonly string ItemId;
        public ShopItemBoughtEvent(string itemId) { ItemId = itemId; }
    }

    public readonly struct WeatherChangedEvent
    {
        public readonly string WeatherId;
        public WeatherChangedEvent(string weatherId) { WeatherId = weatherId; }
    }

    /// <summary>Se aplicó el progreso offline (§13); la UI muestra el informe del contable.</summary>
    public readonly struct OfflineAppliedEvent
    {
        public readonly Save.OfflineReport Report;
        public OfflineAppliedEvent(Save.OfflineReport report) { Report = report; }
    }

    public readonly struct DilemmaEvent
    {
        public readonly string EventId;
        public readonly bool IsSabotage;
        public DilemmaEvent(string eventId, bool isSabotage) { EventId = eventId; IsSabotage = isSabotage; }
    }

    public readonly struct DilemmaResolvedEvent
    {
        public readonly string EventId;
        public readonly string OptionId;
        public readonly bool IsSabotage;
        public readonly double MoneyDelta;
        public readonly int ReputationDelta;
        public DilemmaResolvedEvent(string eventId, string optionId, bool isSabotage, double moneyDelta, int reputationDelta)
        {
            EventId = eventId; OptionId = optionId; IsSabotage = isSabotage; MoneyDelta = moneyDelta; ReputationDelta = reputationDelta;
        }
    }

    public readonly struct HeadlineAddedEvent
    {
        public readonly Simulation.NewspaperEntry Entry;
        public HeadlineAddedEvent(Simulation.NewspaperEntry entry) => Entry = entry;
    }

    public readonly struct NewspaperReadyEvent
    {
        public readonly int Day;
        public NewspaperReadyEvent(int day) => Day = day;
    }

    public readonly struct RivalArrivedEvent { }

    public readonly struct PlotChangedEvent
    {
        public readonly string PlotId;
        public readonly string DistrictId;
        public readonly Simulation.PlotOwner Owner;
        public PlotChangedEvent(string plotId, string districtId, Simulation.PlotOwner owner)
        {
            PlotId = plotId; DistrictId = districtId; Owner = owner;
        }
    }

    public readonly struct PhoneUnlockedEvent { }

    public readonly struct DailyGrantEvent
    {
        public readonly double Amount;
        public readonly int Day;
        public DailyGrantEvent(double amount, int day) { Amount = amount; Day = day; }
    }
}
