using System;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Random;
using Lemons.Core.Staff;

namespace Lemons.Core.Simulation
{
    /// <summary>
    /// La plantilla en el tiempo (§8): moral que se mueve hacia su objetivo, huelgas, gerentes,
    /// candidatos que se renuevan cada día y las órdenes del panel de Empleados.
    /// </summary>
    internal sealed class StaffSystem
    {
        private readonly GameSimulation sim;
        private GameData Data => sim.Data;
        private GameState State => sim.State;
        private StaffData S => sim.Data.Staff;

        public StaffSystem(GameSimulation sim) => this.sim = sim;

        /// <summary>Rellena los candidatos de un negocio hasta el número de perfiles de los datos.</summary>
        public static void FillCandidates(GameData data, GameState state, BusinessDef def, BusinessState st)
        {
            if (data.Staff == null) return;
            ulong rng = state.RngState;
            // El primo (tutorial) va aparte: no ocupa ninguno de los perfiles normales.
            while (st.Candidates.FindAll(c => !c.IsCousin).Count < data.Staff.Candidates.PerBusiness)
                st.Candidates.Add(StaffModel.NewCandidate(data, def, ref rng));
            state.RngState = rng;
        }

        private void RenewCandidates(BusinessDef def, BusinessState st)
        {
            // El primo no se va: espera hasta que lo contrates.
            st.Candidates.RemoveAll(c => !c.IsCousin);
            FillCandidates(Data, State, def, st);
        }

        public void Tick(double dt)
        {
            if (S == null) return;
            double day = Data.Economy.SecondsPerGameDay;
            foreach (var kv in State.Businesses)
            {
                var def = Data.Business(kv.Key);
                var st = kv.Value;
                UpdateMorale(st, dt / day);
                UpdateStrike(def, st, dt);
                if (st.Manager != null) ManagerActs(def, st);
            }
            int today = EconomyModel.Day(Data.Economy, State.Time + dt);
            if (today > State.LastStaffDay)
            {
                State.LastStaffDay = today;
                foreach (var kv in State.Businesses)
                {
                    RenewCandidates(Data.Business(kv.Key), kv.Value);
                    State.Reputation = ClampRep(State.Reputation + (int)Math.Round(StaffModel.ReputationPerDay(S, kv.Value)));
                }
            }
        }

        private void UpdateMorale(BusinessState st, double days)
        {
            if (st.Strike == StrikeStatus.Striking)
            {
                // Esperar: la gente se calma poco a poco en la puerta.
                foreach (var w in st.AllWorkers())
                    w.Morale = Math.Min(StaffModel.MoraleCap(S, w), w.Morale + S.Strike.WaitRecoveryPerDay * days);
                return;
            }
            double k = 1 - Math.Exp(-S.Morale.ApproachPerDay * days);
            double team = StaffModel.TeamMoraleSum(S, st);
            foreach (var station in st.Stations)
            foreach (var w in station.Workers)
            {
                double target = StaffModel.MoraleTarget(Data, State, st, w, team);
                w.Morale = Math.Min(StaffModel.MoraleCap(S, w), w.Morale + (target - w.Morale) * k);
            }
        }

        private void UpdateStrike(BusinessDef def, BusinessState st, double dt)
        {
            var cfg = S.Strike;
            double day = Data.Economy.SecondsPerGameDay;
            if (st.Strike == StrikeStatus.Striking)
            {
                if (st.CountWorkers() == 0 || StaffModel.AverageMorale(st) >= cfg.EndMorale) EndStrike(st);
                return;
            }
            if (st.CountWorkers() == 0 || StaffModel.AverageMorale(st) >= cfg.Threshold)
            {
                st.LowMoraleSeconds = 0;
                if (st.Strike == StrikeStatus.Warning) st.Strike = StrikeStatus.None;
                return;
            }
            st.LowMoraleSeconds += dt;
            if (st.Strike == StrikeStatus.None && st.LowMoraleSeconds >= cfg.WarningDays * day - 1e-9)
            {
                st.Strike = StrikeStatus.Warning;
                sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.StrikeWarning));
            }
            else if (st.Strike == StrikeStatus.Warning && st.LowMoraleSeconds >= (cfg.WarningDays + cfg.StrikeDays) * day - 1e-9)
            {
                st.Strike = StrikeStatus.Striking;
                sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.StrikeStarted));
            }
        }

        private void EndStrike(BusinessState st)
        {
            st.Strike = StrikeStatus.None;
            st.LowMoraleSeconds = 0;
            sim.Events.Publish(new StaffEvent(st.Id, StaffEventKind.StrikeEnded));
        }

        /// <summary>El gerente lleva el negocio solo: cubre estaciones vacías y sube sueldos ante un aviso de huelga.</summary>
        private void ManagerActs(BusinessDef def, BusinessState st)
        {
            if (st.Strike == StrikeStatus.Warning)
            {
                double before = st.WageMult;
                st.WageMult = Math.Min(S.Morale.WageMultMax, st.WageMult + S.Strike.RaiseWageStep);
                st.LowMoraleSeconds = 0;
                st.Strike = StrikeStatus.None;
                if (st.WageMult > before) sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.ManagerRaisedWages));
            }
            for (int i = 0; i < st.Stations.Count; i++)
            {
                var station = st.Stations[i];
                if (station.Workers.Count > 0 || station.HasMachine || st.Candidates.Count == 0) continue;
                int best = 0;
                for (int c = 1; c < st.Candidates.Count; c++)
                    if (st.Candidates[c].Speed > st.Candidates[best].Speed) best = c;
                HireAt(def, st, best, i, true);
            }
        }

        // ------------------------------------------------------------ órdenes

        private WorkerState Find(BusinessState st, string id, out StationState station)
        {
            foreach (var s in st.Stations)
                foreach (var w in s.Workers)
                    if (w.Id == id) { station = s; return w; }
            station = null;
            return null;
        }

        private void HireAt(BusinessDef def, BusinessState st, int candidate, int station, bool byManager)
        {
            var w = st.Candidates[candidate];
            st.Candidates.RemoveAt(candidate);
            w.Id = $"w{State.NextWorkerId++}";
            st.Stations[station].Workers.Add(w);
            sim.Events.Publish(new WorkerHiredEvent(def.Id, w.Id, station, byManager));
        }

        public CommandResult Hire(HireCandidateCommand cmd)
        {
            if (!sim.TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            if (cmd.Candidate < 0 || cmd.Candidate >= st.Candidates.Count) return CommandResult.InvalidTarget;
            if (cmd.Station < 0 || cmd.Station >= st.Stations.Count) return CommandResult.InvalidTarget;
            HireAt(def, st, cmd.Candidate, cmd.Station, false);
            return CommandResult.Ok;
        }

        public CommandResult Fire(FireWorkerCommand cmd)
        {
            if (!sim.TryGetBusiness(cmd.BusinessId, out _, out var st)) return CommandResult.InvalidTarget;
            var w = Find(st, cmd.WorkerId, out var station);
            if (w == null) return CommandResult.InvalidTarget;
            station.Workers.Remove(w);
            sim.Events.Publish(new StaffEvent(st.Id, StaffEventKind.WorkerFired));
            return CommandResult.Ok;
        }

        public CommandResult Move(MoveWorkerCommand cmd)
        {
            if (!sim.TryGetBusiness(cmd.BusinessId, out _, out var st)) return CommandResult.InvalidTarget;
            if (cmd.Station < 0 || cmd.Station >= st.Stations.Count) return CommandResult.InvalidTarget;
            var w = Find(st, cmd.WorkerId, out var from);
            if (w == null) return CommandResult.InvalidTarget;
            if (from == st.Stations[cmd.Station]) return CommandResult.AlreadyDone;
            from.Workers.Remove(w);
            st.Stations[cmd.Station].Workers.Add(w);
            return CommandResult.Ok;
        }

        public CommandResult Promote(PromoteManagerCommand cmd)
        {
            if (S == null || !sim.TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            if (st.Manager != null) return CommandResult.AlreadyDone;
            var w = Find(st, cmd.WorkerId, out var station);
            if (w == null) return CommandResult.InvalidTarget;
            double cost = S.Manager.CostByBusiness[def.Id];
            if (State.Money < cost) return CommandResult.NotEnoughMoney;
            State.Money -= cost;
            station.Workers.Remove(w);
            st.Manager = w;
            sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.ManagerPromoted));
            if (!State.PhoneUnlocked)
            {
                State.PhoneUnlocked = true;
                sim.Events.Publish(new PhoneUnlockedEvent());
            }
            return CommandResult.Ok;
        }

        public CommandResult Refresh(RefreshCandidatesCommand cmd)
        {
            if (S == null || !sim.TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            if (State.Money < S.Candidates.HeadhunterCost) return CommandResult.NotEnoughMoney;
            State.Money -= S.Candidates.HeadhunterCost;
            RenewCandidates(def, st);
            sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.CandidatesRefreshed));
            return CommandResult.Ok;
        }

        public CommandResult SetPolicy(SetStaffPolicyCommand cmd)
        {
            if (S == null || !sim.TryGetBusiness(cmd.BusinessId, out _, out var st)) return CommandResult.InvalidTarget;
            if (cmd.WageMult.HasValue)
            {
                if (double.IsNaN(cmd.WageMult.Value)) return CommandResult.InvalidTarget;
                st.WageMult = Math.Max(S.Morale.WageMultMin, Math.Min(S.Morale.WageMultMax, cmd.WageMult.Value));
            }
            if (cmd.Overtime.HasValue) st.Overtime = cmd.Overtime.Value;
            if (cmd.CulturePerk.HasValue) st.CulturePerk = cmd.CulturePerk.Value;
            return CommandResult.Ok;
        }

        /// <summary>Las opciones del portavoz de la huelga (§8.3). "Esperar" no es una orden: basta con no hacer nada.</summary>
        public CommandResult ResolveStrike(ResolveStrikeCommand cmd)
        {
            if (S == null || !sim.TryGetBusiness(cmd.BusinessId, out var def, out var st)) return CommandResult.InvalidTarget;
            if (st.Strike != StrikeStatus.Striking) return CommandResult.InvalidTarget;
            var cfg = S.Strike;
            switch (cmd.Option)
            {
                case StrikeOption.RaiseWages:
                    st.WageMult = Math.Min(S.Morale.WageMultMax, st.WageMult + cfg.RaiseWageStep);
                    Boost(st, cfg.RaiseMoraleBoost);
                    State.Reputation = ClampRep(State.Reputation + cfg.RaiseReputation);
                    EndStrike(st);
                    return CommandResult.Ok;
                case StrikeOption.PizzaParty:
                    if (State.Money < cfg.PizzaCost) return CommandResult.NotEnoughMoney;
                    State.Money -= cfg.PizzaCost;
                    ulong rng = State.RngState;
                    bool works = SeededRng.NextDouble(ref rng) < cfg.PizzaSuccessChance;
                    State.RngState = rng;
                    if (!works)
                    {
                        sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.PizzaFailed));
                        return CommandResult.Failed;
                    }
                    Boost(st, cfg.PizzaMoraleBoost);
                    EndStrike(st);
                    return CommandResult.Ok;
                case StrikeOption.ReplaceWithMachines:
                    double cost = 0;
                    for (int i = 0; i < st.Stations.Count; i++)
                        if (!st.Stations[i].HasMachine) cost += def.Stations[i].MachineCost;
                    if (State.Money < cost) return CommandResult.NotEnoughMoney;
                    State.Money -= cost;
                    foreach (var s in st.Stations) { s.HasMachine = true; s.Workers.Clear(); }
                    State.Reputation = ClampRep(State.Reputation + cfg.ReplaceReputation);
                    EndStrike(st);
                    sim.AddHeadline("news.strike_machines", def.Id);
                    sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.ReplacedByMachines));
                    return CommandResult.Ok;
                default:
                    return CommandResult.InvalidTarget;
            }
        }

        private void Boost(BusinessState st, double amount)
        {
            foreach (var w in st.AllWorkers()) w.Morale = Math.Min(StaffModel.MoraleCap(S, w), w.Morale + amount);
        }

        /// <summary>El primo aparece pidiendo trabajo (tutorial, §15).</summary>
        public void OfferCousin(string businessId)
        {
            if (S == null || !sim.TryGetBusiness(businessId, out var def, out var st)) return;
            if (st.Candidates.Exists(c => c.IsCousin)) return;
            ulong rng = State.RngState;
            st.Candidates.Insert(0, StaffModel.Cousin(Data, def, ref rng));
            State.RngState = rng;
            sim.Events.Publish(new StaffEvent(def.Id, StaffEventKind.CousinArrived));
        }

        private static int ClampRep(int r) => Math.Max(-100, Math.Min(100, r));
    }
}
