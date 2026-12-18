using Lemons.Core.Events;
using Lemons.Core.Simulation;

namespace Lemons.Core.Tutorial
{
    /// <summary>Pasos de los primeros minutos (§15). El orden importa: se guardan como número.</summary>
    public enum TutorialStep
    {
        MeetPaco = 0,
        FirstLemonade = 1,
        FirstUpgrade = 2,
        SaveGoal = 3,
    }

    /// <summary>
    /// Avanza el tutorial escuchando lo que pasa en la partida. El paso vive en GameState para poder guardarse.
    /// La presentación muestra la tarjeta de objetivo según el paso.
    /// </summary>
    public sealed class TutorialFlow
    {
        private readonly GameSimulation sim;

        public TutorialFlow(GameSimulation sim)
        {
            this.sim = sim;
            sim.Events.Subscribe<SaleEvent>(OnSale);
            sim.Events.Subscribe<LevelBoughtEvent>(_ => Reach(TutorialStep.FirstUpgrade, TutorialStep.SaveGoal));
        }

        public TutorialStep Step => (TutorialStep)sim.State.TutorialStep;

        /// <summary>Meta de ahorro del último paso, si hay datos.</summary>
        public double SaveGoal => sim.Data.Minigames?.Tutorial?.SaveGoal ?? 0;

        /// <summary>Progreso 0-1 del objetivo actual (solo tiene sentido en el paso de ahorro).</summary>
        public double Progress => Step == TutorialStep.SaveGoal && SaveGoal > 0 ? System.Math.Min(1.0, sim.State.Money / SaveGoal) : 0;

        public void TalkedToPaco() => Reach(TutorialStep.MeetPaco, TutorialStep.FirstLemonade);

        private void OnSale(SaleEvent e)
        {
            if (e.Manual) Reach(TutorialStep.FirstLemonade, TutorialStep.FirstUpgrade);
        }

        /// <summary>Solo avanza si estamos exactamente en <paramref name="from"/>: los pasos no se saltan ni retroceden.</summary>
        private void Reach(TutorialStep from, TutorialStep to)
        {
            if (Step != from) return;
            sim.State.TutorialStep = (int)to;
            sim.Events.Publish(new TutorialStepEvent(to));
        }
    }
}
