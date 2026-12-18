using System;
using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Random;

namespace Lemons.Core.Simulation
{
    public readonly struct EmpireStatus
    {
        public readonly int PlayerPlots;
        public readonly int RivalPlots;
        public readonly int FreePlots;
        public readonly int PlayerDistricts;
        public readonly int RivalDistricts;
        public readonly double RivalNetWorth;
        /// <summary>0 = todo tuyo, 1 = todo de Profitt (0,5 si nadie tiene parcelas aún).</summary>
        public readonly double RivalControlShare;

        public EmpireStatus(int playerPlots, int rivalPlots, int freePlots, int playerDistricts, int rivalDistricts, double rivalNetWorth)
        {
            PlayerPlots = playerPlots; RivalPlots = rivalPlots; FreePlots = freePlots;
            PlayerDistricts = playerDistricts; RivalDistricts = rivalDistricts; RivalNetWorth = rivalNetWorth;
            int owned = playerPlots + rivalPlots;
            RivalControlShare = owned > 0 ? (double)rivalPlots / owned : 0.5;
        }
    }

    /// <summary>Cálculos puros sobre parcelas, cuota y patrimonio de Max Profitt (§10).</summary>
    public static class RivalModel
    {
        public static PlotOwner OwnerOf(GameState s, string plotId) =>
            s?.Plots != null && s.Plots.TryGetValue(plotId, out var o) ? o : PlotOwner.Free;

        public static double BasePlotCost(GameData d, string districtId) =>
            d?.Rival?.PlotBaseCostByDistrict != null && d.Rival.PlotBaseCostByDistrict.TryGetValue(districtId, out double c) ? c : 0;

        public static double PlotPrice(GameData d, GameState s, string plotId, out PlotOwner owner, out string districtId)
        {
            owner = PlotOwner.Free;
            districtId = null;
            if (d?.Rival == null || d.City == null) return 0;
            var plots = CityModel.Plots(d.City);
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].Id != plotId) continue;
                districtId = plots[i].DistrictId;
                owner = OwnerOf(s, plotId);
                double baseCost = BasePlotCost(d, districtId);
                if (owner == PlotOwner.Rival) baseCost *= d.Rival.BuyoutMult;
                double repMult = EconomyModel.ReputationTierOf(d.Economy, s.Reputation)?.PlotCostMult ?? 1.0;
                return baseCost * repMult;
            }
            return 0;
        }

        public static double PlayerPlotsValue(GameData d, GameState s)
        {
            if (d?.Rival == null || d.City == null || s?.Plots == null || s.Plots.Count == 0) return 0;
            double total = 0;
            var plots = CityModel.Plots(d.City);
            for (int i = 0; i < plots.Count; i++)
                if (OwnerOf(s, plots[i].Id) == PlotOwner.Player)
                    total += BasePlotCost(d, plots[i].DistrictId) * d.Rival.PlotBookValue;
            return total;
        }

        public static double RivalNetWorth(GameData d, GameState s)
        {
            if (d?.Rival == null) return 0;
            double hours = Math.Max(0, s.Time / 3600.0);
            double worth = d.Rival.StartNetWorth * Math.Pow(d.Rival.GrowthPerHour, hours);
            if (d.City != null)
            {
                var plots = CityModel.Plots(d.City);
                for (int i = 0; i < plots.Count; i++)
                    if (OwnerOf(s, plots[i].Id) == PlotOwner.Rival)
                        worth += BasePlotCost(d, plots[i].DistrictId);
            }
            return worth;
        }

        public static double DistrictRivalShare(GameData d, GameState s, string districtId)
        {
            if (d?.City == null || d.Rival == null) return 0;
            int total = 0, rival = 0;
            var plots = CityModel.Plots(d.City);
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i].DistrictId != districtId) continue;
                total++;
                if (OwnerOf(s, plots[i].Id) == PlotOwner.Rival) rival++;
            }
            if (total == 0) return 0;
            return Math.Min(d.Economy.MaxRivalShare, d.Economy.MaxRivalShare * rival / total);
        }

        public static void SyncRivalShares(GameData d, GameState s)
        {
            if (d?.City == null || d.Rival == null) return;
            foreach (var kv in s.Businesses)
            {
                var dist = d.City.DistrictOfBusiness(kv.Key);
                if (dist != null)
                    kv.Value.RivalShare = DistrictRivalShare(d, s, dist.Id);
            }
        }

        public static EmpireStatus EmpireSummary(GameData d, GameState s)
        {
            if (d?.City == null || d.Rival == null) return new EmpireStatus(0, 0, 0, 0, 0, 0);
            var plots = CityModel.Plots(d.City);
            int pTotal = 0, rTotal = 0, fTotal = 0;
            var pByDist = new Dictionary<string, int>();
            var rByDist = new Dictionary<string, int>();
            for (int i = 0; i < plots.Count; i++)
            {
                var p = plots[i];
                var o = OwnerOf(s, p.Id);
                if (o == PlotOwner.Player)
                {
                    pTotal++;
                    pByDist[p.DistrictId] = (pByDist.TryGetValue(p.DistrictId, out int c) ? c : 0) + 1;
                }
                else if (o == PlotOwner.Rival)
                {
                    rTotal++;
                    rByDist[p.DistrictId] = (rByDist.TryGetValue(p.DistrictId, out int c) ? c : 0) + 1;
                }
                else fTotal++;
            }
            int pDist = 0, rDist = 0;
            for (int i = 0; i < d.City.DistrictDefs.Count; i++)
            {
                string id = d.City.DistrictDefs[i].Id;
                int pc = pByDist.TryGetValue(id, out int a) ? a : 0;
                int rc = rByDist.TryGetValue(id, out int b) ? b : 0;
                if (pc > rc) pDist++;
                else if (rc > pc) rDist++;
            }
            return new EmpireStatus(pTotal, rTotal, fTotal, pDist, rDist, RivalNetWorth(d, s));
        }
    }

    /// <summary>Comportamiento de Max Profitt en el tiempo: llegada, compra de parcelas y sabotajes (§10).</summary>
    public sealed class RivalSystem
    {
        private readonly GameSimulation sim;
        private GameData Data => sim.Data;
        private GameState State => sim.State;
        private RivalData Cfg => sim.Data.Rival;

        public RivalSystem(GameSimulation sim) => this.sim = sim;

        public void Tick(double dt)
        {
            if (Cfg == null || Data.City == null) return;

            if (!State.RivalArrived)
            {
                if (State.Time < Cfg.FirstAppearanceSeconds) return;
                State.RivalArrived = true;
                State.NextRivalPlotAt = State.Time + Cfg.PlotBuyBaseSeconds;
                State.NextSabotageAt = State.Time + RollSabotageDelay();
                sim.AddHeadline("news.profitt_arrived");
                sim.Events.Publish(new RivalArrivedEvent());
                return;
            }

            if (State.NextRivalPlotAt <= 0)
                State.NextRivalPlotAt = State.Time + CurrentPlotInterval();

            if (State.Time >= State.NextRivalPlotAt)
            {
                TryBuyFreePlotForRival();
                State.NextRivalPlotAt = State.Time + CurrentPlotInterval();
            }

            if (State.NextSabotageAt <= 0)
                State.NextSabotageAt = State.Time + RollSabotageDelay();

            if (State.Time >= State.NextSabotageAt && State.Pending == null && State.Businesses.Count >= Cfg.SabotageMinBusinesses)
            {
                var sab = PickEligibleSabotage();
                if (sab != null)
                    sim.EventsSystem.OpenDilemma(sab.Id, true);
                State.NextSabotageAt = State.Time + RollSabotageDelay();
            }
        }

        public CommandResult BuyPlot(BuyPlotCommand cmd)
        {
            if (Cfg == null || Data.City == null) return CommandResult.InvalidTarget;
            double price = RivalModel.PlotPrice(Data, State, cmd.PlotId, out var owner, out string districtId);
            if (districtId == null) return CommandResult.InvalidTarget;
            if (!sim.DistrictOpen(districtId)) return CommandResult.Locked;
            if (owner == PlotOwner.Player) return CommandResult.AlreadyDone;
            if (State.Money < price) return CommandResult.NotEnoughMoney;

            State.Money -= price;
            State.Plots[cmd.PlotId] = PlotOwner.Player;
            RivalModel.SyncRivalShares(Data, State);

            if (owner == PlotOwner.Rival)
            {
                State.RivalBuyouts++;
                sim.AddHeadline("news.player_buyout", districtId);
            }
            sim.Events.Publish(new PlotChangedEvent(cmd.PlotId, districtId, PlotOwner.Player));
            return CommandResult.Ok;
        }

        public bool ForceRivalBuyPlot(string districtId = null)
        {
            if (Cfg == null || Data.City == null) return false;
            return TryBuyFreePlotForRival(districtId);
        }

        private bool TryBuyFreePlotForRival(string onlyDistrict = null)
        {
            var plots = CityModel.Plots(Data.City);
            var free = new List<CityModel.PlotInfo>();
            for (int i = 0; i < plots.Count; i++)
            {
                var p = plots[i];
                if (onlyDistrict != null && p.DistrictId != onlyDistrict) continue;
                if (!sim.DistrictOpen(p.DistrictId)) continue;
                if (RivalModel.OwnerOf(State, p.Id) == PlotOwner.Free) free.Add(p);
            }
            if (free.Count == 0) return false;

            ulong rng = State.RngState;
            var pick = free[SeededRng.Range(ref rng, 0, free.Count)];
            State.RngState = rng;

            State.Plots[pick.Id] = PlotOwner.Rival;
            RivalModel.SyncRivalShares(Data, State);
            sim.AddHeadline("news.profitt_plot", pick.DistrictId);
            sim.Events.Publish(new PlotChangedEvent(pick.Id, pick.DistrictId, PlotOwner.Rival));
            return true;
        }

        private double CurrentPlotInterval()
        {
            double elapsed = Math.Max(0, State.Time - Cfg.FirstAppearanceSeconds);
            double factor = 1.0 + elapsed / Math.Max(1.0, Cfg.PlotBuyAccelSeconds);
            return Math.Max(Cfg.PlotBuyMinSeconds, Cfg.PlotBuyBaseSeconds / factor);
        }

        private double RollSabotageDelay()
        {
            ulong rng = State.RngState;
            double raw = Cfg.SabotageMinSeconds + SeededRng.NextDouble(ref rng) * (Cfg.SabotageMaxSeconds - Cfg.SabotageMinSeconds);
            State.RngState = rng;
            double repMult = EconomyModel.ReputationTierOf(Data.Economy, State.Reputation)?.RivalAttackMult ?? 1.0;
            return raw * repMult;
        }

        private EventDef PickEligibleSabotage()
        {
            if (Cfg.Sabotages == null || Cfg.Sabotages.Count == 0) return null;
            int day = EconomyModel.Day(Data.Economy, State.Time) + 1;
            double nw = sim.NetWorth();
            var eligible = new List<EventDef>();
            for (int i = 0; i < Cfg.Sabotages.Count; i++)
                if (sim.EventsSystem.IsEligible(Cfg.Sabotages[i], day, nw))
                    eligible.Add(Cfg.Sabotages[i]);
            if (eligible.Count == 0) return null;
            ulong rng = State.RngState;
            var pick = eligible[SeededRng.Range(ref rng, 0, eligible.Count)];
            State.RngState = rng;
            return pick;
        }
    }
}
