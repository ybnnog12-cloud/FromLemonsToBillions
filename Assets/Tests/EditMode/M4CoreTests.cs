using System.Collections.Generic;
using System.Linq;
using Lemons.Core.City;
using Lemons.Core.Data;
using Lemons.Core.Events;
using Lemons.Core.Minigames;
using Lemons.Core.Simulation;
using NUnit.Framework;

namespace Lemons.Tests
{
    /// <summary>M4: ciudad por teselas, barrios con permiso, vehículos, clima diario, patrimonio y minijuegos 2-6.</summary>
    public class M4CoreTests
    {
        // ------------------------------------------------------------------ Ciudad

        [Test]
        public void CityOneIsValid()
        {
            var data = TestData.Load();
            Assert.IsNotNull(data.City);
            CollectionAssert.IsEmpty(CityModel.Validate(data.City, data.Businesses));
            Assert.AreEqual(6, data.City.DistrictDefs.Count);
            Assert.AreEqual(6, data.City.PlayableBusinesses.Count);
        }

        [Test]
        public void CityIsAboutSixHundredMetres()
        {
            var c = TestData.Load().City;
            Assert.That(c.Width * c.TileSize, Is.InRange(500, 700));
            Assert.That(c.Height * c.TileSize, Is.InRange(500, 700));
        }

        [Test]
        public void EveryDistrictHasBusinessesOrIsTheLastOne()
        {
            var c = TestData.Load().City;
            foreach (var d in c.DistrictDefs.Where(d => d.Index < 6)) Assert.AreEqual(2, d.Businesses.Count, d.Id);
        }

        [Test]
        public void ValidationCatchesBrokenCities()
        {
            var data = TestData.Fresh();
            var c = data.City;
            // Un local que no da a ninguna calle.
            var v = c.Venue("tacos");
            v.Facing = v.Facing == "N" ? "S" : "N";
            var errors = CityModel.Validate(c, data.Businesses);
            Assert.IsNotEmpty(errors);

            data = TestData.Fresh();
            data.City.Tiles[0] = data.City.Tiles[0].Substring(1);
            Assert.IsNotEmpty(CityModel.Validate(data.City, data.Businesses), "una fila más corta debe fallar");

            data = TestData.Fresh();
            data.City.Tiles[3] = data.City.Tiles[3].Replace('R', 'Z');
            Assert.IsNotEmpty(CityModel.Validate(data.City, data.Businesses), "letra desconocida");
        }

        [Test]
        public void TileCentresRoundTrip()
        {
            var c = TestData.Load().City;
            for (int x = 0; x < c.Width; x += 7)
                for (int y = 0; y < c.Height; y += 5)
                {
                    var (wx, wz) = CityModel.TileCenter(c, x, y);
                    Assert.AreEqual((x, y), CityModel.TileAt(c, wx, wz));
                }
        }

        [Test]
        public void StartIsOnARoadInCalleMayor()
        {
            var c = TestData.Load().City;
            Assert.AreEqual(TileKind.Road, CityModel.Tile(c, c.Start.X, c.Start.Y));
            Assert.AreEqual(1, CityModel.DistrictIndex(c, c.Start.X, c.Start.Y));
        }

        // ------------------------------------------------------------------ Permisos

        [Test]
        public void NewGameOnlyHasTheFirstDistrict()
        {
            var sim = TestData.NewSim();
            CollectionAssert.AreEqual(new[] { "calle_mayor" }, sim.State.Districts);
            Assert.IsTrue(sim.BusinessAvailable("tacos"));
            Assert.IsFalse(sim.BusinessAvailable("carwash"));
            Assert.IsFalse(sim.BusinessAvailable("factory"), "la fábrica no se juega en M4");
        }

        [Test]
        public void LockedDistrictBlocksItsBusinesses()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1e9;
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new UnlockBusinessCommand { BusinessId = "carwash" }));
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyPermitCommand { DistrictId = "el_puerto" }));
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new UnlockBusinessCommand { BusinessId = "carwash" }));
            Assert.AreEqual(CommandResult.AlreadyDone, sim.Execute(new BuyPermitCommand { DistrictId = "el_puerto" }));
        }

        [Test]
        public void PermitCostsItsPriceAndPublishes()
        {
            var sim = TestData.NewSim();
            var d = sim.Data.City.District("el_puerto");
            string opened = null;
            sim.Events.Subscribe<DistrictUnlockedEvent>(e => opened = e.DistrictId);
            sim.State.Money = d.PermitCost - 1;
            Assert.AreEqual(CommandResult.NotEnoughMoney, sim.Execute(new BuyPermitCommand { DistrictId = d.Id }));
            sim.State.Money = d.PermitCost + 10;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyPermitCommand { DistrictId = d.Id }));
            Assert.AreEqual(10, sim.State.Money, 1e-9);
            Assert.AreEqual("el_puerto", opened);
            Assert.AreEqual(CommandResult.InvalidTarget, sim.Execute(new BuyPermitCommand { DistrictId = "atlantida" }));
        }

        [Test]
        public void BribeNeedsBadReputationAndCostsMore()
        {
            var sim = TestData.NewSim();
            var p = sim.Data.City.Permits;
            var d = sim.Data.City.District("centro");
            sim.State.Money = 1e9;
            sim.State.Reputation = 0;
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new BuyPermitCommand { DistrictId = d.Id, Bribe = true }));
            sim.State.Reputation = p.BribeMaxReputation;
            double before = sim.State.Money;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyPermitCommand { DistrictId = d.Id, Bribe = true }));
            Assert.AreEqual(d.PermitCost * p.BribeCostMult, before - sim.State.Money, 1e-6);
            Assert.AreEqual(p.BribeMaxReputation + p.BribeReputation, sim.State.Reputation);
        }

        // ------------------------------------------------------------------ Vehículos

        [Test]
        public void VehiclesNeedTheirDistrict()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1e6;
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new BuyVehicleCommand { VehicleId = "scooter" }));
            sim.Execute(new BuyPermitCommand { DistrictId = "el_puerto" });
            double before = sim.State.Money;
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyVehicleCommand { VehicleId = "scooter" }));
            Assert.AreEqual(sim.Data.Vehicle("scooter").Cost, before - sim.State.Money, 1e-9);
            Assert.AreEqual(CommandResult.AlreadyDone, sim.Execute(new BuyVehicleCommand { VehicleId = "scooter" }));
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new BuyVehicleCommand { VehicleId = "car" }));
        }

        [Test]
        public void VehicleSpeedsFollowTheDesign()
        {
            var data = TestData.Load();
            Assert.AreEqual(11, data.Vehicle("scooter").Speed);
            Assert.AreEqual(20, data.Vehicle("car").Speed);
        }

        // ------------------------------------------------------------------ Clima y patrimonio

        [Test]
        public void WeatherChangesEveryDayAndRainLeavesPuddles()
        {
            var sim = TestData.NewSim(7);
            var seen = new HashSet<string>();
            string yesterday = sim.State.WeatherId;
            for (int day = 0; day < 60; day++)
            {
                sim.Advance(sim.Data.Economy.SecondsPerGameDay);
                seen.Add(sim.State.WeatherId);
                if (yesterday == "rain") Assert.AreEqual("after_rain", sim.State.WeatherId);
                yesterday = sim.State.WeatherId;
            }
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(4));
        }

        [Test]
        public void WeatherIsDeterministicBySeed()
        {
            List<string> Run(ulong seed)
            {
                var sim = TestData.NewSim(seed);
                var list = new List<string>();
                for (int i = 0; i < 20; i++) { sim.Advance(sim.Data.Economy.SecondsPerGameDay); list.Add(sim.State.WeatherId); }
                return list;
            }
            CollectionAssert.AreEqual(Run(3), Run(3));
        }

        [Test]
        public void NetWorthCountsHalfOfWhatWasInvested()
        {
            var sim = TestData.NewSim();
            sim.State.Money = 1000;
            Assert.AreEqual(1000, sim.NetWorth(), 1e-9);
            sim.Execute(new UnlockBusinessCommand { BusinessId = "tacos" });
            double invested = sim.State.Businesses["tacos"].Invested;
            Assert.AreEqual(sim.Data.Business("tacos").UnlockCost, invested, 1e-9);
            Assert.AreEqual(sim.State.Money + invested * sim.Data.Economy.BusinessBookValue, sim.NetWorth(), 1e-9);
        }

        [Test]
        public void ManualSaleExtrasApply()
        {
            var sim = TestData.NewSim();
            double before = sim.State.Money;
            sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Good });
            double plain = sim.State.Money - before;
            var sim2 = TestData.NewSim();
            double b2 = sim2.State.Money;
            sim2.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Good, ExtraTip = 0.2, ReputationDelta = -1 });
            double tip = sim.Data.Economy.ManualQualityTips[(int)ManualQuality.Good], cost = sim.Data.Business("lemonade").UnitCost;
            Assert.AreEqual((plain + cost) * (1.2 + tip) / (1.0 + tip) - cost, sim2.State.Money - b2, 1e-9);
            Assert.AreEqual(-1, sim2.State.Reputation);
        }

        // ------------------------------------------------------------------ Minijuegos 2-6

        private static MinigameData Mg => TestData.Load().Minigames;

        [Test]
        public void TacosPerfectWithoutMistakesAndCombo()
        {
            var g = new TacosMinigame(Mg.Tacos, 11, 2);
            Assert.AreEqual(Mg.Tacos.Ingredients[0], g.Order[0], "siempre empieza por la tortilla");
            Assert.That(g.Order.Count, Is.InRange(Mg.Tacos.OrderMin, Mg.Tacos.OrderMax));
            CollectionAssert.AllItemsAreUnique(g.Order);
            foreach (var i in g.Order) { g.Tick(0.5); Assert.IsTrue(g.Add(i)); }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ManualQuality.Perfect, g.Quality);
            Assert.AreEqual(3, g.ComboAfter);
            Assert.Greater(g.ComboTip, 0);
        }

        [Test]
        public void TacosMistakesLowerQualityAndBreakCombo()
        {
            var g = new TacosMinigame(Mg.Tacos, 11, 4);
            // Lo primero siempre es la tortilla: echar el segundo ingrediente antes es un error (dos veces).
            Assert.IsFalse(g.Add(g.Order[1]));
            Assert.IsFalse(g.Add(g.Order[1]));
            Assert.AreEqual(2, g.Mistakes);
            foreach (var i in g.Order) g.Add(i);
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ManualQuality.Good, g.Quality);
            Assert.AreEqual(0, g.ComboAfter);
            Assert.AreEqual(0, g.ComboTip);
        }

        [Test]
        public void TacosTimeoutIsSkipped()
        {
            var g = new TacosMinigame(Mg.Tacos, 5, 0);
            g.Tick(Mg.Tacos.MaxSeconds + 1);
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ManualQuality.Skipped, g.Quality);
        }

        private static void Sweep(CarWashMinigame g)
        {
            for (double v = 0; v <= 1; v += 0.05)
                for (double u = 0; u <= 1; u += 0.05)
                    g.Brush(u, v);
        }

        [Test]
        public void CarWashSoapThenRinse()
        {
            var g = new CarWashMinigame(Mg.CarWash, 3);
            Assert.AreEqual(WashPhase.Soap, g.Phase);
            g.Tick(2);
            Sweep(g);
            Assert.AreEqual(WashPhase.Rinse, g.Phase);
            g.Tick(2);
            Sweep(g);
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ManualQuality.Perfect, g.Quality);
        }

        [Test]
        public void CarWashUnfinishedIsSkipped()
        {
            var g = new CarWashMinigame(Mg.CarWash, 3);
            g.Brush(0.5, 0.5);
            g.Tick(Mg.CarWash.MaxSeconds);
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ManualQuality.Skipped, g.Quality);
        }

        [Test]
        public void LatteTracingTheTemplateScoresHigh()
        {
            var g = new LatteMinigame(Mg.Latte, 9);
            CollectionAssert.Contains(LatteMinigame.Shapes, g.Shape);
            foreach (var p in g.Template) g.AddPoint(p.x, p.y);
            g.Serve();
            Assert.AreEqual(ManualQuality.Perfect, g.Quality);
        }

        [Test]
        public void LatteScribbleScoresLow()
        {
            var g = new LatteMinigame(Mg.Latte, 9);
            for (int i = 0; i < 40; i++) g.AddPoint(0.02 + i * 0.0005, 0.98);
            g.Serve();
            Assert.Less(g.Score, Mg.Latte.GoodScore);
            Assert.AreEqual(ManualQuality.Skipped, g.Quality);
            var empty = new LatteMinigame(Mg.Latte, 9);
            empty.Tick(Mg.Latte.MaxSeconds);
            Assert.IsTrue(empty.Done);
            Assert.AreEqual(0, empty.Score);
        }

        [Test]
        public void GymPerfectRetentionCostsReputation()
        {
            var cfg = Mg.Gym;
            var g = new GymMinigame(cfg, 21);
            for (int a = 0; a < cfg.Attempts; a++)
            {
                // Avanza hasta que la ruleta cae en la zona buena.
                int guard = 0;
                while (System.Math.Min(System.Math.Abs(g.Pointer - g.Target), 1 - System.Math.Abs(g.Pointer - g.Target)) > cfg.SegmentWidth / 4 && guard++ < 10000)
                    g.Tick(0.001);
                Assert.IsTrue(g.Stop(), "intento " + a);
            }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ManualQuality.Perfect, g.Quality);
            Assert.AreEqual(cfg.ReputationPerPerfect, g.ReputationDelta(0));
            Assert.AreEqual(0, g.ReputationDelta(cfg.ReputationFloor), "con la reputación por los suelos ya no baja más");
        }

        [Test]
        public void GymMissesAreWorse()
        {
            var cfg = Mg.Gym;
            var g = new GymMinigame(cfg, 21);
            for (int a = 0; a < cfg.Attempts; a++)
            {
                int guard = 0;
                while (System.Math.Min(System.Math.Abs(g.Pointer - g.Target), 1 - System.Math.Abs(g.Pointer - g.Target)) < 0.4 && guard++ < 10000)
                    g.Tick(0.001);
                Assert.IsFalse(g.Stop());
            }
            Assert.AreEqual(ManualQuality.Skipped, g.Quality);
            Assert.AreEqual(0, g.ReputationDelta(0));
        }

        [Test]
        public void HotelFastCornersAndCentredChocolateIsPerfect()
        {
            var g = new HotelMinigame(Mg.Hotel);
            for (int c = 0; c < 4; c++) { g.Tick(0.3); g.Pull(c, 1); }
            Assert.AreEqual(HotelPhase.Chocolate, g.Phase);
            g.Place();
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ManualQuality.Perfect, g.Quality);
        }

        [Test]
        public void HotelSlowAndOffCentreIsGood()
        {
            var g = new HotelMinigame(Mg.Hotel);
            for (int c = 0; c < 4; c++) { g.Tick(2.5); g.Pull(c, 0.5); g.Pull(c, 0.5); }
            // Espera a que la chocolatina esté en un extremo.
            int guard = 0;
            while (System.Math.Abs(g.ChocolatePos - 0.5) < 0.45 && guard++ < 10000) g.Tick(0.005);
            g.Place();
            Assert.AreEqual(ManualQuality.Good, g.Quality);
            Assert.Less(g.Accuracy, Mg.Hotel.GreatAccuracy);
        }
    }
}
