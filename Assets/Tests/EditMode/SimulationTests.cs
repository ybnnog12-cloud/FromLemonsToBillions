using Lemons.Core;
using Lemons.Core.Economy;
using Lemons.Core.Simulation;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class SimulationTests
    {
        [Test]
        public void NewGameStartsWithLemonadeOnly()
        {
            var sim = TestData.NewSim();
            Assert.AreEqual(1, sim.State.Businesses.Count);
            Assert.IsTrue(sim.State.Businesses.ContainsKey("lemonade"));
            Assert.AreEqual(0, sim.State.Money);
        }

        [Test]
        public void ManualSaleEarnsTicketPlusTip()
        {
            var sim = TestData.NewSim();
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Perfect }));
            Assert.AreEqual(1.0 * (1 + sim.Data.Economy.ManualQualityTips[(int)ManualQuality.Perfect]) - sim.Data.Business("lemonade").UnitCost, sim.State.Money, 1e-9);
        }

        [Test]
        public void SkippedManualSaleHasNoTip()
        {
            var sim = TestData.NewSim();
            sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Skipped });
            Assert.AreEqual(1.0 - sim.Data.Business("lemonade").UnitCost, sim.State.Money, 1e-9);
        }

        [Test]
        public void ManualWorkGrantsBossTouchUpToCap()
        {
            var sim = TestData.NewSim();
            for (int i = 0; i < 10; i++) sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Good });
            Assert.AreEqual(sim.Data.Economy.BossTouchMaxSeconds, sim.State.Businesses["lemonade"].BossTouch, 1e-9);
        }

        [Test]
        public void BossTouchBoostsIncomeAndExpires()
        {
            var sim = TestData.NewSim();
            var st = sim.State.Businesses["lemonade"];
            st.BossTouch = 1.0;
            Assert.AreEqual(1.5, EconomyModel.BossTouchMult(sim.Data.Economy, st), 1e-9);
            sim.Advance(1.05);
            Assert.AreEqual(0, st.BossTouch, 1e-9);
            Assert.AreEqual(1.0, EconomyModel.BossTouchMult(sim.Data.Economy, st), 1e-9);
        }

        [Test]
        public void BuyLevelSpendsMoneyAndRaisesLevel()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 100;
            double cost = sim.LevelCost(sim.Data.Business("lemonade"), sim.State.Businesses["lemonade"].Stations[0], 1);
            Assert.AreEqual(sim.Data.Business("lemonade").Stations[0].LevelCostBase, cost, 1e-9);
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 0 }));
            Assert.AreEqual(2, sim.State.Businesses["lemonade"].Stations[0].Level);
            Assert.AreEqual(100 - cost, sim.State.Money, 1e-9);
        }

        [Test]
        public void BuyLevelFailsWithoutMoney()
        {
            var sim = TestData.NewSim();
            Assert.AreEqual(CommandResult.NotEnoughMoney, sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 0 }));
            Assert.AreEqual(1, sim.State.Businesses["lemonade"].Stations[0].Level);
        }

        [TestCase(10)]
        [TestCase(100)]
        public void BuyLevelInBulk(int count)
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1e12;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 1, Count = count }));
            Assert.AreEqual(1 + count, sim.State.Businesses["lemonade"].Stations[1].Level);
        }

        [Test]
        public void BuyMaxLeavesLessThanNextLevelCost()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 5000;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 0, Count = -1 }));
            var def = sim.Data.Business("lemonade");
            var st = sim.State.Businesses["lemonade"].Stations[0];
            Assert.Less(sim.State.Money, sim.LevelCost(def, st, 1));
            Assert.GreaterOrEqual(sim.State.Money, 0);
        }

        [Test]
        public void BuyLevelRejectsBadStation() =>
            Assert.AreEqual(CommandResult.InvalidTarget, TestData.NewSim().Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 9 }));

        [Test]
        public void UnknownBusinessIsInvalid() =>
            Assert.AreEqual(CommandResult.InvalidTarget, TestData.NewSim().Execute(new ManualSaleCommand { BusinessId = "nope" }));

        [Test]
        public void LockedBusinessIsInvalidUntilUnlocked()
        {
            var sim = TestData.NewSim();
            Assert.AreEqual(CommandResult.InvalidTarget, sim.Execute(new ManualSaleCommand { BusinessId = "tacos" }));
            Assert.AreEqual(CommandResult.NotEnoughMoney, sim.Execute(new UnlockBusinessCommand { BusinessId = "tacos" }));
            sim.State.Money = sim.Data.Business("tacos").UnlockCost + 50;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new UnlockBusinessCommand { BusinessId = "tacos" }));
            Assert.AreEqual(50, sim.State.Money, 1e-9);
            Assert.AreEqual(CommandResult.AlreadyDone, sim.Execute(new UnlockBusinessCommand { BusinessId = "tacos" }));
            Assert.AreEqual(3, sim.State.Businesses["tacos"].Stations.Count);
        }

        [TestCase(0.1, 0.5)]
        [TestCase(1.7, 1.7)]
        [TestCase(10, 3.0)]
        public void SetPriceClamps(double requested, double expected)
        {
            var sim = TestData.NewSim();
            sim.Execute(new SetPriceCommand { BusinessId = "lemonade", Price = requested });
            Assert.AreEqual(expected, sim.State.Businesses["lemonade"].Price, 1e-9);
        }

        [Test]
        public void MachineCanOnlyBeBoughtOnce()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1000;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyMachineCommand { BusinessId = "lemonade", Station = 0 }));
            Assert.AreEqual(CommandResult.AlreadyDone, sim.Execute(new BuyMachineCommand { BusinessId = "lemonade", Station = 0 }));
            Assert.AreEqual(750, sim.State.Money, 1e-9);
        }

        [Test]
        public void HireRejectsInvalidSpeed() =>
            Assert.AreEqual(CommandResult.InvalidTarget, TestData.NewSim().Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = 0, Speed = 7 }));

        [Test]
        public void AdvanceRunsFixedTicks()
        {
            var sim = TestData.NewSim();
            Assert.AreEqual(10, sim.Advance(1.0));
            Assert.AreEqual(1.0, sim.State.Time, 1e-9);
            Assert.AreEqual(0, sim.Advance(0.05));
            Assert.AreEqual(1, sim.Advance(0.05));
        }

        [Test]
        public void TaxIsChargedAtEndOfDay()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1000;
            sim.State.DayProfit = 1000;
            sim.State.Time = 899.95;
            sim.Tick(GameInfo.TickSeconds);
            Assert.AreEqual(800, sim.State.Money, 1e-6);
            Assert.AreEqual(200, sim.State.TaxesPaid, 1e-6);
            Assert.AreEqual(0, sim.State.DayProfit);
        }

        [Test]
        public void NoTaxOnLosses()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1000;
            sim.State.DayProfit = -50;
            sim.State.Time = 899.95;
            sim.Tick(GameInfo.TickSeconds);
            Assert.AreEqual(1000, sim.State.Money, 1e-6);
        }

        [Test]
        public void SimulationIsDeterministic()
        {
            GameState Run()
            {
                var sim = TestData.NewSim(seed: 42);
                for (int i = 0; i < 3; i++) sim.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = i });
                sim.Advance(600);
                return sim.State;
            }
            Assert.AreEqual(Run().Money, Run().Money);
        }

        [Test]
        public void StaffedLemonadeMatchesAnalyticFlow()
        {
            var sim = TestData.NewSim();
            for (int i = 0; i < 3; i++) sim.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = i });
            double expected = 0;
            var def = sim.Data.Business("lemonade");
            var probe = TestData.NewSim();
            for (int i = 0; i < 3; i++) probe.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = i });
            for (int t = 0; t < 600; t++)
            {
                probe.State.Time = t * 0.1;
                expected += EconomyModel.Flow(probe.Data, def, probe.State.Businesses["lemonade"], probe.State).Profit * 0.1;
            }
            sim.Advance(60);
            Assert.AreEqual(expected, sim.State.Money, 1e-6);
        }
    }
}
