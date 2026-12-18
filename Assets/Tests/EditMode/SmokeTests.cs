using Lemons.Core;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class SmokeTests
    {
        [Test]
        public void TickRateIsTenHertz() => Assert.AreEqual(0.1, GameInfo.TickSeconds, 1e-9);
    }
}
