using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Game.Audio;
using Lemons.Game.Player;
using Lemons.Game.Vehicles;
using Lemons.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Lemons.Game.City
{
    /// <summary>
    /// Abre el mapa (M), le pasa barrios, negocios, vehículos y jugador, y guarda el destino marcado. Fuera del mapa,
    /// el destino se ve como una chincheta en pantalla con la distancia (la "línea guía" de §14).
    /// </summary>
    public sealed class MapPresenter : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private UIDocument document;
        [SerializeField] private CityView city;
        [SerializeField] private VehicleGarage garage;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private float arriveDistance = 12f;

        public MapView View { get; private set; }
        public bool IsOpen => View != null && View.Visible;
        public Vector3? Destination { get; private set; }

        private readonly List<MapMarker> markers = new List<MapMarker>();
        private readonly List<(Vector2, string)> names = new List<(Vector2, string)>();
        private VisualElement pin;
        private Label pinLabel;
        private Vector2 cursor = new Vector2(0.5f, 0.5f);
        private bool padCursor;

        private void Awake()
        {
            var root = document.rootVisualElement;
            View = new MapView(root);
            View.Clicked += uv => SetDestination(uv);
            pin = new VisualElement { name = "waypoint" };
            pin.pickingMode = PickingMode.Ignore;
            pinLabel = new Label { name = "waypoint-label" };
            pin.Add(pinLabel);
            root.Add(pin);
            pin.style.display = DisplayStyle.None;
        }

        private void Start()
        {
            View.SetCity(city.City, index =>
            {
                var d = city.City.DistrictByIndex(index);
                return d == null || boot.Ctx.Sim.DistrictOpen(d.Id);
            });
        }

        public void Toggle()
        {
            if (IsOpen) Hide(true); else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            View.Show(true);
            boot.Input.UseMenu();
            FirstPersonController.LockCursor(false);
            padCursor = false;
            sfx.Play(Sfx.Click);
        }

        /// <summary>Cierra el mapa; <paramref name="restore"/> devuelve el control al juego.</summary>
        public void Hide(bool restore)
        {
            if (!IsOpen) return;
            View.Show(false);
            if (restore) { hud.RestoreInput(); sfx.Play(Sfx.Click); }
        }

        private void SetDestination(Vector2 uv)
        {
            var r = city.WorldRect;
            // Arriba en el mapa es el norte (Z positivo).
            var world = new Vector3(r.x + uv.x * r.width, 0, r.y + (1 - uv.y) * r.height);
            if (Destination.HasValue && (Destination.Value - world).sqrMagnitude < 15f * 15f) Destination = null;
            else Destination = world;
            sfx.Play(Sfx.Click);
        }

        private Vector2 ToUv(Vector3 world)
        {
            var r = city.WorldRect;
            return new Vector2((world.x - r.x) / r.width, 1 - (world.z - r.y) / r.height);
        }

        private void Update()
        {
            if (IsOpen) UpdateMap();
            UpdatePin();
        }

        private void UpdateMap()
        {
            var sim = boot.Ctx.Sim;
            var c = city.City;
            markers.Clear();
            foreach (var v in city.Venues)
            {
                bool mine = sim.State.Businesses.ContainsKey(v.BusinessId);
                markers.Add(new MapMarker { Uv = ToUv(v.transform.position), Kind = mine ? MapMarkerKind.MyBusiness : MapMarkerKind.ClosedVenue });
            }
            if (garage != null)
                foreach (var v in garage.Vehicles)
                    if (v.gameObject.activeInHierarchy && v != garage.Driving)
                        markers.Add(new MapMarker { Uv = ToUv(v.transform.position), Kind = MapMarkerKind.Vehicle });

            names.Clear();
            foreach (var d in c.DistrictDefs) names.Add((DistrictCenter(d.Index), Loc.T("district." + d.Id)));
            View.SetDistrictNames(names);

            var pad = Gamepad.current;
            if (pad != null)
            {
                var stick = pad.leftStick.ReadValue();
                if (stick.sqrMagnitude > 0.04f) { padCursor = true; cursor += new Vector2(stick.x, -stick.y) * 0.6f * Time.unscaledDeltaTime; }
                cursor = new Vector2(Mathf.Clamp01(cursor.x), Mathf.Clamp01(cursor.y));
                if (pad.buttonSouth.wasPressedThisFrame) SetDestination(cursor);
            }
            var cam = player.Camera.transform;
            View.SetState(markers, ToUv(player.transform.position), cam.eulerAngles.y,
                Destination.HasValue ? ToUv(Destination.Value) : (Vector2?)null, cursor, padCursor);
            var input = boot.Input;
            View.SetTexts(Loc.T("map.title"), Loc.T("map.legend"), Loc.T("map.help", input.MapKey, input.UsingGamepad ? "A" : Loc.T("key.mouseLeft")));
        }

        private Vector2 DistrictCenter(int index)
        {
            var c = city.City;
            float sx = 0, sy = 0;
            int n = 0;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                    if (CityModel.DistrictIndex(c, x, y) == index) { sx += x + 0.5f; sy += y + 0.5f; n++; }
            return n == 0 ? Vector2.zero : new Vector2(sx / n / c.Width, sy / n / c.Height);
        }

        private void UpdatePin()
        {
            if (!Destination.HasValue || IsOpen || boot.Paused) { pin.style.display = DisplayStyle.None; return; }
            var target = Destination.Value;
            var me = player.transform.position;
            float dist = new Vector2(target.x - me.x, target.z - me.z).magnitude;
            if (dist < arriveDistance)
            {
                Destination = null;
                hud.Notify(Loc.T("notif.arrived"));
                sfx.Play(Sfx.Cash);
                pin.style.display = DisplayStyle.None;
                return;
            }
            var world = new Vector3(target.x, me.y + 2f, target.z);
            var cam = player.Camera;
            var sp = cam.WorldToScreenPoint(world);
            bool behind = sp.z <= 0;
            if (behind) sp = -sp;
            // Pegado al borde de la pantalla si queda fuera o detrás.
            float margin = 40;
            sp.x = Mathf.Clamp(sp.x, margin, Screen.width - margin);
            sp.y = Mathf.Clamp(behind ? margin : sp.y, margin, Screen.height - margin);
            var panel = document.rootVisualElement.panel;
            if (panel == null) return;
            var pos = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(sp.x, Screen.height - sp.y));
            pin.style.display = DisplayStyle.Flex;
            pin.style.left = pos.x;
            pin.style.top = pos.y;
            pinLabel.text = Loc.T("map.distance", Mathf.RoundToInt(dist));
        }
    }
}
