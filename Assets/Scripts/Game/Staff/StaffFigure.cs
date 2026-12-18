using Lemons.Game.Customers;
using Lemons.Game.Input;
using Lemons.Game.Npc;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.Staff
{
    /// <summary>
    /// Muñeco 3D de un empleado (§8). Anda como un cliente (mismo cuerpo), lleva delantal y, si hay huelga y es
    /// el primero de la fila, hace de portavoz: hablar con él abre la pestaña de empleados.
    /// </summary>
    [RequireComponent(typeof(Customer))]
    public class StaffFigure : Interactable, ISpeaker
    {
        private Customer body;
        public Customer Body => body != null ? body : body = GetComponent<Customer>();

        /// <summary>Empleado al que representa, o null si está libre en la reserva.</summary>
        public string WorkerId { get; set; }
        public bool Spokesperson { get; set; }
        public StaffPresenter Owner { get; set; }
        /// <summary>Último destino pedido, para no recalcular rutas sin motivo.</summary>
        public Vector3? Target { get; set; }

        public Vector3 HeadPosition => Body.HeadPosition;

        private Collider trigger;

        // El disparador solo existe mientras se le puede hablar: así no tapa el mostrador ni las estaciones.
        private void LateUpdate()
        {
            if (trigger == null) trigger = GetComponent<Collider>();
            if (trigger != null && trigger.enabled != Available) trigger.enabled = Available;
        }

        public override bool Available => Spokesperson;

        public override string Prompt(LemonsInput input) => Loc.T("prompt.spokesperson", input.InteractKey);

        public override void Interact() => Owner.TalkToSpokesperson(this);
    }
}
