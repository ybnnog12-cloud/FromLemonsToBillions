using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Game.Vehicles;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>
    /// Tráfico ligero (§5.1): unos cuantos coches que circulan por la derecha cerca del jugador, solo por barrios
    /// abiertos. Frenan si tienen a alguien delante; sin choques ni daños. Puro decorado: no toca la simulación.
    /// </summary>
    public sealed class TrafficSystem : MonoBehaviour
    {
        [SerializeField] private CityView city;
        [SerializeField] private Transform player;
        [SerializeField] private VehicleGarage garage;
        [SerializeField] private GameObject[] carTemplates = new GameObject[0];
        [SerializeField] private int count = 10;
        [SerializeField] private float speed = 8f;
        [SerializeField] private float lane = 2.2f;
        [SerializeField] private float spawnRadius = 140f;
        [SerializeField] private float despawnRadius = 190f;
        [SerializeField] private float safeDistance = 7f;

        private sealed class Car
        {
            public GameObject Go;
            public StreetWalker Walker;
            public float Speed;
        }

        private readonly List<Car> cars = new List<Car>();
        private int seed = 1234;

        private void Start()
        {
            if (carTemplates.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                var template = carTemplates[i % carTemplates.Length];
                var go = Instantiate(template, transform);
                go.name = "TrafficCar" + i;
                go.SetActive(false);
                cars.Add(new Car { Go = go, Walker = new StreetWalker(city, seed++) { Lane = lane } });
            }
        }

        private void Update()
        {
            var me = player.position;
            float dt = Time.deltaTime;
            foreach (var car in cars)
            {
                if (!car.Go.activeSelf || (car.Go.transform.position - me).sqrMagnitude > despawnRadius * despawnRadius
                    || !car.Walker.RoadOpen(car.Walker.X, car.Walker.Y))
                {
                    Respawn(car, me);
                    continue;
                }
                var t = car.Go.transform;
                // Frena si hay alguien delante (jugador, su vehículo u otro coche).
                float target = speed;
                if (Blocked(car, t.position, t.forward)) target = 0;
                car.Speed = Mathf.MoveTowards(car.Speed, target, (target > car.Speed ? 4f : 14f) * dt);
                car.Walker.Advance(car.Speed * dt);
                var pos = car.Walker.Position(out var fwd);
                t.position = Vector3.Lerp(t.position, pos, Mathf.Clamp01(dt * 6f));
                if (fwd.sqrMagnitude > 0.01f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(fwd), dt * 5f);
            }
        }

        private bool Blocked(Car self, Vector3 pos, Vector3 fwd)
        {
            if (InFront(pos, fwd, player.position)) return true;
            if (garage != null && garage.Driving != null && InFront(pos, fwd, garage.Driving.transform.position)) return true;
            foreach (var other in cars)
                if (other != self && other.Go.activeSelf && InFront(pos, fwd, other.Go.transform.position)) return true;
            return false;
        }

        private bool InFront(Vector3 pos, Vector3 fwd, Vector3 other)
        {
            var d = other - pos;
            d.y = 0;
            float ahead = Vector3.Dot(d, fwd);
            if (ahead <= 0.5f || ahead > safeDistance) return false;
            var side = d - fwd * ahead;
            return side.sqrMagnitude < 2.2f * 2.2f;
        }

        private void Respawn(Car car, Vector3 around)
        {
            var c = city.City;
            for (int tries = 0; tries < 12; tries++)
            {
                var offset = Random.insideUnitCircle * spawnRadius;
                var p = around + new Vector3(offset.x, 0, offset.y);
                // Que no aparezca en la cara del jugador.
                if (offset.magnitude < 45f) continue;
                var (x, y) = city.WorldToTile(p);
                if (!CityModel.InBounds(c, x, y) || !car.Walker.Place(x, y)) continue;
                var pos = car.Walker.Position(out var fwd);
                car.Go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
                car.Speed = speed;
                car.Go.SetActive(true);
                return;
            }
            car.Go.SetActive(false);
        }
    }
}
