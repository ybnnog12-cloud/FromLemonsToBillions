using System;
using Lemons.Core.Data;
using Lemons.Core.Simulation;
using Lemons.Core.Staff;

namespace Lemons.Core.Economy
{
    /// <summary>Fórmulas de §6.2. Funciones puras: no cambian el estado.</summary>
    public static class EconomyModel
    {
        public static double MoraleMult(EconomyConfig c, double morale)
        {
            double m = Math.Max(0, Math.Min(100, morale)) / 100.0;
            return c.MoraleMultAtZero + (c.MoraleMultAtHundred - c.MoraleMultAtZero) * m;
        }

        /// <summary>Multiplicador de velocidad por nivel: lineal por nivel × hitos de velocidad alcanzados.</summary>
        public static double LevelSpeedMult(EconomyConfig c, StationDef s, int level)
        {
            double mult = 1.0 + s.SpeedPerLevel * Math.Max(0, level - 1);
            foreach (var m in c.LevelMilestones)
                if (m.Kind == "speed" && level >= m.Level) mult *= m.Multiplier;
            return mult;
        }

        public static double LevelTicketMult(EconomyConfig c, int level)
        {
            double mult = 1.0;
            foreach (var m in c.LevelMilestones)
                if (m.Kind == "ticket" && level >= m.Level) mult *= m.Multiplier;
            return mult;
        }

        /// <summary>Ventas/s que puede producir una estación con sus trabajadores.</summary>
        public static double StationCapacity(EconomyConfig c, StationDef def, StationState st)
        {
            double workforce = 0;
            foreach (var w in st.Workers) workforce += w.Speed * MoraleMult(c, w.Morale);
            if (workforce <= 0) return 0;
            double machine = st.HasMachine ? def.MachineMult : 1.0;
            return LevelSpeedMult(c, def, st.Level) * machine * workforce / def.BaseTime;
        }

        /// <summary>El cuello de botella manda: mínimo de las estaciones en cadena.</summary>
        public static double BusinessCapacity(EconomyConfig c, BusinessDef def, BusinessState st, out int bottleneckIndex)
        {
            double min = double.MaxValue;
            bottleneckIndex = -1;
            for (int i = 0; i < def.Stations.Count; i++)
            {
                double cap = StationCapacity(c, def.Stations[i], st.Stations[i]);
                if (cap < min) { min = cap; bottleneckIndex = i; }
            }
            return min == double.MaxValue ? 0 : min;
        }

        /// <summary>
        /// Capacidad del negocio con todas las reglas de plantilla (§8): rasgos, máquinas que trabajan solas,
        /// estaciones vacías cubiertas por los compañeros, horas extra y huelga.
        /// </summary>
        public static double BusinessCapacity(GameData d, BusinessDef def, BusinessState st, out int bottleneckIndex)
        {
            bottleneckIndex = -1;
            var c = d.Economy;
            var work = d.Staff?.Work;
            if (st.Strike == StrikeStatus.Striking) { bottleneckIndex = 0; return 0; }
            double staffed = 0;
            foreach (var s in st.Stations) staffed += StaffModel.StationWorkforce(d, s);
            double min = double.MaxValue;
            for (int i = 0; i < def.Stations.Count; i++)
            {
                var sdef = def.Stations[i];
                var sst = st.Stations[i];
                double workforce = StaffModel.StationWorkforce(d, sst);
                if (workforce <= 0 && work != null)
                    workforce = sst.HasMachine ? work.MachineSoloWorkforce : work.CoverShare * staffed;
                double machine = sst.HasMachine ? sdef.MachineMult : 1.0;
                double cap = workforce <= 0 ? 0 : LevelSpeedMult(c, sdef, sst.Level) * machine * workforce / sdef.BaseTime;
                if (cap < min) { min = cap; bottleneckIndex = i; }
            }
            if (min == double.MaxValue) return 0;
            if (st.Overtime && work != null) min *= work.OvertimeCapacityMult;
            return min;
        }

        public static ReputationTier ReputationTierOf(EconomyConfig c, int reputation)
        {
            if (c?.ReputationTiers == null) return null;
            for (int i = 0; i < c.ReputationTiers.Count; i++)
            {
                var t = c.ReputationTiers[i];
                if (reputation >= t.Min && reputation <= t.Max) return t;
            }
            return null;
        }

        public static double ReputationMult(EconomyConfig c, int reputation) =>
            ReputationTierOf(c, reputation)?.CustomerMult ?? 1.0;

        public static double EffectiveTaxRate(EconomyConfig c, GameState g)
        {
            double rate = c.TaxRate;
            if (g?.Flags != null && g.Flags.Contains("tax_haven"))
                rate = Math.Max(0, rate - c.TaxHavenDiscount);
            return rate;
        }

        public static double HourOfDay(EconomyConfig c, double time)
        {
            double dayFraction = (time % c.SecondsPerGameDay) / c.SecondsPerGameDay;
            // El día empieza a las 6:00 (amanecer, §5.4).
            return (6.0 + dayFraction * 24.0) % 24.0;
        }

        public static int Day(EconomyConfig c, double time) => (int)Math.Floor(time / c.SecondsPerGameDay);

        public static double ClampPrice(EconomyConfig c, double price) => Math.Max(c.PriceMin, Math.Min(c.PriceMax, price));

        /// <summary>Clientes/s que quieren comprar.</summary>
        public static double Demand(GameData d, BusinessDef def, BusinessState st, GameState g)
        {
            var c = d.Economy;
            double hour = HourOfDay(c, g.Time);
            if (hour < def.OpenHour || hour >= def.CloseHour) return 0;
            double hourMult = c.HourCurve[(int)Math.Floor(hour) % 24];
            double weather = 1.0;
            var w = d.WeatherById(g.WeatherId);
            if (w != null && w.DemandByBusiness.TryGetValue(def.Id, out var wm)) weather = wm;
            double price = ClampPrice(c, st.Price);
            double rival = Math.Min(c.MaxRivalShare, Math.Max(0, st.RivalShare));
            return def.BaseCustomersPerSecond * hourMult * weather * ReputationMult(c, g.Reputation)
                   * st.NeighbourhoodMult * Math.Pow(price, -def.Elasticity) * (1.0 - rival)
                   * StaffModel.CustomerMult(d.Staff, st) * Shop.ShopModel.DemandMult(d, g, def.Id)
                   * EventSystem.DemandMult(g, def.Id);
        }

        /// <summary>Dinero por venta, sin el Toque del Jefe.</summary>
        public static double RevenuePerSale(GameData d, BusinessDef def, BusinessState st, GameState g)
        {
            double ticket = def.TicketBase;
            foreach (var s in st.Stations) ticket *= LevelTicketMult(d.Economy, s.Level);
            return ticket * ClampPrice(d.Economy, st.Price) * g.GlobalIncomeMult * Shop.ShopModel.TicketMult(d, g, def.Id);
        }

        public static double BossTouchMult(EconomyConfig c, BusinessState st) => st.BossTouch > 0 ? 1.0 + c.BossTouchBonus : 1.0;

        public static double SalariesPerSecond(EconomyConfig c, BusinessState st)
        {
            double perDay = 0;
            foreach (var s in st.Stations) foreach (var w in s.Workers) perDay += w.SalaryPerDay;
            return perDay / c.SecondsPerGameDay;
        }

        public static double UpkeepPerSecond(EconomyConfig c, BusinessDef def, BusinessState st)
        {
            double perDay = 0;
            for (int i = 0; i < def.Stations.Count; i++)
                if (st.Stations[i].HasMachine) perDay += def.Stations[i].MachineUpkeepPerDay;
            return perDay / c.SecondsPerGameDay;
        }

        /// <summary>Resumen por segundo de un negocio en el instante actual.</summary>
        public static BusinessFlow Flow(GameData d, BusinessDef def, BusinessState st, GameState g)
        {
            var c = d.Economy;
            double capacity = d.Staff != null ? BusinessCapacity(d, def, st, out int bottleneck) : BusinessCapacity(c, def, st, out bottleneck);
            double demand = Demand(d, def, st, g);
            double sales = Math.Min(demand, capacity);
            double revenue = sales * RevenuePerSale(d, def, st, g) * BossTouchMult(c, st) * StaffModel.CashMult(d.Staff, st);
            double salaries = d.Staff != null ? StaffModel.CostsPerDay(d.Staff, st) / c.SecondsPerGameDay : SalariesPerSecond(c, st);
            double upkeep = UpkeepPerSecond(c, def, st);
            return new BusinessFlow(demand, capacity, sales, revenue, salaries, upkeep, sales * def.UnitCost, bottleneck);
        }
    }

    public readonly struct BusinessFlow
    {
        public readonly double Demand, Capacity, Sales, Revenue, Salaries, Upkeep, Ingredients;
        public readonly int BottleneckStation;
        public double Profit => Revenue - Salaries - Upkeep - Ingredients;
        public bool IsLosingMoney => Profit < 0;

        public BusinessFlow(double demand, double capacity, double sales, double revenue, double salaries, double upkeep, double ingredients, int bottleneck)
        {
            Demand = demand; Capacity = capacity; Sales = sales; Revenue = revenue;
            Salaries = salaries; Upkeep = upkeep; Ingredients = ingredients; BottleneckStation = bottleneck;
        }
    }
}
