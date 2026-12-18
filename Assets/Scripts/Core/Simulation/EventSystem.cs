using System;
using System.Collections.Generic;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Random;
using Lemons.Core.Staff;

namespace Lemons.Core.Simulation
{
    /// <summary>Motor de eventos, dilemas morales, modificadores temporales y periódico (§9.2).</summary>
    public sealed class EventSystem
    {
        private readonly GameSimulation sim;
        private GameData Data => sim.Data;
        private GameState State => sim.State;
        private EventsData Cfg => sim.Data.Events;
        private double pollAccumulator;

        public EventSystem(GameSimulation sim) => this.sim = sim;

        public static double DemandMult(GameState g, string businessId)
        {
            if (g?.Modifiers == null || g.Modifiers.Count == 0) return 1.0;
            double m = 1.0;
            for (int i = 0; i < g.Modifiers.Count; i++)
            {
                var mod = g.Modifiers[i];
                if (mod.RemainingSeconds <= 0) continue;
                if (string.IsNullOrEmpty(mod.BusinessId) || mod.BusinessId == businessId)
                    m *= mod.DemandMult;
            }
            return Math.Max(0.2, Math.Min(3.0, m));
        }

        public static bool HasWorkerTrait(GameState g, string traitId)
        {
            if (string.IsNullOrEmpty(traitId) || g?.Businesses == null) return false;
            foreach (var b in g.Businesses.Values)
            {
                if (b.Manager != null && b.Manager.TraitId == traitId) return true;
                for (int i = 0; i < b.Stations.Count; i++)
                {
                    var ws = b.Stations[i].Workers;
                    for (int j = 0; j < ws.Count; j++)
                        if (ws[j].TraitId == traitId) return true;
                }
            }
            return false;
        }

        public static double PreviewMoneyDelta(GameState g, EventOptionDef opt)
        {
            if (opt == null) return 0;
            bool exempt = !string.IsNullOrEmpty(opt.FineExemptTrait) && HasWorkerTrait(g, opt.FineExemptTrait);
            double delta = opt.MoneyDelta;
            if (opt.MoneyFraction != 0)
            {
                double mag = Math.Abs(Math.Max(0, g.Money) * opt.MoneyFraction);
                if (opt.MoneyMin > 0) mag = Math.Max(opt.MoneyMin, mag);
                if (opt.MoneyMax > 0) mag = Math.Min(opt.MoneyMax, mag);
                delta += opt.MoneyFraction > 0 ? mag : -mag;
            }
            if (exempt && delta < 0) return 0;
            return delta;
        }

        public static bool CanPickOption(GameData d, GameState g, EventOptionDef opt)
        {
            if (opt == null) return false;
            if (opt.Shady)
            {
                var tier = EconomyModel.ReputationTierOf(d.Economy, g.Reputation);
                if (tier != null && !tier.AllowShady) return false;
            }
            if (opt.GambleChance > 0 && g.Money < 1) return false;
            return true;
        }

        public EventDef ActiveDefinition()
        {
            if (State.Pending == null) return null;
            if (State.Pending.IsSabotage) return Data.Rival?.FindSabotage(State.Pending.EventId);
            return Cfg?.Find(State.Pending.EventId);
        }

        public void Tick(double dt)
        {
            TickModifiers(dt);
            CheckNewDayNewspaper();
            if (Cfg == null || Cfg.Events.Count == 0) return;

            if (State.NextEventAt <= 0)
                State.NextEventAt = Cfg.FirstEventSeconds;

            if (State.Pending != null || State.Time < State.NextEventAt) return;

            pollAccumulator += dt;
            if (pollAccumulator < 15.0) return;
            double stepMinutes = pollAccumulator / 60.0;
            pollAccumulator = 0;

            double chance = 1.0 - Math.Pow(1.0 - Cfg.TriggerChancePerMinute, stepMinutes);
            ulong rng = State.RngState;
            bool roll = SeededRng.NextDouble(ref rng) < chance;
            State.RngState = rng;
            if (!roll) return;

            var chosen = PickEligibleEvent();
            if (chosen == null)
            {
                State.NextEventAt = State.Time + 60.0;
                return;
            }
            OpenDilemma(chosen.Id, false);
        }

        public bool Trigger(string eventId, bool isSabotage = false)
        {
            var def = isSabotage ? Data.Rival?.FindSabotage(eventId) : Cfg?.Find(eventId);
            if (def == null) return false;
            OpenDilemma(def.Id, isSabotage);
            return true;
        }

        internal void OpenDilemma(string eventId, bool isSabotage)
        {
            State.Pending = new PendingDilemma { EventId = eventId, IsSabotage = isSabotage, CreatedAt = State.Time };
            if (!isSabotage && Cfg != null)
                State.NextEventAt = State.Time + Cfg.CooldownSeconds;
            sim.Events.Publish(new DilemmaEvent(eventId, isSabotage));
        }

        public CommandResult Resolve(ResolveEventCommand cmd)
        {
            if (State.Pending == null) return CommandResult.InvalidTarget;
            var def = ActiveDefinition();
            if (def == null) { State.Pending = null; return CommandResult.InvalidTarget; }
            if (cmd.Option < 0 || cmd.Option >= def.Options.Count) return CommandResult.InvalidTarget;
            var opt = def.Options[cmd.Option];
            if (!CanPickOption(Data, State, opt)) return CommandResult.Locked;

            bool isSabotage = State.Pending.IsSabotage;
            double moneyDelta = 0;
            string headline = opt.HeadlineKey;

            if (opt.GambleChance > 0)
            {
                double stake = Math.Max(0, State.Money) * opt.GambleStakeFraction;
                if (opt.GambleMaxStake > 0) stake = Math.Min(opt.GambleMaxStake, stake);
                ulong rng = State.RngState;
                bool won = SeededRng.NextDouble(ref rng) < opt.GambleChance;
                State.RngState = rng;
                moneyDelta = won ? stake : -stake;
                if (!won && !string.IsNullOrEmpty(opt.FailHeadlineKey)) headline = opt.FailHeadlineKey;
            }
            else
            {
                moneyDelta = PreviewMoneyDelta(State, opt);
            }

            if (moneyDelta >= 0)
            {
                State.Money += moneyDelta;
                State.TotalEarned += moneyDelta;
                State.DayProfit += moneyDelta;
            }
            else
            {
                double paid = Math.Min(Math.Max(0, State.Money), -moneyDelta);
                State.Money -= paid;
                State.DayProfit -= paid;
                moneyDelta = -paid;
            }

            if (opt.ReputationDelta != 0)
                State.Reputation = Math.Max(-100, Math.Min(100, State.Reputation + opt.ReputationDelta));

            if (opt.MoraleDelta != 0)
            {
                foreach (var b in State.Businesses.Values)
                    foreach (var w in b.AllWorkers())
                        w.Morale = Math.Max(0, Math.Min(StaffModel.MoraleCap(Data.Staff, w), w.Morale + opt.MoraleDelta));
            }

            if (opt.DemandSeconds > 0 && Math.Abs(opt.DemandMult - 1.0) > 1e-6)
            {
                State.Modifiers.Add(new TimedModifier
                {
                    SourceId = def.Id,
                    BusinessId = opt.DemandBusiness ?? "",
                    DemandMult = opt.DemandMult,
                    RemainingSeconds = opt.DemandSeconds,
                });
            }

            if (!string.IsNullOrEmpty(opt.SetFlag) && !State.Flags.Contains(opt.SetFlag))
                State.Flags.Add(opt.SetFlag);

            if (opt.FireOneWorker)
                FireOneNonCousinWorker();

            if (!string.IsNullOrEmpty(headline))
                AddHeadline(headline, opt.DemandBusiness ?? "");

            if (!isSabotage && !State.ShownEvents.Contains(def.Id))
                State.ShownEvents.Add(def.Id);

            State.Pending = null;
            if (!isSabotage && Cfg != null)
                State.NextEventAt = Math.Max(State.NextEventAt, State.Time + Cfg.CooldownSeconds);

            sim.Events.Publish(new DilemmaResolvedEvent(def.Id, opt.Id, isSabotage, moneyDelta, opt.ReputationDelta));
            return CommandResult.Ok;
        }

        public void AddHeadline(string key, string arg = "")
        {
            if (string.IsNullOrEmpty(key)) return;
            int day = EconomyModel.Day(Data.Economy, State.Time) + 1;
            var entry = new NewspaperEntry { Day = day, Key = key, Arg = arg ?? "" };
            State.Headlines.Add(entry);
            int cap = Cfg != null ? Cfg.MaxHeadlines : 50;
            while (State.Headlines.Count > cap) State.Headlines.RemoveAt(0);
            sim.Events.Publish(new HeadlineAddedEvent(entry));
        }

        private void CheckNewDayNewspaper()
        {
            int day = EconomyModel.Day(Data.Economy, State.Time);
            if (day <= State.LastNewspaperDay) return;
            if (State.Headlines.Count == 0) { State.LastNewspaperDay = day; return; }
            sim.Events.Publish(new NewspaperReadyEvent(day));
        }

        private void TickModifiers(double dt)
        {
            for (int i = State.Modifiers.Count - 1; i >= 0; i--)
            {
                State.Modifiers[i].RemainingSeconds -= dt;
                if (State.Modifiers[i].RemainingSeconds <= 0)
                    State.Modifiers.RemoveAt(i);
            }
        }

        private EventDef PickEligibleEvent()
        {
            int day = EconomyModel.Day(Data.Economy, State.Time) + 1;
            double nw = sim.NetWorth();
            var tier = EconomyModel.ReputationTierOf(Data.Economy, State.Reputation);
            double inspMult = tier != null ? tier.InspectionMult : 1.0;
            if (State.Flags.Contains("tax_haven")) inspMult *= 1.5;

            var eligible = new List<EventDef>();
            var weights = new List<double>();
            double total = 0;

            for (int i = 0; i < Cfg.Events.Count; i++)
            {
                var e = Cfg.Events[i];
                if (!IsEligible(e, day, nw)) continue;
                double w = e.Weight * (e.IsInspection ? inspMult : 1.0);
                if (w <= 0) continue;
                eligible.Add(e);
                weights.Add(w);
                total += w;
            }
            if (eligible.Count == 0 || total <= 0) return null;

            ulong rng = State.RngState;
            double roll = SeededRng.NextDouble(ref rng) * total;
            State.RngState = rng;
            for (int i = 0; i < eligible.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0) return eligible[i];
            }
            return eligible[eligible.Count - 1];
        }

        public bool IsEligible(EventDef e, int day, double netWorth)
        {
            if (e.Once && State.ShownEvents.Contains(e.Id)) return false;
            if (day < e.MinDay) return false;
            if (State.Money < e.MinMoney) return false;
            if (netWorth < e.MinNetWorth) return false;
            if (State.Reputation < e.MinReputation || State.Reputation > e.MaxReputation) return false;
            if (!string.IsNullOrEmpty(e.RequiresBusiness) && !State.Businesses.ContainsKey(e.RequiresBusiness)) return false;
            if (!string.IsNullOrEmpty(e.RequiresDistrict) && !State.Districts.Contains(e.RequiresDistrict)) return false;
            if (e.RequiresStaff && !AnyWorker()) return false;
            return true;
        }

        private bool AnyWorker()
        {
            foreach (var b in State.Businesses.Values)
                if (b.CountWorkers() > 0) return true;
            return false;
        }

        private void FireOneNonCousinWorker()
        {
            foreach (var b in State.Businesses.Values)
                for (int s = 0; s < b.Stations.Count; s++)
                {
                    var ws = b.Stations[s].Workers;
                    for (int i = ws.Count - 1; i >= 0; i--)
                        if (!ws[i].IsCousin) { ws.RemoveAt(i); return; }
                }
        }
    }
}
