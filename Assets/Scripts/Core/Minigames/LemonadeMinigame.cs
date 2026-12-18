using System;
using Lemons.Core.Data;
using Lemons.Core.Simulation;

namespace Lemons.Core.Minigames
{
    public enum LemonadePhase { Squeeze, Sweeten, Serve, Done }

    /// <summary>
    /// Minijuego de limonada (§7.1), sin Unity: exprimir (mantener pulsado), endulzar (girar la rueda)
    /// y servir. La presentación solo le pasa el input de cada fotograma y dibuja su estado.
    /// </summary>
    public sealed class LemonadeMinigame
    {
        private readonly LemonadeMinigameConfig cfg;
        private readonly double squeezeSpeed, sweetenSpeed;
        private bool wasSqueezing;

        public LemonadePhase Phase { get; private set; } = LemonadePhase.Squeeze;
        /// <summary>Vaso: 0 vacío, 1 lleno; por encima de JuiceSpill rebosa.</summary>
        public double Juice { get; private set; }
        public double Sugar { get; private set; }
        public bool Spilled => Juice > cfg.JuiceSpill;
        public double Elapsed { get; private set; }
        public ManualQuality Quality { get; private set; } = ManualQuality.Skipped;
        public LemonadeMinigameConfig Config => cfg;

        /// <param name="squeezeSpeedMult">Multiplicador del nivel de la estación de exprimir (§6.2), con tope en datos.</param>
        /// <param name="sweetenSpeedMult">Ídem para la estación de endulzar.</param>
        public LemonadeMinigame(LemonadeMinigameConfig config, double squeezeSpeedMult = 1.0, double sweetenSpeedMult = 1.0)
        {
            cfg = config ?? throw new ArgumentNullException(nameof(config));
            squeezeSpeed = Clamp(squeezeSpeedMult, 1.0, cfg.MaxPhaseSpeedMult);
            sweetenSpeed = Clamp(sweetenSpeedMult, 1.0, cfg.MaxPhaseSpeedMult);
        }

        /// <summary>Avanza un fotograma.</summary>
        /// <param name="squeezeHeld">Botón de exprimir mantenido.</param>
        /// <param name="stirNotches">Muescas de rueda (o equivalente del mando) giradas este fotograma, en cualquier sentido.</param>
        public void Update(double dt, bool squeezeHeld, double stirNotches)
        {
            if (Phase == LemonadePhase.Done) return;
            Elapsed += dt;
            switch (Phase)
            {
                case LemonadePhase.Squeeze:
                    if (squeezeHeld) Juice = Math.Min(cfg.JuiceSpill + 0.15, Juice + cfg.JuiceFillPerSecond * squeezeSpeed * dt);
                    // Soltar con algo de jugo pasa a endulzar; soltar sin jugo no hace nada.
                    else if (wasSqueezing && Juice >= cfg.JuiceMinToContinue) Phase = LemonadePhase.Sweeten;
                    wasSqueezing = squeezeHeld;
                    break;
                case LemonadePhase.Sweeten:
                    Sugar = Math.Min(1.0, Sugar + Math.Abs(stirNotches) * cfg.SugarPerNotch * sweetenSpeed);
                    break;
            }
            if (Elapsed >= cfg.MaxSeconds) Finish();
        }

        /// <summary>Confirmar: en endulzar pasa a servir; en servir entrega el vaso.</summary>
        public void Confirm()
        {
            if (Phase == LemonadePhase.Sweeten && Sugar > 0) Phase = LemonadePhase.Serve;
            else if (Phase == LemonadePhase.Serve) Finish();
        }

        /// <summary>Venta rápida sin minijuego (§7): sin propina.</summary>
        public void Skip()
        {
            if (Phase == LemonadePhase.Done) return;
            Quality = ManualQuality.Skipped;
            Phase = LemonadePhase.Done;
        }

        public int JuiceGrade()
        {
            if (Spilled || Juice < cfg.JuiceGreat) return 1;
            return Juice >= cfg.JuicePerfect ? 3 : 2;
        }

        public int SugarGrade()
        {
            if (Sugar >= cfg.SugarZoneMin && Sugar <= cfg.SugarZoneMax) return 3;
            if (Sugar >= cfg.SugarZoneMin - cfg.SugarNearMargin && Sugar <= cfg.SugarZoneMax + cfg.SugarNearMargin) return 2;
            return 1;
        }

        public bool SugarInZone => SugarGrade() == 3;

        private void Finish()
        {
            if (Phase == LemonadePhase.Done) return;
            // Perfecto = vaso lleno sin derramar y azúcar en su punto; la peor parte manda.
            Quality = (ManualQuality)Math.Min(JuiceGrade(), SugarGrade());
            Phase = LemonadePhase.Done;
        }

        private static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));
    }
}
