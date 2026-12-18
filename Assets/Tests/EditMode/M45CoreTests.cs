using Lemons.Core;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Simulation;
using Lemons.Core.Tutorial;
using NUnit.Framework;

namespace Lemons.Tests
{
    /// <summary>Dificultad de M4.5: ingredientes, paciencia y tutorial con más mejoras.</summary>
    public class M45CoreTests
    {
        [Test]
        public void EveryBusinessHasIngredientCost()
        {
            foreach (var b in TestData.Load().Businesses)
            {
                Assert.Greater(b.UnitCost, 0, b.Id + " debería costar algo por venta");
                Assert.Less(b.UnitCost, b.TicketBase * TestData.Load().Economy.PriceMin, b.Id + " no puede perder dinero al precio mínimo");
            }
        }

        [Test]
        public void ManualSaleDeductsIngredients()
        {
            var sim = TestData.NewSim();
            var def = sim.Data.Business("lemonade");
            var st = sim.State.Businesses["lemonade"];
            double gross = EconomyModel.RevenuePerSale(sim.Data, def, st, sim.State)
                * (1.0 + sim.Data.Economy.ManualQualityTips[(int)ManualQuality.Good]);
            double before = sim.State.Money;
            sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Good });
            Assert.AreEqual(gross - def.UnitCost, sim.State.Money - before, 1e-9);
        }

        [Test]
        public void FlowProfitIncludesIngredients()
        {
            var sim = TestData.NewSim();
            sim.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = 0 });
            var def = sim.Data.Business("lemonade");
            var st = sim.State.Businesses["lemonade"];
            sim.State.Time = sim.Data.Economy.SecondsPerGameDay * 10 / 24.0; // 10:00, puesto abierto
            var f = EconomyModel.Flow(sim.Data, def, st, sim.State);
            Assert.AreEqual(f.Sales * def.UnitCost, f.Ingredients, 1e-9);
            Assert.AreEqual(f.Revenue - f.Salaries - f.Upkeep - f.Ingredients, f.Profit, 1e-9);
        }

        [Test]
        public void ValidatorRejectsNegativeMargin()
        {
            var d = TestData.Fresh();
            var b = d.Business("lemonade");
            b.UnitCost = b.TicketBase * d.Economy.PriceMin;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
            b.UnitCost = -1;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void CustomersHavePatience()
        {
            var p = TestData.Load().Minigames.Customers.PatienceSeconds;
            Assert.That(p, Is.InRange(10.0, 60.0));
        }

        [Test]
        public void TutorialUpgradeStepShowsProgress()
        {
            var ctx = GameContext.NewGame(TestData.Load(), 1, null);
            ctx.Tutorial.TalkedToPaco();
            ctx.Sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Great });
            Assert.AreEqual(TutorialStep.FirstUpgrade, ctx.Tutorial.Step);
            Assert.AreEqual(0, ctx.Tutorial.UpgradesDone);
            Assert.AreEqual(0, ctx.Tutorial.Progress, 1e-9);
            ctx.Sim.State.Money = 1e6;
            for (int i = 0; i < ctx.Tutorial.UpgradesNeeded; i++)
                ctx.Sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 0 });
            Assert.AreEqual(ctx.Tutorial.UpgradesNeeded, ctx.Tutorial.UpgradesDone);
            Assert.AreEqual(TutorialStep.FirstHire, ctx.Tutorial.Step);
        }
    }
}
