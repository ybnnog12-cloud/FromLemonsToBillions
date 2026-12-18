using Lemons.Core.Simulation;
using NUnit.Framework;

namespace Lemons.Tests
{
    /// <summary>Criterio de M1: 10 minutos de limonada dan ingresos dentro del rango esperado.</summary>
    public class LemonadeTenMinutesTest
    {
        /// <summary>
        /// Guion sencillo: el jugador vende a mano una limonada cada 8 s ("Genial"), compra niveles de exprimir
        /// cuando puede y a los 5 minutos contrata una persona por estación. Rango esperado: entre 100 $ y 400 $ ganados.
        /// </summary>
        [Test]
        public void TenMinutesOfLemonadeEarnsExpectedRange()
        {
            var sim = TestData.NewSim(seed: 7);
            bool hired = false;
            for (int second = 0; second < 600; second++)
            {
                if (second % 8 == 0 && !hired)
                    sim.Execute(new ManualSaleCommand { BusinessId = "lemonade", Quality = ManualQuality.Great });
                if (second == 300)
                {
                    for (int i = 0; i < 3; i++) sim.Execute(new HireWorkerCommand { BusinessId = "lemonade", Station = i });
                    hired = true;
                }
                sim.Advance(1.0);
            }
            TestContext.WriteLine($"Ganado: {sim.State.TotalEarned:F2} $, dinero: {sim.State.Money:F2} $");
            Assert.That(sim.State.TotalEarned, Is.InRange(100.0, 400.0));
            Assert.Greater(sim.State.Money, 0);
        }
    }
}
