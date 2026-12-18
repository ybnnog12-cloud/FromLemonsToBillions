using Lemons.Game.Input;
using Lemons.Game.Rendering;
using UnityEngine;

namespace Lemons.Game.Player
{
    /// <summary>Algo con lo que el jugador puede interactuar mirándolo: E para la acción principal y R para mejorar.</summary>
    [RequireComponent(typeof(OutlineHighlight))]
    public abstract class Interactable : MonoBehaviour
    {
        private OutlineHighlight highlight;
        public OutlineHighlight Highlight => highlight != null ? highlight : highlight = GetComponent<OutlineHighlight>();

        /// <summary>Rótulo de la acción principal ("[E] Hacer limonada") o null si no hay.</summary>
        public abstract string Prompt(LemonsInput input);

        /// <summary>False si ahora mismo no se puede usar (p. ej. un empleado que no es portavoz).</summary>
        public virtual bool Available => true;
        public abstract void Interact();

        /// <summary>Rótulo de mejora ("[R] Mejorar...") o null si no se puede mejorar.</summary>
        public virtual string UpgradePrompt(LemonsInput input) => null;
        public virtual void Upgrade() { }
    }
}
