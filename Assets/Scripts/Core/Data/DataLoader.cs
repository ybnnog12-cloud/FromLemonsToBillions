using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Lemons.Core.Data
{
    /// <summary>Carga y valida los JSON de datos. El texto lo lee la capa de Unity o los tests; aquí solo se parsea.</summary>
    public static class DataLoader
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
        };

        public static GameData Load(string economyJson, string businessesJson, string weatherJson, string minigamesJson = null, string employeesJson = null,
            string cityJson = null, string vehiclesJson = null, string shopJson = null, string eventsJson = null, string rivalJson = null)
        {
            var data = new GameData
            {
                Economy = JsonConvert.DeserializeObject<EconomyConfig>(economyJson, Settings),
                Businesses = JsonConvert.DeserializeObject<List<BusinessDef>>(businessesJson, Settings),
                Weather = JsonConvert.DeserializeObject<List<WeatherDef>>(weatherJson, Settings),
                Minigames = minigamesJson == null ? null : JsonConvert.DeserializeObject<MinigameData>(minigamesJson, Settings),
                Staff = employeesJson == null ? null : JsonConvert.DeserializeObject<StaffData>(employeesJson, Settings),
                City = cityJson == null ? null : JsonConvert.DeserializeObject<CityDef>(cityJson, Settings),
                Vehicles = vehiclesJson == null ? new List<VehicleDef>() : JsonConvert.DeserializeObject<List<VehicleDef>>(vehiclesJson, Settings),
                Shop = shopJson == null ? null : JsonConvert.DeserializeObject<ShopData>(shopJson, Settings),
                Events = eventsJson == null ? null : JsonConvert.DeserializeObject<EventsData>(eventsJson, Settings),
                Rival = rivalJson == null ? null : JsonConvert.DeserializeObject<RivalData>(rivalJson, Settings),
            };
            var errors = DataValidator.Validate(data);
            if (errors.Count > 0) throw new InvalidOperationException("Datos inválidos:\n" + string.Join("\n", errors));
            return data;
        }
    }

    public static class DataValidator
    {
        public static List<string> Validate(GameData d)
        {
            var e = new List<string>();
            if (d.Economy == null) { e.Add("Falta economy"); return e; }
            var ec = d.Economy;
            if (ec.TaxRate < 0 || ec.TaxRate >= 1) e.Add("economy.TaxRate fuera de [0,1)");
            if (ec.TaxHavenDiscount < 0 || ec.TaxHavenDiscount > ec.TaxRate) e.Add("economy.TaxHavenDiscount inválido");
            if (ec.SecondsPerGameDay <= 0) e.Add("economy.SecondsPerGameDay debe ser > 0");
            if (ec.OfflineCapHours <= 0) e.Add("economy.OfflineCapHours debe ser > 0");
            if (ec.OfflineMinSeconds < 0) e.Add("economy.OfflineMinSeconds no puede ser negativo");
            if (ec.PriceMin <= 0 || ec.PriceMax <= ec.PriceMin) e.Add("economy.PriceMin/PriceMax inválidos");
            if (ec.HourCurve == null || ec.HourCurve.Count != 24) e.Add("economy.HourCurve debe tener 24 valores");
            else for (int h = 0; h < 24; h++) if (ec.HourCurve[h] < 0) e.Add($"economy.HourCurve[{h}] negativo");
            if (ec.MaxRivalShare < 0 || ec.MaxRivalShare > 1) e.Add("economy.MaxRivalShare fuera de [0,1]");
            int prev = 0;
            foreach (var m in ec.LevelMilestones)
            {
                if (m.Level <= prev) e.Add($"Hitos de nivel no crecientes en {m.Level}");
                if (m.Kind != "speed" && m.Kind != "ticket") e.Add($"Hito {m.Level}: Kind '{m.Kind}' desconocido");
                if (m.Multiplier <= 1) e.Add($"Hito {m.Level}: Multiplier debe ser > 1");
                prev = m.Level;
            }
            if (ec.ManualQualityTips == null || ec.ManualQualityTips.Count != 4) e.Add("economy.ManualQualityTips debe tener 4 valores");
            if (ec.BossTouchMaxSeconds < ec.BossTouchSecondsPerUse) e.Add("economy.BossTouchMaxSeconds < BossTouchSecondsPerUse");
            if (ec.ReputationTiers.Count == 0) e.Add("Faltan tramos de reputación");
            foreach (var t in ec.ReputationTiers)
            {
                if (t.PermitCostMult <= 0 || t.PlotCostMult <= 0) e.Add($"Tramo {t.Id}: multiplicador de coste <= 0");
                if (t.InspectionMult < 0 || t.RivalAttackMult <= 0) e.Add($"Tramo {t.Id}: InspectionMult o RivalAttackMult inválido");
                if (t.DailyGrantFraction < 0 || t.DailyGrantFraction > 0.5) e.Add($"Tramo {t.Id}: DailyGrantFraction fuera de [0,0.5]");
            }

            if (d.Businesses == null || d.Businesses.Count == 0) { e.Add("No hay negocios"); return e; }
            var ids = new HashSet<string>();
            foreach (var b in d.Businesses)
            {
                string p = "negocio " + (b.Id ?? "?");
                if (string.IsNullOrEmpty(b.Id)) e.Add("Negocio sin Id");
                else if (!ids.Add(b.Id)) e.Add($"Id de negocio duplicado: {b.Id}");
                if (b.TicketBase <= 0) e.Add(p + ": TicketBase <= 0");
                if (b.UnitCost < 0) e.Add(p + ": UnitCost < 0");
                if (b.UnitCost >= b.TicketBase * ec.PriceMin) e.Add(p + ": UnitCost deja margen negativo al precio mínimo");
                if (b.CostRate < 1.0 || b.CostRate > 1.5) e.Add(p + ": CostRate fuera de");
                if (b.Elasticity <= 0) e.Add(p + ": Elasticity <= 0");
                if (b.BaseCustomersPerSecond <= 0) e.Add(p + ": BaseCustomersPerSecond <= 0");
                if (b.UnlockCost < 0) e.Add(p + ": UnlockCost negativo");
                if (b.OpenHour < 0 || b.CloseHour > 24 || b.CloseHour <= b.OpenHour) e.Add(p + ": horario inválido");
                if (b.Stations.Count < 1 || b.Stations.Count > 4) e.Add(p + ": debe tener 1-4 estaciones");
                foreach (var s in b.Stations)
                {
                    if (s.BaseTime <= 0) e.Add($"{p}.{s.Id}: BaseTime <= 0");
                    if (s.LevelCostBase <= 0) e.Add($"{p}.{s.Id}: LevelCostBase <= 0");
                    if (s.MachineMult < 1) e.Add($"{p}.{s.Id}: MachineMult < 1");
                    if (s.WorkerSalaryPerDay < 0) e.Add($"{p}.{s.Id}: sueldo negativo");
                }
            }
            double weights = 0;
            foreach (var w in d.Weather)
            {
                foreach (var kv in w.DemandByBusiness)
                    if (d.Business(kv.Key) == null) e.Add($"Clima {w.Id}: negocio desconocido {kv.Key}");
                if (w.Weight < 0) e.Add($"Clima {w.Id}: Weight negativo");
                if (w.Next != null && d.WeatherById(w.Next) == null) e.Add($"Clima {w.Id}: Next desconocido {w.Next}");
                weights += w.Weight;
            }
            if (d.Weather.Count > 0 && weights <= 0) e.Add("Ningún clima tiene peso > 0");
            if (d.City != null) e.AddRange(City.CityModel.Validate(d.City, d.Businesses));
            foreach (var v in d.Vehicles)
            {
                if (v.Speed <= 0 || v.Cost < 0) e.Add($"Vehículo {v.Id}: velocidad o precio inválidos");
                if (d.City != null && d.City.District(v.RequiresDistrict) == null) e.Add($"Vehículo {v.Id}: barrio desconocido {v.RequiresDistrict}");
            }
            if (d.Minigames != null) ValidateMinigames(d.Minigames, e);
            if (d.Shop != null) ValidateShop(d, e);
            if (d.Staff != null) ValidateStaff(d, e);
            if (d.Events != null) ValidateEvents(d, e);
            if (d.Rival != null) ValidateRival(d, e);
            return e;
        }

        private static void ValidateEvents(GameData d, List<string> e)
        {
            var ev = d.Events;
            if (ev.CooldownSeconds < 60) e.Add("events.CooldownSeconds demasiado corto");
            if (ev.FirstEventSeconds < 0) e.Add("events.FirstEventSeconds negativo");
            if (ev.TriggerChancePerMinute <= 0 || ev.TriggerChancePerMinute > 1) e.Add("events.TriggerChancePerMinute fuera de (0,1]");
            if (ev.MaxHeadlines < 5) e.Add("events.MaxHeadlines demasiado bajo");
            if (ev.Events == null || ev.Events.Count == 0) { e.Add("events.Events vacío"); return; }
            ValidateEventList(d, ev.Events, "evento", e);
        }

        private static void ValidateRival(GameData d, List<string> e)
        {
            var r = d.Rival;
            if (r.FirstAppearanceSeconds < 0) e.Add("rival.FirstAppearanceSeconds negativo");
            if (r.StartNetWorth <= 0 || r.GrowthPerHour < 1) e.Add("rival: StartNetWorth o GrowthPerHour inválidos");
            if (r.PlotBuyBaseSeconds <= 0 || r.PlotBuyMinSeconds <= 0 || r.PlotBuyMinSeconds > r.PlotBuyBaseSeconds) e.Add("rival: cadencia de parcelas inválida");
            if (r.BuyoutMult < 1) e.Add("rival.BuyoutMult debe ser >= 1");
            if (r.PlotBookValue < 0 || r.PlotBookValue > 2) e.Add("rival.PlotBookValue fuera de [0,2]");
            if (r.SabotageMinSeconds <= 0 || r.SabotageMaxSeconds < r.SabotageMinSeconds) e.Add("rival: intervalo de sabotajes inválido");
            if (d.City != null)
                foreach (var dist in d.City.DistrictDefs)
                    if (!r.PlotBaseCostByDistrict.TryGetValue(dist.Id, out double cost) || cost <= 0)
                        e.Add($"rival.PlotBaseCostByDistrict: falta o <= 0 para {dist.Id}");
            if (r.Sabotages == null || r.Sabotages.Count == 0) e.Add("rival.Sabotages vacío");
            else ValidateEventList(d, r.Sabotages, "sabotaje", e);
        }

        private static void ValidateEventList(GameData d, List<EventDef> list, string kind, List<string> e)
        {
            var ids = new HashSet<string>();
            foreach (var it in list)
            {
                string p = kind + " " + (it.Id ?? "?");
                if (string.IsNullOrEmpty(it.Id) || !ids.Add(it.Id)) e.Add(p + ": Id vacío o repetido");
                if (it.Weight <= 0) e.Add(p + ": Weight <= 0");
                if (it.MinReputation > it.MaxReputation) e.Add(p + ": MinReputation > MaxReputation");
                if (!string.IsNullOrEmpty(it.RequiresBusiness) && d.Business(it.RequiresBusiness) == null) e.Add(p + ": negocio desconocido " + it.RequiresBusiness);
                if (!string.IsNullOrEmpty(it.RequiresDistrict) && d.City != null && d.City.District(it.RequiresDistrict) == null) e.Add(p + ": barrio desconocido " + it.RequiresDistrict);
                if (it.Options == null || it.Options.Count < 2 || it.Options.Count > 3) { e.Add(p + ": debe tener 2-3 opciones"); continue; }
                bool hasClean = false;
                var oids = new HashSet<string>();
                foreach (var o in it.Options)
                {
                    if (string.IsNullOrEmpty(o.Id) || !oids.Add(o.Id)) e.Add(p + ": opción con Id vacío o repetido");
                    if (!o.Shady) hasClean = true;
                    if (o.DemandMult <= 0) e.Add(p + "." + o.Id + ": DemandMult <= 0");
                    if (!string.IsNullOrEmpty(o.DemandBusiness) && d.Business(o.DemandBusiness) == null) e.Add(p + "." + o.Id + ": negocio desconocido " + o.DemandBusiness);
                    if (o.GambleChance < 0 || o.GambleChance > 1) e.Add(p + "." + o.Id + ": GambleChance fuera de [0,1]");
                    if (!string.IsNullOrEmpty(o.FineExemptTrait) && d.Staff != null && d.Staff.Trait(o.FineExemptTrait) == null) e.Add(p + "." + o.Id + ": rasgo desconocido " + o.FineExemptTrait);
                }
                if (!hasClean) e.Add(p + ": debe tener al menos una opción no turbia (para empresarios ejemplares)");
            }
        }

        private static void ValidateStaff(GameData d, List<string> e)
        {
            var s = d.Staff;
            if (s.Candidates == null || s.Morale == null || s.Strike == null || s.Manager == null || s.Work == null || s.Cousin == null)
            {
                e.Add("employees: faltan secciones (Candidates, Morale, Strike, Manager, Work, Cousin)");
                return;
            }
            if (s.Candidates.PerBusiness < 1) e.Add("employees.Candidates.PerBusiness debe ser >= 1");
            if (s.Candidates.HeadhunterCost < 0) e.Add("employees.Candidates.HeadhunterCost negativo");
            if (s.Candidates.AskJitter < 0 || s.Candidates.AskJitter >= 1) e.Add("employees.Candidates.AskJitter fuera de [0,1)");
            if (s.Morale.ApproachPerDay <= 0) e.Add("employees.Morale.ApproachPerDay debe ser > 0");
            if (!(0 < s.Morale.WageMultMin && s.Morale.WageMultMin <= 1 && 1 <= s.Morale.WageMultMax)) e.Add("employees.Morale: WageMultMin <= 1 <= WageMultMax");
            if (s.Strike.EndMorale <= s.Strike.Threshold) e.Add("employees.Strike.EndMorale debe superar Threshold");
            if (s.Strike.WarningDays <= 0 || s.Strike.StrikeDays <= 0) e.Add("employees.Strike: días deben ser > 0");
            if (s.Strike.PizzaSuccessChance < 0 || s.Strike.PizzaSuccessChance > 1) e.Add("employees.Strike.PizzaSuccessChance fuera de [0,1]");
            if (s.Work.CoverShare < 0 || s.Work.CoverShare > 1) e.Add("employees.Work.CoverShare fuera de [0,1]");
            if (s.Work.OvertimeCapacityMult < 1) e.Add("employees.Work.OvertimeCapacityMult < 1");
            if (s.Names.Count == 0) e.Add("employees.Names vacío");
            var ids = new HashSet<string>();
            foreach (var t in s.Traits)
            {
                if (string.IsNullOrEmpty(t.Id) || !ids.Add(t.Id)) e.Add($"Rasgo con Id vacío o repetido: {t.Id}");
                if (t.SpeedMult <= 0 || t.CustomerMult <= 0 || t.SalaryMult < 0 || t.BusinessSalaryMult <= 0) e.Add($"Rasgo {t.Id}: multiplicadores inválidos");
                if (t.MoraleCap <= 0 || t.MoraleCap > 100) e.Add($"Rasgo {t.Id}: MoraleCap fuera de (0,100]");
                if (t.Weight < 0) e.Add($"Rasgo {t.Id}: Weight negativo");
            }
            if (s.Trait(s.Cousin.Trait) == null) e.Add($"employees.Cousin.Trait desconocido: {s.Cousin.Trait}");
            foreach (var b in d.Businesses)
                if (!s.Manager.CostByBusiness.ContainsKey(b.Id)) e.Add($"employees.Manager.CostByBusiness: falta {b.Id}");
            foreach (var kv in s.Manager.CostByBusiness)
                if (d.Business(kv.Key) == null) e.Add($"employees.Manager.CostByBusiness: negocio desconocido {kv.Key}");
        }

        private static void ValidateShop(GameData d, List<string> e)
        {
            var ids = new HashSet<string>();
            foreach (var it in d.Shop.Items)
            {
                string p = "tienda " + (it.Id ?? "?");
                if (string.IsNullOrEmpty(it.Id) || !ids.Add(it.Id)) e.Add(p + ": Id vacío o repetido");
                if (it.Cost <= 0) e.Add(p + ": Cost <= 0");
                if (!string.IsNullOrEmpty(it.BusinessId) && d.Business(it.BusinessId) == null) e.Add(p + ": negocio desconocido " + it.BusinessId);
                if (it.Kind == ShopKind.Outfit && !string.IsNullOrEmpty(it.BusinessId)) e.Add(p + ": la ropa no va ligada a un negocio");
                if (it.Kind != ShopKind.Outfit && string.IsNullOrEmpty(it.BusinessId)) e.Add(p + ": falta BusinessId");
                if (it.DemandMult < 1 || it.DemandMult > 2 || it.TicketMult < 1 || it.TicketMult > 2) e.Add(p + ": multiplicadores fuera de [1, 2]");
                if (it.TipBonus < 0 || it.TipBonus > 0.5 || it.Ease < 0 || it.Ease > 0.5) e.Add(p + ": TipBonus o Ease fuera de [0, 0.5]");
                if (it.PatienceBonus < 0 || it.BossTouchSeconds < 0) e.Add(p + ": bonificaciones negativas");
            }
        }

        private static void ValidateMinigames(MinigameData m, List<string> e)
        {
            var l = m.Lemonade;
            if (l == null) e.Add("minigames.Lemonade falta");
            else
            {
                if (l.JuiceFillPerSecond <= 0) e.Add("Lemonade.JuiceFillPerSecond <= 0");
                if (!(0 < l.JuiceMinToContinue && l.JuiceMinToContinue < l.JuiceGreat && l.JuiceGreat < l.JuicePerfect && l.JuicePerfect <= l.JuiceSpill))
                    e.Add("Lemonade: debe cumplirse 0 < JuiceMinToContinue < JuiceGreat < JuicePerfect <= JuiceSpill");
                if (l.SugarPerNotch <= 0) e.Add("Lemonade.SugarPerNotch <= 0");
                if (!(0 < l.SugarZoneMin && l.SugarZoneMin < l.SugarZoneMax && l.SugarZoneMax < 1)) e.Add("Lemonade: zona de azúcar inválida");
                if (l.SugarNearMargin < 0) e.Add("Lemonade.SugarNearMargin negativo");
                if (l.MaxPhaseSpeedMult < 1) e.Add("Lemonade.MaxPhaseSpeedMult < 1");
                if (l.MaxSeconds < 5 || l.MaxSeconds > 20) e.Add("Lemonade.MaxSeconds fuera de 5-20 s (§7)");
            }
            if (m.Customers == null || m.Customers.MaxQueue < 1) e.Add("minigames.Customers.MaxQueue debe ser >= 1");
            if (m.Tutorial == null || m.Tutorial.SaveGoal <= 0) e.Add("minigames.Tutorial.SaveGoal debe ser > 0");
        }
    }
}
