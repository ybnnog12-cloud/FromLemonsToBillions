using Lemons.Core.Data;
using Lemons.Core.Settings;
using Lemons.Core.Simulation;
using Lemons.Core.Tutorial;

namespace Lemons.Core
{
    /// <summary>
    /// Todo lo que una partida necesita, en un solo objeto que se pasa a quien lo use (§20.3: sin singletons con estado).
    /// </summary>
    public sealed class GameContext
    {
        public GameData Data { get; }
        public GameSimulation Sim { get; }
        public TutorialFlow Tutorial { get; }
        public GameSettings Settings { get; set; }

        public GameContext(GameData data, GameState state, GameSettings settings)
        {
            Data = data;
            Sim = new GameSimulation(data, state);
            Tutorial = new TutorialFlow(Sim);
            Settings = settings ?? new GameSettings();
        }

        public static GameContext NewGame(GameData data, ulong seed, GameSettings settings) =>
            new GameContext(data, GameSimulation.NewGame(data, seed), settings);
    }
}
