using System.Collections.Generic;

namespace Lemons.Core.Data
{
    /// <summary>Motor de eventos dirigido por datos (§9.2): condiciones, pesos y opciones.</summary>
    public sealed class EventsData
    {
        public double CooldownSeconds { get; set; } = 240;
        public double FirstEventSeconds { get; set; } = 360;
        public double TriggerChancePerMinute { get; set; } = 0.45;
        public int MaxHeadlines { get; set; } = 50;
        public List<EventDef> Events { get; set; } = new List<EventDef>();

        public EventDef Find(string id)
        {
            for (int i = 0; i < Events.Count; i++) if (Events[i].Id == id) return Events[i];
            return null;
        }
    }

    public sealed class EventDef
    {
        public string Id { get; set; }
        public double Weight { get; set; } = 1.0;
        public bool IsInspection { get; set; }
        public bool Once { get; set; }
        public int MinDay { get; set; }
        public double MinMoney { get; set; }
        public double MinNetWorth { get; set; }
        public int MinReputation { get; set; } = -100;
        public int MaxReputation { get; set; } = 100;
        public string RequiresBusiness { get; set; }
        public string RequiresDistrict { get; set; }
        public bool RequiresStaff { get; set; }
        public List<EventOptionDef> Options { get; set; } = new List<EventOptionDef>();
    }

    public sealed class EventOptionDef
    {
        public string Id { get; set; }
        /// <summary>Atajo turbio: bloqueado si el jugador es "Empresario ejemplar" (§9.1).</summary>
        public bool Shady { get; set; }
        public double MoneyDelta { get; set; }
        /// <summary>Fracción del dinero actual (negativa = coste, positiva = ingreso), acotada por MoneyMin/MoneyMax.</summary>
        public double MoneyFraction { get; set; }
        public double MoneyMin { get; set; }
        public double MoneyMax { get; set; }
        /// <summary>Si un empleado tiene este rasgo (p. ej. sobrino del alcalde), la multa es 0 $.</summary>
        public string FineExemptTrait { get; set; }
        public int ReputationDelta { get; set; }
        public double MoraleDelta { get; set; }
        public double DemandMult { get; set; } = 1.0;
        public double DemandSeconds { get; set; }
        /// <summary>Vacío o null = afecta a todos los negocios.</summary>
        public string DemandBusiness { get; set; }
        public string SetFlag { get; set; }
        public bool FireOneWorker { get; set; }
        /// <summary>Probabilidad de doblar la apuesta (p. ej. LemonCoin). 0 = sin azar.</summary>
        public double GambleChance { get; set; }
        public double GambleStakeFraction { get; set; }
        public double GambleMaxStake { get; set; }
        public string HeadlineKey { get; set; }
        public string FailHeadlineKey { get; set; }
    }
}
