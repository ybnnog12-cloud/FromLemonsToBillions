using System;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;

namespace Lemons.Core.Simulation
{
    /// <summary>Simulación determinista a tick fijo (10 Hz). Toda la lógica vive aquí.</summary>
    public sealed class GameSimulation
    {
        public GameData Data { get; }
        public GameState State { get; }
        /// <summary>Avisos para la presentación (ventas, compras, tutorial).</summary>
        public EventBus Events { get; } = new EventBus();
        private double accumulator;
        private readonly StaffSystem staff;

        public GameSimulation(GameData data, GameState state)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            State = state ?? throw new ArgumentNullException(nameof(state));
            staff = new StaffSystem(this);
        }

        public static GameState NewGame(GameData data, ulong seed)
        {
            var g = new GameState { Seed = seed, Money = data.Economy.StartingMoney, RngState = seed ^ 0x5DEECE66DUL };
            var first = data.Businesses.Find(b => b.UnlockCost <= 0);
            if (first != null)
            {
                g.Businesses[first.Id] = CreateBusinessState(first);
                StaffSystem.FillCandidates(data, g, first, g.Businesses[first.Id]);
            }
            return g;
        }

        /// <summary>El primo pide trabajo en este negocio (lo llama el tutorial).</summary>
        public void OfferCousin(string businessId) => staff.OfferCousin(businessId);

        public static BusinessState CreateBusinessState(BusinessDef def)
        {
            var st = new BusinessState { Id = def.Id };
            foreach (var s in def.Stations) st.Stations.Add(new StationState { Id = s.Id });
            return st;
        }

        /// <summary>Avanza el reloj real; ejecuta tantos ticks fijos como quepan.</summary>
        public int Advance(double realSeconds)
        {
            accumulator += realSeconds;
            int ticks = 0;
            while (accumulator >= GameInfo.TickSeconds - 1e-12)
            {
                Tick(GameInfo.TickSeconds);
                accumulator -= GameInfo.TickSeconds;
                ticks++;
            }
            return ticks;
        }

        public void Tick(double dt)
        {
            var c = Data.Economy;
            foreach (var kv in State.Businesses)
            {
                var def = Data.Business(kv.Key);
                var st = kv.Value;
                var flow = EconomyModel.Flow(Data, def, st, State);
                double revenue = flow.Revenue * dt;
                double costs = (flow.Salaries + flow.Upkeep) * dt;
                State.Money += revenue - costs;
                State.DayProfit += revenue - costs;
                State.TotalEarned += revenue;
                st.LifetimeRevenue += revenue;
                // Las ventas automáticas son continuas en dinero; aquí se cuentan como unidades para la presentación.
                st.SalesProgress += flow.Sales * dt;
                if (st.SalesProgress >= 1.0)
                {
                    int whole = (int)st.SalesProgress;
                    st.SalesProgress -= whole;
                    st.LifetimeSales += whole;
                    double each = flow.Sales > 0 ? flow.Revenue / flow.Sales : 0;
                    for (int i = 0; i < whole; i++) Events.Publish(new SaleEvent(def.Id, each, false, ManualQuality.Skipped));
                }
                if (st.BossTouch > 0)
                {
                    // Restar 0,1 en double deja residuos de ~1e-16: por debajo de medio tick se da por agotado.
                    st.BossTouch -= dt;
                    if (st.BossTouch < dt * 0.5) st.BossTouch = 0;
                }
            }
            staff.Tick(dt);
            State.Time += dt;
            ApplyDailyTax();
        }

        private void ApplyDailyTax()
        {
            int day = EconomyModel.Day(Data.Economy, State.Time);
            if (day <= State.LastTaxedDay) return;
            double tax = Math.Max(0, State.DayProfit) * Data.Economy.TaxRate;
            State.Money -= tax;
            State.TaxesPaid += tax;
            State.DayProfit = 0;
            State.LastTaxedDay = day;
        }

        public CommandResult Execute(ICommand command)
        {
            switch (command)
            {
                case UnlockBusinessCommand u: return Unlock(u);
                case BuyLevelCommand b: return BuyLevel(b);
                case SetPriceCommand p: return SetPrice(p);
                case BuyMachineCommand m: return BuyMachine(m);
                case ManualSaleCommand s: return ManualSale(s);
                case HireWorkerCommand h: return Hire(h);
                case HireCandidateCommand hc: return staff.Hire(hc);
                case FireWorkerCommand f: return staff.Fire(f);
                case MoveWorkerCommand mv: return staff.Move(mv);
                case PromoteManagerCommand pm: return staff.Promote(pm);
                case RefreshCandidatesCommand rc: return staff.Refresh(rc);
                case SetStaffPolicyCommand sp: return staff.SetPolicy(sp);
                case ResolveStrikeCommand rs: return staff.ResolveStrike(rs);
                default: return CommandResult.InvalidTarget;
            }
        }

        public bool TryGetBusiness(string id, out BusinessDef def, out BusinessState st)
        {
            def = Data.Business(id);
            st = null;
            return def != null && State.Businesses.TryGetValue(id, out st);
        }

        private CommandResult Unlock(UnlockBusinessCommand cmd)
        {
            var def = Data.Business(cmd.BusinessId);
            if (def == null) return CommandResult.InvalidTarget;
            if (State.Businesses.ContainsKey(def.Id)) return CommandResult.AlreadyDone;
            if (State.Money < def.UnlockCost) return CommandResult.NotEnoughMoney;
            State.Money -= def.UnlockCost;
            State.Businesses[def.Id] = CreateBusinessState(def);
            StaffSystem.FillCandidates(Data, State, def, State.Businesses[def.Id]);
            return CommandResult.Ok;
        }

        public double LevelCost(BusinessDef def, StationState st, int count) =>
            CostMath.BulkCost(def.Stations.Find(s => s.Id == st.Id).LevelCostBase, def.CostRate, st.Level - 1, count);

        private CommandResult BuyLevel(BuyLevelCommand cmd)
        {
            if (!TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            if (cmd.Station < 0 || cmd.Station >= st.Stations.Count) return CommandResult.InvalidTarget;
            var station = st.Stations[cmd.Station];
            var sdef = def.Stations[cmd.Station];
            int count = cmd.Count < 0
                ? CostMath.MaxAffordable(sdef.LevelCostBase, def.CostRate, station.Level - 1, State.Money)
                : cmd.Count;
            if (count <= 0) return cmd.Count < 0 ? CommandResult.NotEnoughMoney : CommandResult.InvalidTarget;
            double cost = CostMath.BulkCost(sdef.LevelCostBase, def.CostRate, station.Level - 1, count);
            if (cost > State.Money) return CommandResult.NotEnoughMoney;
            State.Money -= cost;
            station.Level += count;
            Events.Publish(new LevelBoughtEvent(def.Id, cmd.Station, station.Level, cost));
            return CommandResult.Ok;
        }

        private CommandResult SetPrice(SetPriceCommand cmd)
        {
            if (!TryGetBusiness(cmd.BusinessId, out _, out var st)) return CommandResult.InvalidTarget;
            if (double.IsNaN(cmd.Price)) return CommandResult.InvalidTarget;
            st.Price = EconomyModel.ClampPrice(Data.Economy, cmd.Price);
            return CommandResult.Ok;
        }

        private CommandResult BuyMachine(BuyMachineCommand cmd)
        {
            if (!TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            if (cmd.Station < 0 || cmd.Station >= st.Stations.Count) return CommandResult.InvalidTarget;
            var station = st.Stations[cmd.Station];
            if (station.HasMachine) return CommandResult.AlreadyDone;
            double cost = def.Stations[cmd.Station].MachineCost;
            if (cost > State.Money) return CommandResult.NotEnoughMoney;
            State.Money -= cost;
            station.HasMachine = true;
            return CommandResult.Ok;
        }

        private CommandResult ManualSale(ManualSaleCommand cmd)
        {
            if (!TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            var c = Data.Economy;
            double tip = c.ManualQualityTips[(int)cmd.Quality];
            double amount = EconomyModel.RevenuePerSale(Data, def, st, State) * (1.0 + tip) * EconomyModel.BossTouchMult(c, st);
            State.Money += amount;
            State.DayProfit += amount;
            State.TotalEarned += amount;
            st.LifetimeRevenue += amount;
            st.LifetimeSales++;
            // Trabajar a mano da el Toque del Jefe, acumulable hasta el máximo (§3.1).
            st.BossTouch = Math.Min(c.BossTouchMaxSeconds, st.BossTouch + c.BossTouchSecondsPerUse);
            Events.Publish(new SaleEvent(def.Id, amount, true, cmd.Quality));
            return CommandResult.Ok;
        }

        private CommandResult Hire(HireWorkerCommand cmd)
        {
            if (!TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            if (cmd.Station < 0 || cmd.Station >= st.Stations.Count) return CommandResult.InvalidTarget;
            if (cmd.Speed < 1 || cmd.Speed > 5) return CommandResult.InvalidTarget;
            var station = st.Stations[cmd.Station];
            station.Workers.Add(new WorkerState
            {
                Id = $"w{State.NextWorkerId++}",
                Name = "?",
                Speed = cmd.Speed,
                Morale = Math.Max(0, Math.Min(100, cmd.Morale)),
                SalaryPerDay = def.Stations[cmd.Station].WorkerSalaryPerDay,
            });
            Events.Publish(new WorkerHiredEvent(def.Id, station.Workers[station.Workers.Count - 1].Id, cmd.Station, false));
            return CommandResult.Ok;
        }
    }
}
