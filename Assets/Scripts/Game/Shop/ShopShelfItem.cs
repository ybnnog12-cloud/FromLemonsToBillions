using Lemons.Core.Data;
using Lemons.Core.Simulation;
using Lemons.Game.Audio;
using Lemons.Game.Input;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;
using ShopRules = Lemons.Core.Shop.ShopModel;

namespace Lemons.Game.Shop
{
    /// <summary>
    /// Un hueco de la estantería del Bazar El Chollo: al mirarlo dice qué es, qué hace y cuánto cuesta; E lo compra.
    /// Si su negocio aún no es tuyo lleva candado; si ya es tuyo, queda la etiqueta de vendido (§11.3).
    /// </summary>
    public sealed class ShopShelfItem : Interactable
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private Confetti confetti;
        [SerializeField] private string itemId;
        [SerializeField] private GameObject model;
        [SerializeField] private GameObject padlock;
        [SerializeField] private GameObject soldTag;

        private float refresh, leave = -1;
        private Vector3 modelScale;

        public string ItemId => itemId;
        private ShopItemDef Def => boot.Ctx.Data.Shop.Item(itemId);
        private GameState State => boot.Ctx.Sim.State;
        public bool Owned => State.OwnedItems.Contains(itemId);
        public bool Locked => !Owned && !ShopRules.Available(State, Def);

        private void Start()
        {
            modelScale = model.transform.localScale;
            Refresh();
        }

        public override string Prompt(LemonsInput input)
        {
            var it = Def;
            string head = ShopTexts.Name(itemId);
            if (Owned) return Loc.T("shop.prompt.owned", head);
            string body = ShopTexts.Blurb(itemId) + "\n" + ShopTexts.Effects(it);
            if (Locked) return head + "\n" + body + "\n" + Loc.T("shop.prompt.locked", Loc.T("biz." + it.BusinessId));
            return head + " · " + Loc.Money(it.Cost) + "\n" + body + "\n" + Loc.T("shop.prompt.buy", input.InteractKey);
        }

        public override void Interact()
        {
            var it = Def;
            if (Owned) return;
            var result = boot.Ctx.Sim.Execute(new BuyShopItemCommand { ItemId = itemId });
            switch (result)
            {
                case CommandResult.Ok:
                    sfx.Play(Sfx.CashBig);
                    hud.Notify(Loc.T(string.IsNullOrEmpty(it.BusinessId) ? "shop.bought.self" : "shop.bought.venue",
                        ShopTexts.Name(itemId), string.IsNullOrEmpty(it.BusinessId) ? "" : Loc.T("biz." + it.BusinessId)), 5f);
                    if (confetti != null) confetti.Burst(model.transform.position, 40);
                    leave = 0;
                    break;
                case CommandResult.Locked:
                    sfx.Play(Sfx.Error);
                    hud.Notify(Loc.T("shop.prompt.locked", Loc.T("biz." + it.BusinessId)));
                    break;
                default:
                    sfx.Play(Sfx.Error);
                    hud.Notify(Loc.T("notif.notEnough", Loc.Money(it.Cost - State.Money)));
                    break;
            }
        }

        private void Update()
        {
            if (leave >= 0)
            {
                // El artículo se despide de la estantería: da un saltito y se encoge (ya va de camino a su sitio).
                leave += Time.deltaTime;
                float k = Mathf.Clamp01(leave / 0.45f);
                model.transform.localScale = modelScale * (k < 0.3f ? 1 + k : (1.3f * (1 - (k - 0.3f) / 0.7f)));
                if (k >= 1) { leave = -1; model.transform.localScale = modelScale; Refresh(); }
                return;
            }
            refresh -= Time.deltaTime;
            if (refresh > 0) return;
            refresh = 0.5f;
            Refresh();
        }

        private void Refresh()
        {
            bool owned = Owned;
            model.SetActive(!owned);
            if (soldTag != null) soldTag.SetActive(owned);
            if (padlock != null) padlock.SetActive(!owned && Locked);
        }
    }
}
