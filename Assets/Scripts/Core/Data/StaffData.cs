using System.Collections.Generic;

namespace Lemons.Core.Data
{
    /// <summary>Empleados, moral, huelga y gerentes (§8, §3.1). Sale de Assets/Data/employees.json.</summary>
    public sealed class StaffData
    {
        public CandidateConfig Candidates { get; set; }
        public MoraleConfig Morale { get; set; }
        public StrikeConfig Strike { get; set; }
        public ManagerConfig Manager { get; set; }
        public WorkConfig Work { get; set; }
        /// <summary>Nombres de pila inventados para los candidatos (no se traducen).</summary>
        public List<string> Names { get; set; } = new List<string>();
        public List<TraitDef> Traits { get; set; } = new List<TraitDef>();
        /// <summary>El primo del tutorial (§15): candidato fijo.</summary>
        public CousinConfig Cousin { get; set; }

        public TraitDef Trait(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Traits.Count; i++) if (Traits[i].Id == id) return Traits[i];
            return null;
        }
    }

    public sealed class CandidateConfig
    {
        /// <summary>Perfiles por negocio (§8.4: 3).</summary>
        public int PerBusiness { get; set; }
        /// <summary>Precio de pagar al headhunter para renovar los perfiles ya.</summary>
        public double HeadhunterCost { get; set; }
        /// <summary>Sueldo pedido = sueldo de mercado × (AskBase + AskPerStatPoint × media de los tres valores).</summary>
        public double AskBase { get; set; }
        public double AskPerStatPoint { get; set; }
        /// <summary>Variación aleatoria del sueldo pedido (± fracción).</summary>
        public double AskJitter { get; set; }
        public double StartMorale { get; set; }
    }

    public sealed class MoraleConfig
    {
        /// <summary>Moral objetivo con sueldo de mercado y nada más.</summary>
        public double Base { get; set; }
        /// <summary>Puntos de moral por cada 1 % de sueldo por encima (o por debajo) del mercado.</summary>
        public double PerWagePercent { get; set; }
        public double OvertimePenalty { get; set; }
        public double CulturePerkBonus { get; set; }
        public double CulturePerkCostPerWorkerPerDay { get; set; }
        /// <summary>Puntos de moral por punto de reputación (tiburones bajan la moral, honrados la suben).</summary>
        public double ReputationFactor { get; set; }
        public double ManagerBonus { get; set; }
        /// <summary>Velocidad con la que la moral se acerca a su objetivo (fracción por día: 1 − e^(−k·días)).</summary>
        public double ApproachPerDay { get; set; }
        public double WageMultMin { get; set; }
        public double WageMultMax { get; set; }
    }

    public sealed class StrikeConfig
    {
        /// <summary>Moral media por debajo de la cual empieza la cuenta (§8.3: 20).</summary>
        public double Threshold { get; set; }
        /// <summary>Días seguidos por debajo hasta el aviso y, después, hasta la huelga.</summary>
        public double WarningDays { get; set; }
        public double StrikeDays { get; set; }
        /// <summary>Esperando, la moral sube estos puntos por día; la huelga acaba al llegar a EndMorale.</summary>
        public double WaitRecoveryPerDay { get; set; }
        public double EndMorale { get; set; }
        public double RaiseWageStep { get; set; }
        public double RaiseMoraleBoost { get; set; }
        public int RaiseReputation { get; set; }
        public double PizzaCost { get; set; }
        public double PizzaSuccessChance { get; set; }
        public double PizzaMoraleBoost { get; set; }
        public int ReplaceReputation { get; set; }
    }

    public sealed class ManagerConfig
    {
        /// <summary>Lo que cuesta ascender a alguien a gerente en cada negocio.</summary>
        public Dictionary<string, double> CostByBusiness { get; set; } = new Dictionary<string, double>();
        public double SalaryMult { get; set; }
    }

    public sealed class WorkConfig
    {
        /// <summary>Capacidad extra con horas extra.</summary>
        public double OvertimeCapacityMult { get; set; }
        /// <summary>Una estación sin nadie la cubren los compañeros con esta fracción de la plantilla total.</summary>
        public double CoverShare { get; set; }
        /// <summary>Una máquina sin empleados en su estación trabaja como esta "fuerza de trabajo".</summary>
        public double MachineSoloWorkforce { get; set; }
        /// <summary>Pérdidas de caja por cada punto de honradez por debajo de 5 (media de la plantilla).</summary>
        public double LossPerDishonestPoint { get; set; }
        /// <summary>Propina extra por cada punto de simpatía por encima de 3 (media de la plantilla).</summary>
        public double TipPerKindPoint { get; set; }
    }

    /// <summary>Un rasgo gracioso (§8.1). El nombre y la descripción están en los textos: trait.&lt;Id&gt; y trait.&lt;Id&gt;.desc.</summary>
    public sealed class TraitDef
    {
        public string Id { get; set; }
        public double SpeedMult { get; set; } = 1;
        public double CustomerMult { get; set; } = 1;
        public double SalaryMult { get; set; } = 1;
        /// <summary>Moral máxima (100 si no limita).</summary>
        public double MoraleCap { get; set; } = 100;
        /// <summary>Moral que da (o quita) al resto del negocio.</summary>
        public double TeamMorale { get; set; }
        public double ReputationPerDay { get; set; }
        /// <summary>Multiplica todos los sueldos del negocio (Ninja del Excel).</summary>
        public double BusinessSalaryMult { get; set; } = 1;
        public int HonestyDelta { get; set; }
        /// <summary>Peso al sortear rasgos de candidatos (0 = solo para personajes fijos).</summary>
        public double Weight { get; set; } = 1;
    }

    public sealed class CousinConfig
    {
        public int Speed { get; set; }
        public int Kindness { get; set; }
        public int Honesty { get; set; }
        public string Trait { get; set; }
        /// <summary>Sueldo como fracción del de mercado.</summary>
        public double AskMult { get; set; }
    }
}
