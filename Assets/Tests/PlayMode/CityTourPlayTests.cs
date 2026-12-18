using System.Collections;
using Lemons.Core.Data;
using Lemons.Core.Simulation;
using Lemons.Game;
using Lemons.Game.City;
using Lemons.Game.Minigames;
using Lemons.Game.Player;
using Lemons.Game.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Lemons.Tests.PlayMode
{
    /// <summary>
    /// Criterio de M4 (§21): se compran los permisos, caen las vallas, se recorren los 6 barrios,
    /// se abre cada local y se atiende a un cliente en cada uno; además se conduce el coche y se abre el mapa.
    /// </summary>
    public sealed class CityTourPlayTests : InputTestFixture
    {
        private const string ScenePath = "Assets/Scenes/Villalimon.unity";
        private Keyboard keyboard;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator LoadScene()
        {
#if UNITY_EDITOR
            Lemons.Game.Session.SessionLaunch.Ephemeral(); // sin título ni guardado
            var op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            while (!op.isDone) yield return null;
#endif
            yield return null;
            yield return null;
        }

        private static T Find<T>() where T : Object => Object.FindFirstObjectByType<T>();

        private IEnumerator Tap(ButtonControl button)
        {
            Press(button);
            yield return null;
            Release(button);
            yield return null;
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            for (float t = 0; t < seconds && !condition(); t += Time.deltaTime) yield return null;
        }

        private static Transform Child(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>Una tesela de calle del barrio, la más cercana a su centro.</summary>
        private static (int x, int y) RoadIn(CityDef c, DistrictDef d)
        {
            (int x, int y) best = (-1, -1);
            float sx = 0, sy = 0; int n = 0;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                    if (c.Districts[y][x] - '0' == d.Index) { sx += x; sy += y; n++; }
            float cx = sx / n, cy = sy / n, bestD = float.MaxValue;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                {
                    if (c.Districts[y][x] - '0' != d.Index || c.Tiles[y][x] != 'R') continue;
                    float dist = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (dist < bestD) { bestD = dist; best = (x, y); }
                }
            return best;
        }

        [UnityTest]
        public IEnumerator PermitsOpenAllDistrictsAndEveryVenueSells()
        {
            yield return LoadScene();
            var boot = Find<GameBootstrap>();
            var city = Find<CityView>();
            var host = Find<MinigameHost>();
            var player = Find<FirstPersonController>();
            var sim = boot.Ctx.Sim;
            var c = city.City;
            boot.Ctx.Tutorial.TalkedToPaco();
            sim.State.Money += 1e9;

            // 1. Permisos: los seis barrios abiertos y ninguna valla en pie.
            Assert.IsNotEmpty(city.Gates, "La ciudad no tiene vallas entre barrios");
            int closedGates = 0;
            foreach (var g in city.Gates) if (g.root.activeSelf) closedGates++;
            Assert.Greater(closedGates, 0, "Al empezar debería haber barrios vallados");
            foreach (var d in c.DistrictDefs)
                if (!sim.DistrictOpen(d.Id)) Assert.IsTrue(sim.Execute(new BuyPermitCommand { DistrictId = d.Id }) == CommandResult.Ok, "No se ha podido comprar el permiso de " + d.Id);
            yield return WaitFor(() => false, 0.4f); // la ciudad repasa vallas y locales cuatro veces por segundo
            foreach (var g in city.Gates) Assert.IsFalse(g.root.activeSelf, $"La valla {g.districtId}/{g.otherDistrictId} sigue en pie");

            // 2. Recorrer los seis barrios: en cada uno el jugador está en la calle y la ciudad sabe dónde está.
            Assert.AreEqual(6, c.DistrictDefs.Count);
            foreach (var d in c.DistrictDefs)
            {
                var (x, y) = RoadIn(c, d);
                Assert.GreaterOrEqual(x, 0, "El barrio " + d.Id + " no tiene calles");
                player.Teleport(city.TileToWorld(x, y) + new Vector3(0, 0.3f, 0), 0);
                Physics.SyncTransforms();
                Press(keyboard.wKey);
                yield return WaitFor(() => false, 0.3f);
                Release(keyboard.wKey);
                yield return null;
                var p = player.transform.position;
                Assert.Greater(p.y, -0.5f, "El jugador se ha caído del mapa en " + d.Id);
                Assert.AreEqual(d.Id, city.DistrictAt(p)?.Id, "La ciudad no sitúa al jugador en " + d.Id);
            }

            // 3. Abrir cada local y venderle a un cliente con la venta rápida (E).
            foreach (var id in c.PlayableBusinesses)
            {
                if (id == "lemonade") continue;
                Assert.IsTrue(sim.Execute(new UnlockBusinessCommand { BusinessId = id }) == CommandResult.Ok, "No se ha podido abrir " + id);
                yield return WaitFor(() => false, 0.4f);
                var venue = city.Venue(id);
                Assert.NotNull(venue, "Falta el local de " + id);
                Assert.IsTrue(venue.IsOpen);
                Assert.NotNull(venue.Customers, id + " no tiene cola de clientes");
                yield return null;

                var slot0 = Child(venue.transform, "QueueSlot0").position;
                var look = Child(venue.transform, "CounterLookAt").position;
                var customer = venue.Customers.Front ?? venue.Customers.Arrive();
                Assert.NotNull(customer, id + ": no llega ningún cliente");
                customer.GetComponent<NavMeshAgent>().Warp(slot0);
                customer.GoTo(slot0, look);
                yield return WaitFor(() => venue.Customers.CustomerAtCounter, 1f);
                Assert.IsTrue(venue.Customers.CustomerAtCounter, id + ": el cliente no llega al mostrador");

                Assert.IsTrue(host.Begin(venue), "No se puede trabajar en " + id);
                ManualQuality? result = null;
                void OnRound(VenueView v, ManualQuality q, string comment) => result = q;
                host.RoundFinished += OnRound;
                yield return WaitFor(() => host.Round != null, 2f);
                Assert.NotNull(host.Round, id + ": no empieza el minijuego");
                double before = sim.State.Money;
                yield return Tap(keyboard.eKey);
                yield return WaitFor(() => result != null, 0.5f);
                host.RoundFinished -= OnRound;
                Assert.AreEqual(ManualQuality.Skipped, result, id + ": E no hace la venta rápida");
                Assert.Greater(sim.State.Money, before, id + ": la venta no se cobra");
                host.End();
                yield return null;
            }

            // 4. El coche: se compra, se sube, anda con W y se baja con F.
            var garage = Find<VehicleGarage>();
            Assert.IsTrue(sim.Execute(new BuyVehicleCommand { VehicleId = "car" }) == CommandResult.Ok, "No se ha podido comprar el coche");
            garage.Refresh();
            var car = garage.Find("car");
            Assert.IsTrue(car.gameObject.activeSelf, "El coche comprado no aparece");
            var (rx, ry) = RoadIn(c, c.DistrictDefs[0]);
            car.Place(city.TileToWorld(rx, ry) + new Vector3(0, 0.2f, 0), 0);
            player.Teleport(car.transform.position + car.transform.right * 2.2f, 0);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            yield return Tap(keyboard.fKey);
            Assert.AreEqual(car, garage.Driving, "F junto al coche no sube al coche");
            var start = car.transform.position;
            Press(keyboard.wKey);
            yield return WaitFor(() => false, 1.0f);
            Release(keyboard.wKey);
            yield return WaitFor(() => car.Speed < 1f, 4f);
            Assert.Greater(Vector3.Distance(start, car.transform.position), 2f, "El coche no avanza");
            yield return Tap(keyboard.fKey);
            Assert.IsNull(garage.Driving, "F parado no baja del coche");

            // 5. El mapa se abre y se cierra con M.
            var map = Find<MapPresenter>();
            yield return Tap(keyboard.mKey);
            Assert.IsTrue(map.IsOpen, "M no abre el mapa");
            yield return Tap(keyboard.mKey);
            Assert.IsFalse(map.IsOpen, "M no cierra el mapa");
        }
    }
}
