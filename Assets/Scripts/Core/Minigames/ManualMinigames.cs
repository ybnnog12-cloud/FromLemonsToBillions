using System;
using System.Collections.Generic;
using Lemons.Core.Data;
using Lemons.Core.Random;
using Lemons.Core.Simulation;

namespace Lemons.Core.Minigames
{
    /// <summary>Lo común a los minijuegos manuales (§7): duran unos segundos y acaban con una calidad.</summary>
    public interface IManualMinigame
    {
        bool Done { get; }
        ManualQuality Quality { get; }
        double Elapsed { get; }
        void Tick(double dt);
    }

    internal static class Grade
    {
        public static ManualQuality ByTime(double seconds, double perfect, double great) =>
            seconds <= perfect ? ManualQuality.Perfect : seconds <= great ? ManualQuality.Great : ManualQuality.Good;
    }

    // ------------------------------------------------------------------ 2. Tacos

    /// <summary>
    /// Tacos (§7.2): la comanda es una lista de ingredientes (siempre empieza por tortilla) y hay que añadirlos en
    /// orden. Equivocarse no rompe el taco pero quita calidad; los pedidos seguidos sin errores hacen combo.
    /// </summary>
    public sealed class TacosMinigame : IManualMinigame
    {
        private readonly TacosConfig cfg;
        public IReadOnlyList<string> Order { get; }
        public int Next { get; private set; }
        public int Mistakes { get; private set; }
        public double Elapsed { get; private set; }
        public bool Done { get; private set; }
        public ManualQuality Quality { get; private set; } = ManualQuality.Skipped;
        /// <summary>Combo tras este pedido (0 si hubo errores).</summary>
        public int ComboAfter { get; private set; }
        private readonly int comboBefore;

        public TacosMinigame(TacosConfig config, ulong seed, int combo)
        {
            cfg = config;
            comboBefore = combo;
            var order = new List<string> { cfg.Ingredients[0] };
            ulong rng = seed;
            int length = SeededRng.Range(ref rng, cfg.OrderMin, cfg.OrderMax + 1);
            var pool = new List<string>(cfg.Ingredients);
            pool.RemoveAt(0);
            while (order.Count < length && pool.Count > 0)
            {
                int i = SeededRng.Range(ref rng, 0, pool.Count);
                order.Add(pool[i]);
                pool.RemoveAt(i);
            }
            Order = order;
        }

        /// <summary>Echa un ingrediente. Devuelve true si era el que tocaba.</summary>
        public bool Add(string ingredient)
        {
            if (Done) return false;
            if (ingredient != Order[Next]) { Mistakes++; return false; }
            Next++;
            if (Next >= Order.Count) Finish(true);
            return true;
        }

        public void Tick(double dt)
        {
            if (Done) return;
            Elapsed += dt;
            if (Elapsed >= cfg.MaxSeconds) Finish(false);
        }

        private void Finish(bool complete)
        {
            Done = true;
            if (!complete) { Quality = ManualQuality.Skipped; ComboAfter = 0; return; }
            if (Mistakes == 0) Quality = Grade.ByTime(Elapsed, cfg.PerfectSeconds, cfg.GreatSeconds);
            else Quality = Mistakes <= cfg.GreatMaxMistakes && Elapsed <= cfg.GreatSeconds ? ManualQuality.Great : ManualQuality.Good;
            ComboAfter = Mistakes == 0 ? comboBefore + 1 : 0;
        }

        /// <summary>Propina extra por combo (fracción del ticket).</summary>
        public double ComboTip => Done && Mistakes == 0 ? Math.Min(ComboAfter, cfg.ComboMax) * cfg.ComboTipPerStep : 0;
    }

    // ------------------------------------------------------------------ 3. Lavado

    public enum WashPhase { Soap, Rinse, Done }

    /// <summary>
    /// Lavado de coches (§7.3): una rejilla de manchas sobre la carrocería; primero se enjabonan con la esponja y
    /// luego se aclaran con la manguera. Coordenadas normalizadas 0-1.
    /// </summary>
    public sealed class CarWashMinigame : IManualMinigame
    {
        /// <summary>0 limpio, 1 sucio, 2 enjabonado, 3 aclarado.</summary>
        private readonly byte[,] cells;
        private readonly CarWashConfig cfg;
        private readonly int dirty;
        private int soaped, rinsed;
        public int Size => cfg.GridSize;
        public WashPhase Phase { get; private set; } = WashPhase.Soap;
        public double Elapsed { get; private set; }
        public bool Done => Phase == WashPhase.Done;
        public ManualQuality Quality { get; private set; } = ManualQuality.Skipped;
        public double SoapProgress => dirty == 0 ? 1 : (double)soaped / dirty;
        public double RinseProgress => dirty == 0 ? 1 : (double)rinsed / dirty;

        public CarWashMinigame(CarWashConfig config, ulong seed)
        {
            cfg = config;
            int n = cfg.GridSize;
            cells = new byte[n, n];
            ulong rng = seed;
            // Manchas: unos cuantos borrones circulares.
            for (int b = 0; b < cfg.Blobs; b++)
            {
                double cx = SeededRng.NextDouble(ref rng), cy = 0.2 + 0.6 * SeededRng.NextDouble(ref rng);
                double r = cfg.BlobRadius * (0.7 + 0.6 * SeededRng.NextDouble(ref rng));
                for (int x = 0; x < n; x++)
                    for (int y = 0; y < n; y++)
                    {
                        double dx = (x + 0.5) / n - cx, dy = (y + 0.5) / n - cy;
                        if (dx * dx + dy * dy <= r * r) cells[x, y] = 1;
                    }
            }
            foreach (var c in cells) if (c == 1) dirty++;
        }

        public byte Cell(int x, int y) => cells[x, y];

        /// <summary>Pasa la esponja (fase de jabón) o la manguera (fase de aclarado) por un punto.</summary>
        public void Brush(double u, double v)
        {
            if (Done) return;
            int n = cfg.GridSize;
            double r = cfg.BrushRadius;
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                {
                    double dx = (x + 0.5) / n - u, dy = (y + 0.5) / n - v;
                    if (dx * dx + dy * dy > r * r) continue;
                    if (Phase == WashPhase.Soap && cells[x, y] == 1) { cells[x, y] = 2; soaped++; }
                    else if (Phase == WashPhase.Rinse && cells[x, y] == 2) { cells[x, y] = 3; rinsed++; }
                }
            if (Phase == WashPhase.Soap && SoapProgress >= cfg.DoneThreshold) Phase = WashPhase.Rinse;
            else if (Phase == WashPhase.Rinse && RinseProgress >= cfg.DoneThreshold) Finish(true);
        }

        public void Tick(double dt)
        {
            if (Done) return;
            Elapsed += dt;
            if (Elapsed >= cfg.MaxSeconds) Finish(Phase == WashPhase.Rinse);
        }

        private void Finish(bool clean)
        {
            Phase = WashPhase.Done;
            Quality = clean ? Grade.ByTime(Elapsed, cfg.PerfectSeconds, cfg.GreatSeconds) : ManualQuality.Skipped;
            if (clean && Elapsed >= cfg.MaxSeconds) Quality = ManualQuality.Good;
        }
    }

    // ------------------------------------------------------------------ 4. Arte latte

    /// <summary>
    /// Arte latte (§7.4): se dibuja sobre la espuma y se compara con la plantilla. Puntuación = cobertura
    /// (cuánto de la plantilla has repasado) × precisión (cuánto de lo dibujado cae sobre ella).
    /// </summary>
    public sealed class LatteMinigame : IManualMinigame
    {
        public static readonly string[] Shapes = { "heart", "leaf", "logo" };
        private readonly LatteConfig cfg;
        private readonly List<(double x, double y)> drawn = new List<(double, double)>();
        public string Shape { get; }
        public IReadOnlyList<(double x, double y)> Template { get; }
        public IReadOnlyList<(double x, double y)> Drawn => drawn;
        public double Elapsed { get; private set; }
        public bool Done { get; private set; }
        public double Score { get; private set; }
        public ManualQuality Quality { get; private set; } = ManualQuality.Skipped;

        public LatteMinigame(LatteConfig config, ulong seed)
        {
            cfg = config;
            ulong rng = seed;
            Shape = Shapes[SeededRng.Range(ref rng, 0, Shapes.Length)];
            Template = TemplatePoints(Shape, 64);
        }

        /// <summary>Puntos de la plantilla en el cuadrado 0-1 (y hacia abajo).</summary>
        public static List<(double x, double y)> TemplatePoints(string shape, int count)
        {
            var p = new List<(double, double)>();
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count * 2 * Math.PI;
                switch (shape)
                {
                    case "heart":
                        double hx = 16 * Math.Pow(Math.Sin(t), 3);
                        double hy = 13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t);
                        p.Add((0.5 + hx / 40, 0.48 - hy / 40));
                        break;
                    case "leaf":
                        // Hoja: dos arcos que se juntan en las puntas.
                        double s = Math.Sin(t);
                        p.Add((0.5 + 0.18 * s * (1 - 0.2 * Math.Cos(t)), 0.5 - 0.36 * Math.Cos(t)));
                        break;
                    default:
                        // Logo: un limón (elipse ancha).
                        p.Add((0.5 + 0.32 * Math.Cos(t), 0.5 + 0.22 * Math.Sin(t)));
                        break;
                }
            }
            return p;
        }

        public void AddPoint(double u, double v)
        {
            if (Done) return;
            if (drawn.Count > 0)
            {
                var last = drawn[drawn.Count - 1];
                if (Dist2(last, (u, v)) < cfg.MinPointSpacing * cfg.MinPointSpacing) return;
            }
            drawn.Add((u, v));
        }

        public void Tick(double dt)
        {
            if (Done) return;
            Elapsed += dt;
            if (Elapsed >= cfg.MaxSeconds) Serve();
        }

        /// <summary>Entregar la taza: se puntúa lo dibujado.</summary>
        public void Serve()
        {
            if (Done) return;
            Done = true;
            Score = Evaluate(Template, drawn, cfg.Tolerance);
            Quality = Score >= cfg.PerfectScore ? ManualQuality.Perfect
                : Score >= cfg.GreatScore ? ManualQuality.Great
                : Score >= cfg.GoodScore ? ManualQuality.Good : ManualQuality.Skipped;
        }

        public static double Evaluate(IReadOnlyList<(double x, double y)> template, IReadOnlyList<(double x, double y)> drawn, double tolerance)
        {
            if (drawn.Count == 0) return 0;
            double tol2 = tolerance * tolerance;
            int covered = 0;
            foreach (var t in template)
                foreach (var d in drawn)
                    if (Dist2(t, d) <= tol2) { covered++; break; }
            int precise = 0;
            foreach (var d in drawn)
                if (DistToPolyline2(d, template) <= tol2) precise++;
            return (double)covered / template.Count * ((double)precise / drawn.Count);
        }

        private static double Dist2((double x, double y) a, (double x, double y) b) => (a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y);

        private static double DistToPolyline2((double x, double y) p, IReadOnlyList<(double x, double y)> poly)
        {
            double best = double.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                double vx = b.x - a.x, vy = b.y - a.y;
                double len2 = vx * vx + vy * vy;
                double t = len2 <= 0 ? 0 : Math.Max(0, Math.Min(1, ((p.x - a.x) * vx + (p.y - a.y) * vy) / len2));
                double cx = a.x + t * vx, cy = a.y + t * vy;
                best = Math.Min(best, (p.x - cx) * (p.x - cx) + (p.y - cy) * (p.y - cy));
            }
            return best;
        }
    }

    // ------------------------------------------------------------------ 5. Gimnasio

    /// <summary>
    /// Gimnasio (§7.5): el cliente intenta darse de baja varias veces; en cada intento gira una ruleta de excusas y
    /// hay que pararla en el sector bueno. Cuanto mejor lo haces, peor para tu reputación (chiste).
    /// </summary>
    public sealed class GymMinigame : IManualMinigame
    {
        private readonly GymConfig cfg;
        private ulong rng;
        public int Attempt { get; private set; }
        public int Successes { get; private set; }
        /// <summary>Posición de la aguja en la ruleta, 0-1.</summary>
        public double Pointer { get; private set; }
        /// <summary>Centro del sector bueno, 0-1.</summary>
        public double Target { get; private set; }
        public double TargetWidth => cfg.SegmentWidth;
        public int Attempts => cfg.Attempts;
        public double Elapsed { get; private set; }
        public bool Done { get; private set; }
        public ManualQuality Quality { get; private set; } = ManualQuality.Skipped;
        /// <summary>Resultado del último intento: null si aún no hay, true acertado.</summary>
        public bool? LastHit { get; private set; }
        /// <summary>Excusa que toca en este intento (índice; la presentación pone el texto).</summary>
        public int Excuse { get; private set; }

        public GymMinigame(GymConfig config, ulong seed)
        {
            cfg = config;
            rng = seed;
            NewTarget();
        }

        private void NewTarget()
        {
            Target = SeededRng.NextDouble(ref rng);
            Excuse = SeededRng.Range(ref rng, 0, cfg.Excuses);
        }

        public void Tick(double dt)
        {
            if (Done) return;
            Elapsed += dt;
            Pointer = (Pointer + dt * cfg.SpinsPerSecond * (1 + Attempt * cfg.SpeedUpPerAttempt)) % 1.0;
            if (Elapsed >= cfg.MaxSeconds) Finish();
        }

        public bool Stop()
        {
            if (Done) return false;
            double d = Math.Abs(Pointer - Target);
            d = Math.Min(d, 1 - d);
            bool hit = d <= cfg.SegmentWidth / 2;
            LastHit = hit;
            if (hit) Successes++;
            Attempt++;
            if (Attempt >= cfg.Attempts) Finish();
            else NewTarget();
            return hit;
        }

        private void Finish()
        {
            Done = true;
            Quality = Successes >= cfg.Attempts ? ManualQuality.Perfect
                : Successes >= cfg.Attempts - 1 ? ManualQuality.Great
                : Successes >= 1 ? ManualQuality.Good : ManualQuality.Skipped;
        }

        /// <summary>Reputación que cuesta esta "retención" (solo un Perfecto, y no por debajo del suelo de datos).</summary>
        public int ReputationDelta(int reputation) =>
            Done && Quality == ManualQuality.Perfect && reputation > cfg.ReputationFloor ? cfg.ReputationPerPerfect : 0;
    }

    // ------------------------------------------------------------------ 6. Hotel

    public enum HotelPhase { Corners, Chocolate, Done }

    /// <summary>
    /// Hotel (§7.6): tirar de las cuatro esquinas de la sábana (arrastrando hacia fuera) y dejar la chocolatina en el
    /// centro de la almohada, que se balancea. Calidad = rapidez en las esquinas + puntería con la chocolatina.
    /// </summary>
    public sealed class HotelMinigame : IManualMinigame
    {
        private readonly HotelConfig cfg;
        private readonly double[] pulled = new double[4];
        public HotelPhase Phase { get; private set; } = HotelPhase.Corners;
        public double Elapsed { get; private set; }
        public double CornersSeconds { get; private set; }
        /// <summary>Posición de la chocolatina en su vaivén, 0-1 (0,5 = centro).</summary>
        public double ChocolatePos { get; private set; } = 0.5;
        public double Accuracy { get; private set; }
        public bool Done => Phase == HotelPhase.Done;
        public ManualQuality Quality { get; private set; } = ManualQuality.Skipped;

        public HotelMinigame(HotelConfig config) { cfg = config; }

        public double Corner(int i) => pulled[i];
        public bool CornerDone(int i) => pulled[i] >= 1;

        /// <summary>Tira de una esquina: <paramref name="amount"/> en fracciones del tirón necesario.</summary>
        public void Pull(int corner, double amount)
        {
            if (Phase != HotelPhase.Corners || corner < 0 || corner > 3 || amount <= 0) return;
            pulled[corner] = Math.Min(1, pulled[corner] + amount);
            for (int i = 0; i < 4; i++) if (pulled[i] < 1) return;
            CornersSeconds = Elapsed;
            Phase = HotelPhase.Chocolate;
        }

        public void Tick(double dt)
        {
            if (Done) return;
            Elapsed += dt;
            if (Phase == HotelPhase.Chocolate)
                ChocolatePos = 0.5 + 0.5 * Math.Sin((Elapsed - CornersSeconds) * cfg.ChocolateSwingSpeed);
            if (Elapsed >= cfg.MaxSeconds) { Phase = HotelPhase.Done; Quality = ManualQuality.Skipped; }
        }

        /// <summary>Soltar la chocolatina.</summary>
        public void Place()
        {
            if (Phase != HotelPhase.Chocolate) return;
            Accuracy = 1 - Math.Abs(ChocolatePos - 0.5) * 2;
            Phase = HotelPhase.Done;
            bool fast = CornersSeconds <= cfg.PerfectCornerSeconds, ok = CornersSeconds <= cfg.GreatCornerSeconds;
            Quality = fast && Accuracy >= cfg.PerfectAccuracy ? ManualQuality.Perfect
                : ok && Accuracy >= cfg.GreatAccuracy ? ManualQuality.Great : ManualQuality.Good;
        }
    }
}
