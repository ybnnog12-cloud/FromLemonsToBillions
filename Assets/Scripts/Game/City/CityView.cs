using System;
using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Core.Data;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>Vallas de obra de un barrio: se quitan al comprar su permiso.</summary>
    [Serializable]
    public sealed class DistrictGate
    {
        public string districtId;
        /// <summary>Barrio del otro lado (vacío si da a un barrio siempre abierto). La valla sigue si cualquiera está cerrado.</summary>
        public string otherDistrictId;
        public GameObject root;
    }

    /// <summary>
    /// La ciudad en escena (§5.1): traduce entre teselas y mundo, quita las vallas de los barrios abiertos y
    /// enciende los locales de los negocios abiertos. Solo lee la simulación.
    /// </summary>
    public sealed class CityView : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        /// <summary>Posición en el mundo del centro de la rejilla (lo que CityModel llama 0,0).</summary>
        [SerializeField] private Vector3 offset;
        [SerializeField] private DistrictGate[] gates = Array.Empty<DistrictGate>();
        [SerializeField] private VenueView[] venues = Array.Empty<VenueView>();

        private readonly HashSet<string> shown = new HashSet<string>();
        private float refreshIn;

        public CityDef City => boot.Ctx.Data.City;
        public IReadOnlyList<VenueView> Venues => venues;
        public IReadOnlyList<DistrictGate> Gates => gates;
        public event Action<string> DistrictOpened;

        public bool DistrictIsOpen(string districtId) => boot.Ctx.Sim.DistrictOpen(districtId);

        public VenueView Venue(string businessId) => Array.Find(venues, v => v.BusinessId == businessId);

        public Vector3 TileToWorld(int x, int y)
        {
            var (wx, wz) = CityModel.TileCenter(City, x, y);
            return offset + new Vector3((float)wx, 0, (float)wz);
        }

        public (int x, int y) WorldToTile(Vector3 p) => CityModel.TileAt(City, p.x - offset.x, p.z - offset.z);

        /// <summary>Esquina noroeste del mapa en el mundo y su tamaño (para dibujar el mapa).</summary>
        public Rect WorldRect
        {
            get
            {
                var c = City;
                float w = (float)(c.Width * c.TileSize), h = (float)(c.Height * c.TileSize);
                return new Rect(offset.x - w / 2, offset.z - h / 2, w, h);
            }
        }

        /// <summary>Barrio en el que cae un punto del mundo (null fuera de la ciudad o en el mar).</summary>
        public DistrictDef DistrictAt(Vector3 p)
        {
            var (x, y) = WorldToTile(p);
            if (!CityModel.InBounds(City, x, y)) return null;
            return City.DistrictByIndex(CityModel.DistrictIndex(City, x, y));
        }

        private void Start() => Refresh(true);

        private void Update()
        {
            refreshIn -= Time.deltaTime;
            if (refreshIn > 0) return;
            refreshIn = 0.25f;
            Refresh(false);
        }

        /// <summary>Pone vallas y locales de acuerdo con la partida.</summary>
        public void Refresh(bool initial)
        {
            var sim = boot.Ctx.Sim;
            foreach (var g in gates)
            {
                bool open = sim.DistrictOpen(g.districtId);
                bool gone = open && (string.IsNullOrEmpty(g.otherDistrictId) || sim.DistrictOpen(g.otherDistrictId));
                if (g.root != null && g.root.activeSelf == gone) g.root.SetActive(!gone);
                if (open && shown.Add(g.districtId) && !initial) DistrictOpened?.Invoke(g.districtId);
                if (open && initial) shown.Add(g.districtId);
            }
            foreach (var v in venues) v.Refresh();
        }
    }
}
