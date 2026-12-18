using System;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Random;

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
        public EventSystem EventsSystem { get; }
        public RivalSystem Rival { get; }

        public GameSimulation(GameData data, GameState state)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            State = state ?? throw new ArgumentNullException(nameof(state));
            staff = new StaffSystem(this);
            EventsSystem = new EventSystem(this);
            Rival = new RivalSystem(this);
        }

        public static GameState NewGame(GameData data, ulong seed)
        {
            var g = new GameState { Seed = seed, Money = data.Economy.StartingMoney, RngState = seed ^ 0x5DEECE66DUL };
            if (data.City != null)
            {
                var start = data.City.DistrictByIndex(City.CityModel.DistrictIndex(data.City, data.City.Start.X, data.City.Start.Y));
                g.Districts.Add(start.Id);
            }
            var first = data.Businesses.Find(b => b.UnlockCost <= 0);
            if (first != null)
            {
                g.Businesses[first.Id] = CreateBusinessState(first);
                StaffSystem.FillCandidates(data, g, first, g.Businesses[first.Id]);
            }
            return g;
        }

        public bool HasLemonPhone
        {
            get
            {
                if (State.PhoneUnlocked) return true;
                foreach (var b in State.Businesses.Values) if (b.Manager != null) return true;
                return false;
            }
        }

        public void AddHeadline(string key, string arg = "") => EventsSystem.AddHeadline(key, arg);

        private CommandResult MarkNewspaperRead()
        {
            State.LastNewspaperDay = EconomyModel.Day(Data.Economy, State.Time);
            return CommandResult.Ok;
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
                double costs = (flow.Salaries + flow.Upkeep + flow.Ingredients) * dt;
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
                    double each = flow.Sales > 0 ? flow.Revenue / flow.Sales - def.UnitCost : 0;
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
            RollWeather();
            EventsSystem.Tick(dt);
            Rival.Tick(dt);
        }

        /// <summary>Clima de cada día (§5.4): sorteo con pesos, salvo que el de ayer obligue (lluvia → después de la lluvia).</summary>
        private void RollWeather()
        {
            int day = EconomyModel.Day(Data.Economy, State.Time);
            if (day <= State.WeatherDay || Data.Weather.Count == 0) return;
            State.WeatherDay = day;
            var today = Data.WeatherById(State.WeatherId);
            string next = today?.Next;
            if (next == null)
            {
                double total = 0;
                foreach (var w in Data.Weather) total += w.Weight;
                ulong rng = State.RngState;
                double pick = SeededRng.NextDouble(ref rng) * total;
                State.RngState = rng;
                foreach (var w in Data.Weather)
                {
                    pick -= w.Weight;
                    if (w.Weight > 0 && pick < 0) { next = w.Id; break; }
                }
                next ??= Data.Weather.Find(w => w.Weight > 0).Id;
            }
            State.WeatherId = next;
            Events.Publish(new WeatherChangedEvent(next));
        }

        /// <summary>
        /// Aplica el informe del contable (§13): suma el neto sin dejar el dinero por debajo de cero por culpa del offline.
        /// El reloj de juego no avanza.
        /// </summary>
        public void ApplyOffline(Save.OfflineReport r)
        {
            if (r == null || !r.HasReport) return;
            double before = State.Money;
            State.Money = Math.Max(Math.Min(before, 0), before + r.Net);
            State.TotalEarned += r.Revenue;
            State.TaxesPaid += r.Taxes;
            foreach (var line in r.Lines)
                if (State.Businesses.TryGetValue(line.BusinessId, out var st)) st.LifetimeRevenue += line.Revenue;
            Events.Publish(new OfflineAppliedEvent(r));
        }

        /// <summary>Patrimonio (§6.1): dinero más el valor de los negocios. Inmuebles y lujos llegan en M7.</summary>
        public double NetWorth()
        {
            double value = 0;
            foreach (var st in State.Businesses.Values) value += st.Invested;
            return State.Money + value * Data.Economy.BusinessBookValue + RivalModel.PlayerPlotsValue(Data, State);
        }

        public bool DistrictOpen(string districtId) => Data.City == null || State.Districts.Contains(districtId);

        /// <summary>El negocio se puede abrir en esta ciudad y su barrio tiene permiso.</summary>
        public bool BusinessAvailable(string businessId)
        {
            var city = Data.City;
            if (city == null) return true;
            if (!city.PlayableBusinesses.Contains(businessId)) return false;
            var d = city.DistrictOfBusiness(businessId);
            return d == null || State.Districts.Contains(d.Id);
        }

        /// <summary>Precio del permiso, con o sin sobre.</summary>
        public double PermitCost(DistrictDef d, bool bribe) =>
            bribe ? d.PermitCost * Data.City.Permits.BribeCostMult
                  : d.PermitCost * (EconomyModel.ReputationTierOf(Data.Economy, State.Reputation)?.PermitCostMult ?? 1.0);

        public bool CanBribe => Data.City?.Permits != null && State.Reputation <= Data.City.Permits.BribeMaxReputation
                                && (EconomyModel.ReputationTierOf(Data.Economy, State.Reputation)?.AllowShady ?? true);

        private CommandResult BuyPermit(BuyPermitCommand cmd)
        {
            var d = Data.City?.District(cmd.DistrictId);
            if (d == null) return CommandResult.InvalidTarget;
            if (State.Districts.Contains(d.Id)) return CommandResult.AlreadyDone;
            if (cmd.Bribe && !CanBribe) return CommandResult.Locked;
            double cost = PermitCost(d, cmd.Bribe);
            if (State.Money < cost) return CommandResult.NotEnoughMoney;
            State.Money -= cost;
            State.Districts.Add(d.Id);
            if (cmd.Bribe)
            {
                State.Reputation = Math.Max(-100, State.Reputation + Data.City.Permits.BribeReputation);
                AddHeadline("news.permit_bribe", d.Id);
            }
            Events.Publish(new DistrictUnlockedEvent(d.Id, cmd.Bribe));
            return CommandResult.Ok;
        }

        private CommandResult BuyShopItem(BuyShopItemCommand cmd)
        {
            var it = Data.Shop?.Item(cmd.ItemId);
            if (it == null) return CommandResult.InvalidTarget;
            if (State.OwnedItems.Contains(it.Id)) return CommandResult.AlreadyDone;
            if (!Shop.ShopModel.Available(State, it)) return CommandResult.Locked;
            if (State.Money < it.Cost) return CommandResult.NotEnoughMoney;
            State.Money -= it.Cost;
            State.OwnedItems.Add(it.Id);
            Events.Publish(new ShopItemBoughtEvent(it.Id));
            return CommandResult.Ok;
        }

        private CommandResult BuyVehicle(BuyVehicleCommand cmd)
        {
            var v = Data.Vehicle(cmd.VehicleId);
            if (v == null) return CommandResult.InvalidTarget;
            if (State.Vehicles.Contains(v.Id)) return CommandResult.AlreadyDone;
            if (!DistrictOpen(v.RequiresDistrict)) return CommandResult.Locked;
            if (State.Money < v.Cost) return CommandResult.NotEnoughMoney;
            State.Money -= v.Cost;
            State.Vehicles.Add(v.Id);
            Events.Publish(new VehicleBoughtEvent(v.Id));
            return CommandResult.Ok;
        }

        private void ApplyDailyTax()
        {
            int day = EconomyModel.Day(Data.Economy, State.Time);
            if (day <= State.LastTaxedDay) return;
            double tax = Math.Max(0, State.DayProfit) * EconomyModel.EffectiveTaxRate(Data.Economy, State);
            State.Money -= tax;
            State.TaxesPaid += tax;
            double grantRate = EconomyModel.ReputationTierOf(Data.Economy, State.Reputation)?.DailyGrantFraction ?? 0;
            if (grantRate > 0 && State.DayProfit > 0)
            {
                double grant = State.DayProfit * grantRate;
                State.Money += grant;
                State.TotalEarned += grant;
                Events.Publish(new DailyGrantEvent(grant, day));
            }
            State.DayProfit = 0;
            State.LastTaxedDay = day;
        }

        public CommandResult Execute(ICommand command)
        {
            switch (command)
            {
                case UnlockBusinessCommand u: return Unlock(u);
                case BuyPermitCommand bp: return BuyPermit(bp);
                case BuyVehicleCommand bv: return BuyVehicle(bv);
                case BuyShopItemCommand bs: return BuyShopItem(bs);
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
                case ResolveEventCommand re: return EventsSystem.Resolve(re);
                case BuyPlotCommand bpl: return Rival.BuyPlot(bpl);
                case MarkNewspaperReadCommand _: return MarkNewspaperRead();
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
            if (!BusinessAvailable(def.Id)) return CommandResult.Locked;
            if (State.Money < def.UnlockCost) return CommandResult.NotEnoughMoney;
            State.Money -= def.UnlockCost;
            var st = CreateBusinessState(def);
            st.Invested = def.UnlockCost;
            State.Businesses[def.Id] = st;
            StaffSystem.FillCandidates(Data, State, def, st);
            RivalModel.SyncRivalShares(Data, State);
            Events.Publish(new BusinessUnlockedEvent(def.Id));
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
            st.Invested += cost;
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
            st.Invested += cost;
            station.HasMachine = true;
            return CommandResult.Ok;
        }

        private CommandResult ManualSale(ManualSaleCommand cmd)
        {
            if (!TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            var c = Data.Economy;
            // La propina de la tienda solo llega si se hace el minijuego (saltarlo es venta básica, §7).
            double tip = c.ManualQualityTips[(int)cmd.Quality] + (cmd.Quality == ManualQuality.Skipped ? 0 : Shop.ShopModel.TipBonus(Data, State, def.Id));
            // Lo que se cobra menos los ingredientes: el número que sale en pantalla es lo que ganas de verdad.
            double amount = EconomyModel.RevenuePerSale(Data, def, st, State) * (1.0 + tip + Math.Max(0, cmd.ExtraTip)) * EconomyModel.BossTouchMult(c, st) - def.UnitCost;
            if (cmd.ReputationDelta != 0) State.Reputation = Math.Max(-100, Math.Min(100, State.Reputation + cmd.ReputationDelta));
            State.Money += amount;
            State.DayProfit += amount;
            State.TotalEarned += amount;
            st.LifetimeRevenue += amount;
            st.LifetimeSales++;
            // Trabajar a mano da el Toque del Jefe, acumulable hasta el máximo (§3.1).
            st.BossTouch = Math.Min(c.BossTouchMaxSeconds, st.BossTouch + c.BossTouchSecondsPerUse + Shop.ShopModel.BossTouchSeconds(Data, State, def.Id));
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
