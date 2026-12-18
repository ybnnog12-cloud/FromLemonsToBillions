using System;
using Lemons.Core.Data;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class DataTests
    {
        [Test]
        public void RealDataLoadsAndValidates() => Assert.AreEqual(0, DataValidator.Validate(TestData.Load()).Count);

        [Test]
        public void HasTenBusinessesInOrder()
        {
            var d = TestData.Load();
            Assert.AreEqual(10, d.Businesses.Count);
            for (int i = 1; i < d.Businesses.Count; i++)
                Assert.Greater(d.Businesses[i].UnlockCost, d.Businesses[i - 1].UnlockCost);
        }

        [TestCase("lemonade", 0, 1, 1.07)]
        [TestCase("tacos", 200, 6, 1.08)]
        [TestCase("carwash", 2500, 25, 1.09)]
        [TestCase("space", 350e6, 500000, 1.15)]
        public void BusinessTableMatchesDesign(string id, double unlock, double ticket, double r)
        {
            var b = TestData.Load().Business(id);
            Assert.AreEqual(unlock, b.UnlockCost);
            Assert.AreEqual(ticket, b.TicketBase);
            Assert.AreEqual(r, b.CostRate, 1e-9);
        }

        [Test]
        public void ValidatorCatchesBadHourCurve()
        {
            var d = TestData.Fresh();
            d.Economy.HourCurve.RemoveAt(0);
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void ValidatorCatchesDuplicateIds()
        {
            var d = TestData.Fresh();
            d.Businesses[1].Id = d.Businesses[0].Id;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void ValidatorCatchesUnknownWeatherBusiness()
        {
            var d = TestData.Fresh();
            d.Weather[0].DemandByBusiness["ghost"] = 2;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void ValidatorCatchesBadTicket()
        {
            var d = TestData.Fresh();
            d.Businesses[0].TicketBase = 0;
            CollectionAssert.IsNotEmpty(DataValidator.Validate(d));
        }

        [Test]
        public void LoaderRejectsUnknownFields() =>
            Assert.Catch<Exception>(() => DataLoader.Load("{\"Nope\":1}", TestData.Read("businesses.json"), TestData.Read("weather.json")));
    }
}
