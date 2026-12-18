using System.Collections.Generic;
using Lemons.Core;
using Lemons.Core.City;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Save;
using Lemons.Core.Simulation;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Lemons.Tests
{
    /// <summary>M6 (§9, §10, §14.3, §21): reputación con efectos, 15 eventos, periódico, Max Profitt y LemonPhone.</summary>
    public class M6CoreTests
    {
        [Test]
        public void VillalimonHasFifteenValidEvents()
        {
            var data = TestData.Load();
            Assert.IsNotNull(data.Events);
            Assert.AreEqual(15, data.Events.Events.Count);
            Assert.AreEqual(240, data.Events.CooldownSeconds, 1e-6);
            foreach (var e in data.Events.Events)
            {
                Assert.That(e.Options.Count, Is.InRange(2, 3), e.Id);
                Assert.IsTrue(e.Options.Exists(o => !o.Shady), e.Id + " necesita al menos una opción honrada");
            }
        }

        [Test]
        public void RivalDataHasFourSabotagesAndAllDistrictPlotCosts()
        {
            var data = TestData.Load();
            Assert.IsNotNull(data.Rival);
            Assert.AreEqual(4, data.Rival.Sabotages.Count);
            foreach (var d in data.City.DistrictDefs)
                Assert.Greater(RivalModel.BasePlotCost(data, d.Id), 0, d.Id);
        }

        [Test]
        public void SharkGetsDiscountOnPermitsAndPlots()
        {
            var sim = TestData.NewSim();
            var d = sim.Data.City.District("el_puerto");
            var plot = CityModel.Plots(sim.Data.City).Find(p => p.DistrictId == "calle_mayor");
            sim.State.Reputation = 0;
            double normalPermit = sim.PermitCost(d, false);
            double normalPlot = RivalModel.PlotPrice(sim.Data, sim.State, plot.Id, out _, out _);

            sim.State.Reputation = -80;
            Assert.AreEqual(normalPermit * 0.75, sim.PermitCost(d, false), 1e-6);
            Assert.AreEqual(normalPlot * 0.75, RivalModel.PlotPrice(sim.Data, sim.State, plot.Id, out _, out _), 1e-6);
        }

        [Test]
        public void ExemplaryReceivesDailyMunicipalGrant()
        {
            var sim = TestData.NewSim();
            sim.State.Reputation = 80;
            sim.State.Money = 1000;
            sim.State.DayProfit = 1000;
            double grantSeen = 0;
            sim.Events.Subscribe<DailyGrantEvent>(e => grantSeen = e.Amount);
            sim.Advance(sim.Data.Economy.SecondsPerGameDay + 1);
            Assert.Greater(grantSeen, 0);
            Assert.AreEqual(60.0, grantSeen, 1e-6, "6% de subvención municipal diaria para empresarios ejemplares");
        }

        [Test]
        public void ExemplaryBlocksShadyEventOptionsAndBribes()
        {
            var sim = TestData.NewSim();
            sim.State.Reputation = 80;
            sim.State.Money = 1e6;
            Assert.IsFalse(sim.CanBribe);
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new BuyPermitCommand { DistrictId = "el_puerto", Bribe = true }));

            Assert.IsTrue(sim.EventsSystem.Trigger("health_inspector"));
            var def = sim.EventsSystem.ActiveDefinition();
            int shadyIdx = def.Options.FindIndex(o => o.Shady);
            int cleanIdx = def.Options.FindIndex(o => !o.Shady);
            Assert.GreaterOrEqual(shadyIdx, 0);
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new ResolveEventCommand { Option = shadyIdx }));
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ResolveEventCommand { Option = cleanIdx }));
        }

        [Test]
        public void MayorsNephewExemptsInspectionFines()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1000;
            sim.State.Businesses["lemonade"].Stations[0].Workers.Add(new WorkerState
            {
                Id = "nep1", Name = "Sobrino", TraitId = "mayors_nephew", SalaryPerDay = 10
            });
            sim.EventsSystem.Trigger("health_inspector");
            double before = sim.State.Money;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ResolveEventCommand { Option = 0 }));
            Assert.AreEqual(before, sim.State.Money, 1e-6, "Con el sobrino del alcalde las inspecciones no multan");
        }

        [Test]
        public void TaxHavenFlagReducesDailyTaxes()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1000;
            sim.State.DayProfit = 1000;
            sim.State.Flags.Add("tax_haven");
            sim.Advance(sim.Data.Economy.SecondsPerGameDay + 1);
            double expectedRate = sim.Data.Economy.TaxRate - sim.Data.Economy.TaxHavenDiscount;
            Assert.AreEqual(1000 * expectedRate, sim.State.TaxesPaid, 1e-3);
        }

        [Test]
        public void EventModifiersBoostDemandAndExpire()
        {
            var sim = TestData.NewSim();
            var def = sim.Data.Business("lemonade");
            var st = sim.State.Businesses["lemonade"];
            double baseDemand = EconomyModel.Demand(sim.Data, def, st, sim.State);

            sim.EventsSystem.Trigger("influencer_deal");
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ResolveEventCommand { Option = 0 }));
            double boosted = EconomyModel.Demand(sim.Data, def, st, sim.State);
            Assert.AreEqual(baseDemand * 1.35, boosted, 1e-6);

            sim.Advance(305);
            Assert.AreEqual(1.0, EventSystem.DemandMult(sim.State, "lemonade"), 1e-6);
        }

        [Test]
        public void OnceEventsAreMarkedShownAndNotEligibleAgain()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 50000;
            var def = sim.Data.Events.Find("lemon_islands");
            Assert.IsTrue(sim.EventsSystem.IsEligible(def, 2, sim.NetWorth()));
            sim.EventsSystem.Trigger("lemon_islands");
            sim.Execute(new ResolveEventCommand { Option = 1 });
            Assert.IsFalse(sim.EventsSystem.IsEligible(def, 2, sim.NetWorth()));
        }

        [Test]
        public void EventsRespectFourMinuteCooldown()
        {
            var sim = TestData.NewSim(3);
            sim.State.Time = 500;
            sim.EventsSystem.Trigger("mom_calls");
            sim.Execute(new ResolveEventCommand { Option = 0 });
            Assert.GreaterOrEqual(sim.State.NextEventAt, 500 + sim.Data.Events.CooldownSeconds - 1e-6);
            sim.Advance(180);
            Assert.IsNull(sim.State.Pending, "No puede saltar otro evento antes de pasar los 4 minutos de enfriamiento");
        }

        [Test]
        public void LemonCoinGambleChangesMoneyDeterministically()
        {
            double Run(ulong seed)
            {
                var sim = TestData.NewSim(seed);
                sim.State.Money = 10000;
                sim.EventsSystem.Trigger("lemoncoin");
                sim.Execute(new ResolveEventCommand { Option = 0 });
                return sim.State.Money;
            }
            double r1 = Run(5);
            Assert.AreEqual(r1, Run(5), 1e-9);
            Assert.IsTrue(System.Math.Abs(r1 - 11500) < 1e-6 || System.Math.Abs(r1 - 8500) < 1e-6);
        }

        [Test]
        public void DecisionAddsHeadlineAndNewDayRaisesNewspaperReady()
        {
            var sim = TestData.NewSim();
            int newsDay = -1;
            sim.Events.Subscribe<NewspaperReadyEvent>(e => newsDay = e.Day);
            sim.EventsSystem.Trigger("health_inspector");
            sim.Execute(new ResolveEventCommand { Option = 0 });
            Assert.AreEqual(1, sim.State.Headlines.Count);
            sim.Advance(sim.Data.Economy.SecondsPerGameDay + 1);
            Assert.AreEqual(1, newsDay);
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new MarkNewspaperReadCommand()));
            Assert.AreEqual(1, sim.State.LastNewspaperDay);
        }

        [Test]
        public void ProfittArrivesAfterAppearanceTimeAndMakesTheNews()
        {
            var sim = TestData.NewSim();
            bool arrived = false;
            sim.Events.Subscribe<RivalArrivedEvent>(_ => arrived = true);
            sim.Advance(sim.Data.Rival.FirstAppearanceSeconds - 10);
            Assert.IsFalse(arrived);
            sim.Advance(20);
            Assert.IsTrue(arrived);
            Assert.IsTrue(sim.State.RivalArrived);
            Assert.IsTrue(sim.State.Headlines.Exists(h => h.Key == "news.profitt_arrived"));
        }

        [Test]
        public void ProfittBuysPlotsInOpenDistrictsAndRaisesRivalShare()
        {
            var sim = TestData.NewSim(2);
            Assert.AreEqual(0.0, sim.State.Businesses["lemonade"].RivalShare, 1e-9);
            Assert.IsTrue(sim.Rival.ForceRivalBuyPlot("calle_mayor"));
            Assert.Greater(sim.State.Businesses["lemonade"].RivalShare, 0.0);
            Assert.LessOrEqual(sim.State.Businesses["lemonade"].RivalShare, sim.Data.Economy.MaxRivalShare);
        }

        [Test]
        public void PlayerCanBuyFreeAndRivalPlotsAndBuyoutCostsMore()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1e6;
            var plots = CityModel.Plots(sim.Data.City).FindAll(p => p.DistrictId == "calle_mayor");
            Assert.GreaterOrEqual(plots.Count, 2);

            double freePrice = RivalModel.PlotPrice(sim.Data, sim.State, plots[0].Id, out var o0, out _);
            Assert.AreEqual(PlotOwner.Free, o0);
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyPlotCommand { PlotId = plots[0].Id }));
            Assert.AreEqual(PlotOwner.Player, RivalModel.OwnerOf(sim.State, plots[0].Id));
            Assert.AreEqual(CommandResult.AlreadyDone, sim.Execute(new BuyPlotCommand { PlotId = plots[0].Id }));

            sim.State.Plots[plots[1].Id] = PlotOwner.Rival;
            RivalModel.SyncRivalShares(sim.Data, sim.State);
            double shareBefore = sim.State.Businesses["lemonade"].RivalShare;
            double buyoutPrice = RivalModel.PlotPrice(sim.Data, sim.State, plots[1].Id, out var o1, out _);
            Assert.AreEqual(PlotOwner.Rival, o1);
            Assert.AreEqual(freePrice * sim.Data.Rival.BuyoutMult, buyoutPrice, 1e-6);

            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyPlotCommand { PlotId = plots[1].Id }));
            Assert.Less(sim.State.Businesses["lemonade"].RivalShare, shareBefore);
            Assert.AreEqual(1, sim.State.RivalBuyouts);
            Assert.IsTrue(sim.State.Headlines.Exists(h => h.Key == "news.player_buyout"));
        }

        [Test]
        public void LockedDistrictPlotCannotBeBought()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1e9;
            var lockedPlot = CityModel.Plots(sim.Data.City).Find(p => p.DistrictId == "el_puerto");
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new BuyPlotCommand { PlotId = lockedPlot.Id }));
        }

        [Test]
        public void EmpireSummaryTracksDistrictDominanceAndNetWorth()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1e6;
            var plots = CityModel.Plots(sim.Data.City).FindAll(p => p.DistrictId == "calle_mayor");
            sim.Execute(new BuyPlotCommand { PlotId = plots[0].Id });
            var emp = RivalModel.EmpireSummary(sim.Data, sim.State);
            Assert.AreEqual(1, emp.PlayerPlots);
            Assert.AreEqual(0, emp.RivalPlots);
            Assert.AreEqual(1, emp.PlayerDistricts);
            Assert.Greater(emp.RivalNetWorth, 0);
            Assert.Greater(RivalModel.PlayerPlotsValue(sim.Data, sim.State), 0);
        }

        [Test]
        public void SabotageSupportsHonestAndShadyResponses()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 5000;
            Assert.IsTrue(sim.EventsSystem.Trigger("sabotage_fake_reviews", isSabotage: true));
            Assert.IsTrue(sim.State.Pending.IsSabotage);
            int repBefore = sim.State.Reputation;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ResolveEventCommand { Option = 0 }));
            Assert.Greater(sim.State.Reputation, repBefore);

            Assert.IsTrue(sim.EventsSystem.Trigger("sabotage_price_war", isSabotage: true));
            repBefore = sim.State.Reputation;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new ResolveEventCommand { Option = 1 }));
            Assert.Less(sim.State.Reputation, repBefore);
        }

        [Test]
        public void LemonPhoneUnlocksOnFirstManager()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1e6;
            Assert.IsFalse(sim.HasLemonPhone);
            bool unlocked = false;
            sim.Events.Subscribe<PhoneUnlockedEvent>(_ => unlocked = true);
            sim.Execute(new HireCandidateCommand { BusinessId = "lemonade", Candidate = 0, Station = 0 });
            var w = sim.State.Businesses["lemonade"].Stations[0].Workers[0];
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new PromoteManagerCommand { BusinessId = "lemonade", WorkerId = w.Id }));
            Assert.IsTrue(unlocked);
            Assert.IsTrue(sim.HasLemonPhone);
        }

        [Test]
        public void SaveVersionTwoMigratesCleanlyToVersionThree()
        {
            var sim = TestData.NewSim(4);
            string v3Json = SaveCodec.Serialize(sim.State, 1_800_000_000L, 120);
            var root = JObject.Parse(v3Json);
            root["Version"] = 2;
            var st = (JObject)root["State"];
            st["Version"] = 2;
            foreach (var k in new[] { "Plots", "Flags", "ShownEvents", "Modifiers", "Headlines", "PhoneUnlocked", "RivalArrived" })
                st.Remove(k);

            Assert.IsTrue(SaveCodec.TryDeserialize(root.ToString(), out var migrated, out var err), err);
            Assert.AreEqual(GameInfo.SaveVersion, migrated.Version);
            Assert.IsNotNull(migrated.State.Plots);
            Assert.IsNotNull(migrated.State.Headlines);
            Assert.IsNotNull(migrated.State.Flags);
        }

        [Test]
        public void RoundTripPreservesM6State()
        {
            var sim = TestData.NewSim(9);
            sim.State.Money = 1e6;
            sim.State.PhoneUnlocked = true;
            sim.State.Flags.Add("tax_haven");
            sim.AddHeadline("news.profitt_arrived");
            var plot = CityModel.Plots(sim.Data.City).Find(p => p.DistrictId == "calle_mayor");
            sim.Execute(new BuyPlotCommand { PlotId = plot.Id });
            sim.EventsSystem.Trigger("influencer_deal");

            string json = SaveCodec.Serialize(sim.State, 1_800_000_000L, 600);
            Assert.IsTrue(SaveCodec.TryDeserialize(json, out var loaded, out var err), err);
            Assert.IsTrue(loaded.State.PhoneUnlocked);
            Assert.IsTrue(loaded.State.Flags.Contains("tax_haven"));
            Assert.AreEqual(PlotOwner.Player, RivalModel.OwnerOf(loaded.State, plot.Id));
            Assert.AreEqual("influencer_deal", loaded.State.Pending.EventId);
            Assert.AreEqual(1, loaded.State.Headlines.Count);
        }

        [Test]
        public void DataValidatorCatchesInvalidEventAndRivalData()
        {
            var data = TestData.Fresh();
            data.Events.Events[0].Options.RemoveAll(o => !o.Shady);
            Assert.IsNotEmpty(DataValidator.Validate(data), "Un evento sin opciones honradas debe fallar");

            data = TestData.Fresh();
            data.Rival.PlotBaseCostByDistrict.Remove("calle_mayor");
            Assert.IsNotEmpty(DataValidator.Validate(data), "Falta precio de parcela de un barrio");
        }
    }
}
