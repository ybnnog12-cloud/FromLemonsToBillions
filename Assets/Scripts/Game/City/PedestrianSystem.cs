using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Game.Npc;
using Lemons.Game.Vehicles;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>
    /// Peatones (§5.1, §4): pasean por las aceras de los barrios abiertos cerca del jugador. Si se les echa encima un
    /// vehículo, se apartan de un salto y protestan con un bocadillo. Puro decorado.
    /// </summary>
    public sealed class PedestrianSystem : MonoBehaviour
    {
        [SerializeField] private CityView city;
        [SerializeField] private Transform player;
        [SerializeField] private VehicleGarage garage;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private Pedestrian template;
        [SerializeField] private int count = 18;
        [SerializeField] private float spawnRadius = 90f;
        [SerializeField] private float despawnRadius = 130f;
        [SerializeField] private float sidewalk = 6.8f;
        [SerializeField] private int shouts = 8;

        private sealed class Walker
        {
            public Pedestrian P;
            public StreetWalker Street;
            public float Speed, Dodge, DodgeSide;
        }

        private readonly List<Walker> walkers = new List<Walker>();
        private float shoutCooldown;

        private static readonly Color[] Shirts =
        {
            new Color(0.95f, 0.45f, 0.35f), new Color(0.3f, 0.65f, 0.85f), new Color(0.98f, 0.8f, 0.3f), new Color(0.55f, 0.8f, 0.45f),
            new Color(0.75f, 0.55f, 0.9f), new Color(0.95f, 0.95f, 0.92f), new Color(0.25f, 0.3f, 0.45f),
        };
        private static readonly Color[] Skins =
        {
            new Color(0.98f, 0.85f, 0.72f), new Color(0.85f, 0.65f, 0.5f), new Color(0.6f, 0.42f, 0.3f), new Color(0.4f, 0.28f, 0.2f),
        };
        private static readonly Color[] Hairs =
        {
            new Color(0.15f, 0.1f, 0.08f), new Color(0.5f, 0.32f, 0.15f), new Color(0.95f, 0.8f, 0.45f), new Color(0.6f, 0.6f, 0.62f), new Color(0.85f, 0.35f, 0.2f),
        };

        private void Start()
        {
            if (template == null) return;
            var rng = new System.Random(77);
            for (int i = 0; i < count; i++)
            {
                var p = Instantiate(template, transform);
                p.name = "Pedestrian" + i;
                p.Dress(Shirts[rng.Next(Shirts.Length)], Skins[rng.Next(Skins.Length)], Hairs[rng.Next(Hairs.Length)]);
                p.gameObject.SetActive(false);
                walkers.Add(new Walker
                {
                    P = p,
                    Street = new StreetWalker(city, 500 + i) { Lane = (rng.Next(2) == 0 ? 1 : -1) * sidewalk },
                    Speed = 1.2f + (float)rng.NextDouble() * 0.6f,
                });
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            shoutCooldown -= dt;
            var me = player.position;
            var vehicle = garage != null ? garage.Driving : null;
            foreach (var w in walkers)
            {
                var t = w.P.transform;
                if (!w.P.gameObject.activeSelf || (t.position - me).sqrMagnitude > despawnRadius * despawnRadius
                    || !w.Street.RoadOpen(w.Street.X, w.Street.Y))
                {
                    Respawn(w, me);
                    continue;
                }
                w.Street.Advance(w.Speed * dt);
                var pos = w.Street.Position(out var fwd);
                pos.y = Ground(pos);

                // Esquivar el vehículo del jugador.
                if (vehicle != null && Mathf.Abs(vehicle.Speed) > 3f)
                {
                    var d = t.position - vehicle.transform.position;
                    d.y = 0;
                    if (d.magnitude < 6f && Vector3.Dot(vehicle.Velocity.normalized, -d.normalized) < -0.2f && w.Dodge <= 0)
                    {
                        w.Dodge = 1.2f;
                        var right = Vector3.Cross(Vector3.up, vehicle.Velocity.normalized);
                        w.DodgeSide = Vector3.Dot(d, right) >= 0 ? 1 : -1;
                        w.P.Hop();
                        if (shoutCooldown <= 0)
                        {
                            shoutCooldown = 2.5f;
                            hud.Speak(Loc.T("npc.pedestrian"), Loc.T("shout." + Random.Range(0, shouts)), w.P, 2.2f);
                        }
                    }
                }
                if (w.Dodge > 0)
                {
                    w.Dodge -= dt;
                    var right = Vector3.Cross(Vector3.up, vehicle != null ? vehicle.Velocity.normalized : fwd);
                    pos += right * w.DodgeSide * 2.5f * Mathf.Sin(Mathf.Clamp01(w.Dodge / 1.2f) * Mathf.PI);
                }

                t.position = Vector3.Lerp(t.position, pos, Mathf.Clamp01(dt * 8f));
                if (fwd.sqrMagnitude > 0.01f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(fwd), dt * 6f);
            }
        }

        private static float Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return 0.15f;
        }

        private void Respawn(Walker w, Vector3 around)
        {
            var c = city.City;
            for (int tries = 0; tries < 10; tries++)
            {
                var offset = Random.insideUnitCircle * spawnRadius;
                if (offset.magnitude < 25f) continue;
                var (x, y) = city.WorldToTile(around + new Vector3(offset.x, 0, offset.y));
                if (!CityModel.InBounds(c, x, y) || !w.Street.Place(x, y)) continue;
                var pos = w.Street.Position(out var fwd);
                pos.y = Ground(pos);
                w.P.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
                w.P.gameObject.SetActive(true);
                w.Dodge = 0;
                return;
            }
            w.P.gameObject.SetActive(false);
        }
    }
}
