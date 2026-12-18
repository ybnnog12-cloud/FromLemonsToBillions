namespace Lemons.Core.Simulation
{
    /// <summary>
    /// Convierte una demanda continua (clientes/s) en llegadas enteras de clientes visibles.
    /// Determinista: sin azar, para que los tests sean reproducibles.
    /// </summary>
    public sealed class ArrivalClock
    {
        public double Progress { get; private set; }

        /// <summary>Devuelve cuántos clientes llegan en este paso.</summary>
        public int Advance(double dt, double customersPerSecond)
        {
            if (customersPerSecond <= 0 || dt <= 0) return 0;
            Progress += customersPerSecond * dt;
            int arrivals = (int)Progress;
            Progress -= arrivals;
            return arrivals;
        }
    }
}
