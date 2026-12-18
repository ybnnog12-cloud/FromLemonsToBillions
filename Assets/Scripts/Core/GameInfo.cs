namespace Lemons.Core
{
    /// <summary>Información básica del juego. Sin dependencias de Unity.</summary>
    public static class GameInfo
    {
        public const string InternalName = "FromLemonsToBillions";
        public const int SaveVersion = 3;
        public const double TickRateHz = 10.0;
        public const double TickSeconds = 1.0 / TickRateHz;
    }
}
