using System.IO;
using Lemons.Core.Data;
using Lemons.Core.Simulation;

namespace Lemons.Tests
{
    /// <summary>Carga los JSON reales de Assets/Data (el directorio de trabajo de Unity es la raíz del proyecto).</summary>
    public static class TestData
    {
        private static GameData cached;

        public static string Read(string name) => File.ReadAllText(Path.Combine("Assets", "Data", name));

        public static GameData Load() =>
            cached ??= DataLoader.Load(Read("economy.json"), Read("businesses.json"), Read("weather.json"), Read("minigames.json"), Read("employees.json"),
                Read(Path.Combine("cities", "city_01.json")), Read("vehicles.json"), Read("shop.json"),
                Read(Path.Combine("events", "villalimon.json")), Read("rival.json"));

        /// <summary>Copia fresca para tests que modifican los datos.</summary>
        public static GameData Fresh() =>
            DataLoader.Load(Read("economy.json"), Read("businesses.json"), Read("weather.json"), Read("minigames.json"), Read("employees.json"),
                Read(Path.Combine("cities", "city_01.json")), Read("vehicles.json"), Read("shop.json"),
                Read(Path.Combine("events", "villalimon.json")), Read("rival.json"));

        public static GameSimulation NewSim(ulong seed = 1)
        {
            var data = Load();
            return new GameSimulation(data, GameSimulation.NewGame(data, seed));
        }
    }
}
