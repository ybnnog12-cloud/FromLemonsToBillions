using System;
using System.Collections.Generic;
using Lemons.Core;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Shop;
using Lemons.Core.Simulation;
using Lemons.Core.Staff;
using Lemons.Core.Tutorial;

namespace Lemons.Tests.Balance
{
    /// <summary>
    /// Simulador de balance (§20.4): un jugador razonable, sin prisas ni trucos, que juega con la misma simulación
    /// que el juego. Trabaja a mano en su negocio más nuevo una parte del tiempo, compra niveles del cuello de
    /// botella, contrata, abre negocios, compra permisos y vehículos y nombra gerentes. Anota cuándo pasa cada hito.
    /// Las suposiciones sobre el jugador (no la economía) son constantes de esta clase.
    /// </summary>
    public sealed class BalanceBot
    {
        /// <summary>Segundos que tarda un ciclo del minijuego de cada negocio, cliente incluido.</summary>
        /// <summary>Las herramientas de la tienda hacen la ronda más corta.</summary>
        private double RoundSeconds(string id) => BaseRoundSeconds[id] / (1 + ShopModel.Ease(Data, Sim.State, id));

        private static readonly Dictionary<string, double> BaseRoundSeconds = new Dictionary<string, double>
        {
            ["lemonade"] = 9, ["tacos"] = 9, ["carwash"] = 13, ["cafe"] = 11, ["gym"] = 9, ["hotel"] = 13,
        };
        /// <summary>Parte del tiempo que el jugador pasa haciendo minijuegos (el resto anda, mira paneles...).</summary>
        private const double ManualShare = 0.5;
        /// <summary>Con un solo negocio no hay nada más que hacer: casi todo el tiempo se vende a mano.</summary>
        private const double ManualShareFirstBusiness = 0.8;
        /// <summary>Segundos hasta encontrar a Don Paco y escucharle.</summary>
        private const double PacoSeconds = 15;
        /// <summary>Lo que tarda una persona en leer el aviso del tutorial, abrir el panel y decidirse.</summary>
        private const double TutorialReaction = 90;
        /// <summary>Calidad media: "Genial".</summary>
        private const ManualQuality Quality = ManualQuality.Great;
        /// <summary>Cada cuánto (s) mira el panel y compra.</summary>
        private const double ThinkEvery = 10;

        public readonly GameContext Ctx;
        private GameSimulation Sim => Ctx.Sim;
        private GameData Data => Ctx.Data;
        public readonly Dictionary<string, double> Milestones = new Dictionary<string, double>();
        private double manualClock, thinkClock, hireAskedAt = -1;
        private readonly Dictionary<string, int> headhunterDay = new Dictionary<string, int>();
        public double Time { get; private set; }
        /// <summary>Traza opcional cada 10 minutos (para afinar a mano).</summary>
        public Action<string> Log;
        public int TraceEvery = 600;

        public BalanceBot(GameData data, ulong seed = 1)
        {
            Ctx = GameContext.NewGame(data, seed, null);
        }

        private void Mark(string id)
        {
            if (!Milestones.ContainsKey(id)) Milestones[id] = Time;
        }

        /// <summary>Juega hasta <paramref name="seconds"/> de tiempo real o hasta llegar a <paramref name="netWorthGoal"/>.</summary>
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
            // Los primeros segundos: andar hasta Don Paco y escucharle.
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
            // Una venta por ronda, sin pasar de los clientes que llegan.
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

        private void Think()
        {
            var state = Sim.State;
            // 1. El tutorial: el primo se contrata en cuanto el jugador lee el aviso y abre el panel.
            if (Ctx.Tutorial.Step == TutorialStep.FirstHire && hireAskedAt < 0) hireAskedAt = Time;
            if (Ctx.Tutorial.Step == TutorialStep.FirstHire && Time - hireAskedAt >= TutorialReaction)
                foreach (var kv in state.Businesses)
                {
                    int i = kv.Value.Candidates.FindIndex(c => c.IsCousin);
                    if (i >= 0 && Sim.Execute(new HireCandidateCommand { BusinessId = kv.Key, Candidate = i, Station = 0 }) == CommandResult.Ok) Mark("first_hire");
                }

            // El tutorial pide una mejora: se compra la más barata en cuanto llega el dinero.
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
                    target = district.PermitCost + next.UnlockCost;
                    if (Sim.Execute(new BuyPermitCommand { DistrictId = district.Id }) == CommandResult.Ok) Mark("district_" + district.Id);
                }
                else
                {
                    target = next.UnlockCost;
                    if (Sim.Execute(new UnlockBusinessCommand { BusinessId = next.Id }) == CommandResult.Ok) { Mark("open_" + next.Id); target = 0; }
                }
            }
            // 3. Vehículos: en cuanto ya hay un negocio abierto en su barrio y sobra para ellos.
            foreach (var v in Data.Vehicles)
                if (!state.Vehicles.Contains(v.Id) && Sim.DistrictOpen(v.RequiresDistrict) && state.Money >= v.Cost
                    && Data.City.District(v.RequiresDistrict).Businesses.Exists(b => state.Businesses.ContainsKey(b))
                    && Sim.Execute(new BuyVehicleCommand { VehicleId = v.Id }) == CommandResult.Ok) Mark("vehicle_" + v.Id);

            // Ahorro hacia el próximo objetivo: solo valen las compras que se pagan antes de llegar a él
            // (así lo adelantan en vez de retrasarlo), y lo que pase de lo necesario para el objetivo se gasta libre.
            double income = Math.Max(0.01, AverageProfit() + ManualIncome());
            double toTarget = target > state.Money ? (target - state.Money) / income : 0;
            maxPayback = toTarget > 0 ? Math.Min(MaxPayback, toTarget) : MaxPayback;
            double budget = state.Money;

            foreach (var kv in state.Businesses)
            {
                var def = Data.Business(kv.Key);
                var st = kv.Value;
                if (Ctx.Tutorial.Step < TutorialStep.FirstUpgrade) break;
                // 4. Personal en las estaciones vacías, todas a la vez (el cuello de botella manda: una sola no se nota);
                //    si el beneficio medio no sube, se despiden el mismo día.
                if (Ctx.Tutorial.Step >= TutorialStep.SaveGoal)
                {
                    // Si no hay candidatos para todas las estaciones vacías, se llama al cazatalentos.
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
                // 4b. Refuerzo en el cuello de botella (un segundo trabajador), si sale a cuenta.
                // Como mucho una llamada al cazatalentos por negocio y día de juego (si no, contratar y despedir en bucle se come el dinero).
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
                // 4c. Sobra gente: si despedir al último de una estación con dos o más sube el beneficio, se despide.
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
                // 5. Gerente cuando el negocio da para pagarlo con holgura.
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
            // 6. Mejoras: la que antes se paga sola (niveles sueltos, hasta el próximo hito o máquinas).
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
                Mark(cmd is BuyMachineCommand ? "first_machine" : cmd is BuyShopItemCommand ? "first_shop_item" : "first_upgrade");
                if (cmd is BuyShopItemCommand bought) Mark("shop_" + bought.ItemId);
            }
        }

        /// <summary>El candidato más rápido (a igualdad, el que pide menos).</summary>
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

        /// <summary>Varias compras que el bot evalúa como una sola.</summary>
        private sealed class Batch : ICommand
        {
            public readonly List<ICommand> Commands;
            public Batch(List<ICommand> commands) { Commands = commands; }
        }

        /// <summary>Segundos máximos que el bot acepta para recuperar una mejora.</summary>
        private const double MaxPayback = 1800;
        /// <summary>
        /// El bot no sabe valorar lo que da un gerente (funcionar sin ti y offline), así que imita a la persona:
        /// nombra el primero cuando ya lleva tantos negocios que no llega a todos, si cuesta poco para lo que tiene.
        /// </summary>
        private const int ManagerAfterBusinesses = 5;
        private const double ManagerShare = 0.1;
        private double maxPayback = MaxPayback;

        /// <summary>Ingreso medio/s de las ventas a mano en el negocio más nuevo.</summary>
        private double ManualIncome()
        {
            string id = NewestBusiness();
            if (id == null) return 0;
            double share = Sim.State.Businesses.Count == 1 ? ManualShareFirstBusiness : ManualShare;
            var def = Data.Business(id);
            double perSale = EconomyModel.RevenuePerSale(Data, def, Sim.State.Businesses[id], Sim.State)
                * (1 + Data.Economy.ManualQualityTips[(int)Quality] + ShopModel.TipBonus(Data, Sim.State, id)) - def.UnitCost;
            return share / RoundSeconds(id) * perSale * 0.67;  // cerrado de noche un tercio del día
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
                // Todas las estaciones juntas hasta el siguiente hito común (los multiplicadores de precio se multiplican).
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
            // Artículos del Bazar El Chollo: se valoran igual que una mejora (lo que suben el beneficio, también a mano).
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
            return best == null ? null : ((ICommand, double)?)(best, bestCost);

            void Consider(ICommand cmd, double cost, double gain)
            {
                if (gain <= 0) return;
                double payback = cost / gain;
                if (payback < bestPayback && payback <= maxPayback) { best = cmd; bestCost = cost; bestPayback = payback; }
            }
        }

        /// <summary>Beneficio/s medio de un día de todos los negocios (se evalúa a varias horas del día).</summary>
        private double AverageProfit()
        {
            double total = 0;
            foreach (var kv in Sim.State.Businesses) total += AverageProfit(kv.Key);
            return total;
        }

        /// <summary>Lo mismo para un solo negocio (lo que cambia una mejora suya).</summary>
        private double AverageProfit(string businessId)
        {
            var state = Sim.State;
            var def = Data.Business(businessId);
            var st = state.Businesses[businessId];
            double saved = state.Time, total = 0;
            // Se juzga con un día normal: contratar en plena ola de calor deja la plantilla sobrada el resto de días.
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
            var sb = new System.Text.StringBuilder($"[{(int)Time / 60} min] {Sim.State.Money:0} $ ({Income():0.00}/s) clima {Sim.State.WeatherId}:");
            foreach (var kv in Sim.State.Businesses)
            {
                var def = Data.Business(kv.Key);
                var st = kv.Value;
                var f = EconomyModel.Flow(Data, def, st, Sim.State);
                sb.Append($" {kv.Key}[niv {string.Join("/", st.Stations.ConvertAll(x => x.Level))} pers {st.CountWorkers()} huelga {(int)st.Strike} dem {f.Demand:0.00} cap {f.Capacity:0.00} ing {f.Revenue:0.00} gas {f.Salaries + f.Upkeep:0.00}]");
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

        /// <summary>Partidas que se juegan; cada hito se mide por la mediana (el clima y los candidatos cambian con la semilla).</summary>
        public static readonly ulong[] Seeds = { 1, 2, 3 };
        public const double MaxSeconds = 8 * 3600;
        public const double NetWorthGoal = 1_000_000;

        /// <summary>Mediana del momento de un hito (NaN si en la mayoría de partidas no llega).</summary>
        public static double Median(IList<BalanceBot> runs, string id)
        {
            var t = new List<double>();
            foreach (var b in runs) t.Add(b.Milestones.TryGetValue(id, out double v) ? v : double.PositiveInfinity);
            t.Sort();
            double m = t.Count % 2 == 1 ? t[t.Count / 2] : (t[t.Count / 2 - 1] + t[t.Count / 2]) / 2;
            return double.IsInfinity(m) ? double.NaN : m;
        }

        /// <summary>Objetivos de §6.5 en segundos (ciudad 1), con el hito que los mide.</summary>
        public static readonly (string id, double seconds)[] Targets =
        {
            ("first_sale", 30), ("first_upgrade", 300), ("first_hire", 480), ("open_tacos", 1500),
            ("open_carwash", 3300), ("vehicle_scooter", 3300), ("open_cafe", 6300), ("open_gym", 12600),
            ("first_manager", 12600), ("networth_goal", 5 * 3600),
        };
    }
}
