using System.Collections.Generic;

namespace Lemons.Core.Data
{
    /// <summary>
    /// Una ciudad (§5.1): rejilla de teselas de <see cref="TileSize"/> metros, una letra por tesela, y una segunda
    /// rejilla con el barrio (1-6, 0 = mar) de cada tesela. Fila 0 = norte, columna 0 = oeste.
    /// </summary>
    public sealed class CityDef
    {
        public string Id { get; set; }
        public double TileSize { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public TilePos Start { get; set; }
        /// <summary>Letras: R carretera, B edificio, P parcela, K parque, W agua, A playa, D muelle, V local, O punto de interés, M mansión, T torre del rival.</summary>
        public List<string> Tiles { get; set; } = new List<string>();
        public List<string> Districts { get; set; } = new List<string>();
        public List<DistrictDef> DistrictDefs { get; set; } = new List<DistrictDef>();
        public List<VenueDef> Venues { get; set; } = new List<VenueDef>();
        public PermitConfig Permits { get; set; }
        /// <summary>Negocios que se pueden abrir en esta ciudad (el resto de locales muestran "Próximamente").</summary>
        public List<string> PlayableBusinesses { get; set; } = new List<string>();

        public DistrictDef District(string id) => DistrictDefs.Find(d => d.Id == id);
        public DistrictDef DistrictByIndex(int index) => DistrictDefs.Find(d => d.Index == index);
        /// <summary>Bazar El Chollo (§11.3): una tesela V sin negocio. BusinessId vacío.</summary>
        public VenueDef Shop { get; set; }
        public VenueDef Venue(string businessId) => Venues.Find(v => v.BusinessId == businessId);
        public DistrictDef DistrictOfBusiness(string businessId) => DistrictDefs.Find(d => d.Businesses.Contains(businessId));
    }

    public sealed class TilePos
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public sealed class DistrictDef
    {
        public string Id { get; set; }
        public int Index { get; set; }
        public double PermitCost { get; set; }
        public List<string> Businesses { get; set; } = new List<string>();
    }

    public sealed class VenueDef
    {
        public string BusinessId { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        /// <summary>Hacia dónde da la puerta: N, E, S u O (W). Siempre a una carretera.</summary>
        public string Facing { get; set; }
    }

    /// <summary>Permisos municipales (§5.1). Con mala reputación se pueden "agilizar" con un sobre.</summary>
    public sealed class PermitConfig
    {
        public int BribeMaxReputation { get; set; }
        public double BribeCostMult { get; set; }
        public int BribeReputation { get; set; }
    }

    /// <summary>Medios de transporte (§4.1).</summary>
    public sealed class VehicleDef
    {
        public string Id { get; set; }
        public double Speed { get; set; }
        public double Cost { get; set; }
        /// <summary>Barrio cuyo permiso hay que tener para poder comprarlo.</summary>
        public string RequiresDistrict { get; set; }
    }
}
