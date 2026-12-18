using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Lemons.Core.Data;
using NUnit.Framework;

namespace Lemons.Tests.Balance
{
    /// <summary>
    /// Simulador de balance (§20.4, §21 M6): valida que los estilos equilibrado, tiburón y honrado
    /// llegan a la primera mudanza (1 M $) dentro de los objetivos de §6.5 (±20 %).
    /// </summary>
    [Category("Balance")]
    public class BalanceTests
    {
        private static string R(string f) => File.ReadAllText(Path.Combine("Assets", "Data", f));

        private static GameData LoadAll() => DataLoader.Load(
            R("economy.json"), R("businesses.json"), R("weather.json"), R("minigames.json"), R("employees.json"),
            R(Path.Combine("cities", "city_01.json")), R("vehicles.json"), R("shop.json"),
            R(Path.Combine("events", "villalimon.json")), R("rival.json"));

        private static List<BalanceBot> RunStyle(PlayStyle style)
        {
            var runs = new List<BalanceBot>();
            foreach (var seed in BalanceBot.Seeds)
                runs.Add(new BalanceBot(LoadAll(), seed, style));
            var tasks = runs.ConvertAll(bot => Task.Run(() => bot.Run(BalanceBot.MaxSeconds, BalanceBot.NetWorthGoal)));
            Task.WaitAll(tasks.ToArray());
            return runs;
        }

        [Test, Timeout(120000)]
        public void FirstCityPacingMatchesTheDesign()
        {
            var runs = RunStyle(PlayStyle.Balanced);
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

        [Test, Timeout(120000)]
        public void SharkAndHonestBothReachFirstMoveOnTime()
        {
            var shark = new List<BalanceBot>();
            var honest = new List<BalanceBot>();
            foreach (var seed in BalanceBot.Seeds)
            {
                shark.Add(new BalanceBot(LoadAll(), seed, PlayStyle.Shark));
                honest.Add(new BalanceBot(LoadAll(), seed, PlayStyle.Honest));
            }
            var all = new List<BalanceBot>();
            all.AddRange(shark);
            all.AddRange(honest);
            Task.WaitAll(all.ConvertAll(b => Task.Run(() => b.Run(BalanceBot.MaxSeconds, BalanceBot.NetWorthGoal))).ToArray());

            double target = 5 * 3600;
            double tShark = BalanceBot.Median(shark, "networth_goal");
            double tHonest = BalanceBot.Median(honest, "networth_goal");
            Assert.IsFalse(double.IsNaN(tShark), "Tiburón no llegó al millón");
            Assert.IsFalse(double.IsNaN(tHonest), "Honrado no llegó al millón");
            Assert.That(tShark / target, Is.InRange(0.8, 1.2), $"Tiburón: {tShark / 60:0.0} min (objetivo 300 min)");
            Assert.That(tHonest / target, Is.InRange(0.8, 1.2), $"Honrado: {tHonest / 60:0.0} min (objetivo 300 min)");

            var repShark = shark.ConvertAll(b => b.Ctx.Sim.State.Reputation);
            var repHonest = honest.ConvertAll(b => b.Ctx.Sim.State.Reputation);
            repShark.Sort();
            repHonest.Sort();
            Assert.LessOrEqual(repShark[repShark.Count / 2], -40, "Tiburón debería acabar con reputación muy negativa");
            Assert.GreaterOrEqual(repHonest[repHonest.Count / 2], 40, "Honrado debería acabar con reputación muy positiva");
        }
    }
}
