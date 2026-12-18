using Lemons.Core.Simulation;
using Lemons.Game.Audio;
using Lemons.Game.Input;
using Lemons.Game.Minigames;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>
    /// Mostrador de un local (negocios 2-6): si está cerrado, E lo abre pagando su precio; si está abierto, E para
    /// atender (minijuego, §7) y R para ir a su ficha en el panel de gestión.
    /// </summary>
    public sealed class VenueCounter : Interactable
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private MinigameHost host;
        [SerializeField] private VenueView venue;

        private string Id => venue.BusinessId;
        private string Name => Loc.T("biz." + Id);

        public override string Prompt(LemonsInput input)
        {
            var sim = boot.Ctx.Sim;
            if (venue.IsOpen) return Loc.T("prompt.serve", input.InteractKey, Name);
            if (!sim.BusinessAvailable(Id))
            {
                var d = sim.Data.City?.DistrictOfBusiness(Id);
                return Loc.T("prompt.needPermit", Loc.T("district." + (d?.Id ?? "")));
            }
            return Loc.T("prompt.openBusiness", input.InteractKey, Name, Loc.Money(sim.Data.Business(Id).UnlockCost));
        }

        public override string UpgradePrompt(LemonsInput input) => venue.IsOpen ? Loc.T("prompt.manage", input.UpgradeKey) : null;

        public override void Interact()
        {
            if (venue.IsOpen) { host.Begin(venue); return; }
            var result = boot.Ctx.Sim.Execute(new UnlockBusinessCommand { BusinessId = Id });
            switch (result)
            {
                case CommandResult.Ok:
                    sfx.Play(Sfx.CashBig);
                    hud.Notify(Loc.T("notif.opened", Name), 6f);
                    venue.Refresh();
                    break;
                case CommandResult.NotEnoughMoney:
                    sfx.Play(Sfx.Error);
                    hud.Notify(Loc.T("notif.cantAfford"));
                    break;
                default:
                    sfx.Play(Sfx.Error);
                    hud.Notify(Loc.T("notif.needPermit"));
                    break;
            }
        }

        public override void Upgrade()
        {
            if (!venue.IsOpen) return;
            hud.Management.Select(Id);
            hud.Management.Open(ManagementPanelView.Tab.Business);
        }
    }
}
