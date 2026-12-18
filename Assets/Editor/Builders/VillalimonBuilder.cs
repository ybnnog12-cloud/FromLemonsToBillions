using System.IO;
using Lemons.Core.Data;
using Lemons.Game;
using Lemons.Game.City;
using Lemons.Game.Minigames;
using Lemons.Game.Vehicles;
using Lemons.Game.Audio;
using Lemons.Game.Customers;
using Lemons.Game.Npc;
using Lemons.Game.Player;
using Lemons.Game.Rendering;
using Lemons.Game.Stand;
using Lemons.Game.Staff;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Lemons.Editor.Builders
{
    /// <summary>
    /// Genera la escena de Villalimón para M2 (§16.1, §21): la calle del paseo marítimo, el puesto de limonada,
    /// Don Paco, el jugador, los clientes, el HUD y la luz. Todo sale de aquí: no se edita la escena a mano.
    /// </summary>
    public static class VillalimonBuilder
    {
        public const string ScenePath = "Assets/Scenes/Villalimon.unity";
        private const string PalettePath = BuildKit.Generated + "/Villalimon.palette.asset";
        private const string PostFxPath = BuildKit.Generated + "/PostFx.asset";
        private const string SkyPath = BuildKit.Generated + "/Materials/Sky.mat";
        private const string PanelPath = "Assets/UI/LemonsPanel.asset";
        private const string CustomerPrefabPath = BuildKit.Generated + "/Prefabs/Customer.prefab";
        private const string WorkerPrefabPath = BuildKit.Generated + "/Prefabs/Worker.prefab";
        private const string CityJsonPath = "Assets/Data/cities/city_01.json";
        /// <summary>Dónde cae el centro de la rejilla: la calle del puesto (tesela 13,25) queda en el origen, como en M2-M3.</summary>
        public static readonly Vector3 CityOffset = new Vector3(30, 0, 210);
        private const string NavMeshPath = "Assets/Scenes/Villalimon/NavMesh.asset";

        // Las alturas: la calzada está a 0 y las aceras a 0,15.
        private const float Curb = 0.15f;

        [MenuItem("Lemons/Build/Villalimón")]
        public static void Build()
        {
            var palette = LoadOrCreate<CityPalette>(PalettePath);
            var kit = new BuildKit(palette);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var data = DataLoader.Load(Load<TextAsset>("Assets/Data/economy.json").text, Load<TextAsset>("Assets/Data/businesses.json").text,
                Load<TextAsset>("Assets/Data/weather.json").text, Load<TextAsset>("Assets/Data/minigames.json").text,
                Load<TextAsset>("Assets/Data/employees.json").text, Load<TextAsset>(CityJsonPath).text, Load<TextAsset>("Assets/Data/vehicles.json").text,
                Load<TextAsset>("Assets/Data/shop.json").text);

            var world = new GameObject("World").transform;
            var cityBuilder = new CityBuilder(kit, data.City, CityOffset);
            foreach (var v in data.City.Venues)
                if (data.City.PlayableBusinesses.Contains(v.BusinessId)) cityBuilder.Reserved.Add((v.X, v.Y));
            if (data.City.Shop != null) cityBuilder.Reserved.Add((data.City.Shop.X, data.City.Shop.Y));
            cityBuilder.Build(world);
            Props(kit, world);
            var bench = Bench(kit, world);
            var sun = Lighting(palette);

            // Objetos con lógica.
            var game = new GameObject("Game");
            var boot = game.AddComponent<GameBootstrap>();
            Wire.Set(boot,
                ("economyJson", Load<TextAsset>("Assets/Data/economy.json")),
                ("businessesJson", Load<TextAsset>("Assets/Data/businesses.json")),
                ("weatherJson", Load<TextAsset>("Assets/Data/weather.json")),
                ("minigamesJson", Load<TextAsset>("Assets/Data/minigames.json")),
                ("employeesJson", Load<TextAsset>("Assets/Data/employees.json")),
                ("cityJson", Load<TextAsset>(CityJsonPath)),
                ("vehiclesJson", Load<TextAsset>("Assets/Data/vehicles.json")),
                ("shopJson", Load<TextAsset>("Assets/Data/shop.json")));
            var sfx = game.AddComponent<SfxPlayer>();
            var customers = BuildKit.Empty("LemonadeCustomers", world, Vector3.zero).AddComponent<CustomerManager>();
            var doc = game.AddComponent<UIDocument>();
            doc.panelSettings = Panel();
            var hud = game.AddComponent<HudPresenter>();
            var host = game.AddComponent<MinigameHost>();

            var (player, cam, hands) = Player(kit, boot);
            var interactor = player.gameObject.AddComponent<Interactor>();
            Wire.Set(interactor, ("boot", boot), ("controller", player));
            Wire.Set(host, ("boot", boot), ("player", player), ("hands", hands), ("sfx", sfx), ("hud", hud));

            // Locales de los negocios 2-6, el edificio del puesto y los "próximamente".
            var customerPrefab = CustomerPrefab(kit);
            var workerPrefab = WorkerPrefab(kit);
            var shirts = new[] { palette.accents[0], palette.accents[1], new Color(0.55f, 0.4f, 0.75f), new Color(0.3f, 0.6f, 0.35f), new Color(0.95f, 0.6f, 0.75f), new Color(0.25f, 0.35f, 0.6f) };
            var skins = new[] { new Color(1f, 0.85f, 0.72f), new Color(0.88f, 0.67f, 0.5f), new Color(0.65f, 0.45f, 0.32f), new Color(0.45f, 0.3f, 0.2f) };
            var hairs = new[] { new Color(0.15f, 0.12f, 0.1f), new Color(0.45f, 0.28f, 0.15f), new Color(0.9f, 0.78f, 0.45f), new Color(0.75f, 0.75f, 0.75f), new Color(0.7f, 0.25f, 0.12f) };
            var venuesRoot = BuildKit.Empty("Venues", world, Vector3.zero).transform;
            var venueBuilder = new VenueBuilder(kit, cityBuilder, boot, hud, sfx, host, player.transform, customerPrefab, workerPrefab, shirts, skins, hairs);
            var venues = new System.Collections.Generic.List<VenueView>();
            var signs = new System.Collections.Generic.List<GameObject>(cityBuilder.Signs);
            Vector3 staffDoor = Vector3.zero;
            foreach (var v in data.City.Venues)
            {
                if (v.BusinessId == boot.BusinessId) staffDoor = venueBuilder.LemonadeBackdrop(venuesRoot, v);
                else if (data.City.PlayableBusinesses.Contains(v.BusinessId)) venues.Add(venueBuilder.Playable(venuesRoot, v));
                else venueBuilder.ComingSoon(venuesRoot, v, signs);
            }
            Monuments(kit, world, cityBuilder, signs);
            foreach (var sign in signs)
            {
                if (sign.TryGetComponent<FenceSign>(out var fs)) Wire.Set(fs, ("hud", hud), ("boot", boot));
                if (sign.TryGetComponent<InfoSign>(out var info)) Wire.Set(info, ("hud", hud));
            }

            var cityView = game.AddComponent<CityView>();
            var gateList = new System.Collections.Generic.List<DistrictGate>();
            foreach (var g in cityBuilder.Gates) gateList.Add(new DistrictGate { districtId = g.DistrictId, otherDistrictId = g.OtherDistrictId ?? "", root = g.Root });
            Wire.Set(cityView, ("boot", boot), ("offset", CityOffset), ("gates", gateList.ToArray()), ("venues", venues.ToArray()));

            var stand = Stand(kit, world, boot, player, customers, hands, sfx, hud, out var machines);

            var counterLook = BuildKit.Empty("CounterLookAt", world, new Vector3(0, 1f, 8.5f)).transform;
            var queue = new[]
            {
                new Vector3(0, Curb, 7.45f), new Vector3(0.35f, Curb, 6.6f), new Vector3(1.0f, Curb, 5.8f),
                new Vector3(1.9f, Curb, 5.2f), new Vector3(2.8f, Curb, 4.9f), new Vector3(3.7f, Curb, 4.7f),
            };
            var slots = new Transform[queue.Length];
            for (int i = 0; i < queue.Length; i++) slots[i] = BuildKit.Empty("QueueSlot" + i, world, queue[i]).transform;
            var spawns = new[]
            {
                BuildKit.Empty("SpawnWest", world, new Vector3(-40, Curb, 6.5f)).transform,
                BuildKit.Empty("SpawnEast", world, new Vector3(40, Curb, 6.5f)).transform,
            };
            Wire.Set(customers, ("boot", boot), ("businessId", boot.BusinessId), ("player", player.transform), ("prefab", customerPrefab), ("spawnPoints", spawns),
                ("queueSlots", slots), ("counterLookAt", counterLook), ("shirts", shirts), ("skins", skins), ("hairs", hairs), ("hud", hud));

            // Bazar El Chollo y los artículos que se compran en él (§11.3).
            var shopBuilder = new ShopBuilder(kit, boot, hud, sfx, data.Shop);
            shopBuilder.BuildConfetti(game.transform);
            if (data.City.Shop != null) shopBuilder.Bazaar(venuesRoot, cityBuilder, data.City.Shop);
            var frames = new System.Collections.Generic.Dictionary<string, (Vector3, Quaternion)>
            {
                [boot.BusinessId] = (stand.transform.position, stand.transform.rotation),
            };
            foreach (var v in data.City.Venues)
                if (v.BusinessId != boot.BusinessId && data.City.PlayableBusinesses.Contains(v.BusinessId)) frames[v.BusinessId] = VenueBuilder.Frame(cityBuilder, v);
            var leftHand = hands.transform.Find("LeftHand");
            var rightHand = hands.transform.Find("RightHand");
            var mittens = new System.Collections.Generic.List<Renderer>();
            foreach (var h in new[] { leftHand, rightHand })
                foreach (var r in h.GetComponentsInChildren<Renderer>())
                    if (r.name == "Mitt" || r.name == "Thumb") mittens.Add(r);
            shopBuilder.Placements(world, frames, leftHand, rightHand, mittens.ToArray());
            StandDecor(kit, stand.transform, boot, shopBuilder.Confetti);

            Paco(kit, boot, sfx, hud, bench, player.transform);
            var staff = Staff(kit, world, game, boot, hud, sfx, staffDoor, machines, workerPrefab);

            // Vehículos, mapa, tráfico, peatones, día y noche.
            var garage = Vehicles(kit, game, boot, player, sfx);
            var map = game.AddComponent<MapPresenter>();
            Wire.Set(map, ("boot", boot), ("hud", hud), ("document", doc), ("city", cityView), ("garage", garage), ("player", player), ("sfx", sfx));
            var templates = BuildKit.Empty("Templates", null, new Vector3(0, -50, 0));
            var traffic = BuildKit.Empty("Traffic", null, Vector3.zero).AddComponent<TrafficSystem>();
            Wire.Set(traffic, ("city", cityView), ("player", player.transform), ("garage", garage), ("carTemplates", TrafficCars(kit, templates.transform)));
            var walkers = BuildKit.Empty("Pedestrians", null, Vector3.zero).AddComponent<PedestrianSystem>();
            Wire.Set(walkers, ("city", cityView), ("player", player.transform), ("garage", garage), ("hud", hud), ("template", PedestrianTemplate(kit, templates.transform)));
            var cycle = game.AddComponent<DayNightCycle>();
            Wire.Set(cycle, ("boot", boot), ("sun", sun), ("rain", Rain(game.transform)), ("follow", player.transform));

            Wire.Set(game.AddComponent<DevShots>(), ("boot", boot), ("hud", hud), ("staff", staff), ("player", player),
                ("city", cityView), ("garage", garage), ("host", host), ("map", map), ("cycle", cycle));

            Wire.Set(hud, ("boot", boot), ("document", doc), ("styleSheet", Load<StyleSheet>("Assets/UI/Lemons.uss")),
                ("player", player), ("interactor", interactor), ("stand", stand), ("sfx", sfx),
                ("host", host), ("city", cityView), ("garage", garage), ("map", map), ("confetti", shopBuilder.Confetti), ("hands", hands));

            var volume = new GameObject("PostFx").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostFxProfile();
            var post = game.AddComponent<PostFxSettings>();
            Wire.Set(post, ("boot", boot), ("volume", volume));
            Wire.Set(game.AddComponent<DisplaySettings>(), ("boot", boot), ("document", doc), ("sfx", sfx));
            var session = game.AddComponent<Lemons.Game.Session.SessionManager>();
            Wire.Set(session, ("boot", boot), ("hud", hud), ("player", player), ("sfx", sfx));
            Wire.Set(hud, ("session", session));

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            BakeNavMesh(world);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lemons] Escena generada: " + ScenePath);
        }

        /// <summary>El puesto crece con los hitos de nivel: luces (10), limón gigante (25), alfombra roja (50), mostrador de oro (100).</summary>
        private static void StandDecor(BuildKit kit, Transform stand, GameBootstrap boot, Lemons.Game.Shop.Confetti confetti)
        {
            GameObject Tier(string name, int level)
            {
                var host = BuildKit.Empty("Decor_" + name, stand, Vector3.zero);
                var visual = BuildKit.Empty("Visual", host.transform, Vector3.zero);
                Wire.Set(host.AddComponent<LevelDecor>(), ("boot", boot), ("minLevel", level), ("visual", visual), ("confetti", confetti));
                return visual;
            }
            var p = kit.Palette;
            var bulbs = new[] { kit.Mat("BulbRed", new Color(0.95f, 0.3f, 0.3f), 0.5f, 0.4f), kit.Mat("BulbYellow", new Color(1f, 0.88f, 0.3f), 0.5f, 0.4f),
                kit.Mat("BulbGreen", new Color(0.4f, 0.85f, 0.4f), 0.5f, 0.4f), kit.Mat("BulbBlue", new Color(0.35f, 0.65f, 0.98f), 0.5f, 0.4f) };
            var dark = kit.Mat("Eyes", new Color(0.1f, 0.1f, 0.12f), 0, 0.5f);
            var gold = kit.Mat("Shop_Gold", new Color(0.95f, 0.75f, 0.25f), 0.4f, 0.7f);

            var lights = Tier("Lights", 10).transform;
            lights.localPosition = new Vector3(0, 2.02f, 0.78f);
            kit.Part("Wire", lights, kit.Box(new Vector3(2.3f, 0.012f, 0.012f), 0.004f), dark, Vector3.zero);
            for (int i = 0; i < 10; i++)
            {
                float x = -1.08f + i * 0.24f;
                kit.Part("Bulb", lights, kit.Ball(0.045f, new Vector3(1, 1.3f, 1)), bulbs[i % bulbs.Length], new Vector3(x, -0.04f - Mathf.Sin((i % 5) / 4f * Mathf.PI) * 0.05f, 0));
            }

            var lemon = Tier("GiantLemon", 25).transform;
            lemon.localPosition = new Vector3(0, 3.2f, 0.4f);
            kit.Part("Stick", lemon, kit.Cyl(0.03f, 0.4f, 8), dark, new Vector3(0, -0.2f, 0));
            var spin = BuildKit.Empty("Spin", lemon, new Vector3(0, 0.25f, 0));
            kit.Part("Lemon", spin.transform, kit.Ball(0.32f, new Vector3(1.35f, 1, 1)), kit.Mat("Lemon", new Color(1f, 0.88f, 0.15f), 0.35f, 0.3f), Vector3.zero);
            kit.Part("Leaf", spin.transform, kit.Ball(0.12f, new Vector3(1.6f, 0.4f, 0.6f)), kit.Mat("LemonLeaf", new Color(0.35f, 0.7f, 0.3f), 0.2f, 0.1f), new Vector3(0.25f, 0.28f, 0), new Vector3(0, 0, 30));
            spin.AddComponent<Spinner>();

            var carpet = Tier("RedCarpet", 50).transform;
            kit.Part("Carpet", carpet, kit.Box(new Vector3(1.3f, 0.02f, 2.6f), 0.005f), kit.Mat("Carpet", new Color(0.8f, 0.12f, 0.15f), 0.1f, 0.05f), new Vector3(0, 0.012f, 1.9f));
            foreach (int k in new[] { -1, 1 })
                foreach (float z in new[] { 1.0f, 2.3f })
                {
                    kit.Part("Post", carpet, kit.Cyl(0.035f, 0.85f, 10), gold, new Vector3(k * 0.75f, 0.43f, z));
                    kit.Part("PostTop", carpet, kit.Ball(0.06f), gold, new Vector3(k * 0.75f, 0.88f, z));
                }
            foreach (int k in new[] { -1, 1 })
                kit.Part("Rope", carpet, kit.Box(new Vector3(0.03f, 0.03f, 1.3f), 0.01f), kit.Mat("Rope", new Color(0.6f, 0.08f, 0.12f), 0.2f, 0.1f), new Vector3(k * 0.75f, 0.72f, 1.65f));

            var counterGold = Tier("GoldCounter", 100).transform;
            kit.Part("GoldTop", counterGold, kit.Box(new Vector3(2.38f, 0.03f, 0.83f), 0.01f), gold, new Vector3(0, 1.075f, 0));
            kit.Part("GoldStripe", counterGold, kit.Box(new Vector3(2.23f, 0.05f, 0.73f), 0.01f), gold, new Vector3(0, 0.78f, 0));
        }

        // ---------------------------------------------------------------- detalles del puesto
        private static void Props(BuildKit kit, Transform world)
        {
            var p = kit.Palette;
            var root = BuildKit.Empty("Props", world, Vector3.zero).transform;
            // Bordillo amarillo limón delante del puesto: pista visual hacia el objetivo.
            kit.Part("CurbAccent", root, kit.Box(new Vector3(10, 0.16f, 0.25f), 0.03f), kit.Mat("CurbYellow", p.accents[2]), new Vector3(0, Curb / 2 + 0.005f, 4.1f));
            // Macetas con flores junto al puesto.
            var pot = kit.Mat("Pot", new Color(0.85f, 0.45f, 0.3f));
            var flower = kit.Mat("Flower", new Color(0.98f, 0.5f, 0.6f), 0.3f, 0.1f);
            foreach (float fx in new[] { -2.2f, 2.2f })
            {
                kit.Part("Pot", root, kit.Cyl(0.3f, 0.5f, 12, 0.38f), pot, new Vector3(fx, Curb + 0.25f, 9.6f), collider: true);
                kit.Part("Flowers", root, kit.Ball(0.35f, new Vector3(1, 0.7f, 1)), flower, new Vector3(fx, Curb + 0.65f, 9.6f));
            }
        }

        private static Transform Bench(BuildKit kit, Transform world)
        {
            var wood = kit.Mat("BenchWood", new Color(0.75f, 0.5f, 0.3f), 0.1f, 0.05f);
            var iron = kit.Mat("BenchIron", new Color(0.2f, 0.3f, 0.35f), 0.2f, 0.3f);
            var b = BuildKit.Empty("Bench", world, new Vector3(-5.5f, Curb, 9.8f), new Vector3(0, 180, 0)).transform;
            kit.Part("Seat", b, kit.Box(new Vector3(1.8f, 0.08f, 0.5f), 0.02f), wood, new Vector3(0, 0.45f, 0), collider: true);
            kit.Part("Back", b, kit.Box(new Vector3(1.8f, 0.45f, 0.06f), 0.02f), wood, new Vector3(0, 0.75f, -0.25f), new Vector3(-10, 0, 0));
            foreach (float lx in new[] { -0.8f, 0.8f })
                kit.Part("Leg", b, kit.Box(new Vector3(0.06f, 0.45f, 0.45f), 0.01f), iron, new Vector3(lx, 0.22f, 0));
            // Punto donde Don Paco se queda de pie junto al banco.
            return BuildKit.Empty("BenchSpot", world, new Vector3(-5.5f, Curb, 8.9f)).transform;
        }

        // ---------------------------------------------------------------- puesto

        private static LemonadeStand Stand(BuildKit kit, Transform world, GameBootstrap boot, FirstPersonController player,
            CustomerManager customers, FirstPersonHands hands, SfxPlayer sfx, HudPresenter hud, out GameObject[] machines)
        {
            var p = kit.Palette;
            // El puesto mira a la calle (-z); su +z local apunta hacia los clientes.
            var root = BuildKit.Empty("LemonadeStand", world, new Vector3(0, Curb, 8.5f), new Vector3(0, 180, 0)).transform;
            var stand = root.gameObject.AddComponent<LemonadeStand>();
            var wood = kit.Mat("StandWood", new Color(0.96f, 0.88f, 0.7f), 0.15f, 0.05f);
            var yellow = kit.Mat("StandYellow", p.accents[2], 0.2f, 0.1f);
            var white = kit.Mat("StandWhite", new Color(0.99f, 0.98f, 0.94f), 0.1f, 0.05f);
            var teal = kit.Mat("StandTeal", p.accents[0]);

            var counter = kit.Part("Counter", root, kit.Box(new Vector3(2.2f, 1.0f, 0.7f), 0.05f), wood, new Vector3(0, 0.5f, 0), collider: true);
            kit.Part("CounterTop", counter.transform, kit.Box(new Vector3(2.35f, 0.06f, 0.8f), 0.02f), teal, new Vector3(0, 0.53f, 0));
            kit.Part("CounterStripe", counter.transform, kit.Box(new Vector3(2.21f, 0.22f, 0.71f), 0.02f), yellow, new Vector3(0, 0.05f, 0));
            Station(counter, 2, boot, stand, sfx, hud);

            // Toldo a rayas sobre cuatro postes.
            var postMesh = kit.Cyl(0.04f, 2.2f, 8);
            foreach (var (px, pz) in new[] { (-1.05f, 0.3f), (1.05f, 0.3f), (-1.05f, -0.3f), (1.05f, -0.3f) })
                kit.Part("Post", root, postMesh, white, new Vector3(px, 1.1f, pz));
            var stripe = kit.Box(new Vector3(0.3f, 0.05f, 1.3f), 0.01f);
            for (int i = 0; i < 8; i++)
                kit.Part("Canopy", root, stripe, i % 2 == 0 ? yellow : white, new Vector3(-1.05f + i * 0.3f, 2.25f, 0.15f), new Vector3(-12, 0, 0));
            var sign = kit.Part("Sign", root, kit.Box(new Vector3(1.6f, 0.4f, 0.06f), 0.03f), yellow, new Vector3(0, 2.6f, 0.4f));
            var lemonMat = kit.Mat("Lemon", new Color(1f, 0.88f, 0.15f), 0.35f, 0.3f);
            var leafMat = kit.Mat("LemonLeaf", new Color(0.35f, 0.7f, 0.3f), 0.2f, 0.1f);
            kit.Part("SignLemon", sign.transform, kit.Ball(0.22f, new Vector3(1.3f, 1, 1)), lemonMat, new Vector3(0, 0.05f, 0.06f));
            kit.Part("SignLeaf", sign.transform, kit.Ball(0.1f, new Vector3(1.6f, 0.4f, 0.6f)), leafMat, new Vector3(0.2f, 0.2f, 0.06f), new Vector3(0, 0, 30));

            // Exprimidor y limón (estación 0).
            float top = 1.06f;
            var squeezer = BuildKit.Empty("Squeezer", root, new Vector3(-0.5f, top, -0.12f)).transform;
            kit.Part("Base", squeezer, kit.Cyl(0.13f, 0.05f, 16), white, new Vector3(0, 0.025f, 0));
            kit.Part("Cone", squeezer, kit.Cyl(0.06f, 0.08f, 12, 0.01f), white, new Vector3(0, 0.09f, 0));
            var lemon = kit.Part("Lemon", squeezer, kit.Ball(0.08f, new Vector3(1.3f, 1, 1)), lemonMat, new Vector3(0, 0.19f, 0));
            AddBox(squeezer.gameObject, new Vector3(0, 0.15f, 0), new Vector3(0.35f, 0.35f, 0.35f));
            Station(squeezer.gameObject, 0, boot, stand, sfx, hud);
            var splash = Splash(squeezer, new Vector3(0, 0.2f, 0));

            // Bote de azúcar y cuchara (estación 1).
            var sugar = BuildKit.Empty("SugarJar", root, new Vector3(0.5f, top, -0.12f)).transform;
            kit.Part("Jar", sugar, kit.Cyl(0.09f, 0.18f, 14), kit.Mat("Jar", new Color(0.8f, 0.92f, 0.95f), 0.5f, 0.6f), new Vector3(0, 0.09f, 0));
            kit.Part("Sugar", sugar, kit.Cyl(0.085f, 0.02f, 14), white, new Vector3(0, 0.19f, 0));
            kit.Part("Lid", sugar, kit.Cyl(0.06f, 0.03f, 14), teal, new Vector3(0.14f, 0.015f, 0.1f));
            var spoonPivot = BuildKit.Empty("SpoonPivot", root, new Vector3(0, top, -0.12f)).transform;
            var spoonMat = kit.Mat("Spoon", new Color(0.85f, 0.87f, 0.9f), 0.5f, 0.8f);
            kit.Part("Handle", spoonPivot, kit.Cyl(0.008f, 0.26f, 6), spoonMat, new Vector3(0.025f, 0.24f, 0), new Vector3(0, 0, -12));
            AddBox(sugar.gameObject, new Vector3(0, 0.15f, 0), new Vector3(0.35f, 0.35f, 0.35f));
            Station(sugar.gameObject, 1, boot, stand, sfx, hud);

            // Vaso en el centro: el zumo es un pivote apoyado en el fondo que crece en altura.
            var glassMat = kit.Mat("Glass", new Color(0.82f, 0.94f, 0.98f), 0.6f, 0.9f);
            var glass = BuildKit.Empty("Glass", root, new Vector3(0, top, -0.12f)).transform;
            kit.Part("GlassBase", glass, kit.Cyl(0.07f, 0.015f, 16), glassMat, new Vector3(0, 0.0075f, 0));
            var juice = BuildKit.Empty("JuicePivot", glass, new Vector3(0, 0.015f, 0)).transform;
            var juiceMesh = kit.Part("Juice", juice, kit.Cyl(0.065f, 0.17f, 16), kit.Mat("Juice", new Color(1f, 0.86f, 0.2f), 0.3f, 0.4f), new Vector3(0, 0.085f, 0));

            // Máquinas (§8): aparecen en el lado de los clientes cuando se compran en el panel.
            var steel = kit.Mat("MachineSteel", new Color(0.78f, 0.82f, 0.86f), 0.5f, 0.7f);
            var light = kit.Mat("MachineLight", new Color(0.4f, 1f, 0.5f), 0.6f, 0.2f);
            machines = new GameObject[3];
            var machinePos = new[] { new Vector3(-0.78f, top, 0.22f), new Vector3(0.78f, top, 0.22f), new Vector3(0, top, 0.25f) };
            for (int i = 0; i < 3; i++)
            {
                var m = BuildKit.Empty("Machine" + i, root, machinePos[i]);
                kit.Part("Body", m.transform, kit.Box(new Vector3(0.28f, 0.3f, 0.22f), 0.04f), steel, new Vector3(0, 0.15f, 0));
                kit.Part("Top", m.transform, kit.Box(new Vector3(0.3f, 0.05f, 0.24f), 0.02f), i == 1 ? teal : yellow, new Vector3(0, 0.32f, 0));
                kit.Part("Light", m.transform, kit.Ball(0.03f), light, new Vector3(0.08f, 0.24f, 0.115f));
                kit.Part("Spout", m.transform, kit.Cyl(0.02f, 0.08f, 8), steel, new Vector3(-0.05f, 0.08f, 0.12f), new Vector3(90, 0, 0));
                m.SetActive(false);
                machines[i] = m;
            }

            var workPose = BuildKit.Empty("WorkPose", root, new Vector3(0, 1.72f, -0.72f), new Vector3(42, 0, 0)).transform;
            // Rotación local con el puesto girado 180°: mira hacia los clientes e inclinado hacia el mostrador.
            workPose.localRotation = Quaternion.Euler(42, 0, 0);

            Wire.Set(stand, ("boot", boot), ("player", player), ("customers", customers), ("hands", hands), ("sfx", sfx),
                ("workPose", workPose), ("juice", juice), ("juiceRenderer", juiceMesh.GetComponent<MeshRenderer>()),
                ("lemon", lemon.transform), ("spoon", spoonPivot), ("splash", splash));
            return stand;
        }

        private static void Station(GameObject go, int index, GameBootstrap boot, LemonadeStand stand, SfxPlayer sfx, HudPresenter hud)
        {
            var part = go.AddComponent<StandPart>();
            Wire.Set(part, ("boot", boot), ("stand", stand), ("sfx", sfx), ("hud", hud), ("stationIndex", index));
        }

        private static void AddBox(GameObject go, Vector3 center, Vector3 size)
        {
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            bc.isTrigger = true;
        }

        private static ParticleSystem Splash(Transform parent, Vector3 pos)
        {
            var go = BuildKit.Empty("Splash", parent, pos);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 0.5f;
            main.startSpeed = 1.2f;
            main.startSize = 0.025f;
            main.gravityModifier = 2f;
            main.startColor = new Color(1f, 0.92f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 40;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.05f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            string path = BuildKit.Generated + "/Materials/Splash.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // ---------------------------------------------------------------- personajes

        private static (FirstPersonController, Camera, FirstPersonHands) Player(BuildKit kit, GameBootstrap boot)
        {
            // Empieza en la acera, a la izquierda, mirando hacia Don Paco y el puesto.
            var root = new GameObject("Player");
            root.transform.SetPositionAndRotation(new Vector3(-7, Curb + 0.05f, 6.2f), Quaternion.Euler(0, 75, 0));
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f;
            var head = BuildKit.Empty("Head", root.transform, new Vector3(0, 1.65f, 0)).transform;
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(head, false);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 320f;
            cam.fieldOfView = 75;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var handsRoot = BuildKit.Empty("Hands", camGo.transform, Vector3.zero);
            var mitten = kit.Mat("Mitten", new Color(1f, 0.85f, 0.15f), 0.3f, 0.2f);
            var cuff = kit.Mat("Cuff", new Color(0.99f, 0.98f, 0.94f), 0.1f, 0.05f);
            Transform Hand(string name, float x)
            {
                var h = BuildKit.Empty(name, handsRoot.transform, new Vector3(x, -0.32f, 0.5f)).transform;
                var palm = kit.Part("Mitt", h, kit.Ball(0.06f, new Vector3(1, 0.8f, 1.3f)), mitten, Vector3.zero);
                var thumb = kit.Part("Thumb", h, kit.Ball(0.025f, new Vector3(1, 1, 1.4f)), mitten, new Vector3(-Mathf.Sign(x) * 0.055f, 0.01f, 0.01f));
                var c = kit.Part("Cuff", h, kit.Cyl(0.05f, 0.06f, 12), cuff, new Vector3(0, -0.01f, -0.08f), new Vector3(90, 0, 0));
                foreach (var go in new[] { palm, thumb, c }) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                return h;
            }
            var left = Hand("LeftHand", -0.26f);
            var right = Hand("RightHand", 0.26f);

            var controller = root.AddComponent<FirstPersonController>();
            Wire.Set(controller, ("boot", boot), ("cam", cam), ("head", head));
            var hands = handsRoot.AddComponent<FirstPersonHands>();
            Wire.Set(hands, ("left", left), ("right", right), ("controller", controller));
            return (controller, cam, hands);
        }

        private static void Paco(BuildKit kit, GameBootstrap boot, SfxPlayer sfx, HudPresenter hud, Transform bench, Transform player)
        {
            var root = new GameObject("DonPaco");
            root.transform.SetPositionAndRotation(new Vector3(-2.2f, Curb, 7.0f), Quaternion.Euler(0, 250, 0));
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = 1.2f;
            agent.angularSpeed = 360;
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.95f, 0);
            col.height = 1.9f;
            col.radius = 0.45f;

            var skin = kit.Mat("PacoSkin", new Color(0.93f, 0.72f, 0.58f), 0.2f, 0.1f);
            var shirt = kit.Mat("PacoShirt", new Color(0.98f, 0.96f, 0.9f), 0.15f, 0.05f);
            var trousers = kit.Mat("PacoTrousers", new Color(0.55f, 0.5f, 0.42f), 0.1f, 0);
            var white = kit.Mat("PacoHair", new Color(0.95f, 0.95f, 0.95f), 0.2f, 0.1f);
            var cap = kit.Mat("PacoCap", new Color(0.35f, 0.32f, 0.28f), 0.1f, 0.05f);
            var dark = kit.Mat("Eyes", new Color(0.1f, 0.1f, 0.12f), 0, 0.5f);
            var v = BuildKit.Empty("Visual", root.transform, Vector3.zero).transform;
            var pacoHips = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                pacoHips[i] = BuildKit.Empty(i == 0 ? "HipL" : "HipR", v, new Vector3(i == 0 ? -0.13f : 0.13f, 0.75f, 0)).transform;
                kit.Part("Leg", pacoHips[i], kit.Cyl(0.09f, 0.75f, 10), trousers, new Vector3(0, -0.37f, 0));
            }
            kit.Part("Belly", v, kit.Ball(0.38f, new Vector3(1, 1.15f, 0.95f)), shirt, new Vector3(0, 1.05f, 0.03f));
            foreach (float sx in new[] { -0.17f, 0.17f })
                kit.Part("Strap", v, kit.Box(new Vector3(0.06f, 0.75f, 0.84f), 0.02f), cap, new Vector3(sx, 1.12f, 0.03f));
            var pacoShoulders = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float ax = i == 0 ? -0.37f : 0.37f;
                pacoShoulders[i] = BuildKit.Empty(i == 0 ? "ShoulderL" : "ShoulderR", v, new Vector3(ax, 1.32f, 0), new Vector3(0, 0, ax > 0 ? 12 : -12)).transform;
                kit.Part("Arm", pacoShoulders[i], kit.Cyl(0.07f, 0.55f, 8), skin, new Vector3(0, -0.27f, 0));
            }
            Wire.Set(root.AddComponent<LimbAnimator>(), ("hipL", pacoHips[0]), ("hipR", pacoHips[1]), ("shoulderL", pacoShoulders[0]), ("shoulderR", pacoShoulders[1]), ("armSpread", 12f));
            var head = BuildKit.Empty("Head", v, new Vector3(0, 1.62f, 0)).transform;
            kit.Part("Face", head, kit.Ball(0.27f, new Vector3(1, 1.05f, 1)), skin, Vector3.zero);
            kit.Part("Nose", head, kit.Ball(0.07f), skin, new Vector3(0, -0.02f, 0.27f));
            kit.Part("Moustache", head, kit.Ball(0.13f, new Vector3(1.6f, 0.45f, 0.6f)), white, new Vector3(0, -0.1f, 0.23f));
            foreach (float ex in new[] { -0.09f, 0.09f })
            {
                kit.Part("Eye", head, kit.Ball(0.03f), dark, new Vector3(ex, 0.06f, 0.24f));
                kit.Part("Brow", head, kit.Box(new Vector3(0.1f, 0.025f, 0.03f), 0.01f), white, new Vector3(ex, 0.13f, 0.25f));
            }
            kit.Part("Cap", head, kit.Cyl(0.26f, 0.1f, 16, 0.23f), cap, new Vector3(0, 0.2f, 0), new Vector3(-6, 0, 0));
            kit.Part("Peak", head, kit.Box(new Vector3(0.36f, 0.03f, 0.18f), 0.01f), cap, new Vector3(0, 0.16f, 0.26f));
            var cane = kit.Mat("Cane", new Color(0.5f, 0.32f, 0.2f), 0.1f, 0.1f);
            kit.Part("Cane", v, kit.Cyl(0.025f, 0.95f, 6), cane, new Vector3(0.5f, 0.48f, 0.1f), new Vector3(0, 0, 6));

            var paco = root.AddComponent<DonPaco>();
            Wire.Set(paco, ("boot", boot), ("sfx", sfx), ("hud", hud), ("bench", bench), ("head", head), ("player", player));
        }

        private static Customer CustomerPrefab(BuildKit kit)
        {
            var root = Figure(kit, "Customer", false, 1f);
            root.SetActive(false);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CustomerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Customer>();
        }

        /// <summary>Cuerpo cabezón compartido por clientes y empleados; los empleados llevan delantal y gorra.</summary>
        private static GameObject Figure(BuildKit kit, string name, bool staff, float scale)
        {
            var root = new GameObject(name);
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 1.8f * scale;
            agent.stoppingDistance = 0.1f;
            agent.angularSpeed = 540;
            agent.acceleration = 10;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            var white = kit.Mat("CustomerBase", Color.white, 0.2f, 0.1f);
            var trousers = kit.Mat("CustomerTrousers", new Color(0.25f, 0.27f, 0.35f), 0.1f, 0);
            var dark = kit.Mat("Eyes", new Color(0.1f, 0.1f, 0.12f), 0, 0.5f);
            var visual = BuildKit.Empty("Visual", root.transform, Vector3.zero).transform;
            var shape = BuildKit.Empty("Shape", visual, Vector3.zero).transform;
            shape.localScale = Vector3.one * scale;
            // Piernas y brazos cuelgan de caderas y hombros para poder balancearse (LimbAnimator).
            var hips = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                hips[i] = BuildKit.Empty(i == 0 ? "HipL" : "HipR", shape, new Vector3(i == 0 ? -0.1f : 0.1f, 0.7f, 0)).transform;
                kit.Part("Leg", hips[i], kit.Cyl(0.08f, 0.7f, 8), trousers, new Vector3(0, -0.35f, 0));
            }
            var body = kit.Part("Body", shape, kit.Cyl(0.24f, 0.65f, 12, 0.2f), white, new Vector3(0, 1.0f, 0));
            var shoulderL = BuildKit.Empty("ShoulderL", shape, new Vector3(-0.27f, 1.24f, 0), new Vector3(0, 0, -10)).transform;
            var shoulderR = BuildKit.Empty("ShoulderR", shape, new Vector3(0.27f, 1.24f, 0), new Vector3(0, 0, 10)).transform;
            var armL = kit.Part("ArmL", shoulderL, kit.Cyl(0.06f, 0.5f, 8), white, new Vector3(0, -0.24f, 0));
            var armR = kit.Part("ArmR", shoulderR, kit.Cyl(0.06f, 0.5f, 8), white, new Vector3(0, -0.24f, 0));
            Wire.Set(root.AddComponent<LimbAnimator>(), ("hipL", hips[0]), ("hipR", hips[1]), ("shoulderL", shoulderL), ("shoulderR", shoulderR));
            // Cabezones (§16.3): la cabeza mide casi un tercio del cuerpo.
            var head = kit.Part("Head", shape, kit.Ball(0.3f), white, new Vector3(0, 1.62f, 0));
            var hair = kit.Part("Hair", shape, kit.Ball(0.31f, new Vector3(1, 0.6f, 1)), white, new Vector3(0, 1.78f, -0.03f));
            foreach (float ex in new[] { -0.1f, 0.1f })
                kit.Part("Eye", head.transform, kit.Ball(0.035f), dark, new Vector3(ex, 0.03f, 0.27f));
            if (staff)
            {
                // Delantal blanco con limón y gorra amarilla: se distinguen de los clientes de un vistazo.
                var apron = kit.Mat("Apron", new Color(0.99f, 0.98f, 0.94f), 0.1f, 0.05f);
                var lemonMat = kit.Mat("Lemon", new Color(1f, 0.88f, 0.15f), 0.35f, 0.3f);
                var capMat = kit.Mat("StaffCap", new Color(1f, 0.82f, 0.1f), 0.2f, 0.1f);
                var a = kit.Part("Apron", shape, kit.Box(new Vector3(0.36f, 0.55f, 0.04f), 0.02f), apron, new Vector3(0, 0.92f, 0.235f));
                kit.Part("ApronLemon", a.transform, kit.Ball(0.06f, new Vector3(1.3f, 1, 0.5f)), lemonMat, new Vector3(0, 0.08f, 0.03f));
                kit.Part("Cap", shape, kit.Cyl(0.325f, 0.13f, 16, 0.27f), capMat, new Vector3(0, 1.92f, -0.02f));
                kit.Part("Peak", shape, kit.Box(new Vector3(0.36f, 0.03f, 0.22f), 0.01f), capMat, new Vector3(0, 1.87f, 0.33f));
                // Disparador para poder mirarle y hablarle (portavoz, primo); no estorba al andar.
                var col = root.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                col.center = new Vector3(0, 1.0f * scale, 0);
                col.height = 2.0f * scale;
                col.radius = 0.4f;
            }
            var cup = BuildKit.Empty("Cup", shape, new Vector3(0.36f, 0.85f, 0.15f)).transform;
            kit.Part("CupBody", cup, kit.Cyl(0.06f, 0.16f, 10, 0.07f), kit.Mat("Lemon", new Color(1f, 0.88f, 0.15f), 0.35f, 0.3f), Vector3.zero);
            kit.Part("Straw", cup, kit.Cyl(0.01f, 0.15f, 6), kit.Mat("Straw", new Color(0.95f, 0.45f, 0.3f)), new Vector3(0.02f, 0.12f, 0), new Vector3(0, 0, 12));
            cup.gameObject.SetActive(false);
            var customer = root.AddComponent<Customer>();
            Wire.Set(customer, ("visual", visual),
                ("shirtRenderers", new Renderer[] { body.GetComponent<MeshRenderer>(), armL.GetComponent<MeshRenderer>(), armR.GetComponent<MeshRenderer>() }),
                ("skinRenderers", new Renderer[] { head.GetComponent<MeshRenderer>() }),
                ("hairRenderers", new Renderer[] { hair.GetComponent<MeshRenderer>() }),
                ("cup", cup), ("headHeight", 2.1f * scale));
            return root;
        }

        // ---------------------------------------------------------------- plantilla (M3)

        private static StaffFigure WorkerPrefab(BuildKit kit)
        {
            var workerRoot = Figure(kit, "Worker", true, 1f);
            workerRoot.AddComponent<StaffFigure>();
            workerRoot.SetActive(false);
            var workerPrefab = PrefabUtility.SaveAsPrefabAsset(workerRoot, WorkerPrefabPath).GetComponent<StaffFigure>();
            Object.DestroyImmediate(workerRoot);
            return workerPrefab;
        }

        private static StaffPresenter Staff(BuildKit kit, Transform world, GameObject game, GameBootstrap boot, HudPresenter hud, SfxPlayer sfx,
            Vector3 door, GameObject[] machines, StaffFigure workerPrefab)
        {
            var root = BuildKit.Empty("Staff", world, Vector3.zero).transform;
            // Puerta de personal: la del edificio de detrás del puesto.
            var doorT = BuildKit.Empty("StaffDoor", root, door).transform;

            var behind = new[]
            {
                new Vector3(-1.35f, Curb, 9.35f), new Vector3(1.35f, Curb, 9.35f), new Vector3(-1.9f, Curb, 10.0f), new Vector3(1.9f, Curb, 10.0f),
                new Vector3(-0.65f, Curb, 10.2f), new Vector3(0.65f, Curb, 10.2f), new Vector3(-2.6f, Curb, 10.6f), new Vector3(2.6f, Curb, 10.6f),
            };
            var strike = new[]
            {
                new Vector3(-1.5f, Curb, 6.3f), new Vector3(-2.5f, Curb, 5.9f), new Vector3(-3.5f, Curb, 6.3f), new Vector3(-2.0f, Curb, 5.0f),
                new Vector3(-3.0f, Curb, 4.8f), new Vector3(-4.0f, Curb, 5.2f), new Vector3(-1.0f, Curb, 5.3f), new Vector3(-4.5f, Curb, 6.2f),
            };
            Transform[] Marks(string prefix, Vector3[] at)
            {
                var t = new Transform[at.Length];
                for (int i = 0; i < at.Length; i++) t[i] = BuildKit.Empty(prefix + i, root, at[i]).transform;
                return t;
            }

            // El primo: el mismo cuerpo, más bajito (en la escena, no como prefab).
            var cousinGo = Figure(kit, "Cousin", true, 0.74f);
            cousinGo.transform.SetParent(root, false);
            cousinGo.transform.position = door;
            var cousin = cousinGo.AddComponent<CousinNpc>();
            cousinGo.SetActive(false);

            var presenter = root.gameObject.AddComponent<StaffPresenter>();
            Wire.Set(presenter, ("boot", boot), ("businessId", boot.BusinessId), ("hud", hud), ("sfx", sfx), ("workerPrefab", workerPrefab), ("cousin", cousin),
                ("door", doorT), ("cousinSpot", BuildKit.Empty("CousinSpot", root, new Vector3(-1.3f, Curb, 7.3f)).transform),
                ("behindSlots", Marks("BehindSlot", behind)), ("strikeSpots", Marks("StrikeSpot", strike)),
                ("managerSpot", BuildKit.Empty("ManagerSpot", root, new Vector3(2.9f, Curb, 9.1f)).transform),
                ("lookFront", BuildKit.Empty("StaffLookFront", root, new Vector3(0, 1f, 7f)).transform),
                ("lookBack", BuildKit.Empty("StaffLookBack", root, new Vector3(0, 1f, 9.3f)).transform),
                ("machines", machines));
            return presenter;
        }

        // ---------------------------------------------------------------- ciudad: monumentos, vehículos, tráfico, peatones, lluvia (M4)

        /// <summary>Un monumento de broma por barrio (§5.1); se lee su placa al mirarlo.</summary>
        private static void Monuments(BuildKit kit, Transform world, CityBuilder city, System.Collections.Generic.List<GameObject> signs)
        {
            var root = BuildKit.Empty("Monuments", world, Vector3.zero).transform;
            var stone = kit.Mat("MonumentStone", new Color(0.86f, 0.84f, 0.8f), 0.15f, 0.1f);
            var bronze = kit.Mat("MonumentBronze", new Color(0.55f, 0.42f, 0.3f), 0.3f, 0.5f);
            var gold = kit.Mat("Gold", new Color(0.9f, 0.72f, 0.25f), 0.4f, 0.6f);
            var c = city.City;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                {
                    if (city.Kind(x, y) != Lemons.Core.City.TileKind.Poi) continue;
                    int d = city.District(x, y);
                    string id = d switch { 1 => "fountain", 2 => "tourist", 3 => "founder", 4 => "gear", 5 => "hustle", _ => "golden" };
                    var m = BuildKit.Empty("Monument_" + id, root, city.Center(x, y) + new Vector3(0, Curb, 0)).transform;
                    Vector3 box;
                    switch (id)
                    {
                        case "fountain":
                            kit.Part("Basin", m, kit.Cyl(3f, 0.7f, 24), stone, new Vector3(0, 0.35f, 0));
                            var fw = kit.Mat("FountainWater", new Color(0.45f, 0.78f, 0.95f), 0.5f, 0.6f);
                            fw.SetFloat("_Water", 1f);
                            kit.Part("Water", m, kit.Cyl(2.7f, 0.06f, 24), fw, new Vector3(0, 0.66f, 0));
                            kit.Part("Pillar", m, kit.Cyl(0.35f, 2.2f, 12), stone, new Vector3(0, 1.8f, 0));
                            kit.Part("Lemon", m, kit.Ball(1.0f, new Vector3(1.35f, 1, 1)), kit.Mat("Lemon", new Color(1f, 0.88f, 0.15f), 0.35f, 0.3f), new Vector3(0, 3.6f, 0));
                            kit.Part("Leaf", m, kit.Ball(0.4f, new Vector3(1.6f, 0.4f, 0.6f)), kit.Mat("LemonLeaf", new Color(0.35f, 0.7f, 0.3f), 0.2f, 0.1f), new Vector3(0.6f, 4.5f, 0), new Vector3(0, 0, 30));
                            box = new Vector3(6, 4.6f, 6);
                            break;
                        case "gear":
                            kit.Part("Pedestal", m, kit.Box(new Vector3(3, 1.2f, 1.6f), 0.05f), stone, new Vector3(0, 0.6f, 0));
                            kit.Part("Gear", m, kit.Cyl(2.2f, 0.6f, 20), kit.Mat("GearYellow", new Color(0.95f, 0.75f, 0.2f), 0.3f, 0.4f), new Vector3(0, 3.6f, 0), new Vector3(90, 0, 0));
                            for (int k = 0; k < 12; k++)
                            {
                                var dir = Quaternion.Euler(0, 0, k * 30) * Vector3.up;
                                kit.Part("Tooth", m, kit.Box(new Vector3(0.6f, 0.7f, 0.6f), 0.05f), kit.Mat("GearYellow", new Color(0.95f, 0.75f, 0.2f), 0.3f, 0.4f), new Vector3(0, 3.6f, 0) + dir * 2.4f, new Vector3(0, 0, k * 30));
                            }
                            kit.Part("Hub", m, kit.Cyl(0.6f, 0.8f, 12), stone, new Vector3(0, 3.6f, 0), new Vector3(90, 0, 0));
                            box = new Vector3(5.6f, 6.4f, 1.8f);
                            break;
                        case "hustle":
                            kit.Part("Wall", m, kit.Box(new Vector3(11, 4.5f, 0.5f), 0.05f), stone, new Vector3(0, 2.25f, 0));
                            var colors = new[] { new Color(0.95f, 0.35f, 0.4f), new Color(1f, 0.8f, 0.2f), new Color(0.3f, 0.75f, 0.85f), new Color(0.55f, 0.4f, 0.85f) };
                            for (int k = 0; k < 4; k++)
                                foreach (int side in new[] { -1, 1 })
                                    kit.Part("Stripe", m, kit.Box(new Vector3(10.4f, 0.8f, 0.05f), 0.02f), kit.Mat("Mural" + k, colors[k], 0.2f, 0.1f), new Vector3(0, 0.8f + k * 0.95f, side * 0.27f), new Vector3(0, 0, -6 + k * 4));
                            box = new Vector3(11, 4.5f, 0.6f);
                            break;
                        default:
                            // Estatuas: el turista (bronce), el fundador del banco (piedra, chistera) y el heredero (oro).
                            var mat = id == "tourist" ? bronze : id == "golden" ? gold : stone;
                            kit.Part("Pedestal", m, kit.Box(new Vector3(2.2f, 1.8f, 2.2f), 0.06f), stone, new Vector3(0, 0.9f, 0));
                            var fig = BuildKit.Empty("Figure", m, new Vector3(0, 1.8f, 0)).transform;
                            fig.localScale = Vector3.one * 1.6f;
                            foreach (float lx in new[] { -0.12f, 0.12f }) kit.Part("Leg", fig, kit.Cyl(0.09f, 0.75f, 8), mat, new Vector3(lx, 0.38f, 0));
                            kit.Part("Body", fig, kit.Cyl(0.27f, 0.7f, 12, 0.22f), mat, new Vector3(0, 1.05f, 0));
                            kit.Part("Head", fig, kit.Ball(0.3f), mat, new Vector3(0, 1.68f, 0));
                            kit.Part("ArmL", fig, kit.Cyl(0.065f, 0.55f, 8), mat, new Vector3(-0.33f, 1.05f, 0), new Vector3(0, 0, -12));
                            kit.Part("ArmR", fig, kit.Cyl(0.065f, 0.6f, 8), mat, new Vector3(0.38f, 1.45f, 0), new Vector3(0, 0, id == "golden" ? 160 : 60));
                            if (id == "founder")
                            {
                                kit.Part("Hat", fig, kit.Cyl(0.2f, 0.4f, 12), mat, new Vector3(0, 2.05f, 0));
                                kit.Part("Brim", fig, kit.Cyl(0.32f, 0.03f, 12), mat, new Vector3(0, 1.87f, 0));
                                kit.Part("Coin", fig, kit.Cyl(0.18f, 0.04f, 16), gold, new Vector3(0.62f, 1.72f, 0), new Vector3(90, 0, 0));
                            }
                            else if (id == "tourist")
                            {
                                kit.Part("Camera", fig, kit.Box(new Vector3(0.22f, 0.15f, 0.12f), 0.02f), kit.Mat("MonumentDark", new Color(0.2f, 0.2f, 0.22f)), new Vector3(0, 1.3f, 0.28f));
                                kit.Part("Hat", fig, kit.Cyl(0.36f, 0.08f, 14, 0.2f), mat, new Vector3(0, 1.95f, 0));
                            }
                            box = new Vector3(2.4f, 5.6f, 2.4f);
                            break;
                    }
                    var bc = m.gameObject.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0, box.y / 2, 0);
                    bc.size = box;
                    m.gameObject.AddComponent<OutlineHighlight>();
                    var info = m.gameObject.AddComponent<InfoSign>();
                    Wire.Set(info, ("key", "poi." + id), ("detailKey", "poi." + id + ".detail"));
                    signs.Add(m.gameObject);
                }
        }

        private static VehicleGarage Vehicles(BuildKit kit, GameObject game, GameBootstrap boot, FirstPersonController player, SfxPlayer sfx)
        {
            var root = BuildKit.Empty("Vehicles", null, Vector3.zero).transform;
            var yellow = kit.Mat("VehicleYellow", new Color(1f, 0.85f, 0.15f), 0.3f, 0.3f);
            var teal = kit.Mat("VehicleTeal", new Color(0.16f, 0.6f, 0.68f), 0.25f, 0.3f);
            var tyre = kit.Mat("Tyre", new Color(0.15f, 0.15f, 0.17f), 0.05f, 0.1f);
            var steel = kit.Mat("MachineSteel", new Color(0.78f, 0.82f, 0.86f), 0.5f, 0.7f);
            var glass = kit.Mat("CarGlass", new Color(0.55f, 0.75f, 0.9f), 0.5f, 0.8f);

            Transform Wheel(Transform parent, Vector3 at, float radius, float width)
            {
                var pivot = BuildKit.Empty("Wheel", parent, at).transform;
                kit.Part("Tyre", pivot, kit.Cyl(radius, width, 14), tyre, Vector3.zero, new Vector3(0, 0, 90));
                kit.Part("Hub", pivot, kit.Cyl(radius * 0.45f, width + 0.02f, 10), steel, Vector3.zero, new Vector3(0, 0, 90));
                return pivot;
            }

            // Patinete (§4: 11 m/s).
            var scooter = BuildKit.Empty("Scooter", root, new Vector3(-13, Curb + 0.02f, 5.5f), new Vector3(0, 90, 0));
            var sBody = scooter.AddComponent<VehicleBody>();
            var scc = scooter.GetComponent<CharacterController>();
            scc.radius = 0.35f; scc.height = 1.7f; scc.center = new Vector3(0, 0.85f, 0); scc.stepOffset = 0.3f;
            var lean = BuildKit.Empty("Lean", scooter.transform, Vector3.zero).transform;
            kit.Part("Deck", lean, kit.Box(new Vector3(0.36f, 0.08f, 1.1f), 0.03f), yellow, new Vector3(0, 0.2f, 0));
            kit.Part("Stem", lean, kit.Cyl(0.035f, 1.05f, 8), teal, new Vector3(0, 0.72f, 0.5f), new Vector3(-12, 0, 0));
            kit.Part("Bar", lean, kit.Box(new Vector3(0.6f, 0.05f, 0.05f), 0.02f), teal, new Vector3(0, 1.22f, 0.6f));
            var sw = new[] { Wheel(lean, new Vector3(0, 0.13f, 0.48f), 0.13f, 0.07f), Wheel(lean, new Vector3(0, 0.13f, -0.48f), 0.13f, 0.07f) };
            Wire.Set(sBody, ("vehicleId", "scooter"), ("seat", BuildKit.Empty("Seat", scooter.transform, new Vector3(0, 1.75f, -0.15f)).transform),
                ("wheels", sw), ("tilt", lean), ("wheelRadius", 0.13f), ("acceleration", 8f), ("turnDegreesPerSecond", 120f));
            scooter.SetActive(false);

            // Coche (§4: 20 m/s), amarillo limón con raya turquesa.
            var car = BuildKit.Empty("Car", root, new Vector3(-1, Curb + 0.02f, -7.2f), new Vector3(0, 90, 0));
            var cBody = car.AddComponent<VehicleBody>();
            var ccc = car.GetComponent<CharacterController>();
            ccc.radius = 1.0f; ccc.height = 2.0f; ccc.center = new Vector3(0, 1.0f, 0); ccc.stepOffset = 0.35f;
            var shell = BuildKit.Empty("Shell", car.transform, Vector3.zero).transform;
            CarShape(kit, shell, yellow, teal, glass, convertible: true);
            var cw = new[]
            {
                Wheel(shell, new Vector3(-0.95f, 0.36f, 1.3f), 0.36f, 0.28f), Wheel(shell, new Vector3(0.95f, 0.36f, 1.3f), 0.36f, 0.28f),
                Wheel(shell, new Vector3(-0.95f, 0.36f, -1.3f), 0.36f, 0.28f), Wheel(shell, new Vector3(0.95f, 0.36f, -1.3f), 0.36f, 0.28f),
            };
            Wire.Set(cBody, ("vehicleId", "car"), ("seat", BuildKit.Empty("Seat", car.transform, new Vector3(-0.4f, 1.5f, -0.25f)).transform),
                ("wheels", cw), ("tilt", shell), ("wheelRadius", 0.36f), ("acceleration", 10f), ("leanDegrees", 3f));
            car.SetActive(false);

            var garage = game.AddComponent<VehicleGarage>();
            Wire.Set(garage, ("boot", boot), ("player", player), ("sfx", sfx), ("vehicles", new[] { sBody, cBody }));
            return garage;
        }

        /// <summary>Coche de juguete. El del jugador es descapotable: desde dentro, el contorno de una cabina cerrada taparía la vista.</summary>
        private static void CarShape(BuildKit kit, Transform parent, Material paint, Material stripe, Material glass, bool convertible = false)
        {
            kit.Part("Body", parent, kit.Box(new Vector3(1.9f, 0.7f, 4.0f), 0.18f), paint, new Vector3(0, 0.68f, 0));
            if (convertible)
            {
                kit.Part("Windshield", parent, kit.Box(new Vector3(1.7f, 0.5f, 0.08f), 0.03f), glass, new Vector3(0, 1.28f, 0.72f), new Vector3(-20, 0, 0));
                kit.Part("RollBar", parent, kit.Box(new Vector3(1.6f, 0.12f, 0.12f), 0.04f), stripe, new Vector3(0, 1.45f, -1.05f));
                foreach (float bx in new[] { -0.76f, 0.76f })
                    kit.Part("RollPost", parent, kit.Box(new Vector3(0.1f, 0.45f, 0.1f), 0.03f), stripe, new Vector3(bx, 1.2f, -1.05f));
                kit.Part("Seats", parent, kit.Box(new Vector3(1.5f, 0.5f, 0.35f), 0.1f), stripe, new Vector3(0, 1.2f, -0.6f));
            }
            else
            {
                kit.Part("Cabin", parent, kit.Box(new Vector3(1.7f, 0.62f, 2.1f), 0.2f), paint, new Vector3(0, 1.32f, -0.2f));
                kit.Part("Glass", parent, kit.Box(new Vector3(1.74f, 0.42f, 1.9f), 0.12f), glass, new Vector3(0, 1.34f, -0.2f));
            }
            kit.Part("Stripe", parent, kit.Box(new Vector3(1.92f, 0.12f, 4.02f), 0.04f), stripe, new Vector3(0, 0.78f, 0));
            foreach (float lx in new[] { -0.65f, 0.65f })
                kit.Part("Light", parent, kit.Ball(0.13f, new Vector3(1, 0.7f, 0.5f)), kit.Mat("Headlight", new Color(1f, 0.97f, 0.85f), 0.6f, 0.6f), new Vector3(lx, 0.75f, 2.0f));
        }

        /// <summary>Coches del tráfico (tres colores), desactivados: TrafficSystem los clona.</summary>
        private static GameObject[] TrafficCars(BuildKit kit, Transform templates)
        {
            var colors = new[] { new Color(0.9f, 0.3f, 0.28f), new Color(0.3f, 0.55f, 0.88f), new Color(0.96f, 0.96f, 0.94f), new Color(0.45f, 0.75f, 0.45f) };
            var tyre = kit.Mat("Tyre", new Color(0.15f, 0.15f, 0.17f), 0.05f, 0.1f);
            var glass = kit.Mat("CarGlass", new Color(0.55f, 0.75f, 0.9f), 0.5f, 0.8f);
            var result = new GameObject[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                var car = BuildKit.Empty("TrafficCar" + i, templates, Vector3.zero);
                CarShape(kit, car.transform, kit.Mat("TrafficPaint" + i, colors[i], 0.3f, 0.3f), kit.Mat("TrafficTrim", new Color(0.25f, 0.27f, 0.3f), 0.1f, 0.2f), glass);
                foreach (var (wx, wz) in new[] { (-0.95f, 1.3f), (0.95f, 1.3f), (-0.95f, -1.3f), (0.95f, -1.3f) })
                    kit.Part("Tyre", car.transform, kit.Cyl(0.36f, 0.28f, 14), tyre, new Vector3(wx, 0.36f, wz), new Vector3(0, 0, 90));
                var bc = car.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, 0.85f, 0);
                bc.size = new Vector3(1.9f, 1.7f, 4.0f);
                car.SetActive(false);
                result[i] = car;
            }
            return result;
        }

        private static Pedestrian PedestrianTemplate(BuildKit kit, Transform templates)
        {
            var root = Figure(kit, "Pedestrian", false, 1f);
            Object.DestroyImmediate(root.GetComponent<Customer>());
            Object.DestroyImmediate(root.GetComponent<NavMeshAgent>());
            root.transform.SetParent(templates, false);
            var shape = root.transform.Find("Visual/Shape");
            var p = root.AddComponent<Pedestrian>();
            Renderer R(string n) => shape.Find(n).GetComponent<MeshRenderer>();
            Wire.Set(p, ("visual", root.transform.Find("Visual")),
                ("shirtRenderers", new[] { R("Body"), R("ShoulderL/ArmL"), R("ShoulderR/ArmR") }), ("skinRenderers", new[] { R("Head") }), ("hairRenderers", new[] { R("Hair") }));
            root.SetActive(false);
            return p;
        }

        private static ParticleSystem Rain(Transform parent)
        {
            var go = BuildKit.Empty("Rain", parent, new Vector3(0, 12, 0));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 16f;
            main.startSize = 0.04f;
            main.maxParticles = 4000;
            main.startColor = new Color(0.75f, 0.85f, 1f, 0.6f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 2500;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(50, 1, 50);
            shape.rotation = new Vector3(90, 0, 0);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 6f;
            r.velocityScale = 0.02f;
            string path = BuildKit.Generated + "/Materials/Rain.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.8f, 0.88f, 1f, 0.55f));
            m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(m);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // ---------------------------------------------------------------- luz, cielo, UI y NavMesh

        private static Light Lighting(CityPalette p)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            sun.color = p.sun;
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;

            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, SkyPath);
            }
            sky.SetColor("_SkyTint", p.skyTop);
            sky.SetColor("_GroundColor", p.sea);
            sky.SetFloat("_AtmosphereThickness", 0.7f);
            sky.SetFloat("_Exposure", 1.2f);
            sky.SetFloat("_SunSize", 0.03f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambient;
            RenderSettings.ambientEquatorColor = p.skyHorizon * 0.85f;
            RenderSettings.ambientGroundColor = p.ground * 0.6f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = p.fog;
            RenderSettings.fogStartDistance = 45;
            RenderSettings.fogEndDistance = 220;
            Lightmapping.bakedGI = false;
            Lightmapping.realtimeGI = false;
            return sun;
        }

        private static PanelSettings Panel()
        {
            var panel = LoadOrCreate<PanelSettings>(PanelPath);
            panel.themeStyleSheet = Load<ThemeStyleSheet>("Assets/UI/LemonsTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.scale = 1f; // la escala del jugador se aplica en tiempo de juego (DisplaySettings)
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static VolumeProfile PostFxProfile()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostFxPath) != null) AssetDatabase.DeleteAsset(PostFxPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PostFxPath);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.6f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.6f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.4f);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(12f);
            color.contrast.Override(6f);
            var blur = profile.Add<MotionBlur>(true);
            blur.intensity.Override(0.25f);
            blur.active = false; // opción de confort: apagado por defecto (§4)
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void BakeNavMesh(Transform world)
        {
            var surface = world.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            Directory.CreateDirectory(Path.GetDirectoryName(NavMeshPath));
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }

        // ---------------------------------------------------------------- utilidades

        private static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) throw new FileNotFoundException("Falta el asset " + path);
            return a;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }
    }
}
