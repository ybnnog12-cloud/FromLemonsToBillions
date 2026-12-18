using System.Collections.Generic;
using Lemons.Core.Data;

namespace Lemons.Core.City
{
    public enum TileKind { Road, Building, Plot, Park, Water, Beach, Dock, Venue, Poi, Mansion, Tower }

    /// <summary>Lectura y comprobación de la rejilla de una ciudad (§5.1, §5.3). Sin Unity.</summary>
    public static class CityModel
    {
        public static TileKind? Kind(char c)
        {
            switch (c)
            {
                case 'R': return TileKind.Road;
                case 'B': return TileKind.Building;
                case 'P': return TileKind.Plot;
                case 'K': return TileKind.Park;
                case 'W': return TileKind.Water;
                case 'A': return TileKind.Beach;
                case 'D': return TileKind.Dock;
                case 'V': return TileKind.Venue;
                case 'O': return TileKind.Poi;
                case 'M': return TileKind.Mansion;
                case 'T': return TileKind.Tower;
                default: return null;
            }
        }

        public static TileKind Tile(CityDef c, int x, int y) => Kind(c.Tiles[y][x]) ?? TileKind.Building;
        public static int DistrictIndex(CityDef c, int x, int y) => c.Districts[y][x] - '0';

        /// <summary>Se puede andar por encima (los edificios, locales y el agua son sólidos).</summary>
        public static bool Walkable(TileKind k) =>
            k == TileKind.Road || k == TileKind.Plot || k == TileKind.Park || k == TileKind.Beach || k == TileKind.Dock || k == TileKind.Poi;

        public static bool InBounds(CityDef c, int x, int y) => x >= 0 && y >= 0 && x < c.Width && y < c.Height;

        /// <summary>Desplazamiento de rejilla de una orientación (N es fila −1).</summary>
        public static (int dx, int dy) Step(string facing)
        {
            switch (facing)
            {
                case "N": return (0, -1);
                case "S": return (0, 1);
                case "E": return (1, 0);
                default: return (-1, 0);
            }
        }

        /// <summary>Teselas de carretera alcanzables desde <paramref name="fromX"/>, <paramref name="fromY"/>.</summary>
        public static bool[,] RoadReach(CityDef c, int fromX, int fromY)
        {
            var seen = new bool[c.Width, c.Height];
            if (!InBounds(c, fromX, fromY) || Tile(c, fromX, fromY) != TileKind.Road) return seen;
            var q = new Queue<(int, int)>();
            q.Enqueue((fromX, fromY));
            seen[fromX, fromY] = true;
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (!InBounds(c, nx, ny) || seen[nx, ny] || Tile(c, nx, ny) != TileKind.Road) continue;
                    seen[nx, ny] = true;
                    q.Enqueue((nx, ny));
                }
            }
            return seen;
        }

        /// <summary>Lista de problemas; vacía si la ciudad es correcta.</summary>
        public static List<string> Validate(CityDef c, IList<BusinessDef> businesses)
        {
            var e = new List<string>();
            if (c.TileSize <= 0) e.Add("ciudad: TileSize <= 0");
            if (c.Tiles.Count != c.Height || c.Districts.Count != c.Height) { e.Add("ciudad: número de filas distinto de Height"); return e; }
            for (int y = 0; y < c.Height; y++)
            {
                if (c.Tiles[y].Length != c.Width || c.Districts[y].Length != c.Width) { e.Add($"ciudad: fila {y} de ancho distinto de Width"); return e; }
                for (int x = 0; x < c.Width; x++)
                {
                    if (Kind(c.Tiles[y][x]) == null) e.Add($"ciudad: letra desconocida '{c.Tiles[y][x]}' en ({x},{y})");
                    int d = DistrictIndex(c, x, y);
                    if (d < 0 || d > 9) e.Add($"ciudad: barrio inválido en ({x},{y})");
                    else if (d > 0 && c.DistrictByIndex(d) == null) e.Add($"ciudad: barrio {d} sin definir");
                }
            }
            if (e.Count > 0) return e;
            if (c.Start == null || !InBounds(c, c.Start.X, c.Start.Y) || Tile(c, c.Start.X, c.Start.Y) != TileKind.Road) { e.Add("ciudad: el inicio debe estar en una carretera"); return e; }
            if (c.Permits == null) e.Add("ciudad: faltan Permits");

            // Red de carreteras conexa (§5.3).
            var reach = RoadReach(c, c.Start.X, c.Start.Y);
            var roadDistricts = new HashSet<int>();
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                {
                    if (Tile(c, x, y) != TileKind.Road) continue;
                    if (!reach[x, y]) e.Add($"ciudad: carretera aislada en ({x},{y})");
                    roadDistricts.Add(DistrictIndex(c, x, y));
                }
            // Cada barrio alcanzable por carretera y con su permiso; el barrio de inicio, gratis.
            var ids = new HashSet<string>();
            foreach (var d in c.DistrictDefs)
            {
                if (!ids.Add(d.Id)) e.Add($"ciudad: barrio duplicado {d.Id}");
                if (!roadDistricts.Contains(d.Index)) e.Add($"ciudad: el barrio {d.Id} no tiene carretera");
                if (d.PermitCost < 0) e.Add($"ciudad: permiso negativo en {d.Id}");
                foreach (var b in d.Businesses)
                {
                    var v = c.Venue(b);
                    if (v == null) e.Add($"ciudad: el negocio {b} no tiene local");
                    else if (DistrictIndex(c, v.X, v.Y) != d.Index) e.Add($"ciudad: el local de {b} no está en {d.Id}");
                }
            }
            int startDistrict = DistrictIndex(c, c.Start.X, c.Start.Y);
            var first = c.DistrictByIndex(startDistrict);
            if (first == null || first.PermitCost > 0) e.Add("ciudad: el barrio de inicio debe ser gratis");

            foreach (var v in c.Venues)
            {
                if (businesses != null && !HasBusiness(businesses, v.BusinessId)) e.Add($"ciudad: local de negocio desconocido {v.BusinessId}");
                if (!InBounds(c, v.X, v.Y) || Tile(c, v.X, v.Y) != TileKind.Venue) { e.Add($"ciudad: el local de {v.BusinessId} no está en una tesela V"); continue; }
                var (dx, dy) = Step(v.Facing);
                if (!InBounds(c, v.X + dx, v.Y + dy) || Tile(c, v.X + dx, v.Y + dy) != TileKind.Road)
                    e.Add($"ciudad: la puerta del local de {v.BusinessId} no da a una carretera");
            }
            if (c.Shop != null)
            {
                var (sx, sy) = Step(c.Shop.Facing);
                if (!InBounds(c, c.Shop.X, c.Shop.Y) || Tile(c, c.Shop.X, c.Shop.Y) != TileKind.Venue) e.Add("ciudad: el bazar no está en una tesela V");
                else if (!InBounds(c, c.Shop.X + sx, c.Shop.Y + sy) || Tile(c, c.Shop.X + sx, c.Shop.Y + sy) != TileKind.Road) e.Add("ciudad: la puerta del bazar no da a una carretera");
                foreach (var v in c.Venues) if (v.X == c.Shop.X && v.Y == c.Shop.Y) e.Add("ciudad: el bazar pisa el local de " + v.BusinessId);
            }
            foreach (var b in c.PlayableBusinesses)
                if (c.Venue(b) == null) e.Add($"ciudad: negocio jugable sin local {b}");
            // Los negocios se reparten por barrios en orden de distancia al inicio (§5.3).
            double prev = -1;
            if (businesses != null)
                foreach (var b in SortedByOrder(businesses))
                {
                    var v = c.Venue(b.Id);
                    if (v == null) continue;
                    int dist = c.DistrictByIndex(DistrictIndex(c, v.X, v.Y))?.Index ?? 0;
                    if (dist < prev) e.Add($"ciudad: el local de {b.Id} está en un barrio anterior al del negocio previo");
                    prev = dist;
                }
            return e;
        }

        private static bool HasBusiness(IList<BusinessDef> list, string id)
        {
            foreach (var b in list) if (b.Id == id) return true;
            return false;
        }

        private static List<BusinessDef> SortedByOrder(IList<BusinessDef> list)
        {
            var copy = new List<BusinessDef>(list);
            copy.Sort((a, b) => a.Order.CompareTo(b.Order));
            return copy;
        }

        /// <summary>Puntos de la ciudad en metros: X hacia el este, Z hacia el norte, con el centro de la rejilla en (0,0).</summary>
        public static (double x, double z) TileCenter(CityDef c, int x, int y) =>
            ((x + 0.5) * c.TileSize - c.Width * c.TileSize / 2, c.Height * c.TileSize / 2 - (y + 0.5) * c.TileSize);

        /// <summary>Tesela que contiene un punto del mundo (puede quedar fuera de la rejilla).</summary>
        public static (int x, int y) TileAt(CityDef c, double worldX, double worldZ) =>
            ((int)System.Math.Floor((worldX + c.Width * c.TileSize / 2) / c.TileSize),
             (int)System.Math.Floor((c.Height * c.TileSize / 2 - worldZ) / c.TileSize));

        public readonly struct PlotInfo
        {
            public readonly string Id;
            public readonly int X, Y;
            public readonly string DistrictId;
            public PlotInfo(string id, int x, int y, string districtId) { Id = id; X = x; Y = y; DistrictId = districtId; }
        }

        public static string PlotId(int x, int y) => $"p_{x}_{y}";

        /// <summary>Todas las parcelas (tesela 'P') de la ciudad, en orden determinista.</summary>
        public static List<PlotInfo> Plots(CityDef c)
        {
            var list = new List<PlotInfo>();
            if (c == null) return list;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                    if (Tile(c, x, y) == TileKind.Plot)
                    {
                        var d = c.DistrictByIndex(DistrictIndex(c, x, y));
                        if (d != null) list.Add(new PlotInfo(PlotId(x, y), x, y, d.Id));
                    }
            return list;
        }
    }
}
