using Lemons.Game.Input;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>
    /// Cartel de la valla de obra de un barrio cerrado (§5.1): se lee al mirarlo y E abre la gestión en la
    /// pestaña Ciudad, donde está el permiso (o el sobre).
    /// </summary>
    public sealed class FenceSign : Interactable
    {
        [SerializeField] private HudPresenter hud;
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private string districtId;
        [SerializeField] private string otherDistrictId;
        [SerializeField] private int slogan;

        /// <summary>El barrio cerrado de los dos lados de la valla (el de este lado si los dos lo están).</summary>
        public string DistrictId =>
            boot != null && boot.Ctx.Sim.DistrictOpen(districtId) && !string.IsNullOrEmpty(otherDistrictId) ? otherDistrictId : districtId;

        public override string Prompt(LemonsInput input) =>
            Loc.T("fence.slogan." + slogan) + "\n" + Loc.T("prompt.permit", input.InteractKey, Loc.T("district." + DistrictId));

        public override void Interact() => hud.Management.Open(ManagementPanelView.Tab.City);
    }
}
