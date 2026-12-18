using System.Collections.Generic;
using Lemons.Core.Data;
using Lemons.UI;

namespace Lemons.Game.Shop
{
    /// <summary>Textos de un artículo del bazar: nombre, frase y efectos en palabras (§11.3).</summary>
    public static class ShopTexts
    {
        public static string Name(string id) => Loc.T("shop.item." + id);
        public static string Blurb(string id) => Loc.T("shop.blurb." + id);

        /// <summary>"+20 % clientes en Limonada · minijuego más fácil".</summary>
        public static string Effects(ShopItemDef it)
        {
            var parts = new List<string>();
            if (it.DemandMult > 1) parts.Add(Loc.T("shop.fx.demand", Pct(it.DemandMult - 1)));
            if (it.TicketMult > 1) parts.Add(Loc.T("shop.fx.ticket", Pct(it.TicketMult - 1)));
            if (it.TipBonus > 0) parts.Add(Loc.T("shop.fx.tip", Pct(it.TipBonus)));
            if (it.Ease > 0) parts.Add(Loc.T("shop.fx.ease"));
            if (it.PatienceBonus > 0) parts.Add(Loc.T("shop.fx.patience", it.PatienceBonus.ToString("0")));
            if (it.BossTouchSeconds > 0) parts.Add(Loc.T("shop.fx.boss", it.BossTouchSeconds.ToString("0")));
            string where = string.IsNullOrEmpty(it.BusinessId) ? Loc.T("shop.where.all") : Loc.T("shop.where.one", Loc.T("biz." + it.BusinessId));
            return string.Join(" · ", parts) + " " + where;
        }

        private static string Pct(double fraction) => (fraction * 100).ToString("0");
    }
}
