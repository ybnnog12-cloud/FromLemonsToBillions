using System;
using System.Collections.Generic;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Simulation;
using Lemons.Core.Staff;

namespace Lemons.Core.Save
{
    public sealed class OfflineLine
    {
        public string BusinessId { get; set; }
        public double Revenue { get; set; }
    }

    /// <summary>Informe del contable (§13): lo ganado y gastado mientras el jugador no estaba.</summary>
    public sealed class OfflineReport
    {
        /// <summary>Segundos reales fuera.</summary>
        public double AwaySeconds { get; set; }
        /// <summary>Segundos que cuentan (con el límite de horas). 0 = no hay informe.</summary>
        public double CountedSeconds { get; set; }
        public double Revenue { get; set; }
        public double Wages { get; set; }
        /// <summary>Ingredientes y mantenimiento de máquinas.</summary>
        public double Supplies { get; set; }
        public double Taxes { get; set; }
        public double Net { get; set; }
        /// <summary>0-1: el negocio ha perdido dinero; 2-5: ha ganado (de menos a más).</summary>
        public int CommentIndex { get; set; }
        public bool Capped => AwaySeconds > CountedSeconds && CountedSeconds > 0;
        public bool HasReport => CountedSeconds > 0;
        public List<OfflineLine> Lines { get; set; } = new List<OfflineLine>();
    }

    /// <summary>
    /// Progreso offline analítico (§13): solo producen los negocios con gerente, con el ingreso medio de un día de juego
    /// (curva horaria y horario de apertura, sin clima, Toque del Jefe ni hora punta) por el tiempo fuera, hasta el límite.
    /// Se descuentan sueldos, ingredientes, mantenimiento e impuestos. El reloj de juego no avanza.
    /// </summary>
    public static class OfflineModel
    {
        public const int CommentCount = 6;
        private const int SamplesPerDay = 96;

        public static OfflineReport Compute(GameData data, GameState state, double awaySeconds)
        {
            var c = data.Economy;
            var r = new OfflineReport { AwaySeconds = Math.Max(0, double.IsNaN(awaySeconds) ? 0 : awaySeconds) };
            if (r.AwaySeconds < c.OfflineMinSeconds) return r;
            double counted = Math.Min(r.AwaySeconds, c.OfflineCapHours * 3600.0);

            double revenue = 0, wages = 0, supplies = 0;
            // Se evalúa sobre una copia superficial del estado con otra hora y sin clima: el estado real no se toca.
            var probe = new GameState
            {
                Reputation = state.Reputation,
                GlobalIncomeMult = state.GlobalIncomeMult,
                OwnedItems = state.OwnedItems,
                Businesses = state.Businesses,
                Districts = state.Districts,
                WeatherId = null,
            };
            foreach (var kv in state.Businesses)
            {
                var st = kv.Value;
                if (st.Manager == null) continue;
                var def = data.Business(kv.Key);
                if (def == null) continue;
                double touch = st.BossTouch;
                st.BossTouch = 0;
                double rev = 0, sup = 0, sal = 0;
                for (int i = 0; i < SamplesPerDay; i++)
                {
                    probe.Time = (i + 0.5) * c.SecondsPerGameDay / SamplesPerDay;
                    var f = EconomyModel.Flow(data, def, st, probe);
                    rev += f.Revenue;
                    sup += f.Ingredients + f.Upkeep;
                    sal = f.Salaries;
                }
                st.BossTouch = touch;
                rev = rev / SamplesPerDay * counted;
                sup = sup / SamplesPerDay * counted;
                sal *= counted;
                revenue += rev;
                supplies += sup;
                wages += sal;
                r.Lines.Add(new OfflineLine { BusinessId = def.Id, Revenue = rev });
            }
            r.CountedSeconds = counted;
            r.Revenue = revenue;
            r.Wages = wages;
            r.Supplies = supplies;
            r.Taxes = c.TaxRate * Math.Max(0, revenue - wages - supplies);
            r.Net = revenue - wages - supplies - r.Taxes;
            r.CommentIndex = PickComment(r, state);
            return r;
        }

        /// <summary>Comentario del contable: 0-1 si se perdió dinero (o no hubo ventas), 2-5 según lo ganado por hora.</summary>
        private static int PickComment(OfflineReport r, GameState state)
        {
            int variant = (int)(state.Seed % 2 + (ulong)(r.CountedSeconds / 60)) % 2;
            if (r.Net <= 0) return variant;
            double perHour = r.Net / (r.CountedSeconds / 3600.0);
            double money = Math.Max(1, Math.Abs(state.Money));
            // Mucho respecto a lo que ya tienes: comentarios más eufóricos.
            double share = perHour / money;
            if (share < 0.02) return 2;
            if (share < 0.1) return 3;
            if (share < 0.5) return 4;
            return 5;
        }
    }
}
