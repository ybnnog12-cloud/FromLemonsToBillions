using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Simulation;
using Lemons.Game.Audio;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.Game
{
    /// <summary>
    /// Abre y cierra el panel de gestión, ejecuta sus órdenes en la simulación y convierte lo que pasa con la
    /// plantilla en avisos y sonidos. Lo crea y lo mueve HudPresenter.
    /// </summary>
    public sealed class ManagementController
    {
        private readonly GameBootstrap boot;
        private readonly HudPresenter hud;
        private readonly SfxPlayer sfx;
        public readonly ManagementPanelView View;

        private readonly System.Collections.Generic.Dictionary<string, float> losingSince = new System.Collections.Generic.Dictionary<string, float>();
        private readonly System.Collections.Generic.Dictionary<string, int> losingNotifiedDay = new System.Collections.Generic.Dictionary<string, int>();
        private readonly System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
        private string selected;

        /// <summary>Negocio que enseña la ficha (por defecto, el puesto de limonada).</summary>
        public string Selected => selected != null && boot.Ctx.Sim.State.Businesses.ContainsKey(selected) ? selected : boot.BusinessId;

        public ManagementController(GameBootstrap boot, HudPresenter hud, SfxPlayer sfx, VisualElement root)
        {
            this.boot = boot;
            this.hud = hud;
            this.sfx = sfx;
            View = new ManagementPanelView(root);
            View.Command += Execute;
            View.CloseRequested += Close;
            View.BusinessSelected += Select;
        }

        public void Select(string businessId) => selected = businessId;

        public bool IsOpen => View.Visible;

        public void Subscribe()
        {
            var ev = boot.Ctx.Sim.Events;
            ev.Subscribe<StaffEvent>(OnStaff);
            ev.Subscribe<WorkerHiredEvent>(OnHired);
            ev.Subscribe<VehicleBoughtEvent>(OnVehicle);
        }

        public void Unsubscribe()
        {
            var ev = boot.Ctx.Sim.Events;
            ev.Unsubscribe<StaffEvent>(OnStaff);
            ev.Unsubscribe<WorkerHiredEvent>(OnHired);
            ev.Unsubscribe<VehicleBoughtEvent>(OnVehicle);
        }

        private void OnVehicle(VehicleBoughtEvent e)
        {
            hud.Notify(Loc.T("notif.vehicle", Loc.T("vehicle." + e.VehicleId), boot.Input.VehicleKey), 8f);
            sfx.Play(Sfx.CashBig);
        }

        public void Open(ManagementPanelView.Tab tab)
        {
            if (!IsOpen)
            {
                boot.Input.UseMenu();
                FirstPersonController.LockCursor(false);
                sfx.Play(Sfx.Click);
            }
            View.Show(tab);
            View.Refresh(boot.Ctx.Sim, Selected, boot.Input.PanelKey);
            View.Root.Q<Button>("tab-" + tab)?.Focus();
        }

        public void Close()
        {
            if (!IsOpen) return;
            View.Hide();
            hud.RestoreInput();
            sfx.Play(Sfx.Click);
        }

        /// <summary>Cierra sin sonido ni cambiar de modo (lo usa el mapa al abrirse encima).</summary>
        public void CloseQuietly()
        {
            if (IsOpen) View.Hide();
        }

        public void Toggle()
        {
            if (IsOpen) Close(); else Open(View.Current);
        }

        public void Tick()
        {
            if (IsOpen) View.Refresh(boot.Ctx.Sim, Selected, boot.Input.PanelKey);
            ids.Clear();
            ids.AddRange(boot.Ctx.Sim.State.Businesses.Keys);
            foreach (var id in ids) WatchLosses(id);
        }

        /// <summary>§6.4: si un negocio pierde dinero, se avisa con la causa (no en silencio).</summary>
        private void WatchLosses(string id)
        {
            var ctx = boot.Ctx;
            var def = ctx.Data.Business(id);
            var st = ctx.Sim.State.Businesses[id];
            var flow = EconomyModel.Flow(ctx.Data, def, st, ctx.Sim.State);
            bool losing = flow.IsLosingMoney && flow.Demand > 0 && (st.CountWorkers() > 0 || st.Manager != null);
            if (!losing) { losingSince.Remove(id); return; }
            if (!losingSince.TryGetValue(id, out float since)) losingSince[id] = since = Time.time;
            int day = EconomyModel.Day(ctx.Data.Economy, ctx.Sim.State.Time);
            if (Time.time - since > 15f && (!losingNotifiedDay.TryGetValue(id, out int notified) || notified != day))
            {
                losingNotifiedDay[id] = day;
                hud.Notify(Loc.T("notif.losing", Loc.T("biz." + def.Id)));
                sfx.Play(Sfx.Error);
            }
        }

        private void Execute(ICommand cmd)
        {
            var result = boot.Ctx.Sim.Execute(cmd);
            switch (result)
            {
                case CommandResult.Ok:
                    switch (cmd)
                    {
                        case BuyLevelCommand b:
                            sfx.Play(Sfx.Upgrade);
                            var st = boot.Ctx.Sim.State.Businesses[b.BusinessId].Stations[b.Station];
                            hud.Notify(Loc.T("notif.levelUp", Loc.T("stationName." + st.Id), st.Level));
                            break;
                        case BuyMachineCommand _:
                            sfx.Play(Sfx.Upgrade);
                            hud.Notify(Loc.T("notif.machine"));
                            break;
                        case UnlockBusinessCommand u:
                            sfx.Play(Sfx.CashBig);
                            hud.Notify(Loc.T("notif.opened", Loc.T("biz." + u.BusinessId)), 6f);
                            selected = u.BusinessId;
                            break;
                        case BuyPermitCommand p:
                            // El aviso lo da CityView al quitar las vallas.
                            if (p.Bribe) hud.Notify(Loc.T("notif.districtBribe"), 6f);
                            break;
                        case BuyVehicleCommand _:
                            break;
                        case SetPriceCommand _:
                        case SetStaffPolicyCommand _:
                            break;
                        default:
                            sfx.Play(Sfx.Click);
                            break;
                    }
                    break;
                case CommandResult.NotEnoughMoney:
                    sfx.Play(Sfx.Error);
                    hud.Notify(Loc.T("notif.cantAfford"));
                    break;
                case CommandResult.Locked:
                    sfx.Play(Sfx.Error);
                    hud.Notify(Loc.T("notif.needPermit"));
                    break;
                case CommandResult.InvalidTarget:
                case CommandResult.Failed:
                    sfx.Play(Sfx.Error);
                    break;
            }
        }

        private void OnHired(WorkerHiredEvent e)
        {
            var w = Find(e.BusinessId, e.WorkerId);
            string name = w != null ? ManagementPanelView.DisplayName(w) : "?";
            hud.Notify(Loc.T(e.ByManager ? "notif.managerHired" : "notif.hired", name));
            sfx.Play(Sfx.Cash);
        }

        private WorkerState Find(string business, string id)
        {
            if (!boot.Ctx.Sim.State.Businesses.TryGetValue(business, out var st)) return null;
            foreach (var w in st.AllWorkers()) if (w.Id == id) return w;
            return null;
        }

        private void OnStaff(StaffEvent e)
        {
            string biz = Loc.T("biz." + e.BusinessId);
            switch (e.Kind)
            {
                case StaffEventKind.StrikeWarning: hud.Notify(Loc.T("notif.strikeWarning", biz)); sfx.Play(Sfx.Error); break;
                case StaffEventKind.StrikeStarted: hud.Notify(Loc.T("notif.strikeStarted", biz)); sfx.Play(Sfx.Error); break;
                case StaffEventKind.StrikeEnded: hud.Notify(Loc.T("notif.strikeEnded", biz)); sfx.Play(Sfx.CashBig); break;
                case StaffEventKind.PizzaFailed: hud.Notify(Loc.T("notif.pizzaFailed")); sfx.Play(Sfx.Error); break;
                case StaffEventKind.ReplacedByMachines: hud.Notify(Loc.T("notif.replaced")); break;
                case StaffEventKind.ManagerRaisedWages: hud.Notify(Loc.T("notif.managerRaised")); break;
                case StaffEventKind.WorkerFired: hud.Notify(Loc.T("notif.fired")); break;
                case StaffEventKind.CandidatesRefreshed: hud.Notify(Loc.T("notif.headhunter")); break;
                case StaffEventKind.CousinArrived: hud.Notify(Loc.T("notif.cousin")); break;
                case StaffEventKind.ManagerPromoted:
                    var m = boot.Ctx.Sim.State.Businesses[e.BusinessId].Manager;
                    hud.Notify(Loc.T("notif.promoted", m != null ? ManagementPanelView.DisplayName(m) : "?"));
                    sfx.Play(Sfx.CashBig);
                    break;
            }
        }
    }
}
