using System;
using Lemons.Core.Data;
using Lemons.Core.Simulation;

namespace Lemons.Core.Shop
{
    /// <summary>
    /// Efectos de los artículos comprados en el Bazar El Chollo (§11.3). Sin estado: lee lo que hay en GameState.
    /// Un artículo de negocio solo afecta a su negocio; la ropa (sin negocio) afecta a todos.
    /// </summary>
    public static class ShopModel
    {
        public static bool Owns(GameState g, string itemId) => g.OwnedItems.Contains(itemId);

        /// <summary>Se puede comprar ya: es ropa o el negocio está abierto.</summary>
        public static bool Available(GameState g, ShopItemDef item) =>
            string.IsNullOrEmpty(item.BusinessId) || g.Businesses.ContainsKey(item.BusinessId);

        private static bool Applies(ShopItemDef item, string businessId) =>
            string.IsNullOrEmpty(item.BusinessId) || item.BusinessId == businessId;

        // Bucles simples sin lambdas: Demand y RevenuePerSale se llaman en cada tick.
        public static double DemandMult(GameData d, GameState g, string businessId)
        {
            double m = 1;
            if (d.Shop == null) return m;
            foreach (var id in g.OwnedItems)
            {
                var it = d.Shop.Item(id);
                if (it != null && Applies(it, businessId)) m *= it.DemandMult;
            }
            return m;
        }

        public static double TicketMult(GameData d, GameState g, string businessId)
        {
            double m = 1;
            if (d.Shop == null) return m;
            foreach (var id in g.OwnedItems)
            {
                var it = d.Shop.Item(id);
                if (it != null && Applies(it, businessId)) m *= it.TicketMult;
            }
            return m;
        }

        public static double TipBonus(GameData d, GameState g, string businessId) => Sum(d, g, businessId, it => it.TipBonus);

        /// <summary>Facilidad total del minijuego (0-0,5).</summary>
        public static double Ease(GameData d, GameState g, string businessId) => Math.Min(0.5, Sum(d, g, businessId, it => it.Ease));

        public static double PatienceBonus(GameData d, GameState g, string businessId) => Sum(d, g, businessId, it => it.PatienceBonus);

        public static double BossTouchSeconds(GameData d, GameState g, string businessId) => Sum(d, g, businessId, it => it.BossTouchSeconds);

        private static double Sum(GameData d, GameState g, string businessId, Func<ShopItemDef, double> f)
        {
            double s = 0;
            if (d.Shop == null) return s;
            foreach (var id in g.OwnedItems)
            {
                var it = d.Shop.Item(id);
                if (it != null && Applies(it, businessId)) s += f(it);
            }
            return s;
        }

        // --- Minijuegos más fáciles con herramientas: copia del ajuste con las zonas abiertas ---

        public static LemonadeMinigameConfig Eased(LemonadeMinigameConfig c, double ease)
        {
            if (ease <= 0) return c;
            var e = (LemonadeMinigameConfig)Copy(c);
            double grow = (c.SugarZoneMax - c.SugarZoneMin) * ease * 0.5;
            e.SugarZoneMin = Math.Max(0.01, c.SugarZoneMin - grow);
            e.SugarZoneMax = Math.Min(0.99, c.SugarZoneMax + grow);
            e.JuiceFillPerSecond = c.JuiceFillPerSecond * (1 + ease);
            e.SugarNearMargin = c.SugarNearMargin * (1 + ease);
            return e;
        }

        public static TacosConfig Eased(TacosConfig c, double ease)
        {
            if (ease <= 0) return c;
            var e = (TacosConfig)Copy(c);
            e.PerfectSeconds = c.PerfectSeconds * (1 + ease);
            e.GreatSeconds = c.GreatSeconds * (1 + ease);
            return e;
        }

        public static CarWashConfig Eased(CarWashConfig c, double ease)
        {
            if (ease <= 0) return c;
            var e = (CarWashConfig)Copy(c);
            e.PerfectSeconds = c.PerfectSeconds * (1 + ease);
            e.GreatSeconds = c.GreatSeconds * (1 + ease);
            e.BrushRadius = c.BrushRadius * (1 + ease);
            return e;
        }

        public static LatteConfig Eased(LatteConfig c, double ease)
        {
            if (ease <= 0) return c;
            var e = (LatteConfig)Copy(c);
            e.Tolerance = c.Tolerance * (1 + ease);
            return e;
        }

        public static GymConfig Eased(GymConfig c, double ease)
        {
            if (ease <= 0) return c;
            var e = (GymConfig)Copy(c);
            e.SegmentWidth = Math.Min(0.5, c.SegmentWidth * (1 + ease));
            return e;
        }

        public static HotelConfig Eased(HotelConfig c, double ease)
        {
            if (ease <= 0) return c;
            var e = (HotelConfig)Copy(c);
            e.PerfectCornerSeconds = c.PerfectCornerSeconds * (1 + ease);
            e.GreatCornerSeconds = c.GreatCornerSeconds * (1 + ease);
            e.PerfectAccuracy = Math.Max(0.5, c.PerfectAccuracy - 0.2 * ease);
            e.GreatAccuracy = Math.Max(0.3, c.GreatAccuracy - 0.2 * ease);
            return e;
        }

        /// <summary>Copia superficial: los ajustes solo tienen números (y listas que no se tocan).</summary>
        private static object Copy(object o)
        {
            var copy = Activator.CreateInstance(o.GetType());
            foreach (var p in o.GetType().GetProperties())
                if (p.CanRead && p.CanWrite) p.SetValue(copy, p.GetValue(o));
            return copy;
        }
    }
}
