using System.Globalization;
using Lemons.Core.Simulation;
using Lemons.Game.Audio;
using Lemons.Game.Input;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.Stand
{
    /// <summary>
    /// Una parte del puesto que es también una estación (exprimidor, azucarero, mostrador):
    /// E para ponerse a trabajar, R para mejorar su nivel (§6.2).
    /// </summary>
    public sealed class StandPart : Interactable
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private LemonadeStand stand;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private int stationIndex;

        public int StationIndex => stationIndex;

        private StationState Station => boot.Ctx.Sim.State.Businesses[boot.BusinessId].Stations[stationIndex];
        private string StationId => boot.Ctx.Data.Business(boot.BusinessId).Stations[stationIndex].Id;
        public string StationName => Loc.T("station." + StationId);

        public double NextLevelCost
        {
            get
            {
                var def = boot.Ctx.Data.Business(boot.BusinessId);
                return boot.Ctx.Sim.LevelCost(def, Station, 1);
            }
        }

        public override string Prompt(LemonsInput input) => Loc.T("prompt.make", input.InteractKey);

        public override string UpgradePrompt(LemonsInput input) =>
            Loc.T("prompt.upgrade", input.UpgradeKey, StationName, Station.Level + 1, Loc.Money(NextLevelCost));

        public override void Interact()
        {
            if (!stand.BeginWork())
            {
                sfx.Play(Sfx.Error);
                hud.Notify(Loc.T("mg.closed"));
            }
        }

        public override void Upgrade()
        {
            double cost = NextLevelCost;
            var result = boot.Ctx.Sim.Execute(new BuyLevelCommand { BusinessId = boot.BusinessId, Station = stationIndex, Count = 1 });
            if (result == CommandResult.Ok)
            {
                sfx.Play(Sfx.Upgrade);
                hud.Notify(Loc.T("notif.levelUp", Capitalize(StationName), Station.Level));
            }
            else
            {
                sfx.Play(Sfx.Error);
                hud.Notify(Loc.T("notif.notEnough", Loc.Money(cost - boot.Ctx.Sim.State.Money)));
            }
        }

        private static string Capitalize(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], CultureInfo.InvariantCulture) + s.Substring(1);
    }
}
