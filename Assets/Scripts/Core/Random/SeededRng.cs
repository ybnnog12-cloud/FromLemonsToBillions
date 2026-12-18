namespace Lemons.Core.Random
{
    /// <summary>
    /// Azar con semilla (SplitMix64). El estado es un número que vive en GameState: la partida es reproducible
    /// y se puede guardar a mitad sin perder la secuencia.
    /// </summary>
    public static class SeededRng
    {
        public static ulong Next(ref ulong state)
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Número en [0, 1).</summary>
        public static double NextDouble(ref ulong state) => (Next(ref state) >> 11) * (1.0 / (1UL << 53));

        /// <summary>Entero en [min, maxExclusive).</summary>
        public static int Range(ref ulong state, int min, int maxExclusive) =>
            min + (int)(NextDouble(ref state) * (maxExclusive - min));
    }
}
