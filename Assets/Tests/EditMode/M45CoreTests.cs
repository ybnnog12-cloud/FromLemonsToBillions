using Lemons.Core;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Settings;
using Lemons.Core.Shop;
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

        [Test]
        public void ShopHasThreeKindsAndEveryBusinessItemIsForAPlayableBusiness()
        {
            var d = TestData.Load();
            Assert.IsNotNull(d.Shop);
            foreach (ShopKind k in System.Enum.GetValues(typeof(ShopKind)))
                Assert.IsTrue(d.Shop.Items.Exists(i => i.Kind == k), "Falta el tipo " + k);
            foreach (var b in d.City.PlayableBusinesses)
                Assert.IsTrue(d.Shop.Items.Exists(i => i.BusinessId == b), "Sin artículos para " + b);
        }

        [Test]
        public void BuyingNeedsMoneyAndTheBusiness()
        {
            var sim = TestData.NewSim();
            Assert.AreEqual(CommandResult.InvalidTarget, sim.Execute(new BuyShopItemCommand { ItemId = "nope" }));
            Assert.AreEqual(CommandResult.NotEnoughMoney, sim.Execute(new BuyShopItemCommand { ItemId = "lemon_parasol" }));
            sim.State.Money = 1e7;
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new BuyShopItemCommand { ItemId = "tacos_lights" }));
            string bought = null;
            sim.Events.Subscribe<ShopItemBoughtEvent>(e => bought = e.ItemId);
            double cost = sim.Data.Shop.Item("lemon_parasol").Cost;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyShopItemCommand { ItemId = "lemon_parasol" }));
            Assert.AreEqual(1e7 - cost, sim.State.Money, 1e-6);
            Assert.AreEqual("lemon_parasol", bought);
            Assert.AreEqual(CommandResult.AlreadyDone, sim.Execute(new BuyShopItemCommand { ItemId = "lemon_parasol" }));
        }

        [Test]
        public void DecorRaisesDemandOnlyInItsBusiness()
        {
            var sim = TestData.NewSim();
            var def = sim.Data.Business("lemonade");
            var st = sim.State.Businesses["lemonade"];
            sim.State.Time = sim.Data.Economy.SecondsPerGameDay * 10 / 24.0;
            double before = EconomyModel.Demand(sim.Data, def, st, sim.State);
            sim.State.OwnedItems.Add("lemon_parasol");
            sim.State.OwnedItems.Add("tacos_lights");
            Assert.AreEqual(before * sim.Data.Shop.Item("lemon_parasol").DemandMult, EconomyModel.Demand(sim.Data, def, st, sim.State), 1e-9);
        }

        [Test]
        public void ToolTipAppliesOnlyWhenPlaying()
        {
            var sim = TestData.NewSim();
            sim.State.OwnedItems.Add("lemon_ice");
            double bonus = sim.Data.Shop.Item("lemon_ice").TipBonus;
            double gross = 1.0;
            sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Good });
            double unit = sim.Data.Business("lemonade").UnitCost;
            Assert.AreEqual(gross * (1 + sim.Data.Economy.ManualQualityTips[1] + bonus) - unit, sim.State.Money, 1e-9);
            double m = sim.State.Money;
            double boss = EconomyModel.BossTouchMult(sim.Data.Economy, sim.State.Businesses["lemonade"]); // la primera venta dio Toque del Jefe
            sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Skipped });
            Assert.AreEqual(gross * boss - unit, sim.State.Money - m, 1e-9);
        }

        [Test]
        public void OutfitsApplyEverywhereAndEaseWidensZones()
        {
            var sim = TestData.NewSim();
            sim.State.OwnedItems.Add("gloves");
            sim.State.OwnedItems.Add("lemon_press");
            double ease = ShopModel.Ease(sim.Data, sim.State, "lemonade");
            Assert.AreEqual(0.3, ease, 1e-9);
            Assert.AreEqual(0.1, ShopModel.Ease(sim.Data, sim.State, "tacos"), 1e-9);
            var c = sim.Data.Minigames.Lemonade;
            var e = ShopModel.Eased(c, ease);
            Assert.Greater(e.SugarZoneMax - e.SugarZoneMin, c.SugarZoneMax - c.SugarZoneMin);
            Assert.AreNotSame(c, e);
            Assert.AreSame(c, ShopModel.Eased(c, 0));
            Assert.Greater(ShopModel.Eased(sim.Data.Minigames.Gym, ease).SegmentWidth, sim.Data.Minigames.Gym.SegmentWidth);
        }

        [Test]
        public void ValidatorRejectsBadShopItems()
        {
            var d = TestData.Fresh();
            d.Shop.Items[0].Cost = 0;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void GraphicsAutoPicksLowOnIntegratedGpus()
        {
            var s = new GameSettings();
            Assert.IsNull(s.Graphics);
            Assert.IsTrue(GameSettings.IsWeakGpu("Intel(R) UHD Graphics 600", 4096));
            Assert.IsTrue(GameSettings.IsWeakGpu("Some GPU", 1024));
            Assert.IsFalse(GameSettings.IsWeakGpu("Radeon RX 6600", 8192));
            Assert.AreEqual(GraphicsQuality.Low, s.ResolveGraphics(true));
            Assert.AreEqual(GraphicsQuality.High, s.ResolveGraphics(false));
            s.Graphics = GraphicsQuality.Medium;
            Assert.AreEqual(GraphicsQuality.Medium, s.ResolveGraphics(true));
        }

        [Test]
        public void GraphicsOutOfRangeFallsBackToAuto()
        {
            var s = new GameSettings { Graphics = (GraphicsQuality)42 }.Sanitize();
            Assert.IsNull(s.Graphics);
            Assert.AreEqual(GraphicsQuality.High, new GameSettings { Graphics = GraphicsQuality.High }.Sanitize().Graphics);
        }

        [Test]
        public void NewSettingsAreClampedAndResettable()
        {
            var s = new GameSettings { MasterVolume = 3f, SfxVolume = -1f, VoiceVolume = float.NaN, UiScale = 9f, Language = Lemons.Core.Format.Language.Spanish }.Sanitize();
            Assert.AreEqual(1f, s.MasterVolume);
            Assert.AreEqual(0f, s.SfxVolume);
            Assert.AreEqual(1f, s.VoiceVolume);
            Assert.AreEqual(GameSettings.UiScaleMax, s.UiScale);
            var d = GameSettings.Defaults(s);
            Assert.AreEqual(Lemons.Core.Format.Language.Spanish, d.Language, "Restablecer no debe cambiar el idioma");
            Assert.AreEqual(1f, d.UiScale);
            Assert.IsTrue(d.Fullscreen);
        }

        [Test]
        public void ValidatorRejectsBadOfflineLimits()
        {
            var d = TestData.Fresh();
            d.Economy.OfflineCapHours = 0;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }
    }
}
