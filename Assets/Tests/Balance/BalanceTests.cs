using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Lemons.Core.Data;
using NUnit.Framework;

namespace Lemons.Tests.Balance
{
    /// <summary>
    /// Simulador de balance (§20.4): un jugador razonable juega la primera ciudad hasta el millón de patrimonio
    /// (la primera mudanza) y cada hito de §6.5 debe caer a ±20 % de su objetivo.
    /// </summary>
    [Category("Balance")]
    public class BalanceTests
    {
        private static string R(string f) => File.ReadAllText(Path.Combine("Assets", "Data", f));

        [Test, Timeout(120000)]
        public void FirstCityPacingMatchesTheDesign()
        {
            // Cada semilla es una partida independiente (sin estado compartido): se juegan a la vez para caber en 2 min.
            var runs = new List<BalanceBot>();
            foreach (var seed in BalanceBot.Seeds)
                runs.Add(new BalanceBot(DataLoader.Load(R("economy.json"), R("businesses.json"), R("weather.json"), R("minigames.json"), R("employees.json"),
                    R(Path.Combine("cities", "city_01.json")), R("vehicles.json"), R("shop.json")), seed));
            var tasks = runs.ConvertAll(bot => Task.Run(() => bot.Run(BalanceBot.MaxSeconds, BalanceBot.NetWorthGoal)));
            Task.WaitAll(tasks.ToArray());
            var errors = new List<string>();
            foreach (var (id, target) in BalanceBot.Targets)
            {
                double t = BalanceBot.Median(runs, id);
                if (double.IsNaN(t)) { errors.Add($"{id}: no llega en {BalanceBot.MaxSeconds / 3600} h"); continue; }
                double ratio = t / target;
                if (ratio < 0.8 || ratio > 1.2) errors.Add($"{id}: {t / 60:0.0} min, objetivo {target / 60:0.0} min ({ratio:0.00})");
            }
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
