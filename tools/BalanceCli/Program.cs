using System;
using System.Collections.Generic;
using System.IO;
using Lemons.Core.Data;
using Lemons.Tests.Balance;

// Ejecuta el simulador de balance fuera de Unity: scripts/core.sh balance [semillas, p. ej. 1,2,3] [-v]
// Imprime cada hito con la mediana de las partidas y la nota OK/XX (±20 % del objetivo de §6.5).
public static class Program
{
    public static int Main(string[] args)
    {
        string dir = args[0];
        var seeds = new List<ulong>();
        if (args.Length > 1 && args[1] != "-v") foreach (var s in args[1].Split(',')) seeds.Add(ulong.Parse(s));
        else seeds.AddRange(BalanceBot.Seeds);
        bool verbose = Array.IndexOf(args, "-v") >= 0;
        string R(string f) => File.ReadAllText(Path.Combine(dir, f));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var runs = new List<BalanceBot>();
        foreach (var seed in seeds)
        {
            var data = DataLoader.Load(R("economy.json"), R("businesses.json"), R("weather.json"), R("minigames.json"), R("employees.json"),
                R("cities/city_01.json"), R("vehicles.json"), R("shop.json"));
            var bot = new BalanceBot(data, seed);
            if (verbose) { Console.WriteLine($"== semilla {seed}"); bot.Log = Console.WriteLine; bot.TraceEvery = int.Parse(Environment.GetEnvironmentVariable("TRACE") ?? "600"); }
            bot.Run(BalanceBot.MaxSeconds, BalanceBot.NetWorthGoal);
            runs.Add(bot);
            Console.WriteLine($"semilla {seed}: patrimonio {bot.Ctx.Sim.NetWorth():0} $ en {Fmt(bot.Time)}");
        }
        int bad = 0;
        foreach (var (id, target) in BalanceBot.Targets)
        {
            var times = new List<string>();
            foreach (var b in runs) times.Add(b.Milestones.TryGetValue(id, out double t) ? Fmt(t) : "-");
            double med = BalanceBot.Median(runs, id);
            double ratio = med / target;
            bool ok = ratio >= 0.8 && ratio <= 1.2;
            if (!ok) bad++;
            Console.WriteLine($"{(ok ? "OK " : "XX ")} {id,-16} objetivo {Fmt(target),8}  mediana {(double.IsNaN(med) ? "-" : Fmt(med)),8} ({ratio:0.00})  [{string.Join(" ", times)}]");
        }
        Console.WriteLine($"cálculo {watch.ElapsedMilliseconds} ms");
        return bad;
    }

    private static string Fmt(double s) => $"{(int)(s / 3600)}:{(int)(s % 3600 / 60):00}:{(int)(s % 60):00}";
}
