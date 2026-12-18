using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Core.Data;
using Lemons.Game;
using Lemons.Game.City;
using Lemons.Game.Rendering;
using Unity.AI.Navigation;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>
    /// Generador de la ciudad por teselas (§5.1, M4): lee city_01.json y levanta calles, aceras, edificios con el
    /// estilo de cada barrio, parques, solares, playa, puerto, monumentos de broma, vallas de obra entre barrios y
    /// los límites invisibles. Las piezas se juntan en mallas por trozos (CityBatch) para que pinte rápido.
    /// Los locales de los negocios los monta VenueBuilder.
    /// </summary>
    public sealed class CityBuilder
    {
        public const float Curb = 0.15f;
        private const int Chunk = 5;

        public sealed class Gate
        {
            public string DistrictId, OtherDistrictId;
            public GameObject Root;
        }

        private readonly BuildKit kit;
        private readonly CityDef city;
        private readonly Vector3 offset;
        private readonly Material ground, body, window, bulb;
        private readonly Dictionary<(int, int), Gate> gates = new Dictionary<(int, int), Gate>();
        private readonly List<GameObject> signs = new List<GameObject>();
        private GameObject colliders;
        private int sloganCounter;

        public CityDef City => city;
        public Vector3 Offset => offset;
        public IEnumerable<Gate> Gates => gates.Values;
        public Material BodyMat => body;
        public Material GroundMat => ground;
        public Material WindowMat => window;
        public Material BulbMat => bulb;
        /// <summary>Teselas cuyo contenido pone otro (los locales).</summary>
        public readonly HashSet<(int, int)> Reserved = new HashSet<(int, int)>();
        /// <summary>Carteles de valla y placas por conectar (FenceSign, InfoSign) tras crear el HUD.</summary>
        public IReadOnlyList<GameObject> Signs => signs;

        public CityBuilder(BuildKit kit, CityDef city, Vector3 offset)
        {
            this.kit = kit;
            this.city = city;
            this.offset = offset;
            ground = kit.Mat("CityGround", Color.white, 0.05f, 0f);
            ground.SetShaderPassEnabled("SRPDefaultUnlit", false);
            body = kit.Mat("CityBody", Color.white, 0.15f, 0.05f);
            window = kit.Mat("CityWindow", Color.white, 0.3f, 0.5f);
            window.SetShaderPassEnabled("SRPDefaultUnlit", false);
            window.SetColor("_EmissionColor", new Color(1.5f, 1.25f, 0.65f));
            bulb = kit.Mat("CityBulb", Color.white, 0.6f, 0.4f);
            bulb.SetShaderPassEnabled("SRPDefaultUnlit", false);
            bulb.SetColor("_EmissionColor", new Color(2.6f, 2.2f, 1.5f));
        }

        // ------------------------------------------------------------------ coordenadas

        public Vector3 Center(int x, int y)
        {
            var (wx, wz) = CityModel.TileCenter(city, x, y);
            return offset + new Vector3((float)wx, 0, (float)wz);
        }

        public TileKind Kind(int x, int y) => CityModel.InBounds(city, x, y) ? CityModel.Tile(city, x, y) : TileKind.Water;
        public int District(int x, int y) => CityModel.InBounds(city, x, y) ? CityModel.DistrictIndex(city, x, y) : 0;
        private bool Road(int x, int y) => Kind(x, y) == TileKind.Road;
        private bool Water(int x, int y) => Kind(x, y) == TileKind.Water;
        private bool Open(int x, int y) => CityModel.InBounds(city, x, y) && CityModel.Walkable(Kind(x, y));

        /// <summary>Dirección del mundo (x, z) de un paso de rejilla: +y de la rejilla es el sur (-z).</summary>
        public static Vector3 WorldDir(int dx, int dy) => new Vector3(dx, 0, -dy);

        // ------------------------------------------------------------------ colores por barrio

        private static readonly Color[][] Facades =
        {
            new Color[0],
            new[] { new Color(0.98f, 0.96f, 0.9f), new Color(0.99f, 0.86f, 0.4f), new Color(0.45f, 0.8f, 0.76f), new Color(0.97f, 0.72f, 0.58f), new Color(0.98f, 0.76f, 0.8f) },
            new[] { new Color(0.93f, 0.38f, 0.32f), new Color(0.3f, 0.58f, 0.86f), new Color(0.99f, 0.8f, 0.3f), new Color(0.42f, 0.76f, 0.5f), new Color(0.98f, 0.97f, 0.93f) },
            new[] { new Color(0.86f, 0.82f, 0.74f), new Color(0.72f, 0.74f, 0.77f), new Color(0.93f, 0.89f, 0.8f), new Color(0.6f, 0.65f, 0.74f), new Color(0.8f, 0.68f, 0.58f) },
            new[] { new Color(0.64f, 0.66f, 0.68f), new Color(0.76f, 0.71f, 0.6f), new Color(0.52f, 0.57f, 0.62f), new Color(0.7f, 0.62f, 0.52f) },
            new[] { new Color(0.36f, 0.6f, 0.8f), new Color(0.32f, 0.74f, 0.76f), new Color(0.55f, 0.56f, 0.78f), new Color(0.7f, 0.8f, 0.9f) },
            new[] { new Color(0.99f, 0.97f, 0.92f), new Color(0.97f, 0.9f, 0.78f), new Color(0.95f, 0.93f, 0.88f) },
        };
        private static readonly Color[] Accents =
        {
            new Color(0.16f, 0.6f, 0.68f), new Color(0.95f, 0.45f, 0.3f), new Color(1f, 0.83f, 0.15f), new Color(0.3f, 0.35f, 0.5f), new Color(0.85f, 0.85f, 0.82f),
        };
        private static readonly Color Asphalt = new Color(0.36f, 0.37f, 0.42f);
        private static readonly Color Pavement = new Color(0.82f, 0.8f, 0.76f);
        private static readonly Color Grass = new Color(0.5f, 0.78f, 0.4f);
        private static readonly Color Dirt = new Color(0.74f, 0.62f, 0.46f);
        private static readonly Color Sand = new Color(0.95f, 0.88f, 0.68f);
        private static readonly Color Wood = new Color(0.62f, 0.46f, 0.32f);
        private static readonly Color Line = new Color(0.97f, 0.95f, 0.85f);
        private static readonly Color Glass = new Color(0.55f, 0.7f, 0.86f);
        private static readonly Color GlassDark = new Color(0.22f, 0.28f, 0.38f);
        private static readonly Color Pole = new Color(0.2f, 0.35f, 0.4f);
        private static readonly Color Leaf = new Color(0.35f, 0.7f, 0.35f);
        /// <summary>Alfa 0 en el color de vértice: el shader toon lo mece con el viento.</summary>
        private static Color Sway(Color c) { c.a = 0; return c; }
        private static readonly Color Trunk = new Color(0.62f, 0.45f, 0.3f);
        private static readonly Color Terracotta = new Color(0.82f, 0.42f, 0.3f);

        // ------------------------------------------------------------------ construcción

        public void Build(Transform world)
        {
            var root = BuildKit.Empty("City", world, Vector3.zero).transform;
            int chunksX = (city.Width + Chunk - 1) / Chunk, chunksY = (city.Height + Chunk - 1) / Chunk;
            var batch = new CityBatch();
            for (int cy = 0; cy < chunksY; cy++)
                for (int cx = 0; cx < chunksX; cx++)
                {
                    var chunk = BuildKit.Empty($"Chunk_{cx}_{cy}", root, Vector3.zero).transform;
                    colliders = BuildKit.Empty("Colliders", chunk, Vector3.zero);
                    for (int y = cy * Chunk; y < Mathf.Min(city.Height, (cy + 1) * Chunk); y++)
                        for (int x = cx * Chunk; x < Mathf.Min(city.Width, (cx + 1) * Chunk); x++)
                            Tile(batch, x, y);
                    var origin = Center(cx * Chunk + Chunk / 2, cy * Chunk + Chunk / 2);
                    batch.Flush(kit, chunk, $"city_{cx}_{cy}", new Vector3(origin.x, 0, origin.z));
                    if (colliders.GetComponents<BoxCollider>().Length == 0) Object.DestroyImmediate(colliders);
                }
            Surroundings(root, batch);
            Fences(root);
            Bounds(root);
            CityBatch.ClearCache();
        }

        private void Col(Vector3 center, Vector3 size)
        {
            var bc = colliders.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        private void Tile(CityBatch b, int x, int y)
        {
            var c = Center(x, y);
            float s = (float)city.TileSize;
            var rng = new System.Random(x * 7919 + y * 104729 + 13);
            int d = District(x, y);
            switch (Kind(x, y))
            {
                case TileKind.Road: RoadTile(b, x, y, c, s, rng); break;
                case TileKind.Water: break;
                case TileKind.Beach: BeachTile(b, x, y, c, s, rng); break;
                case TileKind.Dock: DockTile(b, x, y, c, s); break;
                case TileKind.Park: Plate(b, c, s, Grass); Park(b, c, rng); break;
                case TileKind.Plot: Plate(b, c, s, Dirt); Plot(b, x, y, c, rng); break;
                case TileKind.Poi: Plate(b, c, s, Pavement * 1.05f); break;
                case TileKind.Venue: Plate(b, c, s, Pavement); if (!Reserved.Contains((x, y))) Building(b, x, y, c, d, rng); break;
                case TileKind.Mansion: Plate(b, c, s, Grass); Mansion(b, x, y, c, rng); break;
                case TileKind.Tower: Plate(b, c, s, Pavement); Tower(b, c); break;
                default: Plate(b, c, s, d == 6 ? Grass : Pavement); Building(b, x, y, c, d, rng); break;
            }
        }

        /// <summary>Losa de suelo a la altura de la acera (de -0,15 a 0,15).</summary>
        private void Plate(CityBatch b, Vector3 c, float s, Color color)
        {
            b.Flat(ground, c + new Vector3(0, Curb - 0.15f, 0), new Vector3(s, 0.3f, s), color);
            Col(c + new Vector3(0, Curb - 0.15f, 0), new Vector3(s, 0.3f, s));
        }

        // ------------------------------------------------------------------ calles

        private void RoadTile(CityBatch b, int x, int y, Vector3 c, float s, System.Random rng)
        {
            float half = s / 2, lane = 4f, walk = half - lane;
            bool n = Road(x, y - 1), so = Road(x, y + 1), e = Road(x + 1, y), w = Road(x - 1, y);
            int links = (n ? 1 : 0) + (so ? 1 : 0) + (e ? 1 : 0) + (w ? 1 : 0);
            // Calzada: el centro y los brazos hacia las calles vecinas.
            AsphaltSlab(b, c, new Vector3(lane * 2, 0.2f, lane * 2));
            var arms = new[] { (n, 0, -1), (so, 0, 1), (e, 1, 0), (w, -1, 0) };
            foreach (var (has, dx, dy) in arms)
            {
                var dir = WorldDir(dx, dy);
                if (has)
                {
                    var mid = c + dir * (lane + walk / 2);
                    AsphaltSlab(b, mid, dx != 0 ? new Vector3(walk, 0.2f, lane * 2) : new Vector3(lane * 2, 0.2f, walk));
                    // Raya discontinua del centro.
                    for (float t = lane + 1f; t < half; t += 4f)
                        b.Flat(ground, c + dir * (t + 0.8f) + new Vector3(0, 0.006f, 0), dx != 0 ? new Vector3(1.6f, 0.02f, 0.15f) : new Vector3(0.15f, 0.02f, 1.6f), Line);
                    // Paso de cebra junto a los cruces.
                    if (links >= 3)
                        for (int k = -3; k <= 3; k++)
                        {
                            var side = dx != 0 ? new Vector3(0, 0, k * 1.1f) : new Vector3(k * 1.1f, 0, 0);
                            b.Flat(ground, c + dir * (lane + 1.4f) + side + new Vector3(0, 0.007f, 0), dx != 0 ? new Vector3(2.2f, 0.02f, 0.55f) : new Vector3(0.55f, 0.02f, 2.2f), Line);
                        }
                }
                else
                {
                    // Acera donde no sigue la calle.
                    var mid = c + dir * (lane + walk / 2);
                    Sidewalk(b, mid, dx != 0 ? new Vector3(walk, 0, lane * 2) : new Vector3(lane * 2, 0, walk));
                }
            }
            if (links == 2 && ((n && so) || (e && w)))
            {
                // Tramo recto: raya del centro también en el cuadrado central.
                bool ns = n && so;
                for (float t = -lane + 1f; t < lane; t += 4f)
                    b.Flat(ground, c + (ns ? Vector3.forward : Vector3.right) * (t + 0.8f) + new Vector3(0, 0.006f, 0), ns ? new Vector3(0.15f, 0.02f, 1.6f) : new Vector3(1.6f, 0.02f, 0.15f), Line);
            }
            // Esquinas de acera.
            foreach (var (sx, sz) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
                Sidewalk(b, c + new Vector3(sx * (lane + walk / 2), 0, sz * (lane + walk / 2)), new Vector3(walk, 0, walk));

            // Una farola por tesela, en la esquina noreste.
            var lampAt = c + new Vector3(8f, Curb, 7.5f);
            b.Cyl(body, lampAt + new Vector3(0, 2.3f, 0), 0.08f, 4.6f, Pole, 8);
            b.Flat(body, lampAt + new Vector3(-0.4f, 4.55f, 0), new Vector3(0.9f, 0.08f, 0.08f), Pole);
            b.Ball(bulb, lampAt + new Vector3(-0.8f, 4.42f, 0), 0.22f, new Vector3(1, 0.8f, 1), new Color(1f, 0.95f, 0.8f));
            Col(lampAt + new Vector3(0, 1.5f, 0), new Vector3(0.25f, 3f, 0.25f));

            // Paseo marítimo: palmeras en la acera que da a la playa.
            if (Kind(x, y + 1) == TileKind.Beach)
                foreach (float px in new[] { -5f, 5f })
                    Palm(b, c + new Vector3(px, Curb, -7.2f), rng);
        }

        private void AsphaltSlab(CityBatch b, Vector3 center, Vector3 size)
        {
            b.Flat(ground, center + new Vector3(0, -0.1f, 0), size, Asphalt);
            Col(center + new Vector3(0, -0.1f, 0), size);
        }

        private void Sidewalk(CityBatch b, Vector3 center, Vector3 size)
        {
            var sz = new Vector3(size.x, 0.3f, size.z);
            b.Flat(ground, center + new Vector3(0, Curb - 0.15f, 0), sz, Pavement);
            Col(center + new Vector3(0, Curb - 0.15f, 0), sz);
        }

        // ------------------------------------------------------------------ playa, puerto, mar

        private void BeachTile(CityBatch b, int x, int y, Vector3 c, float s, System.Random rng)
        {
            b.Flat(ground, c + new Vector3(0, -0.1f, 0), new Vector3(s, 0.3f, s), Sand);
            Col(c + new Vector3(0, -0.1f, 0), new Vector3(s, 0.3f, s));
            if (rng.NextDouble() < 0.6)
            {
                // Sombrilla de rayas y toalla.
                var at = c + new Vector3((float)rng.NextDouble() * 10 - 5, 0.05f, (float)rng.NextDouble() * 8 - 4);
                var col = Accents[rng.Next(3)];
                b.Cyl(body, at + new Vector3(0, 1.2f, 0), 0.04f, 2.4f, Color.white, 6);
                b.Cyl(body, at + new Vector3(0, 2.3f, 0), 1.3f, 0.35f, col, 12, 0.08f);
                b.Flat(ground, at + new Vector3(1.4f, 0.02f, 0.3f), new Vector3(0.9f, 0.03f, 1.8f), Accents[(rng.Next(3) + 1) % 3]);
            }
        }

        private void DockTile(CityBatch b, int x, int y, Vector3 c, float s)
        {
            // Muelle de tablones sobre pilotes; sobre la arena hace de pasarela.
            var deck = new Vector3(s, 0.25f, s);
            b.Flat(ground, c + new Vector3(0, 0.125f, 0), deck, Wood);
            Col(c + new Vector3(0, 0.125f, 0), deck);
            for (float t = -s / 2 + 1; t < s / 2; t += 2f)
                b.Flat(ground, c + new Vector3(t, 0.255f, 0), new Vector3(0.06f, 0.01f, s), Wood * 0.8f);
            if (Water(x - 1, y) || Water(x + 1, y))
                foreach (var (px, pz) in new[] { (-9f, -9f), (9f, -9f), (-9f, 9f), (9f, 9f), (-9f, 0f), (9f, 0f) })
                    b.Cyl(body, c + new Vector3(px, -0.6f, pz), 0.22f, 1.8f, Wood * 0.9f, 8);
            if (Water(x + 1, y) && y == city.Height - 2)
            {
                // Una barca amarrada.
                var boat = c + new Vector3(13.5f, -0.2f, 0);
                b.Box(body, boat + new Vector3(0, 0.3f, 0), new Vector3(2.6f, 0.9f, 6f), new Color(0.98f, 0.97f, 0.93f), 0.3f);
                b.Flat(body, boat + new Vector3(0, 0.78f, 0), new Vector3(2.7f, 0.12f, 6.1f), Accents[0]);
                b.Box(body, boat + new Vector3(0, 1.4f, -0.8f), new Vector3(1.6f, 1.2f, 1.8f), Color.white, 0.1f);
            }
        }

        private void Surroundings(Transform root, CityBatch b)
        {
            var p = kit.Palette;
            var r = WorldRect();
            // Mar: un plano grande al sur (y bajo toda la ciudad, por si se asoma algo).
            var sea = kit.Mat("Sea", p.sea, 0.5f, 0.6f);
            sea.SetFloat("_Water", 1f);
            sea.SetShaderPassEnabled("SRPDefaultUnlit", false);
            var seaGo = kit.Part("Sea", root, kit.Box(new Vector3(2400, 0.1f, 1400), 0.01f), sea, new Vector3(r.center.x, -0.4f, r.yMin + 120 - 700));
            seaGo.isStatic = true;
            // Campo alrededor (norte, este y oeste) y unas colinas lejanas.
            var field = kit.Mat("Field", new Color(0.56f, 0.76f, 0.42f), 0.05f, 0);
            field.SetShaderPassEnabled("SRPDefaultUnlit", false);
            float south = r.yMin + 80;
            kit.Part("FieldNorth", root, kit.Box(new Vector3(2400, 0.2f, 900), 0.01f), field, new Vector3(r.center.x, -0.12f, r.yMax + 450)).isStatic = true;
            kit.Part("FieldWest", root, kit.Box(new Vector3(800, 0.2f, r.yMax - south), 0.01f), field, new Vector3(r.xMin - 400, -0.12f, (r.yMax + south) / 2)).isStatic = true;
            kit.Part("FieldEast", root, kit.Box(new Vector3(800, 0.2f, r.yMax - south), 0.01f), field, new Vector3(r.xMax + 400, -0.12f, (r.yMax + south) / 2)).isStatic = true;
            var rng = new System.Random(5);
            for (int i = 0; i < 14; i++)
            {
                float a = Mathf.Lerp(-30, 210, i / 13f) * Mathf.Deg2Rad;
                float dist = 420 + (float)rng.NextDouble() * 120;
                var at = new Vector3(r.center.x + Mathf.Cos(a) * dist, -6, r.center.y + Mathf.Sin(a) * dist);
                float radius = 60 + (float)rng.NextDouble() * 50;
                b.Ball(ground, at, radius, new Vector3(1.4f, 0.35f + (float)rng.NextDouble() * 0.25f, 1), new Color(0.48f, 0.7f, 0.4f) * (0.9f + 0.15f * (float)rng.NextDouble()));
            }
            var hills = BuildKit.Empty("Hills", root, Vector3.zero).transform;
            b.Flush(kit, hills, "city_hills", new Vector3(r.center.x, 0, r.center.y));
        }

        public Rect WorldRect()
        {
            float w = (float)(city.Width * city.TileSize), h = (float)(city.Height * city.TileSize);
            return new Rect(offset.x - w / 2, offset.z - h / 2, w, h);
        }

        // ------------------------------------------------------------------ edificios

        private bool FacesOpen(int x, int y, int dx, int dy)
        {
            var k = Kind(x + dx, y + dy);
            return CityModel.InBounds(city, x + dx, y + dy) && (CityModel.Walkable(k) || k == TileKind.Mansion);
        }

        public void Building(CityBatch b, int x, int y, Vector3 c, int d, System.Random rng)
        {
            var facades = Facades[Mathf.Clamp(d, 1, 6)];
            Color facade = facades[rng.Next(facades.Length)];
            Color accent = Accents[rng.Next(Accents.Length)];
            switch (d)
            {
                case 2 when y >= 22 && rng.NextDouble() < 0.5: Warehouse(b, x, y, c, facade, accent, rng); return;
                case 4: Shed(b, x, y, c, facade, rng); return;
                case 5: GlassTower(b, x, y, c, facade, rng); return;
                case 6: Villa(b, x, y, c, rng); return;
            }
            float minH = d == 3 ? 14 : 6, maxH = d == 3 ? 32 : d == 2 ? 10 : 13;
            if (d != 3 && rng.NextDouble() < 0.5)
            {
                // Dos edificios estrechos en la misma tesela (calle con más variedad).
                bool alongX = FacesOpen(x, y, 0, 1) || FacesOpen(x, y, 0, -1);
                for (int k = -1; k <= 1; k += 2)
                {
                    var off = alongX ? new Vector3(k * 4.4f, 0, 0) : new Vector3(0, 0, k * 4.4f);
                    var size = alongX ? new Vector3(8.4f, 0, 17) : new Vector3(17, 0, 8.4f);
                    size.y = Mathf.Round(Mathf.Lerp(minH, maxH, (float)rng.NextDouble()));
                    Block(b, x, y, c + off, size, facades[rng.Next(facades.Length)], Accents[rng.Next(Accents.Length)], d, rng);
                }
                return;
            }
            var full = new Vector3(17, Mathf.Round(Mathf.Lerp(minH, maxH, (float)rng.NextDouble())), 17);
            Block(b, x, y, c, full, facade, accent, d, rng);
        }

        /// <summary>Bloque de pisos con cornisa, ventanas en las fachadas que dan a la calle, puerta y toldo.</summary>
        private void Block(CityBatch b, int x, int y, Vector3 c, Vector3 size, Color facade, Color accent, int d, System.Random rng)
        {
            float h = size.y;
            b.Box(body, c + new Vector3(0, Curb + h / 2, 0), size, facade, 0.15f);
            Col(c + new Vector3(0, Curb + h / 2, 0), size);
            b.Flat(body, c + new Vector3(0, Curb + h + 0.2f, 0), new Vector3(size.x + 0.5f, 0.4f, size.z + 0.5f), accent);
            if (d == 1 && rng.NextDouble() < 0.5)
                b.Cyl(body, c + new Vector3(size.x * 0.2f, Curb + h + 1.2f, -size.z * 0.2f), 0.8f, 1.6f, new Color(0.7f, 0.55f, 0.4f), 10);
            if (d == 3 && rng.NextDouble() < 0.7)
                b.Box(body, c + new Vector3(-size.x * 0.2f, Curb + h + 1.0f, size.z * 0.15f), new Vector3(3, 1.6f, 2.5f), new Color(0.75f, 0.77f, 0.8f), 0.1f);
            bool doorDone = false;
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                if (!FacesOpen(x, y, dx, dy)) continue;
                var n = WorldDir(dx, dy);
                float faceHalf = Mathf.Abs(n.x) > 0 ? size.x / 2 : size.z / 2;
                // Solo la fachada exterior de la tesela (en bloques partidos, la que da a la calle).
                if (Vector3.Dot(c - Center(x, y), n) < -0.1f) continue;
                float width = Mathf.Abs(n.x) > 0 ? size.z : size.x;
                var along = new Vector3(Mathf.Abs(n.z), 0, Mathf.Abs(n.x));
                var face = c + n * (faceHalf + 0.03f);
                Windows(b, face, n, along, width, h, rng);
                if (!doorDone)
                {
                    doorDone = true;
                    float dOff = ((float)rng.NextDouble() - 0.5f) * (width - 4);
                    b.Flat(body, face + along * dOff + new Vector3(0, Curb + 1.15f, 0), Scale(along, 1.3f, n, 0.12f, 2.3f), accent);
                    if (d <= 2)
                    {
                        var awning = face + n * 0.6f + along * dOff + new Vector3(0, Curb + 2.7f, 0);
                        b.Flat(body, awning, Scale(along, 2.4f, n, 1.2f, 0.12f), accent);
                    }
                }
            }
        }

        private static Vector3 Scale(Vector3 along, float a, Vector3 n, float depth, float height)
        {
            var s = along * a + new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z)) * depth;
            s.y = height;
            return s;
        }

        private void Windows(CityBatch b, Vector3 face, Vector3 n, Vector3 along, float width, float h, System.Random rng)
        {
            int cols = Mathf.Max(1, Mathf.FloorToInt((width - 1.5f) / 2.4f));
            for (float wy = 3.4f; wy < h - 1.0f; wy += 2.8f)
                for (int i = 0; i < cols; i++)
                {
                    float u = -((cols - 1) * 2.4f) / 2 + i * 2.4f;
                    bool lit = rng.NextDouble() < 0.6;
                    b.Flat(window, face + along * u + new Vector3(0, Curb + wy, 0), Scale(along, 1.1f, n, 0.1f, 1.4f), lit ? Glass : GlassDark);
                }
        }

        private void Warehouse(CityBatch b, int x, int y, Vector3 c, Color facade, Color accent, System.Random rng)
        {
            var size = new Vector3(17, 7, 17);
            b.Box(body, c + new Vector3(0, Curb + 3.5f, 0), size, Color.Lerp(facade, new Color(0.6f, 0.45f, 0.35f), 0.5f), 0.15f);
            Col(c + new Vector3(0, Curb + 3.5f, 0), size);
            // Tejado a dos aguas hecho con dos losas inclinadas.
            foreach (int k in new[] { -1, 1 })
                b.Flat(body, c + new Vector3(0, Curb + 7.6f - k * 0.0f, k * 4.2f), new Vector3(17.6f, 0.3f, 9f), Terracotta);
            b.Flat(body, c + new Vector3(0, Curb + 7.3f, 0), new Vector3(17.6f, 1.4f, 0.6f), Terracotta * 0.9f);
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                if (!FacesOpen(x, y, dx, dy)) continue;
                var n = WorldDir(dx, dy);
                var along = new Vector3(Mathf.Abs(n.z), 0, Mathf.Abs(n.x));
                var face = c + n * 8.53f;
                b.Flat(body, face + new Vector3(0, Curb + 2.2f, 0), Scale(along, 6f, n, 0.12f, 4.4f), accent);
                for (float t = -2.5f; t <= 2.5f; t += 1f)
                    b.Flat(body, face + n * 0.02f + along * t + new Vector3(0, Curb + 2.2f, 0), Scale(along, 0.08f, n, 0.12f, 4.4f), accent * 0.8f);
            }
        }

        private void Shed(CityBatch b, int x, int y, Vector3 c, Color facade, System.Random rng)
        {
            float h = 6 + (float)rng.NextDouble() * 4;
            var size = new Vector3(17, h, 17);
            b.Box(body, c + new Vector3(0, Curb + h / 2, 0), size, facade, 0.12f);
            Col(c + new Vector3(0, Curb + h / 2, 0), size);
            // Cubierta en diente de sierra y alguna chimenea.
            for (int k = 0; k < 4; k++)
                b.Flat(body, c + new Vector3(0, Curb + h + 0.6f, -6.4f + k * 4.25f), new Vector3(17, 1.2f, 0.3f), new Color(0.42f, 0.44f, 0.47f));
            if (rng.NextDouble() < 0.6)
            {
                var at = c + new Vector3(5, Curb + h, 5);
                b.Cyl(body, at + new Vector3(0, 5, 0), 0.9f, 10, new Color(0.85f, 0.35f, 0.3f), 12, 0.7f);
                b.Cyl(body, at + new Vector3(0, 7.5f, 0), 0.82f, 1.2f, Color.white, 12);
            }
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                if (!FacesOpen(x, y, dx, dy)) continue;
                var n = WorldDir(dx, dy);
                var along = new Vector3(Mathf.Abs(n.z), 0, Mathf.Abs(n.x));
                var face = c + n * 8.53f;
                b.Flat(body, face + new Vector3(0, Curb + 2.5f, 0), Scale(along, 7f, n, 0.12f, 5f), new Color(0.95f, 0.75f, 0.2f));
                b.Flat(window, face + new Vector3(0, Curb + h - 1.6f, 0), Scale(along, 14f, n, 0.1f, 1.0f), Glass);
            }
        }

        private void GlassTower(CityBatch b, int x, int y, Vector3 c, Color glassColor, System.Random rng)
        {
            float h = Mathf.Round(22 + (float)rng.NextDouble() * 36);
            var size = new Vector3(15, h, 15);
            b.Box(body, c + new Vector3(0, Curb + h / 2, 0), size, glassColor, 0.2f);
            Col(c + new Vector3(0, Curb + h / 2, 0), size);
            b.Flat(body, c + new Vector3(0, Curb + h + 0.4f, 0), new Vector3(15.6f, 0.8f, 15.6f), new Color(0.92f, 0.94f, 0.96f));
            if (rng.NextDouble() < 0.5)
                b.Cyl(body, c + new Vector3(3, Curb + h + 3.5f, -3), 0.12f, 6, new Color(0.9f, 0.9f, 0.9f), 6);
            // Bandas de cristal (menos piezas que ventanas sueltas).
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                var n = WorldDir(dx, dy);
                var along = new Vector3(Mathf.Abs(n.z), 0, Mathf.Abs(n.x));
                var face = c + n * 7.55f;
                for (float wy = 4f; wy < h - 1; wy += 3.5f)
                    b.Flat(window, face + new Vector3(0, Curb + wy, 0), Scale(along, 14f, n, 0.1f, 1.6f), rng.NextDouble() < 0.5 ? Glass : GlassDark);
            }
        }

        private void Villa(CityBatch b, int x, int y, Vector3 c, System.Random rng)
        {
            var wall = Facades[6][rng.Next(Facades[6].Length)];
            var size = new Vector3(11, 6, 9);
            var at = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 3, 0, ((float)rng.NextDouble() - 0.5f) * 3);
            b.Box(body, at + new Vector3(0, Curb + 3, 0), size, wall, 0.15f);
            Col(at + new Vector3(0, Curb + 3, 0), size);
            b.Box(body, at + new Vector3(0, Curb + 6.6f, 0), new Vector3(12, 1.2f, 10), Terracotta, 0.4f);
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                var n = WorldDir(dx, dy);
                var along = new Vector3(Mathf.Abs(n.z), 0, Mathf.Abs(n.x));
                float half = Mathf.Abs(n.x) > 0 ? 5.53f : 4.53f;
                float width = Mathf.Abs(n.x) > 0 ? 9 : 11;
                for (float wy = 1.8f; wy < 5.5f; wy += 2.6f)
                    for (float u = -width / 2 + 2; u <= width / 2 - 2; u += 2.6f)
                        b.Flat(window, at + n * half + along * u + new Vector3(0, Curb + wy, 0), Scale(along, 1.2f, n, 0.1f, 1.3f), rng.NextDouble() < 0.5 ? Glass : GlassDark);
            }
            // Seto alrededor de la parcela.
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                if (!FacesOpen(x, y, dx, dy)) continue;
                var n = WorldDir(dx, dy);
                var along = new Vector3(Mathf.Abs(n.z), 0, Mathf.Abs(n.x));
                var hedge = c + n * 9.2f + new Vector3(0, Curb + 0.6f, 0);
                b.Box(body, hedge + along * -5.5f, Scale(along, 7f, n, 0.9f, 1.2f), Leaf * 0.85f, 0.3f);
                b.Box(body, hedge + along * 5.5f, Scale(along, 7f, n, 0.9f, 1.2f), Leaf * 0.85f, 0.3f);
                Col(hedge + along * -5.5f, Scale(along, 7f, n, 0.9f, 1.2f));
                Col(hedge + along * 5.5f, Scale(along, 7f, n, 0.9f, 1.2f));
            }
            Tree(b, c + new Vector3(-7, Curb, 7), rng);
        }

        private void Mansion(CityBatch b, int x, int y, Vector3 c, System.Random rng)
        {
            var size = new Vector3(15, 9, 10);
            var at = c + new Vector3(0, 0, 2);
            b.Box(body, at + new Vector3(0, Curb + 4.5f, 0), size, new Color(0.99f, 0.98f, 0.95f), 0.15f);
            Col(at + new Vector3(0, Curb + 4.5f, 0), size);
            b.Box(body, at + new Vector3(0, Curb + 9.5f, 0), new Vector3(16, 1.2f, 11), new Color(0.35f, 0.4f, 0.5f), 0.3f);
            for (float px = -6; px <= 6; px += 3)
                b.Cyl(body, at + new Vector3(px, Curb + 3.5f, -5.6f), 0.35f, 7, Color.white, 12);
            b.Flat(body, at + new Vector3(0, Curb + 7.2f, -5.8f), new Vector3(15, 0.5f, 1.6f), Color.white);
            // Piscina.
            b.Flat(ground, c + new Vector3(4, Curb + 0.02f, -6.5f), new Vector3(7, 0.04f, 3.5f), new Color(0.35f, 0.75f, 0.95f));
            b.Flat(ground, c + new Vector3(4, Curb + 0.01f, -6.5f), new Vector3(8, 0.03f, 4.5f), Color.white);
            Tree(b, c + new Vector3(-7, Curb, -7), rng);
        }

        private void Tower(CityBatch b, Vector3 c)
        {
            // La torre del rival (§5.1, broma): negra, altísima y con una franja roja arriba.
            var dark = new Color(0.18f, 0.18f, 0.22f);
            b.Box(body, c + new Vector3(0, Curb + 45, 0), new Vector3(14, 90, 14), dark, 0.3f);
            Col(c + new Vector3(0, Curb + 45, 0), new Vector3(14, 90, 14));
            b.Flat(body, c + new Vector3(0, Curb + 86, 0), new Vector3(14.4f, 3, 14.4f), new Color(0.85f, 0.15f, 0.2f));
            b.Cyl(body, c + new Vector3(0, Curb + 96, 0), 0.25f, 14, new Color(0.85f, 0.85f, 0.85f), 6);
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                var n = WorldDir(dx, dy);
                var along = new Vector3(Mathf.Abs(n.z), 0, Mathf.Abs(n.x));
                for (float wy = 4; wy < 82; wy += 4)
                    b.Flat(window, c + n * 7.05f + new Vector3(0, Curb + wy, 0), Scale(along, 12.5f, n, 0.1f, 1.8f), GlassDark);
            }
        }

        // ------------------------------------------------------------------ parques y solares

        private void Park(CityBatch b, Vector3 c, System.Random rng)
        {
            b.Flat(ground, c + new Vector3(0, Curb + 0.01f, 0), new Vector3(20, 0.02f, 2.2f), Pavement);
            b.Flat(ground, c + new Vector3(0, Curb + 0.01f, 0), new Vector3(2.2f, 0.02f, 20), Pavement);
            foreach (var (tx, tz) in new[] { (-5.5f, -5.5f), (5.5f, 5.5f), (-5.5f, 5.5f), (5.5f, -5.5f) })
                if (rng.NextDouble() < 0.85) Tree(b, c + new Vector3(tx, Curb, tz), rng);
            Bench(b, c + new Vector3(2.2f, Curb, 3), 0);
            Bench(b, c + new Vector3(-2.2f, Curb, -3), 180);
        }

        private void Plot(CityBatch b, int x, int y, Vector3 c, System.Random rng)
        {
            for (int i = 0; i < 4; i++)
                b.Ball(body, c + new Vector3((float)rng.NextDouble() * 14 - 7, Curb, (float)rng.NextDouble() * 14 - 7), 0.4f + (float)rng.NextDouble() * 0.4f, new Vector3(1.3f, 0.6f, 1), new Color(0.6f, 0.58f, 0.55f));
            // Cartel "Se vende" (lo explica una placa al mirarlo).
            var road = (0, 1);
            foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
                if (Road(x + dx, y + dy)) { road = (dx, dy); break; }
            var n = WorldDir(road.Item1, road.Item2);
            var at = c + n * 7.5f + new Vector3(0, Curb, 0);
            var sign = BuildKit.Empty("PlotSign", colliders.transform.parent, at);
            sign.transform.rotation = Quaternion.LookRotation(n);
            var post = kit.Mat("SignPost", new Color(0.55f, 0.4f, 0.28f), 0.1f, 0.05f);
            var board = kit.Mat("SignForSale", new Color(1f, 0.85f, 0.2f), 0.2f, 0.1f);
            kit.Part("Post", sign.transform, kit.Cyl(0.06f, 2.2f, 6), post, new Vector3(-0.8f, 1.1f, 0));
            kit.Part("Post", sign.transform, kit.Cyl(0.06f, 2.2f, 6), post, new Vector3(0.8f, 1.1f, 0));
            kit.Part("Board", sign.transform, kit.Box(new Vector3(2.2f, 1.1f, 0.08f), 0.03f), board, new Vector3(0, 1.75f, 0));
            kit.Part("Euro", sign.transform, kit.Ball(0.28f, new Vector3(1, 1, 0.3f)), kit.Mat("SignRed", new Color(0.9f, 0.3f, 0.25f)), new Vector3(0, 1.75f, 0.06f));
            var bc = sign.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1.4f, 0);
            bc.size = new Vector3(2.4f, 2.8f, 0.4f);
            sign.AddComponent<OutlineHighlight>();
            var info = sign.AddComponent<InfoSign>();
            Wire.Set(info, ("key", "plot.forSale"), ("detailKey", "plot.forSale.detail"));
            signs.Add(sign);
        }

        private void Tree(CityBatch b, Vector3 at, System.Random rng)
        {
            float h = 2.6f + (float)rng.NextDouble() * 1.4f;
            b.Cyl(body, at + new Vector3(0, h / 2, 0), 0.18f, h, Trunk, 8, 0.13f);
            b.Ball(body, at + new Vector3(0, h + 0.9f, 0), 1.6f, new Vector3(1, 0.9f, 1), Sway(Leaf * (0.9f + 0.2f * (float)rng.NextDouble())));
            b.Ball(body, at + new Vector3(0.7f, h + 0.3f, 0.4f), 1.0f, Vector3.one, Sway(Leaf * 0.9f));
            Col(at + new Vector3(0, 1.5f, 0), new Vector3(0.4f, 3, 0.4f));
        }

        private void Palm(CityBatch b, Vector3 at, System.Random rng)
        {
            b.Cyl(body, at + new Vector3(0, 2.25f, 0), 0.16f, 4.5f, Trunk, 8, 0.11f);
            for (int k = 0; k < 5; k++)
            {
                var dir = Quaternion.Euler(0, k * 72 + (float)rng.NextDouble() * 20, 0) * Vector3.right;
                b.Ball(body, at + dir * 1.0f + new Vector3(0, 4.4f, 0), 1.0f, new Vector3(1.6f, 0.3f, 0.6f), Sway(Leaf));
            }
            Col(at + new Vector3(0, 1.5f, 0), new Vector3(0.35f, 3, 0.35f));
        }

        private void Bench(CityBatch b, Vector3 at, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            b.Flat(body, at + new Vector3(0, 0.45f, 0), new Vector3(1.8f, 0.08f, 0.5f), new Color(0.75f, 0.5f, 0.3f), yaw);
            b.Flat(body, at + q * new Vector3(0, 0.75f, -0.25f), new Vector3(1.8f, 0.45f, 0.06f), new Color(0.75f, 0.5f, 0.3f), yaw);
            b.Flat(body, at + q * new Vector3(-0.8f, 0.22f, 0), new Vector3(0.06f, 0.45f, 0.45f), Pole, yaw);
            b.Flat(body, at + q * new Vector3(0.8f, 0.22f, 0), new Vector3(0.06f, 0.45f, 0.45f), Pole, yaw);
            Col(at + new Vector3(0, 0.4f, 0), new Vector3(1.8f, 0.8f, 0.6f));
        }

        // ------------------------------------------------------------------ vallas y límites

        private void Fences(Transform root)
        {
            var gatesRoot = BuildKit.Empty("Gates", root, Vector3.zero);
            gatesRoot.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var batches = new Dictionary<(int, int), CityBatch>();
            for (int y = 0; y < city.Height; y++)
                for (int x = 0; x < city.Width; x++)
                {
                    if (!Open(x, y)) continue;
                    foreach (var (dx, dy) in new[] { (1, 0), (0, 1) })
                    {
                        int nx = x + dx, ny = y + dy;
                        if (!Open(nx, ny)) continue;
                        int a = District(x, y), b = District(nx, ny);
                        if (a == b || a == 0 || b == 0) continue;
                        var key = (Mathf.Min(a, b), Mathf.Max(a, b));
                        if (!gates.TryGetValue(key, out var gate))
                        {
                            var hi = city.DistrictByIndex(key.Item2);
                            var lo = city.DistrictByIndex(key.Item1);
                            gate = new Gate
                            {
                                DistrictId = hi.Id,
                                OtherDistrictId = lo.PermitCost > 0 ? lo.Id : null,
                                Root = BuildKit.Empty($"Gate_{lo.Id}_{hi.Id}", gatesRoot.transform, Vector3.zero),
                            };
                            gates[key] = gate;
                            batches[key] = new CityBatch();
                        }
                        FenceSegment(batches[key], gate, (Center(x, y) + Center(nx, ny)) / 2, dx != 0, Road(x, y) || Road(nx, ny));
                    }
                }
            foreach (var kv in gates)
            {
                var g = kv.Value;
                var r = g.Root.transform;
                batches[kv.Key].Flush(kit, r, "fence_" + kv.Key.Item1 + "_" + kv.Key.Item2, Vector3.zero);
            }
        }

        /// <summary>Tramo de valla de obra a lo largo de un borde de tesela (paneles blancos y rojos).</summary>
        private void FenceSegment(CityBatch b, Gate gate, Vector3 mid, bool alongZ, bool withSign)
        {
            float s = (float)city.TileSize;
            var along = alongZ ? Vector3.forward : Vector3.right;
            var across = alongZ ? Vector3.right : Vector3.forward;
            var red = new Color(0.9f, 0.25f, 0.22f);
            var white = new Color(0.98f, 0.97f, 0.94f);
            for (float t = -s / 2 + 0.6f; t <= s / 2 - 0.5f; t += 2.4f)
            {
                var p = mid + along * t;
                b.Flat(body, p + new Vector3(0, Curb + 1.1f, 0), new Vector3(0.12f, 2.2f, 0.12f), new Color(0.75f, 0.77f, 0.8f));
                b.Flat(body, p + across * 0.25f + new Vector3(0, Curb + 0.05f, 0), new Vector3(0.6f, 0.1f, 0.6f), new Color(0.35f, 0.36f, 0.4f));
            }
            for (float t = -s / 2 + 1.8f; t < s / 2; t += 2.4f)
            {
                var p = mid + along * t;
                var panel = alongZ ? new Vector3(0.05f, 0.5f, 2.2f) : new Vector3(2.2f, 0.5f, 0.05f);
                b.Flat(body, p + new Vector3(0, Curb + 1.8f, 0), panel, ((int)(t + 20) / 2) % 2 == 0 ? red : white);
                b.Flat(body, p + new Vector3(0, Curb + 1.2f, 0), panel, ((int)(t + 20) / 2) % 2 == 0 ? white : red);
                b.Flat(body, p + new Vector3(0, Curb + 0.6f, 0), panel, ((int)(t + 20) / 2) % 2 == 0 ? red : white);
            }
            var col = BuildKit.Empty("FenceCollider", gate.Root.transform, mid + new Vector3(0, 1.5f, 0));
            col.AddComponent<BoxCollider>().size = alongZ ? new Vector3(0.5f, 3.4f, s) : new Vector3(s, 3.4f, 0.5f);
            if (!withSign) return;

            // Cartel con el lema satírico: se mira para leerlo y E abre el permiso.
            var sign = BuildKit.Empty("FenceSign", gate.Root.transform, mid);
            sign.transform.rotation = Quaternion.LookRotation(across);
            var board = kit.Mat("FenceBoard", new Color(1f, 0.85f, 0.2f), 0.25f, 0.1f);
            var ink = kit.Mat("FenceInk", new Color(0.17f, 0.15f, 0.2f), 0.1f, 0.05f);
            kit.Part("Board", sign.transform, kit.Box(new Vector3(3.2f, 1.6f, 0.1f), 0.04f), board, new Vector3(0, Curb + 2.9f, 0));
            kit.Part("Stripe", sign.transform, kit.Box(new Vector3(2.6f, 0.18f, 0.12f), 0.02f), ink, new Vector3(0, Curb + 3.2f, 0));
            kit.Part("Stripe", sign.transform, kit.Box(new Vector3(2.0f, 0.12f, 0.12f), 0.02f), ink, new Vector3(0, Curb + 2.85f, 0));
            kit.Part("Stripe", sign.transform, kit.Box(new Vector3(2.3f, 0.12f, 0.12f), 0.02f), ink, new Vector3(0, Curb + 2.55f, 0));
            kit.Part("Cone", sign.transform, kit.Cyl(0.3f, 0.7f, 10, 0.05f), kit.Mat("Cone", new Color(1f, 0.5f, 0.15f), 0.3f, 0.1f), new Vector3(1.2f, Curb + 0.35f, 0.6f));
            var bc = sign.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0, Curb + 2.2f, 0);
            bc.size = new Vector3(3.4f, 3.2f, 0.8f);
            sign.AddComponent<OutlineHighlight>();
            var fs = sign.AddComponent<FenceSign>();
            Wire.Set(fs, ("districtId", gate.DistrictId), ("otherDistrictId", gate.OtherDistrictId ?? ""), ("slogan", sloganCounter++ % 6));
            signs.Add(sign);
        }

        private void Bounds(Transform root)
        {
            var bounds = BuildKit.Empty("Bounds", root, Vector3.zero);
            bounds.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            float s = (float)city.TileSize;
            void Wall(Vector3 center, Vector3 size)
            {
                var bc = bounds.AddComponent<BoxCollider>();
                bc.center = center;
                bc.size = size;
            }
            var r = WorldRect();
            Wall(new Vector3(r.xMin - 0.5f, 5, r.center.y), new Vector3(1, 10, r.height));
            Wall(new Vector3(r.xMax + 0.5f, 5, r.center.y), new Vector3(1, 10, r.height));
            Wall(new Vector3(r.center.x, 5, r.yMax + 0.5f), new Vector3(r.width, 10, 1));
            // Orilla: entre lo que se pisa y el agua.
            for (int y = 0; y < city.Height; y++)
                for (int x = 0; x < city.Width; x++)
                {
                    if (Water(x, y)) continue;
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        if (!CityModel.InBounds(city, x + dx, y + dy) || !Water(x + dx, y + dy)) continue;
                        var mid = (Center(x, y) + Center(x + dx, y + dy)) / 2 + new Vector3(0, 5, 0);
                        Wall(mid, dx != 0 ? new Vector3(0.6f, 10, s) : new Vector3(s, 10, 0.6f));
                    }
                }
        }
    }
}
