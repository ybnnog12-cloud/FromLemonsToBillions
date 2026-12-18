using System;
using System.Collections;
using System.IO;
using Lemons.Core.Simulation;
using Lemons.Game.Player;
using Lemons.Game.Staff;
using Lemons.UI;
using UnityEngine;
using UnityEngine.AI;

namespace Lemons.Game
{
    /// <summary>
    /// Herramienta de desarrollo: con el argumento <c>-lemons-shots &lt;carpeta&gt;</c> monta unas escenas fijas
    /// (locales, minijuegos, barrios, vehículos, mapa, noche y lluvia), guarda capturas y cierra el juego. Sin ese argumento no hace nada.
    /// </summary>
    public sealed class DevShots : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private StaffPresenter staff;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private Lemons.Game.City.CityView city;
        [SerializeField] private Lemons.Game.Vehicles.VehicleGarage garage;
        [SerializeField] private Lemons.Game.Minigames.MinigameHost host;
        [SerializeField] private Lemons.Game.City.MapPresenter map;
        [SerializeField] private Lemons.Game.Rendering.DayNightCycle cycle;

        private string folder;

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-lemons-shots");
            if (i < 0 || i + 1 >= args.Length) { enabled = false; return; }
            folder = args[i + 1];
            Application.runInBackground = true; // sin gestor de ventanas no hay foco y el juego se pararía
            Directory.CreateDirectory(folder);
            StartCoroutine(Array.IndexOf(args, "-lemons-shots-m5") >= 0 ? RunSession()
                : Array.IndexOf(args, "-lemons-shots-m45") >= 0 ? RunShop() : Run());
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            var cam = Camera.main;
            Debug.Log($"[Lemons] Captura {name} cam={(cam != null ? cam.transform.position.ToString() : "-")} rot={(cam != null ? cam.transform.eulerAngles.ToString() : "-")}");
            Destroy(tex);
        }

        private void Look(Vector3 from, Vector3 target)
        {
            var dir = target - (from + Vector3.up * 1.65f);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Teleport(from, yaw, pitch);
        }

        private void Place(BusinessState st)
        {
            staff.Sync();
            foreach (var w in st.AllWorkers())
            {
                var f = staff.FigureOf(w.Id);
                if (f != null && f.Target.HasValue) f.GetComponent<NavMeshAgent>().Warp(f.Target.Value);
            }
        }

        private static Vector3 TileWorld(int x, int y) => new Vector3(20 * x - 260, 0.15f, 500 - 20 * y);

        /// <summary>Capturas de M5: título con ranuras, ajustes, pausa e informe del contable, en español y en inglés.</summary>
        private IEnumerator RunSession()
        {
            yield return Wait(1.5f);
            var session = FindFirstObjectByType<Lemons.Game.Session.SessionManager>();
            var sim = boot.Ctx.Sim;
            // Una ranura de ejemplo (se borra al final): así se ve una partida guardada.
            var sample = Lemons.Core.Simulation.GameSimulation.NewGame(sim.Data, 7);
            sample.Money = 18_450;
            sample.Time = sim.Data.Economy.SecondsPerGameDay * 6.3;
            boot.Saves.Save(0, Lemons.Core.Save.SaveCodec.Serialize(sample, DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 3600, 2 * 3600 + 15 * 60));
            foreach (var lang in new[] { Lemons.Core.Format.Language.Spanish, Lemons.Core.Format.Language.English })
            {
                var gs = boot.Ctx.Settings.Clone();
                gs.Language = lang;
                boot.ApplySettings(gs);
                string suffix = lang == Lemons.Core.Format.Language.Spanish ? "es" : "en";

                session.ShowTitle();
                yield return Wait(1.2f);
                yield return Shot("m5-title-" + suffix);
                var open = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(session.Title.Root, "title-settings");
                using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = open; open.SendEvent(e); }
                yield return Wait(0.5f);
                yield return Shot("m5-settings-" + suffix);
                session.Title.Hide();
                hud.Hud.SetVisible(true);

                session.ShowReport(new Lemons.Core.Save.OfflineReport
                {
                    AwaySeconds = 5 * 3600 + 20 * 60, CountedSeconds = 5 * 3600 + 20 * 60, Revenue = 2480, Supplies = 310, Wages = 640, Taxes = 306, Net = 1224, CommentIndex = 3,
                    Lines = { new Lemons.Core.Save.OfflineLine { BusinessId = "lemonade", Revenue = 1630 }, new Lemons.Core.Save.OfflineLine { BusinessId = "tacos", Revenue = 850 } },
                });
                yield return Wait(0.5f);
                yield return Shot("m5-accountant-" + suffix);
                session.Accountant.Close();

                hud.SetPaused(true);
                yield return Wait(0.4f);
                yield return Shot("m5-pause-" + suffix);
                hud.SetPaused(false);
            }
            boot.Saves.Delete(0);
            Application.Quit();
        }

        /// <summary>Capturas de M4.5: el bazar, su estantería y los artículos comprados en el puesto, los locales y las manos.</summary>
        private IEnumerator RunShop()
        {
            yield return Wait(1.5f);
            var sim = boot.Ctx.Sim;
            boot.Ctx.Tutorial.TalkedToPaco();
            sim.State.Money = 1200;
            var bazaar = GameObject.Find("BazarElChollo").transform;

            Look(bazaar.position + bazaar.forward * 10f - bazaar.right * 5f, bazaar.position + Vector3.up * 2.6f - bazaar.forward * 3f);
            yield return Wait(1.5f);
            yield return Shot("m45-bazaar");

            Look(bazaar.position - bazaar.forward * 3.2f, bazaar.position - bazaar.forward * 7.3f + Vector3.up * 1.2f);
            yield return Wait(1.0f);
            yield return Shot("m45-shelf");

            // Mirando un artículo concreto: aparece su ficha con el precio.
            Lemons.Game.Shop.ShopShelfItem parasol = null;
            foreach (var it in FindObjectsByType<Lemons.Game.Shop.ShopShelfItem>(FindObjectsSortMode.None))
                if (it.ItemId == "lemon_parasol") parasol = it;
            var tp = parasol.transform.position + Vector3.up * 0.25f;
            Look(new Vector3(tp.x, bazaar.position.y + 0.05f, tp.z) + bazaar.forward * 1.4f, tp);
            yield return Wait(0.8f);
            yield return Shot("m45-item-prompt");

            // Comprado todo lo de la limonada y la ropa: sale en el puesto y en las manos.
            foreach (var id in new[] { "lemon_parasol", "lemon_sign", "lemon_cooler", "lemon_press", "lemon_ice", "gloves", "watch", "rings", "suit_sleeve" })
            {
                sim.State.Money += 1e6;
                sim.Execute(new BuyShopItemCommand { ItemId = id });
            }
            Look(new Vector3(-1.5f, 0.15f, 2.2f), new Vector3(0, 1.4f, 8.5f));
            yield return Wait(0.35f);
            yield return Shot("m45-stand-pop");
            yield return Wait(1.5f);
            yield return Shot("m45-stand-items");
            Look(new Vector3(0.5f, 0.15f, 6.2f), new Vector3(0.6f, 1.2f, 9.5f));
            yield return Wait(0.8f);
            yield return Shot("m45-hands");

            // Hito de nivel: cartel, confeti y el limón gigante del puesto.
            var lem = sim.State.Businesses[boot.BusinessId];
            foreach (var stn in lem.Stations) stn.Level = Mathf.Max(stn.Level, 24);
            sim.State.Money += 1e7;
            sim.Execute(new BuyLevelCommand { BusinessId = boot.BusinessId, Station = 0 });
            Look(new Vector3(-2.5f, 0.15f, 1.0f), new Vector3(0, 2.0f, 8.5f));
            yield return Wait(0.6f);
            yield return Shot("m45-milestone");
            yield return Wait(1.6f);
            yield return Shot("m45-milestone-after");

            // Calidad gráfica: Alto y Bajo desde la calle del puesto, con tiempo medio por fotograma.
            foreach (var q in new[] { Lemons.Core.Settings.GraphicsQuality.High, Lemons.Core.Settings.GraphicsQuality.Low })
            {
                var gs = boot.Ctx.Settings.Clone();
                gs.Graphics = q;
                boot.ApplySettings(gs);
                Look(new Vector3(-9f, 0.15f, 2.5f), new Vector3(2f, 3.5f, 14f));
                yield return Wait(0.5f);
                int frames = 0; float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 3f) { frames++; yield return null; }
                Debug.Log($"[Lemons] Calidad {q}: {frames / (Time.realtimeSinceStartup - t0):0.0} FPS (render por software en la máquina de capturas)");
                yield return Shot("m45-quality-" + q.ToString().ToLowerInvariant());
            }
            var auto = boot.Ctx.Settings.Clone();
            auto.Graphics = null;
            boot.ApplySettings(auto);

            // El mar con destellos y los árboles al viento.
            // Fila 26: el paseo marítimo; al sur, el mar.
            Look(TileWorld(11, 26) + new Vector3(0, 0, 4f), TileWorld(13, 28) + Vector3.down * 1f);
            yield return Wait(1.0f);
            yield return Shot("m45-sea");

            // Los demás locales con sus artículos.
            sim.State.Money += 50_000_000;
            foreach (var d in sim.Data.City.DistrictDefs) sim.Execute(new BuyPermitCommand { DistrictId = d.Id });
            foreach (var id in sim.Data.City.PlayableBusinesses) sim.Execute(new UnlockBusinessCommand { BusinessId = id });
            foreach (var it in sim.Data.Shop.Items) { sim.State.Money += 1e7; sim.Execute(new BuyShopItemCommand { ItemId = it.Id }); }
            yield return Wait(0.5f);
            foreach (var id in new[] { "tacos", "carwash", "cafe", "gym" })
            {
                var v = city.Venue(id);
                Look(v.transform.position + v.transform.forward * 7.5f + v.transform.right * 2f, v.transform.position + Vector3.up * 1.8f);
                yield return Wait(1.6f);
                yield return Shot("m45-venue-" + id);
            }
            Application.Quit();
        }

        private IEnumerator Run()
        {
            yield return Wait(1.5f);
            var sim = boot.Ctx.Sim;
            sim.State.Money += 50_000_000;
            boot.Ctx.Tutorial.TalkedToPaco();
            foreach (var d in sim.Data.City.DistrictDefs) sim.Execute(new BuyPermitCommand { DistrictId = d.Id });
            foreach (var id in sim.Data.City.PlayableBusinesses) sim.Execute(new UnlockBusinessCommand { BusinessId = id });
            yield return Wait(0.5f);

            // Calle Mayor desde la acera, mirando al puesto y a la ciudad.
            Look(new Vector3(-9f, 0.15f, 2.5f), new Vector3(2f, 3.5f, 14f));
            yield return Wait(1.5f);
            yield return Shot("m4-street");

            // Un local de cada negocio y su minijuego.
            foreach (var id in new[] { "tacos", "carwash", "cafe", "gym", "hotel" })
            {
                var v = city.Venue(id);
                var front = v.transform.position + v.transform.forward * 6.5f + v.transform.right * 3f;
                Look(front, v.transform.position + Vector3.up * 2.6f - v.transform.right * 0.5f);
                yield return Wait(1.2f);
                yield return Shot("m4-venue-" + id);
                host.Begin(v);
                host.ForceRound();
                yield return Wait(0.6f);
                host.DemoProgress();
                yield return Wait(0.8f);
                yield return Shot("m4-mg-" + id);
                host.End();
                yield return Wait(0.3f);
            }

            // Barrios.
            Look(TileWorld(7, 25) + new Vector3(4, 0, 3), TileWorld(4, 24) + new Vector3(0, 3, 0));
            yield return Wait(1.2f);
            yield return Shot("m4-puerto");
            Look(TileWorld(22, 19) + new Vector3(-4, 0, 4), TileWorld(24, 17) + new Vector3(0, 8, 0));
            yield return Wait(1.2f);
            yield return Shot("m4-centro");
            Look(TileWorld(7, 8) + new Vector3(6, 0, -6), TileWorld(4, 6) + new Vector3(0, 5, 0));
            yield return Wait(1.2f);
            yield return Shot("m4-poligono");
            Look(TileWorld(12, 8) + new Vector3(6, 0, -6), TileWorld(15, 4) + new Vector3(0, 22, 0));
            yield return Wait(1.2f);
            yield return Shot("m4-tech");
            Look(TileWorld(22, 3) + new Vector3(6, 0, -6), TileWorld(25, 1) + new Vector3(0, 30, 0));
            yield return Wait(1.2f);
            yield return Shot("m4-colina");

            // Vehículos.
            sim.Execute(new BuyVehicleCommand { VehicleId = "scooter" });
            sim.Execute(new BuyVehicleCommand { VehicleId = "car" });
            garage.Refresh();
            var car = garage.Find("car");
            car.Place(TileWorld(13, 19) + new Vector3(2, 0, 0), 0);
            yield return Wait(0.3f);
            garage.Mount(car);
            yield return Wait(1.0f);
            yield return Shot("m4-car");
            garage.Dismount();

            // Mapa y pestaña Ciudad.
            map.Open();
            yield return Wait(0.8f);
            yield return Shot("m4-map");
            map.Hide(true);
            hud.Management.Open(ManagementPanelView.Tab.City);
            yield return Wait(0.6f);
            yield return Shot("m4-panel-city");
            hud.Management.Close();

            // Noche y lluvia en la calle del puesto.
            Look(new Vector3(-12f, 0.15f, 1f), new Vector3(4f, 3f, 12f));
            sim.State.Time = boot.Ctx.Data.Economy.SecondsPerGameDay * (16.5 / 24.0);
            yield return Wait(2.5f);
            yield return Shot("m4-night");
            sim.State.Time = boot.Ctx.Data.Economy.SecondsPerGameDay * (1.0 + 6.0 / 24.0);
            yield return Wait(0.3f);
            sim.State.WeatherId = "rain";
            yield return Wait(4f);
            yield return Shot("m4-rain");
            Application.Quit();
        }
    }
}
