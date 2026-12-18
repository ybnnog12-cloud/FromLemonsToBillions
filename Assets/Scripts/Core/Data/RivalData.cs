using System.Collections.Generic;

namespace Lemons.Core.Data
{
    /// <summary>Datos de Max Profitt (§10): patrimonio, parcelas y sabotajes.</summary>
    public sealed class RivalData
    {
        public double FirstAppearanceSeconds { get; set; } = 360;
        public double StartNetWorth { get; set; } = 250000;
        public double GrowthPerHour { get; set; } = 1.22;
        public double PlotBuyBaseSeconds { get; set; } = 540;
        public double PlotBuyMinSeconds { get; set; } = 180;
        public double PlotBuyAccelSeconds { get; set; } = 7200;
        /// <summary>Multiplicador de precio al comprar una parcela que ya es del rival (§10.1).</summary>
        public double BuyoutMult { get; set; } = 1.6;
        /// <summary>Parte del valor base de las parcelas que cuenta para el patrimonio.</summary>
        public double PlotBookValue { get; set; } = 0.8;
        public double SabotageMinSeconds { get; set; } = 600;
        public double SabotageMaxSeconds { get; set; } = 1200;
        public int SabotageMinBusinesses { get; set; } = 2;
        public Dictionary<string, double> PlotBaseCostByDistrict { get; set; } = new Dictionary<string, double>();
        public List<EventDef> Sabotages { get; set; } = new List<EventDef>();

        public EventDef FindSabotage(string id)
        {
            for (int i = 0; i < Sabotages.Count; i++) if (Sabotages[i].Id == id) return Sabotages[i];
            return null;
        }
    }
}
