using System.Collections.Generic;
using Lemons.Core;
using Lemons.Core.Data;
using Lemons.Core.Events;
using Lemons.Core.Format;
using Lemons.Core.Settings;
using Lemons.Core.Simulation;
using Lemons.Core.Tutorial;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class TutorialTests
    {
        private static GameContext NewCtx() => GameContext.NewGame(TestData.Load(), 1, null);

        [Test]
        public void StartsWithDonPaco() => Assert.AreEqual(TutorialStep.MeetPaco, NewCtx().Tutorial.Step);

        [Test]
        public void FullSequence()
        {
            var ctx = NewCtx();
            var steps = new List<TutorialStep>();
            ctx.Sim.Events.Subscribe<TutorialStepEvent>(e => steps.Add(e.Step));
            ctx.Tutorial.TalkedToPaco();
            ctx.Sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Great });
            ctx.Sim.State.Money = 1000;
            ctx.Sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 0 });
            var cousin = ctx.Sim.State.Businesses["lemonade"].Candidates[0];
            Assert.IsTrue(cousin.IsCousin, "El primo aparece el primero en la lista de candidatos");
            ctx.Sim.Execute(new HireCandidateCommand { BusinessId = "lemonade", Candidate = 0, Station = 0 });
            CollectionAssert.AreEqual(new[] { TutorialStep.FirstLemonade, TutorialStep.FirstUpgrade, TutorialStep.FirstHire, TutorialStep.SaveGoal }, steps);
            Assert.AreEqual(TutorialStep.SaveGoal, ctx.Tutorial.Step);
        }

        [Test]
        public void SellingBeforeTalkingDoesNotSkipSteps()
        {
            var ctx = NewCtx();
            ctx.Sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Good });
            Assert.AreEqual(TutorialStep.MeetPaco, ctx.Tutorial.Step);
        }

        [Test]
        public void AutomaticSalesDoNotCountAsFirstLemonade()
        {
            var ctx = NewCtx();
            ctx.Tutorial.TalkedToPaco();
            for (int i = 0; i < 3; i++) ctx.Sim.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = i });
            ctx.Sim.State.Time = 4 * 37.5; // 10:00, puesto abierto
            ctx.Sim.Advance(60);
            Assert.Greater(ctx.Sim.State.Businesses["lemonade"].LifetimeSales, 0);
            Assert.AreEqual(TutorialStep.FirstLemonade, ctx.Tutorial.Step);
        }

        [Test]
        public void SaveGoalProgressFollowsMoney()
        {
            var ctx = NewCtx();
            ctx.Sim.State.TutorialStep = (int)TutorialStep.SaveGoal;
            ctx.Sim.State.Money = ctx.Tutorial.SaveGoal / 2;
            Assert.AreEqual(0.5, ctx.Tutorial.Progress, 1e-9);
            ctx.Sim.State.Money = ctx.Tutorial.SaveGoal * 3;
            Assert.AreEqual(1.0, ctx.Tutorial.Progress, 1e-9);
        }

        [Test]
        public void SaveGoalComesFromData() => Assert.AreEqual(TestData.Load().Minigames.Tutorial.SaveGoal, NewCtx().Tutorial.SaveGoal);
    }

    public class EventTests
    {
        [Test]
        public void ManualSalePublishesAmountAndQuality()
        {
            var sim = TestData.NewSim();
            SaleEvent? got = null;
            sim.Events.Subscribe<SaleEvent>(e => got = e);
            double before = sim.State.Money;
            sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Perfect });
            Assert.IsTrue(got.HasValue);
            Assert.IsTrue(got.Value.Manual);
            Assert.AreEqual(ManualQuality.Perfect, got.Value.Quality);
            Assert.AreEqual(sim.State.Money - before, got.Value.Amount, 1e-9);
        }

        [Test]
        public void AutomaticSalesAreCountedAsWholeUnits()
        {
            var sim = TestData.NewSim();
            for (int i = 0; i < 3; i++) sim.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = i });
            sim.State.Time = 4 * 37.5;
            int events = 0;
            sim.Events.Subscribe<SaleEvent>(e => { if (!e.Manual) events++; });
            sim.Advance(100);
            var st = sim.State.Businesses["lemonade"];
            Assert.AreEqual(st.LifetimeSales, events);
            Assert.That(st.SalesProgress, Is.InRange(0.0, 1.0));
        }

        [Test]
        public void BuyingLevelPublishesNewLevel()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1000;
            LevelBoughtEvent? got = null;
            sim.Events.Subscribe<LevelBoughtEvent>(e => got = e);
            sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 1, Count = 2 });
            Assert.AreEqual(3, got.Value.NewLevel);
            Assert.AreEqual(1, got.Value.Station);
        }

        [Test]
        public void FailedPurchasePublishesNothing()
        {
            var sim = TestData.NewSim();
            bool any = false;
            sim.Events.Subscribe<LevelBoughtEvent>(_ => any = true);
            sim.Execute(new BuyLevelCommand { BusinessId = "lemonade", Station = 0 });
            Assert.IsFalse(any);
        }

        [Test]
        public void UnsubscribeStopsDelivery()
        {
            var bus = new EventBus();
            int n = 0;
            void H(int _) => n++;
            bus.Subscribe<int>(H);
            bus.Publish(1);
            bus.Unsubscribe<int>(H);
            bus.Publish(2);
            Assert.AreEqual(1, n);
        }

        [Test]
        public void HandlerMayUnsubscribeWhilePublishing()
        {
            var bus = new EventBus();
            int n = 0;
            System.Action<int> h = null;
            h = _ => { n++; bus.Unsubscribe(h); };
            bus.Subscribe(h);
            bus.Publish(1);
            bus.Publish(1);
            Assert.AreEqual(1, n);
        }
    }

    public class ArrivalClockTests
    {
        [Test]
        public void ArrivalsMatchRateOverTime()
        {
            var c = new ArrivalClock();
            int total = 0;
            for (int i = 0; i < 1000; i++) total += c.Advance(0.1, 0.5);
            Assert.AreEqual(50, total);
        }

        [Test]
        public void NoDemandNoArrivals()
        {
            var c = new ArrivalClock();
            Assert.AreEqual(0, c.Advance(100, 0));
            Assert.AreEqual(0, c.Advance(100, -1));
        }

        [Test]
        public void BigStepCanBringSeveral() => Assert.AreEqual(3, new ArrivalClock().Advance(1, 3.5));
    }

    public class SettingsTests
    {
        [Test]
        public void DefaultsRespectComfortRules()
        {
            var s = new GameSettings();
            Assert.IsFalse(s.MotionBlur, "Desenfoque de movimiento desactivado por defecto (§4)");
            Assert.That(s.FieldOfView, Is.InRange(GameSettings.FovMin, GameSettings.FovMax));
        }

        [TestCase(10f, 60f)]
        [TestCase(200f, 110f)]
        [TestCase(float.NaN, 75f)]
        public void FovIsClamped(float input, float expected)
        {
            var s = new GameSettings { FieldOfView = input }.Sanitize();
            Assert.AreEqual(expected, s.FieldOfView);
        }

        [Test]
        public void BadEnumsAreRepaired()
        {
            var s = new GameSettings { Crosshair = (CrosshairShape)99, Language = (Language)42 }.Sanitize();
            Assert.AreEqual(CrosshairShape.Dot, s.Crosshair);
            Assert.IsNull(s.Language);
        }

        [TestCase("es", Language.Spanish)]
        [TestCase("ES", Language.Spanish)]
        [TestCase("en", Language.English)]
        [TestCase("fr", Language.English)]
        public void LanguageFollowsSystemByDefault(string iso, Language expected) =>
            Assert.AreEqual(expected, new GameSettings().ResolveLanguage(iso));

        [Test]
        public void ChosenLanguageWins() =>
            Assert.AreEqual(Language.English, new GameSettings { Language = Language.English }.ResolveLanguage("es"));

        [Test]
        public void CloneIsIndependent()
        {
            var a = new GameSettings();
            var b = a.Clone();
            b.FieldOfView = 100;
            Assert.AreEqual(75f, a.FieldOfView);
        }
    }

    public class MinigameDataTests
    {
        [Test]
        public void MinigameDataIsPresent() => Assert.IsNotNull(TestData.Load().Minigames?.Lemonade);

        [Test]
        public void ValidatorCatchesBrokenJuiceThresholds()
        {
            var d = TestData.Fresh();
            d.Minigames.Lemonade.JuicePerfect = 0.1;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void ValidatorCatchesTooLongMinigame()
        {
            var d = TestData.Fresh();
            d.Minigames.Lemonade.MaxSeconds = 60;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void ValidatorCatchesEmptyQueue()
        {
            var d = TestData.Fresh();
            d.Minigames.Customers.MaxQueue = 0;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }
    }
}

namespace Lemons.Tests
{
    public class MoneyFormatTests
    {
        [TestCase(1.0, "$1", "1 $")]
        [TestCase(1.25, "$1.25", "1,25 $")]
        [TestCase(1500.0, "$1.5K", "1,5 mil $")]
        [TestCase(-3.5, "-$3.50", "-3,50 $")]
        [TestCase(200.0, "$200", "200 $")]
        public void MoneyByLanguage(double v, string en, string es)
        {
            Assert.AreEqual(en, Lemons.Core.Format.NumberFormatter.Money(v, Lemons.Core.Format.Language.English));
            Assert.AreEqual(es, Lemons.Core.Format.NumberFormatter.Money(v, Lemons.Core.Format.Language.Spanish));
        }
    }
}
