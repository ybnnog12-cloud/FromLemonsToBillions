using System;

namespace Lemons.Core.Economy
{
    /// <summary>Costes de nivel: coste(n) = base × r^n. Compras en bloque con suma geométrica cerrada (§6.2).</summary>
    public static class CostMath
    {
        /// <summary>Coste de subir del nivel <paramref name="level"/> al siguiente.</summary>
        public static double LevelCost(double baseCost, double rate, int level)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level));
            return baseCost * Math.Pow(rate, level);
        }

        /// <summary>Coste total de comprar <paramref name="count"/> niveles empezando en <paramref name="level"/>.</summary>
        public static double BulkCost(double baseCost, double rate, int level, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count == 0) return 0;
            if (Math.Abs(rate - 1.0) < 1e-12) return baseCost * count;
            return baseCost * Math.Pow(rate, level) * (Math.Pow(rate, count) - 1.0) / (rate - 1.0);
        }

        /// <summary>Cuántos niveles se pueden comprar con <paramref name="money"/> empezando en <paramref name="level"/> (botón "Máx").</summary>
        public static int MaxAffordable(double baseCost, double rate, int level, double money)
        {
            if (money <= 0 || baseCost <= 0) return 0;
            double first = baseCost * Math.Pow(rate, level);
            if (money < first) return 0;
            int n;
            if (Math.Abs(rate - 1.0) < 1e-12) n = (int)Math.Floor(money / baseCost);
            else n = (int)Math.Floor(Math.Log(money * (rate - 1.0) / first + 1.0) / Math.Log(rate));
            // Corrige errores de redondeo en los bordes.
            while (n > 0 && BulkCost(baseCost, rate, level, n) > money * (1 + 1e-12)) n--;
            while (BulkCost(baseCost, rate, level, n + 1) <= money) n++;
            return Math.Max(0, n);
        }
    }
}
