using Lemons.Core.Data;
using Lemons.Core.Minigames;
using Lemons.Core.Simulation;
using NUnit.Framework;

namespace Lemons.Tests
{
    public class LemonadeMinigameTests
    {
        private static LemonadeMinigameConfig Cfg => TestData.Load().Minigames.Lemonade;

        /// <summary>Mantiene pulsado hasta alcanzar el jugo pedido y suelta.</summary>
        private static void SqueezeTo(LemonadeMinigame g, double target)
        {
            while (g.Juice < target) g.Update(0.01, true, 0);
            g.Update(0.01, false, 0);
        }

        private static void StirTo(LemonadeMinigame g, double target)
        {
            while (g.Sugar < target) g.Update(0.01, false, 1);
        }

        private static LemonadeMinigame Play(double juice, double sugar)
        {
            var g = new LemonadeMinigame(Cfg);
            SqueezeTo(g, juice);
            StirTo(g, sugar);
            g.Confirm();
            g.Confirm();
            return g;
        }

        private static double ZoneMid => (Cfg.SugarZoneMin + Cfg.SugarZoneMax) / 2;

        [Test]
        public void StartsSqueezing() => Assert.AreEqual(LemonadePhase.Squeeze, new LemonadeMinigame(Cfg).Phase);

        [Test]
        public void HoldingFillsTheGlass()
        {
            var g = new LemonadeMinigame(Cfg);
            g.Update(1.0, true, 0);
            Assert.AreEqual(Cfg.JuiceFillPerSecond, g.Juice, 1e-9);
            Assert.AreEqual(LemonadePhase.Squeeze, g.Phase);
        }

        [Test]
        public void ReleasingWithoutJuiceDoesNotAdvance()
        {
            var g = new LemonadeMinigame(Cfg);
            g.Update(0.01, true, 0);
            g.Update(0.01, false, 0);
            Assert.AreEqual(LemonadePhase.Squeeze, g.Phase);
        }

        [Test]
        public void ReleasingWithJuiceMovesToSweeten()
        {
            var g = new LemonadeMinigame(Cfg);
            SqueezeTo(g, 0.5);
            Assert.AreEqual(LemonadePhase.Sweeten, g.Phase);
        }

        [Test]
        public void StirringOnlyCountsInSweetenPhase()
        {
            var g = new LemonadeMinigame(Cfg);
            g.Update(0.1, false, 5);
            Assert.AreEqual(0, g.Sugar);
        }

        [Test]
        public void ScrollDirectionDoesNotMatter()
        {
            var a = new LemonadeMinigame(Cfg); SqueezeTo(a, 0.5); a.Update(0.01, false, 3);
            var b = new LemonadeMinigame(Cfg); SqueezeTo(b, 0.5); b.Update(0.01, false, -3);
            Assert.AreEqual(a.Sugar, b.Sugar, 1e-12);
        }

        [Test]
        public void ConfirmWithoutSugarStaysInSweeten()
        {
            var g = new LemonadeMinigame(Cfg);
            SqueezeTo(g, 0.5);
            g.Confirm();
            Assert.AreEqual(LemonadePhase.Sweeten, g.Phase);
        }

        [Test]
        public void FullGlassAndRightSugarIsPerfect() => Assert.AreEqual(ManualQuality.Perfect, Play(0.95, ZoneMid).Quality);

        [Test]
        public void SpillingIsNeverBetterThanGood()
        {
            var g = Play(Cfg.JuiceSpill + 0.05, ZoneMid);
            Assert.IsTrue(g.Spilled);
            Assert.AreEqual(ManualQuality.Good, g.Quality);
        }

        [Test]
        public void AlmostFullGlassIsGreat() => Assert.AreEqual(ManualQuality.Great, Play((Cfg.JuiceGreat + Cfg.JuicePerfect) / 2, ZoneMid).Quality);

        [Test]
        public void TooSweetLowersQuality()
        {
            var g = Play(0.95, Cfg.SugarZoneMax + Cfg.SugarNearMargin + 0.1);
            Assert.AreEqual(ManualQuality.Good, g.Quality);
        }

        [Test]
        public void SlightlyOffSugarIsGreat()
        {
            var g = Play(0.95, Cfg.SugarZoneMax + Cfg.SugarNearMargin / 2);
            Assert.AreEqual(ManualQuality.Great, g.Quality);
        }

        [Test]
        public void SkipGivesBasicSale()
        {
            var g = new LemonadeMinigame(Cfg);
            g.Skip();
            Assert.AreEqual(LemonadePhase.Done, g.Phase);
            Assert.AreEqual(ManualQuality.Skipped, g.Quality);
        }

        [Test]
        public void TimeoutServesWhateverThereIs()
        {
            var g = new LemonadeMinigame(Cfg);
            for (int i = 0; i < 1000 && g.Phase != LemonadePhase.Done; i++) g.Update(0.05, false, 0);
            Assert.AreEqual(LemonadePhase.Done, g.Phase);
            Assert.LessOrEqual(g.Elapsed, Cfg.MaxSeconds + 0.05);
            Assert.AreEqual(ManualQuality.Good, g.Quality);
        }

        [Test]
        public void StationLevelSpeedsUpSqueezingWithCap()
        {
            var fast = new LemonadeMinigame(Cfg, squeezeSpeedMult: 2.0);
            fast.Update(0.1, true, 0);
            Assert.AreEqual(Cfg.JuiceFillPerSecond * 0.2, fast.Juice, 1e-9);
            var capped = new LemonadeMinigame(Cfg, squeezeSpeedMult: 100);
            capped.Update(0.1, true, 0);
            Assert.AreEqual(Cfg.JuiceFillPerSecond * 0.1 * Cfg.MaxPhaseSpeedMult, capped.Juice, 1e-9);
        }

        [Test]
        public void SlowMultipliersAreIgnored()
        {
            var g = new LemonadeMinigame(Cfg, squeezeSpeedMult: 0.1);
            g.Update(1.0, true, 0);
            Assert.AreEqual(Cfg.JuiceFillPerSecond, g.Juice, 1e-9);
        }

        [Test]
        public void TypicalPerfectRoundFitsInTwentySeconds()
        {
            var g = Play(0.95, ZoneMid);
            Assert.Less(g.Elapsed, 20);
        }

        [Test]
        public void DoneIgnoresFurtherInput()
        {
            var g = Play(0.95, ZoneMid);
            var q = g.Quality;
            g.Update(1, true, 10);
            g.Confirm();
            g.Skip();
            Assert.AreEqual(q, g.Quality);
        }
    }
}
