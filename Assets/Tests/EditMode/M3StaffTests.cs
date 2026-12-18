using System.Collections.Generic;
using System.Linq;
using Lemons.Core;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Simulation;
using Lemons.Core.Staff;
using Lemons.Core.Tutorial;
using NUnit.Framework;

namespace Lemons.Tests
{
    /// <summary>M3 (§8, §3.1): candidatos, contratación, moral, huelga, máquinas y gerentes.</summary>
    public class M3StaffTests
    {
        private const string L = "lemonade";
        private static double Day => TestData.Load().Economy.SecondsPerGameDay;

        private static GameSimulation Sim(ulong seed = 3) => TestData.NewSim(seed);
        private static BusinessState B(GameSimulation sim) => sim.State.Businesses[L];

        /// <summary>Contrata a los tres primeros candidatos, uno por estación.</summary>
        private static void HireThree(GameSimulation sim)
        {
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(CommandResult.Ok, sim.Execute(new HireCandidateCommand { BusinessId = L, Candidate = 0, Station = i }));
        }

        /// <summary>Trabajadores sin rasgo ni sorpresas para medir efectos concretos.</summary>
        private static void HirePlain(GameSimulation sim, int speed = 3, double morale = 70)
        {
            for (int i = 0; i < 3; i++) sim.Execute(new HireWorkerCommand { BusinessId = L, Station = i, Speed = speed, Morale = morale });
        }

        private static double Capacity(GameSimulation sim) =>
            EconomyModel.BusinessCapacity(sim.Data, sim.Data.Business(L), B(sim), out _);

        // ---------------------------------------------------------------- candidatos

        [Test]
        public void NewGameHasThreeCandidatesWithValidStats()
        {
            var b = B(Sim());
            Assert.AreEqual(3, b.Candidates.Count);
            foreach (var c in b.Candidates)
            {
                Assert.That(c.Speed, Is.InRange(1, 5));
                Assert.That(c.Kindness, Is.InRange(1, 5));
                Assert.That(c.Honesty, Is.InRange(1, 5));
                Assert.IsNotNull(TestData.Load().Staff.Trait(c.TraitId), "Cada candidato tiene un rasgo de los datos");
                Assert.AreNotEqual("family", c.TraitId, "El rasgo del primo no sale a sorteo");
                Assert.Greater(c.SalaryPerDay, 0);
                Assert.IsFalse(string.IsNullOrEmpty(c.Name));
            }
        }

        [Test]
        public void CandidatesAreDeterministicPerSeed()
        {
            var a = B(Sim(42)).Candidates.Select(c => c.Name + c.Speed + c.TraitId + c.SalaryPerDay);
            var b = B(Sim(42)).Candidates.Select(c => c.Name + c.Speed + c.TraitId + c.SalaryPerDay);
            CollectionAssert.AreEqual(a.ToList(), b.ToList());
        }

        [Test]
        public void CandidatesRenewEachDay()
        {
            var sim = Sim();
            var before = B(sim).Candidates.Select(c => c.Look).ToList();
            sim.Advance(Day + 0.2);
            var after = B(sim).Candidates.Select(c => c.Look).ToList();
            Assert.AreEqual(3, after.Count);
            CollectionAssert.AreNotEqual(before, after);
        }

        [Test]
        public void HeadhunterCostsMoneyAndRenews()
        {
            var sim = Sim();
            Assert.AreEqual(CommandResult.NotEnoughMoney, sim.Execute(new RefreshCandidatesCommand { BusinessId = L }));
            sim.State.Money = 100;
            var before = B(sim).Candidates.Select(c => c.Look).ToList();
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new RefreshCandidatesCommand { BusinessId = L }));
            Assert.AreEqual(100 - sim.Data.Staff.Candidates.HeadhunterCost, sim.State.Money, 1e-9);
            CollectionAssert.AreNotEqual(before, B(sim).Candidates.Select(c => c.Look).ToList());
        }

        // ---------------------------------------------------------------- contratar, mover, despedir

        [Test]
        public void HiringMovesCandidateToStationWithUniqueId()
        {
            var sim = Sim();
            var hired = new List<WorkerHiredEvent>();
            sim.Events.Subscribe<WorkerHiredEvent>(hired.Add);
            var name = B(sim).Candidates[1].Name;
            sim.Execute(new HireCandidateCommand { BusinessId = L, Candidate = 1, Station = 2 });
            sim.Execute(new HireCandidateCommand { BusinessId = L, Candidate = 0, Station = 2 });
            Assert.AreEqual(1, B(sim).Candidates.Count);
            Assert.AreEqual(2, B(sim).Stations[2].Workers.Count);
            Assert.AreEqual(name, B(sim).Stations[2].Workers[0].Name);
            Assert.AreEqual(2, hired.Count);
            Assert.AreNotEqual(hired[0].WorkerId, hired[1].WorkerId);
        }

        [Test]
        public void HireRejectsBadIndexes()
        {
            var sim = Sim();
            Assert.AreEqual(CommandResult.InvalidTarget, sim.Execute(new HireCandidateCommand { BusinessId = L, Candidate = 9, Station = 0 }));
            Assert.AreEqual(CommandResult.InvalidTarget, sim.Execute(new HireCandidateCommand { BusinessId = L, Candidate = 0, Station = 7 }));
        }

        [Test]
        public void MoveAndFireWorkers()
        {
            var sim = Sim();
            HireThree(sim);
            string id = B(sim).Stations[0].Workers[0].Id;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new MoveWorkerCommand { BusinessId = L, WorkerId = id, Station = 1 }));
            Assert.AreEqual(0, B(sim).Stations[0].Workers.Count);
            Assert.AreEqual(2, B(sim).Stations[1].Workers.Count);
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new FireWorkerCommand { BusinessId = L, WorkerId = id }));
            Assert.AreEqual(2, B(sim).CountWorkers());
            Assert.AreEqual(CommandResult.InvalidTarget, sim.Execute(new FireWorkerCommand { BusinessId = L, WorkerId = id }));
        }

        // ---------------------------------------------------------------- el negocio funciona solo

        [Test]
        public void BusinessRunsOnItsOwnWithStaff()
        {
            // Criterio de M3: con una persona por estación el puesto vende sin que el jugador haga nada.
            var sim = Sim();
            HirePlain(sim);
            sim.State.Time = 4 * 37.5; // 10:00
            double before = sim.State.Money;
            sim.Advance(300);
            Assert.Greater(B(sim).LifetimeSales, 10);
            Assert.Greater(sim.State.Money, before, "Gana más de lo que cuesta la plantilla");
        }

        [Test]
        public void EmptyStationsAreCoveredByColleagues()
        {
            var sim = Sim();
            Assert.AreEqual(0, Capacity(sim), "Sin nadie no hay capacidad");
            sim.Execute(new HireWorkerCommand { BusinessId = L, Station = 0 });
            double one = Capacity(sim);
            Assert.Greater(one, 0, "Con una sola persona el negocio ya funciona algo");
            sim.Execute(new HireWorkerCommand { BusinessId = L, Station = 1 });
            sim.Execute(new HireWorkerCommand { BusinessId = L, Station = 2 });
            Assert.Greater(Capacity(sim), one * 2);
        }

        [Test]
        public void MachineWorksAloneAndMultiplies()
        {
            var sim = Sim();
            HirePlain(sim);
            double withPeople = Capacity(sim);
            foreach (var s in B(sim).Stations) { s.Workers.Clear(); s.HasMachine = true; }
            Assert.Greater(Capacity(sim), 0, "Las máquinas trabajan sin nadie");
            HirePlain(sim);
            Assert.Greater(Capacity(sim), withPeople * 2, "Máquina + personas va mucho más rápido");
        }

        [Test]
        public void OvertimeAddsCapacityButCostsMorale()
        {
            var sim = Sim();
            HirePlain(sim);
            var w = B(sim).Stations[0].Workers[0];
            double cap = Capacity(sim);
            double target = StaffModel.MoraleTarget(sim.Data, sim.State, B(sim), w);
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, Overtime = true });
            Assert.AreEqual(cap * sim.Data.Staff.Work.OvertimeCapacityMult, Capacity(sim), 1e-9);
            Assert.AreEqual(target - sim.Data.Staff.Morale.OvertimePenalty, StaffModel.MoraleTarget(sim.Data, sim.State, B(sim), w), 1e-9);
        }

        // ---------------------------------------------------------------- sueldos y rasgos

        [Test]
        public void WagePolicyScalesSalariesAndIsClamped()
        {
            var sim = Sim();
            HirePlain(sim);
            var s = sim.Data.Staff;
            double baseCost = StaffModel.CostsPerDay(s, B(sim));
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, WageMult = 1.5 });
            Assert.AreEqual(baseCost * 1.5, StaffModel.CostsPerDay(s, B(sim)), 1e-9);
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, WageMult = 99 });
            Assert.AreEqual(s.Morale.WageMultMax, B(sim).WageMult);
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, WageMult = 0 });
            Assert.AreEqual(s.Morale.WageMultMin, B(sim).WageMult);
        }

        [Test]
        public void EternalInternIsFreeButMoraleCapped()
        {
            var sim = Sim();
            sim.Execute(new HireWorkerCommand { BusinessId = L, Station = 0, Morale = 90 });
            var w = B(sim).Stations[0].Workers[0];
            w.TraitId = "eternal_intern";
            Assert.AreEqual(0, StaffModel.WorkerSalaryPerDay(sim.Data.Staff, B(sim), w));
            sim.Advance(Day * 2);
            Assert.LessOrEqual(w.Morale, 40 + 1e-9);
        }

        [Test]
        public void ExcelNinjaLowersEveryonesSalary()
        {
            var sim = Sim();
            HirePlain(sim);
            double before = StaffModel.CostsPerDay(sim.Data.Staff, B(sim));
            B(sim).Stations[0].Workers[0].TraitId = "excel_ninja";
            Assert.AreEqual(before * 0.9, StaffModel.CostsPerDay(sim.Data.Staff, B(sim)), 1e-9);
        }

        [Test]
        public void InfluencerBringsCustomersAndCoachLiftsTeam()
        {
            var sim = Sim();
            HirePlain(sim);
            var b = B(sim);
            var def = sim.Data.Business(L);
            sim.State.Time = 4 * 37.5;
            double demand = EconomyModel.Demand(sim.Data, def, b, sim.State);
            double teammate = StaffModel.MoraleTarget(sim.Data, sim.State, b, b.Stations[1].Workers[0]);
            b.Stations[0].Workers[0].TraitId = "influencer";
            Assert.AreEqual(demand * 1.15, EconomyModel.Demand(sim.Data, def, b, sim.State), 1e-9);
            b.Stations[0].Workers[0].TraitId = "motivational_coach";
            Assert.AreEqual(teammate + 10, StaffModel.MoraleTarget(sim.Data, sim.State, b, b.Stations[1].Workers[0]), 1e-9);
        }

        [Test]
        public void HonestyAndKindnessChangeTheTill()
        {
            var sim = Sim();
            HirePlain(sim);
            var s = sim.Data.Staff;
            foreach (var w in B(sim).AllWorkers()) { w.Honesty = 5; w.Kindness = 3; }
            Assert.AreEqual(1.0, StaffModel.CashMult(s, B(sim)), 1e-9);
            foreach (var w in B(sim).AllWorkers()) w.Honesty = 1;
            Assert.AreEqual(1 - 4 * s.Work.LossPerDishonestPoint, StaffModel.CashMult(s, B(sim)), 1e-9);
            foreach (var w in B(sim).AllWorkers()) { w.Honesty = 5; w.Kindness = 5; }
            Assert.AreEqual(1 + 2 * s.Work.TipPerKindPoint, StaffModel.CashMult(s, B(sim)), 1e-9);
        }

        [Test]
        public void ReformedSharkAddsReputationDaily()
        {
            var sim = Sim();
            HirePlain(sim);
            B(sim).Stations[0].Workers[0].TraitId = "reformed_shark";
            sim.Advance(Day * 3 + 0.2);
            Assert.AreEqual(3, sim.State.Reputation);
        }

        // ---------------------------------------------------------------- moral

        [Test]
        public void MoraleMovesTowardTarget()
        {
            var sim = Sim();
            HirePlain(sim, morale: 90);
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, WageMult = 0.8 }); // objetivo 60 − 20 = 40
            var w = B(sim).Stations[0].Workers[0];
            sim.Advance(Day / 4);
            Assert.Less(w.Morale, 90);
            Assert.Greater(w.Morale, 40);
            sim.Advance(Day * 5);
            Assert.AreEqual(40, w.Morale, 1.0);
        }

        [Test]
        public void CulturePerkRaisesMoraleAndCostsMoney()
        {
            var sim = Sim();
            HirePlain(sim);
            var w = B(sim).Stations[0].Workers[0];
            double target = StaffModel.MoraleTarget(sim.Data, sim.State, B(sim), w);
            double cost = StaffModel.CostsPerDay(sim.Data.Staff, B(sim));
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, CulturePerk = true });
            Assert.AreEqual(target + sim.Data.Staff.Morale.CulturePerkBonus, StaffModel.MoraleTarget(sim.Data, sim.State, B(sim), w), 1e-9);
            Assert.AreEqual(cost + 3 * sim.Data.Staff.Morale.CulturePerkCostPerWorkerPerDay, StaffModel.CostsPerDay(sim.Data.Staff, B(sim)), 1e-9);
        }

        // ---------------------------------------------------------------- huelga (§8.3)

        /// <summary>Sueldos por los suelos y a esperar: aviso al día, huelga al siguiente.</summary>
        private static List<StaffEventKind> ProvokeStrike(GameSimulation sim)
        {
            var events = new List<StaffEventKind>();
            sim.Events.Subscribe<StaffEvent>(e => events.Add(e.Kind));
            HirePlain(sim, morale: 15);
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, WageMult = 0.5 }); // objetivo 60 − 50 = 10
            sim.Advance(Day * 0.5);
            Assert.AreEqual(StrikeStatus.None, B(sim).Strike);
            sim.Advance(Day * 0.6);
            Assert.AreEqual(StrikeStatus.Warning, B(sim).Strike, "Un día entero con la moral por debajo de 20: aviso");
            sim.Advance(Day);
            Assert.AreEqual(StrikeStatus.Striking, B(sim).Strike, "Otro día igual: huelga");
            return events;
        }

        [Test]
        public void StrikeCanBeProvokedAndResolvedByRaisingWages()
        {
            // Criterio de M3: una huelga se provoca y se resuelve en una prueba.
            var sim = Sim();
            var events = ProvokeStrike(sim);
            CollectionAssert.AreEqual(new[] { StaffEventKind.StrikeWarning, StaffEventKind.StrikeStarted }, events);
            Assert.AreEqual(0, Capacity(sim), "En huelga el negocio se para");
            Assert.AreEqual(0, StaffModel.CostsPerDay(sim.Data.Staff, B(sim)), "A los huelguistas no se les paga");
            double moraleBefore = StaffModel.AverageMorale(B(sim));
            int rep = sim.State.Reputation;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ResolveStrikeCommand { BusinessId = L, Option = StrikeOption.RaiseWages }));
            Assert.AreEqual(StrikeStatus.None, B(sim).Strike);
            Assert.AreEqual(0.75, B(sim).WageMult, 1e-9);
            Assert.Greater(StaffModel.AverageMorale(B(sim)), moraleBefore + 20);
            Assert.Greater(sim.State.Reputation, rep);
            Assert.Greater(Capacity(sim), 0);
            Assert.Contains(StaffEventKind.StrikeEnded, events);
        }

        [Test]
        public void PizzaPartyUsuallyFailsButAlwaysCosts()
        {
            int fails = 0;
            for (ulong seed = 1; seed <= 5; seed++)
            {
                var sim = Sim(seed);
                ProvokeStrike(sim);
                sim.State.Money = 10000;
                int tries = 0;
                while (B(sim).Strike == StrikeStatus.Striking && tries < 60)
                {
                    double money = sim.State.Money;
                    var r = sim.Execute(new ResolveStrikeCommand { BusinessId = L, Option = StrikeOption.PizzaParty });
                    Assert.AreEqual(money - sim.Data.Staff.Strike.PizzaCost, sim.State.Money, 1e-9, "La pizza se paga siempre");
                    if (r == CommandResult.Failed) fails++;
                    tries++;
                }
                Assert.AreEqual(StrikeStatus.None, B(sim).Strike, "Al final alguna pizza convence");
            }
            Assert.Greater(fails, 0, "Con un 30 % de éxito lo normal es fallar alguna vez");
        }

        [Test]
        public void ReplacingWithMachinesFiresEveryoneAndHurtsReputation()
        {
            var sim = Sim();
            ProvokeStrike(sim);
            sim.State.Money = 10000;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ResolveStrikeCommand { BusinessId = L, Option = StrikeOption.ReplaceWithMachines }));
            Assert.AreEqual(0, B(sim).CountWorkers());
            Assert.IsTrue(B(sim).Stations.All(s => s.HasMachine));
            Assert.AreEqual(sim.Data.Staff.Strike.ReplaceReputation, sim.State.Reputation);
            Assert.Greater(Capacity(sim), 0);
        }

        [Test]
        public void WaitingEndsTheStrikeEventually()
        {
            var sim = Sim();
            ProvokeStrike(sim);
            sim.Advance(Day * 2);
            Assert.AreNotEqual(StrikeStatus.Striking, B(sim).Strike);
        }

        [Test]
        public void ResolveIsRejectedWithoutStrike()
        {
            var sim = Sim();
            HirePlain(sim);
            Assert.AreEqual(CommandResult.InvalidTarget, sim.Execute(new ResolveStrikeCommand { BusinessId = L, Option = StrikeOption.RaiseWages }));
        }

        // ---------------------------------------------------------------- gerentes

        [Test]
        public void PromotingToManagerCostsAndRemovesFromStation()
        {
            var sim = Sim();
            HireThree(sim);
            string id = B(sim).Stations[1].Workers[0].Id;
            Assert.AreEqual(CommandResult.NotEnoughMoney, sim.Execute(new PromoteManagerCommand { BusinessId = L, WorkerId = id }));
            double cost = sim.Data.Staff.Manager.CostByBusiness[L];
            sim.State.Money = cost + 5;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new PromoteManagerCommand { BusinessId = L, WorkerId = id }));
            Assert.AreEqual(5, sim.State.Money, 1e-9);
            Assert.AreEqual(id, B(sim).Manager.Id);
            Assert.AreEqual(0, B(sim).Stations[1].Workers.Count);
            Assert.AreEqual(CommandResult.AlreadyDone, sim.Execute(new PromoteManagerCommand { BusinessId = L, WorkerId = B(sim).Stations[0].Workers[0].Id }));
        }

        [Test]
        public void ManagerFillsEmptyStationsFromCandidates()
        {
            var sim = Sim();
            HireThree(sim);
            sim.State.Money = 1e6;
            sim.Advance(Day + 0.2); // candidatos nuevos
            sim.Execute(new PromoteManagerCommand { BusinessId = L, WorkerId = B(sim).Stations[2].Workers[0].Id });
            sim.Advance(0.2);
            Assert.AreEqual(1, B(sim).Stations[2].Workers.Count, "El gerente contrata a alguien para el hueco");
        }

        [Test]
        public void ManagerHeadsOffStrikeByRaisingWages()
        {
            var sim = Sim();
            var events = new List<StaffEventKind>();
            sim.Events.Subscribe<StaffEvent>(e => events.Add(e.Kind));
            HirePlain(sim, morale: 15);
            HirePlain(sim, morale: 15);
            sim.State.Money = 1e6;
            sim.Execute(new PromoteManagerCommand { BusinessId = L, WorkerId = B(sim).Stations[0].Workers[0].Id });
            sim.Execute(new SetStaffPolicyCommand { BusinessId = L, WageMult = 0.5 });
            sim.Advance(Day * 3);
            Assert.AreNotEqual(StrikeStatus.Striking, B(sim).Strike);
            Assert.Contains(StaffEventKind.ManagerRaisedWages, events);
            Assert.Greater(B(sim).WageMult, 0.5);
        }

        [Test]
        public void ManagerSalaryIsCounted()
        {
            var sim = Sim();
            HirePlain(sim);
            HirePlain(sim);
            double before = StaffModel.CostsPerDay(sim.Data.Staff, B(sim));
            var w = B(sim).Stations[0].Workers[0];
            sim.State.Money = 1e6;
            sim.Execute(new PromoteManagerCommand { BusinessId = L, WorkerId = w.Id });
            double expected = before - w.SalaryPerDay + w.SalaryPerDay * sim.Data.Staff.Manager.SalaryMult;
            Assert.AreEqual(expected, StaffModel.CostsPerDay(sim.Data.Staff, B(sim)), 1e-9);
        }

        // ---------------------------------------------------------------- tutorial y datos

        [Test]
        public void CousinAppearsAfterFirstUpgradeAndStaysUntilHired()
        {
            var ctx = GameContext.NewGame(TestData.Load(), 5, null);
            ctx.Sim.State.TutorialStep = (int)TutorialStep.FirstUpgrade;
            ctx.Sim.State.Money = 100;
            ctx.Sim.Execute(new BuyLevelCommand { BusinessId = L, Station = 0 });
            Assert.AreEqual(TutorialStep.FirstHire, ctx.Tutorial.Step);
            var b = ctx.Sim.State.Businesses[L];
            Assert.AreEqual(4, b.Candidates.Count);
            Assert.IsTrue(b.Candidates[0].IsCousin);
            ctx.Sim.Advance(Day + 0.2);
            Assert.IsTrue(b.Candidates.Exists(c => c.IsCousin), "El primo no se va al renovar candidatos");
            Assert.AreEqual(4, b.Candidates.Count);
        }

        [Test]
        public void StaffDataIsComplete()
        {
            var s = TestData.Load().Staff;
            Assert.GreaterOrEqual(s.Traits.Count, 25, "§8.1: unos 25 rasgos");
            Assert.GreaterOrEqual(s.Names.Count, 20);
            Assert.AreEqual(3, s.Candidates.PerBusiness, "§8.4: 3 perfiles por negocio");
            Assert.AreEqual(20, s.Strike.Threshold, "§8.3: umbral de huelga 20");
            Assert.AreEqual(0.3, s.Strike.PizzaSuccessChance, 1e-9, "§8.3: la pizza falla el 70 %");
        }

        [Test]
        public void TenMinuteScriptStillWorksWithHiredCandidates()
        {
            // Los sueldos de la plantilla no deben hundir el puesto: con tres candidatos y 10 min de juego se gana dinero.
            var sim = Sim(7);
            sim.State.Time = 4 * 37.5;
            HirePlain(sim);
            sim.Advance(600);
            Assert.Greater(sim.State.Money, 0);
        }
    }
}
