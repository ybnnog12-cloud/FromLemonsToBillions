using System;
using Lemons.Core.Economy;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class CostMathTests
    {
        [TestCase(10, 1.07, 0, 10)]
        [TestCase(10, 1.07, 1, 10.7)]
        [TestCase(10, 1.10, 2, 12.1)]
        [TestCase(5, 1.15, 3, 7.6044)]
        public void LevelCostFollowsExponential(double baseCost, double r, int level, double expected) =>
            Assert.AreEqual(expected, CostMath.LevelCost(baseCost, r, level), 1e-3);

        [Test]
        public void LevelCostRejectsNegativeLevel() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => CostMath.LevelCost(1, 1.1, -1));

        [TestCase(1)]
        [TestCase(10)]
        [TestCase(100)]
        public void BulkCostMatchesLoop(int count)
        {
            double loop = 0;
            for (int i = 0; i < count; i++) loop += CostMath.LevelCost(15, 1.07, 4 + i);
            Assert.AreEqual(loop, CostMath.BulkCost(15, 1.07, 4, count), loop * 1e-9);
        }

        [Test]
        public void BulkCostOfZeroIsZero() => Assert.AreEqual(0, CostMath.BulkCost(15, 1.07, 3, 0));

        [Test]
        public void BulkCostWithRateOneIsLinear() => Assert.AreEqual(50, CostMath.BulkCost(10, 1.0, 7, 5), 1e-9);

        [Test]
        public void BulkCostRejectsNegativeCount() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => CostMath.BulkCost(1, 1.1, 0, -1));

        [TestCase(0)]
        [TestCase(14.99)]
        public void MaxAffordableZeroWhenTooPoor(double money) => Assert.AreEqual(0, CostMath.MaxAffordable(15, 1.07, 0, money));

        [TestCase(15, 1)]
        [TestCase(31.05, 2)]
        [TestCase(1000, 0)]
        [TestCase(1e6, 0)]
        [TestCase(1e30, 0)]
        public void MaxAffordableIsExactlyTheLargestAffordable(double money, int expectedOrZeroToCheck)
        {
            int n = CostMath.MaxAffordable(15, 1.07, 0, money);
            if (expectedOrZeroToCheck > 0) Assert.AreEqual(expectedOrZeroToCheck, n);
            Assert.LessOrEqual(CostMath.BulkCost(15, 1.07, 0, n), money * (1 + 1e-12));
            Assert.Greater(CostMath.BulkCost(15, 1.07, 0, n + 1), money);
        }

        [Test]
        public void MaxAffordableWithRateOne() => Assert.AreEqual(7, CostMath.MaxAffordable(10, 1.0, 3, 75));
    }
}
