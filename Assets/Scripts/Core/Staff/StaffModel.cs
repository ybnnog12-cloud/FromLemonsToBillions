using System;
using System.Collections.Generic;
using Lemons.Core.Data;
using Lemons.Core.Economy;
using Lemons.Core.Random;
using Lemons.Core.Simulation;

namespace Lemons.Core.Staff
{
    /// <summary>
    /// Fórmulas de la plantilla (§8): fuerza de trabajo, sueldos, moral y efectos de los rasgos.
    /// Funciones puras salvo la generación de candidatos, que avanza el azar con semilla.
    /// Si los datos no traen plantilla (StaffData null) todo vale 1 y nadie tiene rasgos.
    /// </summary>
    public static class StaffModel
    {
        private static TraitDef Trait(StaffData s, WorkerState w) => s?.Trait(w.TraitId);

        /// <summary>Lo que aporta un empleado a su estación: velocidad × rasgo × moral.</summary>
        public static double Workforce(GameData d, WorkerState w) =>
            w.Speed * (Trait(d.Staff, w)?.SpeedMult ?? 1.0) * EconomyModel.MoraleMult(d.Economy, w.Morale);

        public static double StationWorkforce(GameData d, StationState st)
        {
            double sum = 0;
            foreach (var w in st.Workers) sum += Workforce(d, w);
            return sum;
        }

        /// <summary>Sueldo de mercado de un negocio: media de lo que piden sus estaciones.</summary>
        public static double MarketSalary(BusinessDef def)
        {
            double sum = 0;
            foreach (var s in def.Stations) sum += s.WorkerSalaryPerDay;
            return def.Stations.Count > 0 ? sum / def.Stations.Count : 0;
        }

        /// <summary>Multiplicador de todos los sueldos del negocio por rasgos como "Ninja del Excel".</summary>
        public static double BusinessSalaryMult(StaffData s, BusinessState b)
        {
            double m = 1;
            foreach (var st in b.Stations) foreach (var w in st.Workers) m *= Trait(s, w)?.BusinessSalaryMult ?? 1.0;
            if (b.Manager != null) m *= Trait(s, b.Manager)?.BusinessSalaryMult ?? 1.0;
            return Math.Max(0.5, m);
        }

        public static double WorkerSalaryPerDay(StaffData s, BusinessState b, WorkerState w) =>
            w.SalaryPerDay * (Trait(s, w)?.SalaryMult ?? 1.0) * b.WageMult * BusinessSalaryMult(s, b);

        public static double ManagerSalaryPerDay(StaffData s, BusinessState b) =>
            b.Manager == null ? 0 : WorkerSalaryPerDay(s, b, b.Manager) * (s?.Manager?.SalaryMult ?? 1.0);

        public static double PerksPerDay(StaffData s, BusinessState b) =>
            b.CulturePerk && s != null ? s.Morale.CulturePerkCostPerWorkerPerDay * b.CountWorkers() : 0;

        /// <summary>Sueldos + gerente + ventajas, por día. En huelga no se pagan los sueldos de los huelguistas.</summary>
        public static double CostsPerDay(StaffData s, BusinessState b)
        {
            double sum = ManagerSalaryPerDay(s, b) + PerksPerDay(s, b);
            if (b.Strike == StrikeStatus.Striking) return sum;
            // Igual que sumar WorkerSalaryPerDay de cada uno, pero el multiplicador común se calcula una sola vez (se llama en cada tick).
            double common = b.WageMult * BusinessSalaryMult(s, b);
            foreach (var st in b.Stations)
                foreach (var w in st.Workers) sum += w.SalaryPerDay * (Trait(s, w)?.SalaryMult ?? 1.0) * common;
            return sum;
        }

        /// <summary>Clientes extra o de menos por rasgos (Influencer, DJ aficionado...).</summary>
        public static double CustomerMult(StaffData s, BusinessState b)
        {
            // Un mismo rasgo no se acumula: diez influencers no traen diez veces más clientes que uno.
            double m = 1;
            if (s == null) return m;
            foreach (var t in s.Traits)
            {
                if (t.CustomerMult == 1.0) continue;
                if (HasTrait(b, t.Id)) m *= t.CustomerMult;
            }
            return m;
        }

        private static bool HasTrait(BusinessState b, string traitId)
        {
            foreach (var st in b.Stations)
                foreach (var w in st.Workers)
                    if (w.TraitId == traitId) return true;
            return false;
        }

        /// <summary>Suma de la moral que aportan los rasgos de todo el equipo (gerente incluido).</summary>
        public static double TeamMoraleSum(StaffData s, BusinessState b)
        {
            double t = 0;
            foreach (var st in b.Stations) foreach (var w in st.Workers) t += Trait(s, w)?.TeamMorale ?? 0;
            if (b.Manager != null) t += Trait(s, b.Manager)?.TeamMorale ?? 0;
            return t;
        }

        public static int EffectiveHonesty(StaffData s, WorkerState w) =>
            Math.Max(1, Math.Min(5, w.Honesty + (Trait(s, w)?.HonestyDelta ?? 0)));

        /// <summary>Caja de las ventas automáticas: pérdidas por poca honradez y propinas por simpatía (§8.1).</summary>
        public static double CashMult(StaffData s, BusinessState b)
        {
            if (s == null) return 1;
            int n = 0;
            double dishonest = 0, kind = 0;
            foreach (var w in b.AllWorkers())
            {
                n++;
                dishonest += 5 - EffectiveHonesty(s, w);
                kind += w.Kindness - 3;
            }
            if (n == 0) return 1;
            double loss = Math.Max(0, 1 - s.Work.LossPerDishonestPoint * dishonest / n);
            return loss * (1 + s.Work.TipPerKindPoint * kind / n);
        }

        public static double MoraleCap(StaffData s, WorkerState w) => Math.Min(100, Trait(s, w)?.MoraleCap ?? 100);

        /// <summary>Hacia dónde tiende la moral de un empleado (§8.2).</summary>
        public static double MoraleTarget(GameData d, GameState g, BusinessState b, WorkerState w) =>
            MoraleTarget(d, g, b, w, TeamMoraleSum(d.Staff, b));

        /// <summary>Igual, con la suma del equipo ya calculada (cada uno no cuenta su propio rasgo).</summary>
        public static double MoraleTarget(GameData d, GameState g, BusinessState b, WorkerState w, double teamSum)
        {
            var s = d.Staff;
            if (s == null) return w.Morale;
            var m = s.Morale;
            double t = m.Base + m.PerWagePercent * (b.WageMult - 1.0) * 100.0;
            if (b.Overtime) t -= m.OvertimePenalty;
            if (b.CulturePerk) t += m.CulturePerkBonus;
            if (b.Manager != null) t += m.ManagerBonus;
            t += m.ReputationFactor * g.Reputation;
            t += teamSum - (Trait(s, w)?.TeamMorale ?? 0);
            return Math.Max(0, Math.Min(MoraleCap(s, w), t));
        }

        public static double AverageMorale(BusinessState b)
        {
            int n = 0;
            double sum = 0;
            foreach (var st in b.Stations) foreach (var w in st.Workers) { n++; sum += w.Morale; }
            return n == 0 ? 100 : sum / n;
        }

        public static double ReputationPerDay(StaffData s, BusinessState b)
        {
            double r = 0;
            foreach (var w in b.AllWorkers()) r += Trait(s, w)?.ReputationPerDay ?? 0;
            if (b.Manager != null) r += Trait(s, b.Manager)?.ReputationPerDay ?? 0;
            return r;
        }

        /// <summary>Un perfil nuevo para el panel de candidatos (§8.4).</summary>
        public static WorkerState NewCandidate(GameData d, BusinessDef def, ref ulong rng)
        {
            var s = d.Staff;
            var c = new WorkerState
            {
                Speed = SeededRng.Range(ref rng, 1, 6),
                Kindness = SeededRng.Range(ref rng, 1, 6),
                Honesty = SeededRng.Range(ref rng, 1, 6),
                Look = SeededRng.Range(ref rng, 0, int.MaxValue),
                Morale = s.Candidates.StartMorale,
                Name = s.Names.Count > 0 ? s.Names[SeededRng.Range(ref rng, 0, s.Names.Count)] : "?",
                TraitId = PickTrait(s, ref rng),
            };
            double stats = (c.Speed + c.Kindness + c.Honesty) / 3.0;
            double jitter = 1 + s.Candidates.AskJitter * (2 * SeededRng.NextDouble(ref rng) - 1);
            c.SalaryPerDay = Math.Round(MarketSalary(def) * (s.Candidates.AskBase + s.Candidates.AskPerStatPoint * stats) * jitter, 2);
            return c;
        }

        public static WorkerState Cousin(GameData d, BusinessDef def, ref ulong rng)
        {
            var k = d.Staff.Cousin;
            return new WorkerState
            {
                Name = "@cousin",
                IsCousin = true,
                Speed = k.Speed,
                Kindness = k.Kindness,
                Honesty = k.Honesty,
                TraitId = k.Trait,
                Look = SeededRng.Range(ref rng, 0, int.MaxValue),
                Morale = d.Staff.Candidates.StartMorale,
                SalaryPerDay = Math.Round(MarketSalary(def) * k.AskMult, 2),
            };
        }

        private static string PickTrait(StaffData s, ref ulong rng)
        {
            double total = 0;
            foreach (var t in s.Traits) total += Math.Max(0, t.Weight);
            if (total <= 0) return null;
            double r = SeededRng.NextDouble(ref rng) * total;
            foreach (var t in s.Traits)
            {
                r -= Math.Max(0, t.Weight);
                if (r < 0) return t.Id;
            }
            return s.Traits[s.Traits.Count - 1].Id;
        }
    }
}
