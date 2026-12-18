using Lemons.Core.Economy;
using Lemons.Core.Simulation;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class EconomyModelTests
    {
        private static GameSimulation SimWithWorkers(int speed = 3, double morale = 70)
        {
            var sim = TestData.NewSim();
            for (int i = 0; i < 3; i++)
                sim.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = i, Speed = speed, Morale = morale });
            return sim;
        }

        [TestCase(0, 0.5)]
        [TestCase(50, 0.85)]
        [TestCase(100, 1.2)]
        [TestCase(-20, 0.5)]
        [TestCase(150, 1.2)]
        public void MoraleMultIsLinearAndClamped(double morale, double expected) =>
            Assert.AreEqual(expected, EconomyModel.MoraleMult(TestData.Load().Economy, morale), 1e-9);

        [Test]
        public void StationWithoutWorkersHasNoCapacity()
        {
            var sim = TestData.NewSim();
            var def = sim.Data.Business("lemonade");
            Assert.AreEqual(0, EconomyModel.StationCapacity(sim.Data.Economy, def.Stations[0], sim.State.Businesses["lemonade"].Stations[0]));
        }

        [Test]
        public void StationCapacityFormula()
        {
            var sim = SimWithWorkers(speed: 3, morale: 100);
            var def = sim.Data.Business("lemonade");
            double expected = 1.0 * 1.0 * (3 * 1.2) / def.Stations[0].BaseTime;
            Assert.AreEqual(expected, EconomyModel.StationCapacity(sim.Data.Economy, def.Stations[0], sim.State.Businesses["lemonade"].Stations[0]), 1e-9);
        }

        [Test]
        public void MachineMultipliesCapacity()
        {
            var sim = SimWithWorkers();
            var c = sim.Data.Economy; var def = sim.Data.Business("lemonade"); var st = sim.State.Businesses["lemonade"].Stations[0];
            double before = EconomyModel.StationCapacity(c, def.Stations[0], st);
            st.HasMachine = true;
            Assert.AreEqual(before * def.Stations[0].MachineMult, EconomyModel.StationCapacity(c, def.Stations[0], st), 1e-9);
        }

        [Test]
        public void BottleneckIsSlowestStation()
        {
            var sim = SimWithWorkers();
            var c = sim.Data.Economy; var def = sim.Data.Business("lemonade"); var st = sim.State.Businesses["lemonade"];
            double cap = EconomyModel.BusinessCapacity(c, def, st, out int bottleneck);
            Assert.AreEqual(0, bottleneck, "Exprimir es la estación más lenta");
            Assert.AreEqual(EconomyModel.StationCapacity(c, def.Stations[0], st.Stations[0]), cap, 1e-9);
            st.Stations[0].HasMachine = true;
            EconomyModel.BusinessCapacity(c, def, st, out bottleneck);
            Assert.AreNotEqual(0, bottleneck, "Con máquina, el cuello de botella se mueve");
        }

        [TestCase(1, 1.0)]
        [TestCase(5, 1.4)]
        [TestCase(10, 3.8)]
        [TestCase(50, 23.6)]
        public void LevelSpeedMultIncludesMilestones(int level, double expected)
        {
            var d = TestData.Load();
            Assert.AreEqual(expected, EconomyModel.LevelSpeedMult(d.Economy, d.Business("lemonade").Stations[0], level), 1e-9);
        }

        [TestCase(24, 1)]
        [TestCase(25, 3)]
        [TestCase(100, 9)]
        public void LevelTicketMult(int level, double expected) =>
            Assert.AreEqual(expected, EconomyModel.LevelTicketMult(TestData.Load().Economy, level), 1e-9);

        [TestCase(-100, 0.85)]
        [TestCase(-40, 0.93)]
        [TestCase(0, 1.0)]
        [TestCase(30, 1.07)]
        [TestCase(100, 1.15)]
        public void ReputationMult(int rep, double expected) =>
            Assert.AreEqual(expected, EconomyModel.ReputationMult(TestData.Load().Economy, rep), 1e-9);

        [TestCase(0, 6.0)]
        [TestCase(450, 18.0)]
        [TestCase(900, 6.0)]
        public void DayStartsAtSixAM(double time, double hour) =>
            Assert.AreEqual(hour, EconomyModel.HourOfDay(TestData.Load().Economy, time), 1e-9);

        [Test]
        public void HigherPriceLowersDemand()
        {
            var sim = TestData.NewSim();
            var def = sim.Data.Business("lemonade"); var st = sim.State.Businesses["lemonade"];
            sim.State.Time = 300;
            double d1 = EconomyModel.Demand(sim.Data, def, st, sim.State);
            st.Price = 2.0;
            double d2 = EconomyModel.Demand(sim.Data, def, st, sim.State);
            Assert.AreEqual(d1 * System.Math.Pow(2.0, -def.Elasticity), d2, 1e-12);
        }

        [Test]
        public void ClosedBusinessHasNoDemand()
        {
            var sim = TestData.NewSim();
            sim.State.Time = 900 * 21.0 / 24.0; // 03:00
            Assert.AreEqual(0, EconomyModel.Demand(sim.Data, sim.Data.Business("lemonade"), sim.State.Businesses["lemonade"], sim.State));
        }

        [Test]
        public void HeatwaveBoostsLemonade()
        {
            var sim = TestData.NewSim();
            var def = sim.Data.Business("lemonade"); var st = sim.State.Businesses["lemonade"];
            sim.State.Time = 300;
            double sunny = EconomyModel.Demand(sim.Data, def, st, sim.State);
            sim.State.WeatherId = "heatwave";
            Assert.AreEqual(sunny * 1.6, EconomyModel.Demand(sim.Data, def, st, sim.State), 1e-12);
        }

        [TestCase(0.2, 0.8)]
        [TestCase(0.9, 0.65)]
        public void RivalShareIsCapped(double share, double factor)
        {
            var sim = TestData.NewSim();
            var def = sim.Data.Business("lemonade"); var st = sim.State.Businesses["lemonade"];
            sim.State.Time = 300;
            double full = EconomyModel.Demand(sim.Data, def, st, sim.State);
            st.RivalShare = share;
            Assert.AreEqual(full * factor, EconomyModel.Demand(sim.Data, def, st, sim.State), 1e-12);
        }

        [Test]
        public void SalesAreMinOfDemandAndCapacity()
        {
            var sim = SimWithWorkers(speed: 1, morale: 0);
            sim.State.Time = 300;
            var f = EconomyModel.Flow(sim.Data, sim.Data.Business("lemonade"), sim.State.Businesses["lemonade"], sim.State);
            Assert.AreEqual(System.Math.Min(f.Demand, f.Capacity), f.Sales, 1e-12);
            Assert.Less(f.Capacity, f.Demand, "Un trabajador lento y desmotivado no da abasto");
        }

        [Test]
        public void LosingMoneyIsFlagged()
        {
            var sim = SimWithWorkers();
            sim.State.Time = 900 * 21.0 / 24.0; // 03:00, cerrado: hay sueldos pero no ventas
            var f = EconomyModel.Flow(sim.Data, sim.Data.Business("lemonade"), sim.State.Businesses["lemonade"], sim.State);
            Assert.IsTrue(f.IsLosingMoney);
            Assert.AreEqual(0, f.Revenue);
        }

        [Test]
        public void PriceIsClamped()
        {
            var c = TestData.Load().Economy;
            Assert.AreEqual(c.PriceMin, EconomyModel.ClampPrice(c, 0.01));
            Assert.AreEqual(c.PriceMax, EconomyModel.ClampPrice(c, 99));
        }
    }
}
