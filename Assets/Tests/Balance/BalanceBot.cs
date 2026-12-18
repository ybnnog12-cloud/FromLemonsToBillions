using System;
using System.Collections.Generic;
using Lemons.Core;
using Lemons.Core.City;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Shop;
using Lemons.Core.Simulation;
using Lemons.Core.Staff;
using Lemons.Core.Tutorial;

namespace Lemons.Tests.Balance
{
    public enum PlayStyle { Balanced = 0, Shark = 1, Honest = 2 }

    /// <summary>
    /// Simulador de balance (§20.4): un jugador razonable, sin prisas ni trucos, que juega con la misma simulación
    /// que el juego. Soporta los estilos equilibrado, tiburón y honrado (§21 M6).
    /// </summary>
    public sealed class BalanceBot
    {
        private double RoundSeconds(string id) => BaseRoundSeconds[id] / (1 + ShopModel.Ease(Data, Sim.State, id));

        private static readonly Dictionary<string, double> BaseRoundSeconds = new Dictionary<string, double>
        {
            ["lemonade"] = 9, ["tacos"] = 9, ["carwash"] = 13, ["cafe"] = 11, ["gym"] = 9, ["hotel"] = 13,
        };
        private const double ManualShare = 0.5;
        private const double ManualShareFirstBusiness = 0.8;
        private const double PacoSeconds = 15;
        private const double TutorialReaction = 90;
        private const ManualQuality Quality = ManualQuality.Great;
        private const double ThinkEvery = 10;

        public readonly GameContext Ctx;
        public readonly PlayStyle Style;
        private GameSimulation Sim => Ctx.Sim;
        private GameData Data => Ctx.Data;
        public readonly Dictionary<string, double> Milestones = new Dictionary<string, double>();
        private double manualClock, thinkClock, hireAskedAt = -1;
        private readonly Dictionary<string, int> headhunterDay = new Dictionary<string, int>();
        public double Time { get; private set; }
        public Action<string> Log;
        public int TraceEvery = 600;

        public BalanceBot(GameData data, ulong seed = 1, PlayStyle style = PlayStyle.Balanced)
        {
            Style = style;
            Ctx = GameContext.NewGame(data, seed, null);
        }

        private void Mark(string id)
        {
            if (!Milestones.ContainsKey(id)) Milestones[id] = Time;
        }

        public void Run(double seconds, double netWorthGoal)
        {
            while (Time < seconds)
            {
                Step(1.0);
                if (Sim.NetWorth() >= netWorthGoal) { Mark("networth_goal"); break; }
            }
        }

        public void Step(double dt)
        {
            if (Time >= PacoSeconds && Ctx.Tutorial.Step == TutorialStep.MeetPaco) Ctx.Tutorial.TalkedToPaco();
            if (Ctx.Tutorial.Step != TutorialStep.MeetPaco) Manual(dt);
            thinkClock += dt;
            if (thinkClock >= ThinkEvery) { thinkClock = 0; Think(); }
            Sim.Advance(dt);
            Time += dt;
            if (Log != null && (int)Time % TraceEvery == 0) Trace();
        }

        private string NewestBusiness()
        {
            BusinessDef best = null;
            foreach (var id in Sim.State.Businesses.Keys)
            {
                var d = Data.Business(id);
                if (BaseRoundSeconds.ContainsKey(id) && (best == null || d.Order > best.Order)) best = d;
            }
            return best?.Id;
        }

        private void Manual(double dt)
        {
            string id = NewestBusiness();
            if (id == null) return;
            var def = Data.Business(id);
            var st = Sim.State.Businesses[id];
            double demand = EconomyModel.Demand(Data, def, st, Sim.State);
            if (demand <= 0) return;
            double share = Sim.State.Businesses.Count == 1 ? ManualShareFirstBusiness : ManualShare;
            double rate = Math.Min(1.0 / RoundSeconds(id), demand) * share;
            manualClock += rate * dt;
            while (manualClock >= 1)
            {
                manualClock -= 1;
                if (Sim.Execute(new ManualSaleCommand { BusinessId = id, Quality = Quality }) == CommandResult.Ok) Mark("first_sale");
            }
        }

        private BusinessDef NextBusiness()
        {
            BusinessDef next = null;
            foreach (var b in Data.Businesses)
                if (!Sim.State.Businesses.ContainsKey(b.Id) && (Data.City == null || Data.City.PlayableBusinesses.Contains(b.Id))
                    && (next == null || b.Order < next.Order)) next = b;
            return next;
        }

        private void HandlePendingEvent()
        {
            if (Sim.State.Pending == null) return;
            var def = Sim.EventsSystem.ActiveDefinition();
            if (def == null) return;
            int pick = -1;
            double bestScore = double.NegativeInfinity;
            for (int i = 0; i < def.Options.Count; i++)
            {
                var opt = def.Options[i];
                if (!EventSystem.CanPickOption(Data, Sim.State, opt)) continue;
                double score = ScoreOption(opt);
                if (score > bestScore) { bestScore = score; pick = i; }
            }
            if (pick >= 0) Sim.Execute(new ResolveEventCommand { Option = pick });
        }

        private double ScoreOption(EventOptionDef opt)
        {
            double money = EventSystem.PreviewMoneyDelta(Sim.State, opt);
            double normMoney = Sim.State.Money > 1 ? money / Math.Max(100, Sim.State.Money) : 0;
            if (opt.FireOneWorker) normMoney -= 1.0;
            if (opt.GambleChance > 0) normMoney -= 0.05;
            double dem = (opt.DemandMult - 1.0) * (opt.DemandSeconds / 300.0);

            if (Style == PlayStyle.Shark)
            {
                double repScore = -opt.ReputationDelta * 0.12 + (opt.Shady ? 0.6 : 0);
                if (opt.SetFlag == "tax_haven") repScore += 3.0;
                return repScore + normMoney * 2.0 + dem;
            }
            if (Style == PlayStyle.Honest)
            {
                if (opt.Shady) return -100;
                return opt.ReputationDelta * 0.12 + normMoney * 1.5 + dem + opt.MoraleDelta * 0.03;
            }
            // Balanced: prioriza economía y evita irse a extremos
            double center = -Math.Abs(Sim.State.Reputation + opt.ReputationDelta) * 0.01;
            return normMoney * 2.5 + dem * 1.5 + center + opt.MoraleDelta * 0.02;
        }

        private void HandleStrikes()
        {
            foreach (var kv in Sim.State.Businesses)
            {
                if (kv.Value.Strike != StrikeStatus.Striking) continue;
                if (Style == PlayStyle.Shark)
                {
                    if (Sim.Execute(new ResolveStrikeCommand { BusinessId = kv.Key, Option = StrikeOption.ReplaceWithMachines }) != CommandResult.Ok)
                        Sim.Execute(new ResolveStrikeCommand { BusinessId = kv.Key, Option = StrikeOption.RaiseWages });
                }
                else
                {
                    Sim.Execute(new ResolveStrikeCommand { BusinessId = kv.Key, Option = StrikeOption.RaiseWages });
                }
            }
        }

        private void Think()
        {
            var state = Sim.State;
            HandlePendingEvent();
            HandleStrikes();

            // 1. El tutorial: el primo se contrata en cuanto el jugador lee el aviso y abre el panel.
            if (Ctx.Tutorial.Step == TutorialStep.FirstHire && hireAskedAt < 0) hireAskedAt = Time;
            if (Ctx.Tutorial.Step == TutorialStep.FirstHire && Time - hireAskedAt >= TutorialReaction)
                foreach (var kv in state.Businesses)
                {
                    int i = kv.Value.Candidates.FindIndex(c => c.IsCousin);
                    if (i >= 0 && Sim.Execute(new HireCandidateCommand { BusinessId = kv.Key, Candidate = i, Station = 0 }) == CommandResult.Ok) Mark("first_hire");
                }

            if (Ctx.Tutorial.Step == TutorialStep.FirstUpgrade)
            {
                var lem = state.Businesses["lemonade"];
                var def0 = Data.Business("lemonade");
                int cheapest = 0;
                for (int s = 1; s < lem.Stations.Count; s++)
                    if (Sim.LevelCost(def0, lem.Stations[s], 1) < Sim.LevelCost(def0, lem.Stations[cheapest], 1)) cheapest = s;
                if (Sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = cheapest }) == CommandResult.Ok) Mark("first_upgrade");
            }

            // 2. Abrir el siguiente negocio (y antes su barrio) es la prioridad cuando se puede.
            var next = NextBusiness();
            double target = 0;
            if (next != null)
            {
                var district = Data.City?.DistrictOfBusiness(next.Id);
                if (district != null && !Sim.DistrictOpen(district.Id))
                {
                    double pCost = Sim.PermitCost(district, false);
                    target = pCost + next.UnlockCost;
                    if (Sim.Execute(new BuyPermitCommand { DistrictId = district.Id }) == CommandResult.Ok) Mark("district_" + district.Id);
                }
                else
                {
                    target = next.UnlockCost;
                    if (Sim.Execute(new UnlockBusinessCommand { BusinessId = next.Id }) == CommandResult.Ok) { Mark("open_" + next.Id); target = 0; }
                }
            }
            // 3. Vehículos
            foreach (var v in Data.Vehicles)
                if (!state.Vehicles.Contains(v.Id) && Sim.DistrictOpen(v.RequiresDistrict) && state.Money >= v.Cost
                    && Data.City.District(v.RequiresDistrict).Businesses.Exists(b => state.Businesses.ContainsKey(b))
                    && Sim.Execute(new BuyVehicleCommand { VehicleId = v.Id }) == CommandResult.Ok) Mark("vehicle_" + v.Id);

            double income = Math.Max(0.01, AverageProfit() + ManualIncome());
            double toTarget = target > state.Money ? (target - state.Money) / income : 0;
            maxPayback = toTarget > 0 ? Math.Min(MaxPayback, toTarget) : MaxPayback;
            double budget = state.Money;

            foreach (var kv in state.Businesses)
            {
                var def = Data.Business(kv.Key);
                var st = kv.Value;
                if (Ctx.Tutorial.Step < TutorialStep.FirstUpgrade) break;
                if (Ctx.Tutorial.Step >= TutorialStep.SaveGoal)
                {
                    int empty = st.Stations.FindAll(x => x.Workers.Count == 0 && !x.HasMachine).Count;
                    if (empty > st.Candidates.Count && state.Money >= Data.Staff.Candidates.HeadhunterCost * 10)
                        Sim.Execute(new RefreshCandidatesCommand { BusinessId = def.Id });
                    double before = AverageProfit(def.Id);
                    var hired = new List<string>();
                    for (int s = 0; s < st.Stations.Count; s++)
                    {
                        if (st.Stations[s].Workers.Count > 0 || st.Stations[s].HasMachine || st.Candidates.Count == 0) continue;
                        if (Sim.Execute(new HireCandidateCommand { BusinessId = def.Id, Candidate = BestCandidate(st), Station = s }) == CommandResult.Ok)
                            hired.Add(st.Stations[s].Workers[st.Stations[s].Workers.Count - 1].Id);
                    }
                    if (hired.Count > 0)
                    {
                        if (AverageProfit(def.Id) <= before)
                            foreach (var w in hired) Sim.Execute(new FireWorkerCommand { BusinessId = def.Id, WorkerId = w });
                        else Mark("first_hire");
                    }
                }
                int today = EconomyModel.Day(Data.Economy, state.Time);
                if (Ctx.Tutorial.Step >= TutorialStep.SaveGoal && st.Candidates.Count == 0 && state.Money >= Data.Staff.Candidates.HeadhunterCost * 50
                    && (!headhunterDay.TryGetValue(def.Id, out int lastCall) || lastCall != today))
                {
                    headhunterDay[def.Id] = today;
                    Sim.Execute(new RefreshCandidatesCommand { BusinessId = def.Id });
                }
                if (Ctx.Tutorial.Step >= TutorialStep.SaveGoal && st.Candidates.Count > 0)
                {
                    EconomyModel.BusinessCapacity(Data.Economy, def, st, out int neck);
                    if (neck >= 0 && !st.Stations[neck].HasMachine)
                    {
                        double before = AverageProfit(def.Id);
                        if (Sim.Execute(new HireCandidateCommand { BusinessId = def.Id, Candidate = BestCandidate(st), Station = neck }) == CommandResult.Ok
                            && AverageProfit(def.Id) <= before + 0.05 * Math.Abs(before))
                        {
                            var ws = st.Stations[neck].Workers;
                            Sim.Execute(new FireWorkerCommand { BusinessId = def.Id, WorkerId = ws[ws.Count - 1].Id });
                        }
                    }
                }
                if (Ctx.Tutorial.Step >= TutorialStep.SaveGoal)
                    for (int s = 0; s < st.Stations.Count; s++)
                    {
                        var ws = st.Stations[s].Workers;
                        if (ws.Count < 2) continue;
                        double with = AverageProfit(def.Id);
                        var last = ws[ws.Count - 1];
                        int idx = ws.Count - 1;
                        ws.RemoveAt(idx);
                        double without = AverageProfit(def.Id);
                        ws.Insert(idx, last);
                        if (without > with + 0.02 * Math.Abs(with)) Sim.Execute(new FireWorkerCommand { BusinessId = def.Id, WorkerId = last.Id });
                    }
                if (st.Manager == null && Data.Staff != null && st.CountWorkers() >= 2)
                {
                    double cost = Data.Staff.Manager.CostByBusiness[def.Id];
                    var flow = EconomyModel.Flow(Data, def, st, state);
                    if (state.Businesses.Count >= ManagerAfterBusinesses && cost <= state.Money * ManagerShare && flow.Profit > 0)
                    {
                        string id = null;
                        foreach (var w in st.AllWorkers()) { id = w.Id; break; }
                        if (Sim.Execute(new PromoteManagerCommand { BusinessId = def.Id, WorkerId = id }) == CommandResult.Ok) Mark("first_manager");
                    }
                }
            }
            for (int guard = 0; guard < 40; guard++)
            {
                if (Ctx.Tutorial.Step < TutorialStep.FirstUpgrade) break;
                var best = BestUpgrade(budget);
                if (best == null) break;
                var (cmd, cost) = best.Value;
                if (cmd is Batch batch)
                {
                    bool ok = true;
                    foreach (var c in batch.Commands) ok &= Sim.Execute(c) == CommandResult.Ok;
                    if (!ok) break;
                }
                else if (Sim.Execute(cmd) != CommandResult.Ok) break;
                budget -= cost;
                Mark(cmd is BuyMachineCommand ? "first_machine" : cmd is BuyShopItemCommand ? "first_shop_item" : cmd is BuyPlotCommand ? "first_plot" : "first_upgrade");
                if (cmd is BuyShopItemCommand bought) Mark("shop_" + bought.ItemId);
            }
        }

        private static int BestCandidate(BusinessState st)
        {
            int best = 0;
            for (int i = 1; i < st.Candidates.Count; i++)
            {
                var c = st.Candidates[i]; var b = st.Candidates[best];
                if (c.Speed > b.Speed || (c.Speed == b.Speed && c.SalaryPerDay < b.SalaryPerDay)) best = i;
            }
            return best;
        }

        private sealed class Batch : ICommand
        {
            public readonly List<ICommand> Commands;
            public Batch(List<ICommand> commands) { Commands = commands; }
        }

        private const double MaxPayback = 1800;
        private const int ManagerAfterBusinesses = 5;
        private const double ManagerShare = 0.1;
        private double maxPayback = MaxPayback;

        private double ManualIncome()
        {
            string id = NewestBusiness();
            if (id == null) return 0;
            double share = Sim.State.Businesses.Count == 1 ? ManualShareFirstBusiness : ManualShare;
            var def = Data.Business(id);
            double perSale = EconomyModel.RevenuePerSale(Data, def, Sim.State.Businesses[id], Sim.State)
                * (1 + Data.Economy.ManualQualityTips[(int)Quality] + ShopModel.TipBonus(Data, Sim.State, id)) - def.UnitCost;
            return share / RoundSeconds(id) * perSale * 0.67;
        }

        private (ICommand cmd, double cost)? BestUpgrade(double budget)
        {
            var state = Sim.State;
            ICommand best = null;
            double bestCost = 0, bestPayback = double.MaxValue;
            foreach (var kv in state.Businesses)
            {
                var def = Data.Business(kv.Key);
                var st = kv.Value;
                double basePay = AverageProfit(kv.Key);
                {
                    int maxLevel = 0;
                    foreach (var x in st.Stations) maxLevel = Math.Max(maxLevel, x.Level);
                    int goal = -1;
                    foreach (var m in Data.Economy.LevelMilestones) if (m.Level > maxLevel) { goal = m.Level; break; }
                    if (goal > 0)
                    {
                        double cost = 0;
                        var saved = st.Stations.ConvertAll(x => x.Level);
                        for (int s = 0; s < st.Stations.Count; s++) cost += Sim.LevelCost(def, st.Stations[s], goal - saved[s]);
                        if (cost <= budget)
                        {
                            foreach (var x in st.Stations) x.Level = goal;
                            double gain = AverageProfit(kv.Key) - basePay;
                            for (int s = 0; s < st.Stations.Count; s++) st.Stations[s].Level = saved[s];
                            var cmds = new List<ICommand>();
                            for (int s = 0; s < st.Stations.Count; s++)
                                if (goal > saved[s]) cmds.Add(new BuyLevelCommand { BusinessId = def.Id, Station = s, Count = goal - saved[s] });
                            Consider(new Batch(cmds), cost, gain);
                        }
                    }
                }
                for (int s = 0; s < st.Stations.Count; s++)
                {
                    var station = st.Stations[s];
                    int level = station.Level;
                    int toMilestone = 1;
                    foreach (var m in Data.Economy.LevelMilestones) if (m.Level > level) { toMilestone = m.Level - level; break; }
                    foreach (int n in new[] { 1, toMilestone })
                    {
                        double cost = Sim.LevelCost(def, station, n);
                        if (cost > budget) continue;
                        station.Level = level + n;
                        double gain = AverageProfit(kv.Key) - basePay;
                        station.Level = level;
                        Consider(new BuyLevelCommand { BusinessId = def.Id, Station = s, Count = n }, cost, gain);
                    }
                    if (!station.HasMachine && def.Stations[s].MachineCost <= budget)
                    {
                        station.HasMachine = true;
                        double gain = AverageProfit(kv.Key) - basePay;
                        station.HasMachine = false;
                        Consider(new BuyMachineCommand { BusinessId = def.Id, Station = s }, def.Stations[s].MachineCost, gain);
                    }
                }
            }
            if (Data.Shop != null)
            {
                double baseAll = AverageProfit() + ManualIncome();
                foreach (var it in Data.Shop.Items)
                {
                    if (state.OwnedItems.Contains(it.Id) || !ShopModel.Available(state, it) || it.Cost > budget) continue;
                    state.OwnedItems.Add(it.Id);
                    double gain = AverageProfit() + ManualIncome() - baseAll;
                    state.OwnedItems.RemoveAt(state.OwnedItems.Count - 1);
                    Consider(new BuyShopItemCommand { ItemId = it.Id }, it.Cost, gain);
                }
            }
            // Parcelas del rival: comprarlas recupera cuota de mercado si se amortiza a tiempo.
            if (Data.Rival != null && Data.City != null)
            {
                double baseAll = AverageProfit();
                var plots = CityModel.Plots(Data.City);
                for (int i = 0; i < plots.Count; i++)
                {
                    var p = plots[i];
                    if (!Sim.DistrictOpen(p.DistrictId) || RivalModel.OwnerOf(state, p.Id) != PlotOwner.Rival) continue;
                    double price = RivalModel.PlotPrice(Data, state, p.Id, out _, out _);
                    if (price <= 0 || price > budget) continue;
                    state.Plots[p.Id] = PlotOwner.Player;
                    RivalModel.SyncRivalShares(Data, state);
                    double gain = AverageProfit() - baseAll;
                    state.Plots[p.Id] = PlotOwner.Rival;
                    RivalModel.SyncRivalShares(Data, state);
                    Consider(new BuyPlotCommand { PlotId = p.Id }, price, gain);
                }
            }
            return best == null ? null : ((ICommand, double)?)(best, bestCost);

            void Consider(ICommand cmd, double cost, double gain)
            {
                if (gain <= 0) return;
                double payback = cost / gain;
                if (payback < bestPayback && payback <= maxPayback) { best = cmd; bestCost = cost; bestPayback = payback; }
            }
        }

        private double AverageProfit()
        {
            double total = 0;
            foreach (var kv in Sim.State.Businesses) total += AverageProfit(kv.Key);
            return total;
        }

        private double AverageProfit(string businessId)
        {
            var state = Sim.State;
            var def = Data.Business(businessId);
            var st = state.Businesses[businessId];
            double saved = state.Time, total = 0;
            string weather = state.WeatherId;
            state.WeatherId = "sunny";
            double day = Math.Floor(saved / Data.Economy.SecondsPerGameDay) * Data.Economy.SecondsPerGameDay;
            const int samples = 8;
            for (int i = 0; i < samples; i++)
            {
                state.Time = day + (i + 0.5) / samples * Data.Economy.SecondsPerGameDay;
                total += EconomyModel.Flow(Data, def, st, state).Profit;
            }
            state.Time = saved;
            state.WeatherId = weather;
            return total / samples;
        }

        private void Trace()
        {
            var sb = new System.Text.StringBuilder($"[{(int)Time / 60} min] {Sim.State.Money:0} $ (rep {Sim.State.Reputation}) ({Income():0.00}/s) clima {Sim.State.WeatherId}:");
            foreach (var kv in Sim.State.Businesses)
            {
                var def = Data.Business(kv.Key);
                var st = kv.Value;
                var f = EconomyModel.Flow(Data, def, st, Sim.State);
                sb.Append($" {kv.Key}[niv {string.Join("/", st.Stations.ConvertAll(x => x.Level))} pers {st.CountWorkers()} riv {st.RivalShare:0.00} ing {f.Revenue:0.00}]");
            }
            Log(sb.ToString());
        }

        private double Income()
        {
            double total = 0;
            foreach (var kv in Sim.State.Businesses)
                total += EconomyModel.Flow(Data, Data.Business(kv.Key), kv.Value, Sim.State).Profit;
            return total;
        }

        public static readonly ulong[] Seeds = { 1, 2, 3 };
        public const double MaxSeconds = 8 * 3600;
        public const double NetWorthGoal = 1_000_000;

        public static double Median(IList<BalanceBot> runs, string id)
        {
            var t = new List<double>();
            foreach (var b in runs) t.Add(b.Milestones.TryGetValue(id, out double v) ? v : double.PositiveInfinity);
            t.Sort();
            double m = t.Count % 2 == 1 ? t[t.Count / 2] : (t[t.Count / 2 - 1] + t[t.Count / 2]) / 2;
            return double.IsInfinity(m) ? double.NaN : m;
        }

        public static readonly (string id, double seconds)[] Targets =
        {
            ("first_sale", 30), ("first_upgrade", 300), ("first_hire", 480), ("open_tacos", 1500),
            ("open_carwash", 3300), ("vehicle_scooter", 3300), ("open_cafe", 6300), ("open_gym", 12600),
            ("first_manager", 12600), ("networth_goal", 5 * 3600),
        };
    }
}
