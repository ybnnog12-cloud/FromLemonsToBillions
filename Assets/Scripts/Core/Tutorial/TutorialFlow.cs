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
        /// <summary>El primo pide trabajo: primer empleado (§15, minutos 3-5).</summary>
        FirstHire = 3,
        SaveGoal = 4,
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
            sim.Events.Subscribe<LevelBoughtEvent>(OnLevel);
            sim.Events.Subscribe<WorkerHiredEvent>(_ => Reach(TutorialStep.FirstHire, TutorialStep.SaveGoal));
        }

        public TutorialStep Step => (TutorialStep)sim.State.TutorialStep;

        /// <summary>Meta de ahorro del último paso, si hay datos.</summary>
        public double SaveGoal => sim.Data.Minigames?.Tutorial?.SaveGoal ?? 0;

        /// <summary>Mejoras que pide el paso de mejorar el puesto.</summary>
        public int UpgradesNeeded => System.Math.Max(1, sim.Data.Minigames?.Tutorial?.UpgradesBeforeCousin ?? 1);

        /// <summary>Mejoras ya compradas en el negocio del primo (niveles por encima de 1).</summary>
        public int UpgradesDone
        {
            get
            {
                if (!sim.State.Businesses.TryGetValue(CousinBusiness, out var st)) return 0;
                int n = 0;
                foreach (var s in st.Stations) n += s.Level - 1;
                return n;
            }
        }

        /// <summary>Progreso 0-1 del objetivo actual (mejoras o ahorro; -1 si el paso no tiene barra).</summary>
        public double Progress => Step == TutorialStep.SaveGoal && SaveGoal > 0 ? System.Math.Min(1.0, sim.State.Money / SaveGoal)
            : Step == TutorialStep.FirstUpgrade ? System.Math.Min(1.0, (double)UpgradesDone / UpgradesNeeded) : 0;

        public void TalkedToPaco() => Reach(TutorialStep.MeetPaco, TutorialStep.FirstLemonade);

        /// <summary>Negocio donde el primo pide trabajo.</summary>
        public string CousinBusiness { get; set; } = "lemonade";

        private void OnLevel(LevelBoughtEvent e)
        {
            if (Step != TutorialStep.FirstUpgrade) return;
            if (UpgradesDone < UpgradesNeeded) return;
            if (sim.Data.Staff == null) { Reach(TutorialStep.FirstUpgrade, TutorialStep.SaveGoal); return; }
            Reach(TutorialStep.FirstUpgrade, TutorialStep.FirstHire);
            sim.OfferCousin(CousinBusiness);
        }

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
