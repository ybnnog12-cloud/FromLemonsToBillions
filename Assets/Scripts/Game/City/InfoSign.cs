using Lemons.Game.Input;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>
    /// Placa que se lee al mirarla (monumentos de broma, locales "Próximamente"). E muestra el chiste completo como
    /// aviso. Los textos salen de Loc: <c>key</c> es la placa y <c>detailKey</c> el aviso (opcional).
    /// </summary>
    public sealed class InfoSign : Interactable
    {
        [SerializeField] private HudPresenter hud;
        [SerializeField] private string key;
        [SerializeField] private string argKey;
        [SerializeField] private string detailKey;

        public override string Prompt(LemonsInput input)
        {
            string text = string.IsNullOrEmpty(argKey) ? Loc.T(key) : Loc.T(key, Loc.T(argKey));
            return string.IsNullOrEmpty(detailKey) ? text : text + "\n" + Loc.T("prompt.read", input.InteractKey);
        }

        public override void Interact()
        {
            if (!string.IsNullOrEmpty(detailKey)) hud.Notify(Loc.T(detailKey), 8f);
        }
    }
}
