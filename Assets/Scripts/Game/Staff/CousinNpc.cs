using Lemons.Game.Input;
using Lemons.UI;

namespace Lemons.Game.Staff
{
    /// <summary>
    /// Tu primo Nico (§8, §15): aparece en el puesto tras la primera mejora pidiendo trabajo. Dos frases y luego
    /// se le puede contratar con E (o desde el panel). Una vez contratado, es un empleado más.
    /// </summary>
    public sealed class CousinNpc : StaffFigure
    {
        public const int Lines = 2;
        public int Talked { get; set; }
        private bool Hired => WorkerId != null;

        public override bool Available => !Hired || Spokesperson;

        public override string Prompt(LemonsInput input)
        {
            if (Hired) return base.Prompt(input);
            return Loc.T(Talked < Lines ? "prompt.cousinTalk" : "prompt.cousin", input.InteractKey);
        }

        public override void Interact()
        {
            if (Hired) { base.Interact(); return; }
            if (Talked < Lines)
            {
                Owner.Say(this, Loc.T("cousin.name"), "cousin." + (Talked + 1));
                Talked++;
            }
            else Owner.HireCousin();
        }
    }
}
