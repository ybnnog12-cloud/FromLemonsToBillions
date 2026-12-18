using System.Collections.Generic;
using Newtonsoft.Json;

namespace Lemons.Core.Data
{
    /// <summary>Tipos de artículo del Bazar El Chollo (§11.3).</summary>
    public enum ShopKind { Decor = 0, Tool = 1, Outfit = 2 }

    /// <summary>Un artículo de la tienda (shop.json). Los efectos neutros valen 1 (multiplicadores) o 0 (sumas).</summary>
    public sealed class ShopItemDef
    {
        public string Id { get; set; }
        public ShopKind Kind { get; set; }
        /// <summary>Negocio al que pertenece: solo se vende si ya lo tienes. Vacío: es para ti y vale en todos.</summary>
        public string BusinessId { get; set; }
        public double Cost { get; set; }
        /// <summary>Más clientes (×).</summary>
        public double DemandMult { get; set; } = 1.0;
        /// <summary>Más dinero por venta, automática o a mano (×).</summary>
        public double TicketMult { get; set; } = 1.0;
        /// <summary>Propina extra en las ventas a mano (fracción que se suma).</summary>
        public double TipBonus { get; set; }
        /// <summary>Hace el minijuego más fácil y rápido (0-0,5): zonas más anchas, más tiempo para "Perfecto".</summary>
        public double Ease { get; set; }
        /// <summary>Segundos extra que aguantan los clientes en la cola.</summary>
        public double PatienceBonus { get; set; }
        /// <summary>Segundos extra de Toque del Jefe por cada venta a mano.</summary>
        public double BossTouchSeconds { get; set; }
    }

    public sealed class ShopData
    {
        public List<ShopItemDef> Items { get; set; } = new List<ShopItemDef>();

        [JsonIgnore] private Dictionary<string, ShopItemDef> byId;

        public ShopItemDef Item(string id)
        {
            if (id == null) return null;
            if (byId == null)
            {
                byId = new Dictionary<string, ShopItemDef>();
                foreach (var i in Items) if (i.Id != null) byId[i.Id] = i;
            }
            return byId.TryGetValue(id, out var d) ? d : null;
        }
    }
}
