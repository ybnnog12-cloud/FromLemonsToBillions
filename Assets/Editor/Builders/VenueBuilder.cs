using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Core.Data;
using Lemons.Game;
using Lemons.Game.Audio;
using Lemons.Game.City;
using Lemons.Game.Customers;
using Lemons.Game.Minigames;
using Lemons.Game.Rendering;
using Lemons.Game.Staff;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>
    /// Locales de los negocios 2-6 (§5.1, §7): un mostrador con la misma disposición que el puesto de limonada (cola
    /// delante, plantilla detrás, gerente a un lado, huelguistas en la acera) y un edificio con la cara de cada
    /// negocio. Cerrado lleva persiana y cartel de traspaso; al abrirlo aparecen sus cosas.
    /// En el marco local, +z apunta a la calle y el mostrador está en z = 0.
    /// </summary>
    public sealed class VenueBuilder
    {
        private const float Curb = CityBuilder.Curb;

        private readonly BuildKit kit;
        private readonly CityBuilder city;
        private readonly GameBootstrap boot;
        private readonly HudPresenter hud;
        private readonly SfxPlayer sfx;
        private readonly MinigameHost host;
        private readonly Transform player;
        private readonly Customer customerPrefab;
        private readonly StaffFigure workerPrefab;
        private readonly Color[] shirts, skins, hairs;

        private Transform root;
        private Quaternion rot;
        private float yaw;
        private CityBatch batch;
        private GameObject colliders;

        public VenueBuilder(BuildKit kit, CityBuilder city, GameBootstrap boot, HudPresenter hud, SfxPlayer sfx, MinigameHost host,
            Transform player, Customer customerPrefab, StaffFigure workerPrefab, Color[] shirts, Color[] skins, Color[] hairs)
        {
            this.kit = kit;
            this.city = city;
            this.boot = boot;
            this.hud = hud;
            this.sfx = sfx;
            this.host = host;
            this.player = player;
            this.customerPrefab = customerPrefab;
            this.workerPrefab = workerPrefab;
            this.shirts = shirts;
            this.skins = skins;
            this.hairs = hairs;
        }

        /// <summary>Posición y giro del mostrador de un local: en la acera, 1,5 m por fuera de su tesela.</summary>
        public static (Vector3 pos, Quaternion rot) Frame(CityBuilder city, VenueDef v)
        {
            var (dx, dy) = CityModel.Step(v.Facing);
            var f = CityBuilder.WorldDir(dx, dy);
            var c = city.Center(v.X, v.Y);
            return (c + f * ((float)city.City.TileSize / 2 + 1.5f) + new Vector3(0, Curb, 0), Quaternion.LookRotation(f));
        }

        private Vector3 W(Vector3 local) => root.position + rot * local;

        private void Flat(Material m, Vector3 local, Vector3 size, Color c) => batch.Flat(m, W(local), size, c, yaw);
        private void Box(Vector3 local, Vector3 size, Color c, float bevel = 0.08f) => batch.Box(city.BodyMat, W(local), size, c, bevel, yaw);

        private void Col(Vector3 local, Vector3 size)
        {
            var bc = colliders.AddComponent<BoxCollider>();
            bc.center = local;
            bc.size = size;
        }

        private GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3? euler = null) =>
            kit.Part(name, parent, mesh, mat, localPos, euler);

        // ------------------------------------------------------------------ local jugable

        public VenueView Playable(Transform parent, VenueDef v)
        {
            var (pos, r) = Frame(city, v);
            rot = r;
            yaw = r.eulerAngles.y;
            root = BuildKit.Empty("Venue_" + v.BusinessId, parent, Vector3.zero).transform;
            root.SetPositionAndRotation(pos, r);
            batch = new CityBatch();
            colliders = BuildKit.Empty("Colliders", root, Vector3.zero);
            var view = root.gameObject.AddComponent<VenueView>();

            var style = Style(v.BusinessId);
            Shell(style);
            switch (v.BusinessId)
            {
                case "tacos": Tacos(style); break;
                case "carwash": CarWash(style); break;
                case "cafe": Cafe(style); break;
                case "gym": Gym(style); break;
                default: Hotel(style); break;
            }

            // Mostrador: se mira para abrir o para atender.
            var counter = BuildKit.Empty("Counter", root, Vector3.zero);
            Part("Body", counter.transform, kit.Box(new Vector3(3.2f, 1.0f, 0.7f), 0.05f), kit.Mat("Venue_" + v.BusinessId + "_Counter", style.Counter, 0.15f, 0.05f), new Vector3(0, 0.5f, 0));
            Part("Top", counter.transform, kit.Box(new Vector3(3.35f, 0.06f, 0.8f), 0.02f), kit.Mat("Venue_" + v.BusinessId + "_Accent", style.Accent, 0.2f, 0.1f), new Vector3(0, 1.03f, 0));
            var cbc = counter.AddComponent<BoxCollider>();
            cbc.center = new Vector3(0, 0.55f, 0);
            cbc.size = new Vector3(3.2f, 1.1f, 0.7f);

            // Cerrado: persiana bajada y cartel de traspaso (hijos del mostrador para que el rayo lo encuentre).
            var closed = BuildKit.Empty("Closed", counter.transform, Vector3.zero);
            var shutter = kit.Mat("Shutter", new Color(0.66f, 0.68f, 0.72f), 0.1f, 0.2f);
            Part("Shutter", closed.transform, kit.Box(new Vector3(3.3f, 2.0f, 0.08f), 0.02f), shutter, new Vector3(0, 2.1f, 0.3f));
            for (float y = 1.3f; y < 3.1f; y += 0.25f)
                Part("Slat", closed.transform, kit.Box(new Vector3(3.3f, 0.03f, 0.1f), 0.01f), kit.Mat("ShutterLine", new Color(0.52f, 0.54f, 0.58f), 0.05f, 0.1f), new Vector3(0, y, 0.31f));
            Part("ForSale", closed.transform, kit.Box(new Vector3(1.4f, 0.7f, 0.05f), 0.02f), kit.Mat("SignForSale", new Color(1f, 0.85f, 0.2f), 0.2f, 0.1f), new Vector3(0, 2.2f, 0.37f));
            Part("ForSaleDot", closed.transform, kit.Ball(0.18f, new Vector3(1, 1, 0.3f)), kit.Mat("SignRed", new Color(0.9f, 0.3f, 0.25f)), new Vector3(0, 2.2f, 0.4f));

            // Abierto: utensilios del negocio y la carta.
            var open = BuildKit.Empty("Open", root, Vector3.zero);
            OpenProps(v.BusinessId, open.transform, style);
            open.SetActive(false);

            counter.AddComponent<OutlineHighlight>();
            var vc = counter.AddComponent<VenueCounter>();

            var workPose = BuildKit.Empty("WorkPose", root, new Vector3(0, 1.72f, -0.72f)).transform;
            workPose.localRotation = Quaternion.Euler(42, 0, 0);
            var counterPoint = BuildKit.Empty("CounterPoint", root, new Vector3(0, 1.1f, 0.25f)).transform;

            var customers = Customers(v.BusinessId);
            var staff = Staff(v.BusinessId);

            Wire.Set(view, ("boot", boot), ("businessId", v.BusinessId), ("closedParts", closed), ("openParts", open),
                ("customers", customers), ("staff", staff), ("workPose", workPose), ("counterPoint", counterPoint));
            Wire.Set(vc, ("boot", boot), ("hud", hud), ("sfx", sfx), ("host", host), ("venue", view));

            batch.Flush(kit, root, "venue_" + v.BusinessId, root.position);
            return view;
        }

        private CustomerManager Customers(string id)
        {
            var go = BuildKit.Empty("Customers", root, Vector3.zero);
            var cm = go.AddComponent<CustomerManager>();
            // Mismos huecos que la cola del puesto de limonada, en el marco del local.
            var queue = new[]
            {
                new Vector3(0, 0, 1.05f), new Vector3(-0.35f, 0, 1.9f), new Vector3(-1.0f, 0, 2.7f),
                new Vector3(-1.9f, 0, 3.3f), new Vector3(-2.8f, 0, 3.6f), new Vector3(-3.7f, 0, 3.8f),
            };
            var slots = new Transform[queue.Length];
            for (int i = 0; i < queue.Length; i++) slots[i] = BuildKit.Empty("QueueSlot" + i, go.transform, queue[i]).transform;
            var spawns = new[]
            {
                BuildKit.Empty("SpawnA", go.transform, new Vector3(-40, 0, 2.0f)).transform,
                BuildKit.Empty("SpawnB", go.transform, new Vector3(40, 0, 2.0f)).transform,
            };
            var look = BuildKit.Empty("CounterLookAt", go.transform, new Vector3(0, 0.85f, 0)).transform;
            Wire.Set(cm, ("boot", boot), ("businessId", id), ("player", player), ("prefab", customerPrefab), ("spawnPoints", spawns),
                ("queueSlots", slots), ("counterLookAt", look), ("shirts", shirts), ("skins", skins), ("hairs", hairs), ("hud", hud));
            cm.enabled = false;
            return cm;
        }

        private StaffPresenter Staff(string id)
        {
            var go = BuildKit.Empty("Staff", root, Vector3.zero);
            Transform Mark(string name, Vector3 local) => BuildKit.Empty(name, go.transform, local).transform;
            var behind = new[]
            {
                new Vector3(1.35f, 0, -0.85f), new Vector3(-1.35f, 0, -0.85f), new Vector3(1.9f, 0, -1.5f), new Vector3(-1.9f, 0, -1.5f),
                new Vector3(0.65f, 0, -1.7f), new Vector3(-0.65f, 0, -1.7f), new Vector3(2.6f, 0, -2.1f), new Vector3(-2.6f, 0, -2.1f),
            };
            var strike = new[]
            {
                new Vector3(1.5f, 0, 2.2f), new Vector3(2.5f, 0, 2.6f), new Vector3(3.5f, 0, 2.2f), new Vector3(2.0f, 0, 3.5f),
                new Vector3(3.0f, 0, 3.7f), new Vector3(4.0f, 0, 3.3f), new Vector3(1.0f, 0, 3.2f), new Vector3(4.5f, 0, 2.3f),
            };
            var b = new Transform[behind.Length];
            for (int i = 0; i < behind.Length; i++) b[i] = Mark("BehindSlot" + i, behind[i]);
            var s = new Transform[strike.Length];
            for (int i = 0; i < strike.Length; i++) s[i] = Mark("StrikeSpot" + i, strike[i]);
            var sp = go.AddComponent<StaffPresenter>();
            Wire.Set(sp, ("boot", boot), ("businessId", id), ("hud", hud), ("sfx", sfx), ("workerPrefab", workerPrefab),
                ("door", Mark("StaffDoor", new Vector3(2.3f, 0, -2.9f))), ("cousinSpot", Mark("CousinSpot", new Vector3(2.6f, 0, -1.0f))),
                ("behindSlots", b), ("strikeSpots", s), ("managerSpot", Mark("ManagerSpot", new Vector3(-2.9f, 0, -0.6f))),
                ("lookFront", Mark("LookFront", new Vector3(0, 1, 1.5f))), ("lookBack", Mark("LookBack", new Vector3(0, 1, -0.8f))),
                ("machines", new GameObject[0]));
            sp.enabled = false;
            return sp;
        }

        // ------------------------------------------------------------------ estilos

        private sealed class VenueStyle
        {
            public Color Wall, Trim, Roof, Counter, Accent;
        }

        private static VenueStyle Style(string id) => id switch
        {
            "tacos" => new VenueStyle { Wall = new Color(0.9f, 0.28f, 0.22f), Trim = new Color(0.25f, 0.65f, 0.35f), Roof = new Color(0.98f, 0.97f, 0.93f), Counter = new Color(0.98f, 0.85f, 0.4f), Accent = new Color(0.25f, 0.65f, 0.35f) },
            "carwash" => new VenueStyle { Wall = new Color(0.25f, 0.55f, 0.9f), Trim = Color.white, Roof = new Color(0.95f, 0.97f, 1f), Counter = new Color(0.9f, 0.95f, 1f), Accent = new Color(0.25f, 0.55f, 0.9f) },
            "cafe" => new VenueStyle { Wall = new Color(0.55f, 0.36f, 0.22f), Trim = new Color(0.98f, 0.94f, 0.85f), Roof = new Color(0.35f, 0.24f, 0.16f), Counter = new Color(0.72f, 0.5f, 0.32f), Accent = new Color(0.98f, 0.94f, 0.85f) },
            "gym" => new VenueStyle { Wall = new Color(0.2f, 0.2f, 0.24f), Trim = new Color(0.92f, 0.22f, 0.2f), Roof = new Color(0.15f, 0.15f, 0.18f), Counter = new Color(0.3f, 0.3f, 0.35f), Accent = new Color(0.92f, 0.22f, 0.2f) },
            _ => new VenueStyle { Wall = new Color(0.96f, 0.94f, 0.89f), Trim = new Color(0.85f, 0.68f, 0.25f), Roof = new Color(0.55f, 0.15f, 0.2f), Counter = new Color(0.98f, 0.96f, 0.92f), Accent = new Color(0.85f, 0.68f, 0.25f) },
        };

        /// <summary>
        /// Caseta común: pared trasera, paredes laterales, muebles bajos a los lados del mostrador y tejadillo.
        /// Queda un paso abierto a la derecha (+x) para que la plantilla pueda salir a hacer huelga.
        /// </summary>
        private void Shell(VenueStyle s)
        {
            Box(new Vector3(0, 1.6f, -3.45f), new Vector3(7.4f, 3.2f, 0.3f), s.Wall);
            Col(new Vector3(0, 1.6f, -3.45f), new Vector3(7.4f, 3.2f, 0.3f));
            foreach (int k in new[] { -1, 1 })
            {
                Box(new Vector3(k * 3.6f, 1.6f, -1.95f), new Vector3(0.3f, 3.2f, 3.0f), s.Wall);
                Col(new Vector3(k * 3.6f, 1.6f, -1.95f), new Vector3(0.3f, 3.2f, 3.0f));
            }
            // Mueble bajo a la izquierda del mostrador (por donde llega la cola).
            Box(new Vector3(-2.55f, 0.5f, 0), new Vector3(1.9f, 1.0f, 0.7f), s.Trim);
            Col(new Vector3(-2.55f, 0.5f, 0), new Vector3(1.9f, 1.0f, 0.7f));
            Flat(city.BodyMat, new Vector3(0, 3.3f, -1.4f), new Vector3(7.8f, 0.2f, 4.8f), s.Roof);
            Flat(city.BodyMat, new Vector3(0, 3.0f, 0.85f), new Vector3(7.8f, 0.5f, 0.2f), s.Trim);
            // Suelo interior (por si el local queda en el borde de la acera).
            Flat(city.GroundMat, new Vector3(0, -0.04f, -1.8f), new Vector3(7.2f, 0.1f, 3.4f), new Color(0.75f, 0.72f, 0.68f));
        }

        private void Tacos(VenueStyle s)
        {
            // Food truck: ruedas, raya, taco gigante en el techo y un almacén detrás.
            Flat(city.BodyMat, new Vector3(0, 0.9f, -3.62f), new Vector3(7.4f, 0.3f, 0.06f), s.Trim);
            foreach (int k in new[] { -1, 1 })
                foreach (float z in new[] { -0.9f, -2.9f })
                    batch.Cyl(city.BodyMat, W(new Vector3(k * 3.8f, 0.35f, z)), 0.4f, 0.3f, new Color(0.15f, 0.15f, 0.17f), 12, -1, new Vector3(0, yaw, 90));
            batch.Ball(city.BodyMat, W(new Vector3(0, 4.3f, -1.4f)), 1.3f, new Vector3(1.6f, 0.9f, 0.45f), new Color(0.98f, 0.82f, 0.4f));
            batch.Ball(city.BodyMat, W(new Vector3(0, 4.7f, -1.4f)), 1.0f, new Vector3(1.6f, 0.5f, 0.35f), new Color(0.62f, 0.3f, 0.2f));
            batch.Ball(city.BodyMat, W(new Vector3(0.4f, 5.0f, -1.4f)), 0.5f, new Vector3(1.4f, 0.5f, 0.4f), new Color(0.35f, 0.7f, 0.3f));
            Box(new Vector3(0, 3.0f, -8.0f), new Vector3(12, 6, 7), new Color(0.88f, 0.66f, 0.42f), 0.12f);
            Col(new Vector3(0, 3.0f, -8.0f), new Vector3(12, 6, 7));
            foreach (int k in new[] { -1, 1 })
            {
                Box(new Vector3(k * 7.2f, 0.4f, -1.5f), new Vector3(1.8f, 0.08f, 0.9f), new Color(0.75f, 0.5f, 0.3f));
                Col(new Vector3(k * 7.2f, 0.4f, -1.5f), new Vector3(1.8f, 0.8f, 0.9f));
                batch.Cyl(city.BodyMat, W(new Vector3(k * 7.2f, 1.6f, -1.5f)), 0.05f, 3.2f, Color.white, 6);
                batch.Cyl(city.BodyMat, W(new Vector3(k * 7.2f, 3.2f, -1.5f)), 1.2f, 0.3f, k < 0 ? s.Wall : s.Trim, 10, 0.05f);
            }
        }

        private void CarWash(VenueStyle s)
        {
            // Túnel de lavado a la derecha, con cepillos y un coche dentro.
            float x = 7.5f;
            foreach (float wx in new[] { x - 3.1f, x + 3.1f })
            {
                Box(new Vector3(wx, 2.3f, -9f), new Vector3(0.4f, 4.6f, 13f), s.Wall);
                Col(new Vector3(wx, 2.3f, -9f), new Vector3(0.4f, 4.6f, 13f));
            }
            Flat(city.BodyMat, new Vector3(x, 4.75f, -9f), new Vector3(6.8f, 0.3f, 13.4f), s.Roof);
            for (float z = -3f; z >= -15f; z -= 6f)
                Flat(city.BodyMat, new Vector3(x, 4.4f, z), new Vector3(6.4f, 0.5f, 0.5f), s.Trim);
            foreach (float bx in new[] { x - 2.2f, x + 2.2f })
                batch.Cyl(city.BodyMat, W(new Vector3(bx, 1.8f, -7.5f)), 0.6f, 3.2f, new Color(0.3f, 0.7f, 1f), 12);
            Box(new Vector3(x, 0.75f, -11f), new Vector3(1.9f, 0.9f, 4.0f), new Color(0.98f, 0.85f, 0.2f), 0.2f);
            Box(new Vector3(x, 1.45f, -11.2f), new Vector3(1.6f, 0.6f, 2.0f), new Color(0.98f, 0.85f, 0.2f), 0.15f);
            Col(new Vector3(x, 1f, -11f), new Vector3(2f, 2f, 4f));
            // Oficina y una burbuja gigante de cartel.
            Box(new Vector3(-6f, 2.2f, -9f), new Vector3(6, 4.4f, 9), Color.white, 0.12f);
            Col(new Vector3(-6f, 2.2f, -9f), new Vector3(6, 4.4f, 9));
            batch.Cyl(city.BodyMat, W(new Vector3(-6f, 6f, -6f)), 0.1f, 3.5f, new Color(0.75f, 0.77f, 0.8f), 6);
            batch.Ball(city.BodyMat, W(new Vector3(-6f, 8.2f, -6f)), 1.2f, Vector3.one, new Color(0.55f, 0.85f, 1f));
            batch.Ball(city.BodyMat, W(new Vector3(-5.1f, 7.5f, -5.4f)), 0.55f, Vector3.one, new Color(0.75f, 0.92f, 1f));
        }

        private void Cafe(VenueStyle s)
        {
            Box(new Vector3(0, 3.6f, -10f), new Vector3(16, 7.2f, 12), new Color(0.98f, 0.93f, 0.82f), 0.12f);
            Col(new Vector3(0, 3.6f, -10f), new Vector3(16, 7.2f, 12));
            Flat(city.BodyMat, new Vector3(0, 7.4f, -10f), new Vector3(16.5f, 0.4f, 12.5f), s.Wall);
            for (float wx = -6f; wx <= 6f; wx += 3f)
                Flat(city.WindowMat, new Vector3(wx, 5.2f, -3.95f), new Vector3(2.0f, 1.6f, 0.1f), new Color(0.55f, 0.7f, 0.86f));
            // Toldo a rayas sobre el mostrador.
            for (int i = 0; i < 8; i++)
                Flat(city.BodyMat, new Vector3(-3.5f + i, 3.65f, 0.9f), new Vector3(1.0f, 0.1f, 1.4f), i % 2 == 0 ? s.Wall : s.Trim);
            // Terraza a la derecha.
            foreach (float tx in new[] { 5.6f, 8.2f })
            {
                batch.Cyl(city.BodyMat, W(new Vector3(tx, 0.38f, 0.3f)), 0.05f, 0.75f, new Color(0.2f, 0.2f, 0.22f), 6);
                batch.Cyl(city.BodyMat, W(new Vector3(tx, 0.77f, 0.3f)), 0.45f, 0.05f, Color.white, 12);
                foreach (int k in new[] { -1, 1 })
                    Box(new Vector3(tx + k * 0.7f, 0.25f, 0.3f), new Vector3(0.4f, 0.5f, 0.4f), s.Wall, 0.04f);
                Col(new Vector3(tx, 0.4f, 0.3f), new Vector3(1.9f, 0.8f, 0.9f));
            }
        }

        private void Gym(VenueStyle s)
        {
            Box(new Vector3(0, 4.5f, -10.5f), new Vector3(18, 9, 13), s.Wall, 0.12f);
            Col(new Vector3(0, 4.5f, -10.5f), new Vector3(18, 9, 13));
            Flat(city.BodyMat, new Vector3(0, 6.8f, -3.95f), new Vector3(18, 0.6f, 0.1f), s.Trim);
            Flat(city.WindowMat, new Vector3(0, 4.6f, -3.95f), new Vector3(15, 2.6f, 0.1f), new Color(0.5f, 0.62f, 0.78f));
            // Mancuerna gigante en el tejado.
            batch.Cyl(city.BodyMat, W(new Vector3(0, 10.4f, -9f)), 0.35f, 9f, new Color(0.75f, 0.77f, 0.8f), 10, -1, new Vector3(0, yaw, 90));
            foreach (int k in new[] { -1, 1 })
                batch.Cyl(city.BodyMat, W(new Vector3(k * 3.8f, 10.4f, -9f)), 1.5f, 1.0f, s.Trim, 16, -1, new Vector3(0, yaw, 90));
        }

        private void Hotel(VenueStyle s)
        {
            float h = 28;
            Box(new Vector3(0, h / 2, -11f), new Vector3(18, h, 14), new Color(0.96f, 0.9f, 0.8f), 0.15f);
            Col(new Vector3(0, h / 2, -11f), new Vector3(18, h, 14));
            Flat(city.BodyMat, new Vector3(0, h + 0.5f, -11f), new Vector3(18.6f, 1f, 14.6f), s.Trim);
            for (float wy = 6f; wy < h - 1; wy += 3f)
                for (float wx = -7f; wx <= 7f; wx += 2.8f)
                    Flat(city.WindowMat, new Vector3(wx, wy, -3.95f), new Vector3(1.4f, 1.6f, 0.1f), new Color(0.55f, 0.7f, 0.86f));
            // Marquesina granate con remate dorado y dos banderas.
            Flat(city.BodyMat, new Vector3(0, 3.7f, -1.0f), new Vector3(9f, 0.3f, 5.2f), s.Roof);
            Flat(city.BodyMat, new Vector3(0, 3.95f, 1.55f), new Vector3(9f, 0.25f, 0.2f), s.Trim);
            foreach (int k in new[] { -1, 1 })
            {
                batch.Cyl(city.BodyMat, W(new Vector3(k * 4.3f, 1.8f, 1.4f)), 0.12f, 3.6f, s.Trim, 8);
                Col(new Vector3(k * 4.3f, 1.8f, 1.4f), new Vector3(0.3f, 3.6f, 0.3f));
                batch.Cyl(city.BodyMat, W(new Vector3(k * 6.5f, 4f, -3.2f)), 0.06f, 8f, new Color(0.85f, 0.85f, 0.85f), 6);
                Flat(city.BodyMat, new Vector3(k * 6.5f + 0.7f, 7.2f, -3.2f), new Vector3(1.4f, 0.9f, 0.04f), k < 0 ? s.Roof : s.Trim);
                batch.Cyl(city.BodyMat, W(new Vector3(k * 5.2f, 0.4f, 1.2f)), 0.4f, 0.8f, new Color(0.85f, 0.45f, 0.3f), 10, 0.5f);
                batch.Ball(city.BodyMat, W(new Vector3(k * 5.2f, 1.2f, 1.2f)), 0.55f, Vector3.one, new Color(0.35f, 0.7f, 0.35f));
                Col(new Vector3(k * 5.2f, 0.6f, 1.2f), new Vector3(1f, 1.2f, 1f));
            }
        }

        private void OpenProps(string id, Transform open, VenueStyle s)
        {
            float top = 1.06f;
            var steel = kit.Mat("MachineSteel", new Color(0.78f, 0.82f, 0.86f), 0.5f, 0.7f);
            var menu = Part("Menu", open, kit.Box(new Vector3(2.4f, 0.9f, 0.06f), 0.03f), kit.Mat("MenuBoard", new Color(0.18f, 0.2f, 0.22f), 0.1f, 0.1f), new Vector3(0, 2.4f, -3.25f));
            for (int i = 0; i < 3; i++)
                Part("MenuLine", menu.transform, kit.Box(new Vector3(1.6f - i * 0.3f, 0.07f, 0.02f), 0.01f), kit.Mat("MenuChalk", new Color(0.95f, 0.95f, 0.9f), 0.05f, 0), new Vector3(-0.2f, 0.25f - i * 0.22f, 0.04f));
            switch (id)
            {
                case "tacos":
                    var colors = new[] { new Color(0.96f, 0.85f, 0.55f), new Color(0.62f, 0.3f, 0.2f), new Color(0.93f, 0.9f, 0.95f), new Color(0.35f, 0.7f, 0.3f), new Color(0.86f, 0.2f, 0.18f), new Color(1f, 0.8f, 0.25f) };
                    for (int i = 0; i < 6; i++)
                        Part("Bowl", open, kit.Cyl(0.11f, 0.08f, 12), kit.Mat("TacoBowl" + i, colors[i], 0.2f, 0.2f), new Vector3(-1.25f + i * 0.5f, top + 0.04f, -0.15f));
                    Part("Comal", open, kit.Cyl(0.3f, 0.03f, 16), kit.Mat("Comal", new Color(0.2f, 0.2f, 0.22f), 0.1f, 0.4f), new Vector3(0, 2.2f, -2.9f) - new Vector3(0, 1.1f, 0));
                    break;
                case "carwash":
                    Part("Register", open, kit.Box(new Vector3(0.45f, 0.3f, 0.35f), 0.03f), steel, new Vector3(-0.9f, top + 0.15f, -0.1f));
                    Part("Bucket", open, kit.Cyl(0.16f, 0.3f, 12, 0.19f), kit.Mat("Bucket", new Color(0.25f, 0.55f, 0.9f), 0.2f, 0.2f), new Vector3(0.8f, top + 0.15f, -0.1f));
                    Part("Sponge", open, kit.Box(new Vector3(0.22f, 0.1f, 0.14f), 0.03f), kit.Mat("Sponge", new Color(1f, 0.86f, 0.3f), 0.2f, 0.05f), new Vector3(0.8f, top + 0.35f, -0.1f));
                    break;
                case "cafe":
                    Part("Espresso", open, kit.Box(new Vector3(0.7f, 0.5f, 0.45f), 0.05f), steel, new Vector3(-0.8f, top + 0.25f, -0.15f));
                    for (int i = 0; i < 3; i++)
                        Part("Cup", open, kit.Cyl(0.05f, 0.08f, 10), kit.Mat("Cup", Color.white, 0.2f, 0.2f), new Vector3(0.4f + i * 0.2f, top + 0.04f, -0.05f));
                    break;
                case "gym":
                    Part("Shaker", open, kit.Cyl(0.07f, 0.25f, 10, 0.06f), kit.Mat("Shaker", new Color(0.92f, 0.22f, 0.2f), 0.2f, 0.2f), new Vector3(-0.8f, top + 0.12f, -0.1f));
                    foreach (float dx in new[] { 0.5f, 0.9f })
                    {
                        Part("Bar", open, kit.Cyl(0.025f, 0.35f, 8), steel, new Vector3(dx, top + 0.06f, -0.1f), new Vector3(0, 0, 90));
                        Part("Plate", open, kit.Cyl(0.07f, 0.06f, 10), kit.Mat("Plate", new Color(0.15f, 0.15f, 0.17f), 0.1f, 0.2f), new Vector3(dx - 0.15f, top + 0.06f, -0.1f), new Vector3(0, 0, 90));
                        Part("Plate", open, kit.Cyl(0.07f, 0.06f, 10), kit.Mat("Plate", new Color(0.15f, 0.15f, 0.17f), 0.1f, 0.2f), new Vector3(dx + 0.15f, top + 0.06f, -0.1f), new Vector3(0, 0, 90));
                    }
                    break;
                default:
                    Part("Bell", open, kit.Ball(0.08f, new Vector3(1, 0.7f, 1)), kit.Mat("Gold", new Color(0.9f, 0.72f, 0.25f), 0.4f, 0.6f), new Vector3(0.7f, top + 0.05f, -0.05f));
                    Part("Keys", open, kit.Box(new Vector3(1.2f, 0.8f, 0.05f), 0.02f), kit.Mat("KeyBoard", new Color(0.55f, 0.36f, 0.22f), 0.1f, 0.1f), new Vector3(1.8f, 2.0f, -3.25f));
                    break;
            }
        }

        // ------------------------------------------------------------------ locales "próximamente" y el puesto

        /// <summary>Persiana y placa "Próximamente" delante de un local que aún no se puede abrir.</summary>
        public void ComingSoon(Transform parent, VenueDef v, List<GameObject> signs)
        {
            var (pos, r) = Frame(city, v);
            var go = BuildKit.Empty("ComingSoon_" + v.BusinessId, parent, Vector3.zero);
            go.transform.SetPositionAndRotation(pos - r * new Vector3(0, 0, 1.6f), r);
            var shutter = kit.Mat("Shutter", new Color(0.66f, 0.68f, 0.72f), 0.1f, 0.2f);
            Part("Shutter", go.transform, kit.Box(new Vector3(4f, 3.0f, 0.1f), 0.02f), shutter, new Vector3(0, 1.5f, 0));
            Part("Sign", go.transform, kit.Box(new Vector3(2.2f, 0.8f, 0.06f), 0.02f), kit.Mat("SignSoon", new Color(0.55f, 0.85f, 0.95f), 0.2f, 0.1f), new Vector3(0, 2.0f, 0.1f));
            Part("Tape", go.transform, kit.Box(new Vector3(4.2f, 0.15f, 0.04f), 0.01f), kit.Mat("SignRed", new Color(0.9f, 0.3f, 0.25f)), new Vector3(0, 1.2f, 0.12f), new Vector3(0, 0, 12));
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1.5f, 0.1f);
            bc.size = new Vector3(4f, 3f, 0.4f);
            go.AddComponent<OutlineHighlight>();
            var info = go.AddComponent<InfoSign>();
            Wire.Set(info, ("key", "venue.soon"), ("argKey", "biz." + v.BusinessId), ("detailKey", "venue.soon.detail"));
            signs.Add(go);
        }

        /// <summary>El edificio detrás del puesto de limonada (con la puerta del personal). Devuelve la puerta.</summary>
        public Vector3 LemonadeBackdrop(Transform parent, VenueDef v)
        {
            var c = city.Center(v.X, v.Y);
            var (dx, dy) = CityModel.Step(v.Facing);
            var f = CityBuilder.WorldDir(dx, dy);
            rot = Quaternion.LookRotation(f);
            yaw = rot.eulerAngles.y;
            root = BuildKit.Empty("LemonadeBackdrop", parent, Vector3.zero).transform;
            root.SetPositionAndRotation(c + new Vector3(0, Curb, 0), rot);
            batch = new CityBatch();
            colliders = BuildKit.Empty("Colliders", root, Vector3.zero);
            // Casa de dos plantas amarillo limón con persianas turquesa.
            var wall = new Color(0.99f, 0.88f, 0.45f);
            var teal = new Color(0.16f, 0.6f, 0.68f);
            Box(new Vector3(0, 3.5f, -1f), new Vector3(18, 7, 16), wall, 0.15f);
            Col(new Vector3(0, 3.5f, -1f), new Vector3(18, 7, 16));
            Flat(city.BodyMat, new Vector3(0, 7.2f, -1f), new Vector3(18.5f, 0.4f, 16.5f), teal);
            for (float wx = -6.5f; wx <= 6.5f; wx += 2.6f)
            {
                if (Mathf.Abs(wx - 2.5f) < 1.2f) continue;
                Flat(city.WindowMat, new Vector3(wx, 4.6f, 7.03f), new Vector3(1.1f, 1.4f, 0.1f), new Color(0.55f, 0.7f, 0.86f));
                Flat(city.BodyMat, new Vector3(wx, 3.85f, 7.1f), new Vector3(1.3f, 0.1f, 0.25f), Color.white);
            }
            Flat(city.BodyMat, new Vector3(2.5f, 1.15f, 7.03f), new Vector3(1.3f, 2.3f, 0.12f), teal);
            Flat(city.BodyMat, new Vector3(2.5f, 2.6f, 7.5f), new Vector3(2.2f, 0.12f, 1.1f), teal);
            batch.Flush(kit, root, "venue_lemonade_backdrop", root.position);
            return W(new Vector3(2.5f, 0, 7.7f));
        }
    }
}
