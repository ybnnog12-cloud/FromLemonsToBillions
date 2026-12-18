using System;
using Lemons.Game.Audio;
using Lemons.Game.Input;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.Vehicles
{
    /// <summary>
    /// Los vehículos del jugador (§4): aparecen aparcados al comprarlos, F (RB) para subir y bajar, y se quedan
    /// donde los dejas (salen en el mapa). Mientras conduces, la cámara va en el asiento y miras con el ratón.
    /// </summary>
    public sealed class VehicleGarage : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private VehicleBody[] vehicles = Array.Empty<VehicleBody>();
        [SerializeField] private float reach = 3.5f;
        [SerializeField] private float mouseDegreesPerPixel = 0.08f;

        public VehicleBody Driving { get; private set; }
        public VehicleBody Nearby { get; private set; }
        public VehicleBody[] Vehicles => vehicles;
        public event Action<VehicleBody, bool> DrivingChanged;

        private CharacterController playerBody;
        private float lookYaw, lookPitch;

        private void Awake() => playerBody = player.GetComponent<CharacterController>();

        private void Start()
        {
            foreach (var v in vehicles)
            {
                var def = boot.Ctx.Data.Vehicle(v.VehicleId);
                if (def != null) v.TopSpeed = (float)def.Speed;
            }
            Refresh();
        }

        public bool Owned(VehicleBody v) => boot.Ctx.Sim.State.Vehicles.Contains(v.VehicleId);

        public VehicleBody Find(string id) => Array.Find(vehicles, v => v.VehicleId == id);

        /// <summary>Saca los vehículos comprados (aparcados donde los dejaste).</summary>
        public void Refresh()
        {
            foreach (var v in vehicles)
            {
                bool owned = Owned(v);
                if (v.gameObject.activeSelf != owned) v.gameObject.SetActive(owned);
            }
        }

        public string Prompt(LemonsInput input)
        {
            if (Driving != null) return Driving.Speed < 4f ? Loc.T("prompt.getOff", input.VehicleKey) : null;
            if (Nearby == null) return null;
            return Loc.T("prompt.ride", input.VehicleKey, Loc.T("vehicle." + Nearby.VehicleId));
        }

        private void Update()
        {
            if (Time.frameCount % 15 == 0) Refresh();
            float dt = Time.deltaTime;
            if (boot.Paused) return;
            var input = boot.Input;

            if (Driving == null)
            {
                Nearby = null;
                if (!player.Suspended)
                {
                    float best = reach * reach;
                    foreach (var v in vehicles)
                    {
                        if (!v.gameObject.activeInHierarchy) continue;
                        float d = (v.transform.position - player.transform.position).sqrMagnitude;
                        if (d < best) { best = d; Nearby = v; }
                    }
                    if (Nearby != null && input.Vehicle.WasPressedThisFrame()) Mount(Nearby);
                }
                foreach (var v in vehicles) if (v.gameObject.activeInHierarchy) v.Park(dt);
                return;
            }

            foreach (var v in vehicles) if (v != Driving && v.gameObject.activeInHierarchy) v.Park(dt);
            if (input.Vehicle.WasPressedThisFrame() && Driving.Speed < 4f) { Dismount(); return; }
            if (!input.Player.enabled) { Driving.Park(dt); FollowCamera(); return; }

            Driving.Drive(input.Move.ReadValue<Vector2>(), input.Sprint.IsPressed(), dt);
            // El jugador viaja con el vehículo (sin cuerpo físico para no chocar con él).
            player.transform.position = Driving.transform.position;

            Vector2 look = input.Look.ReadValue<Vector2>();
            var settings = boot.Ctx.Settings;
            bool pad = input.UsingGamepad;
            Vector2 delta = pad ? look * dt * settings.GamepadSensitivity : look * mouseDegreesPerPixel * settings.MouseSensitivity;
            lookYaw = Mathf.Clamp(lookYaw + delta.x, -110f, 110f);
            lookPitch = Mathf.Clamp(lookPitch + (settings.InvertY ? 1 : -1) * delta.y, -40f, 50f);
            // Sin mover el ratón, la mirada vuelve poco a poco al frente.
            if (delta.sqrMagnitude < 0.0001f) lookYaw = Mathf.Lerp(lookYaw, 0, dt * 1.5f);
            FollowCamera();
        }

        private void FollowCamera()
        {
            var cam = player.Camera.transform;
            var seat = Driving.Seat != null ? Driving.Seat : Driving.transform;
            cam.SetPositionAndRotation(seat.position, Quaternion.Euler(lookPitch, Driving.transform.eulerAngles.y + lookYaw, 0));
        }

        public void Mount(VehicleBody v)
        {
            if (Driving != null || v == null) return;
            Driving = v;
            lookYaw = 0;
            lookPitch = 5f;
            player.Suspend(true);
            playerBody.enabled = false;
            sfx.Play(Sfx.Click);
            FollowCamera();
            DrivingChanged?.Invoke(v, true);
        }

        public void Dismount()
        {
            if (Driving == null) return;
            var v = Driving;
            v.Stop();
            Driving = null;
            Vector3 spot = FreeSpotBeside(v);
            player.Suspend(false);
            player.Teleport(spot, v.transform.eulerAngles.y);
            sfx.Play(Sfx.Click);
            DrivingChanged?.Invoke(v, false);
        }

        /// <summary>Un hueco libre a la izquierda, a la derecha o detrás del vehículo.</summary>
        private static Vector3 FreeSpotBeside(VehicleBody v)
        {
            var t = v.transform;
            Vector3[] tries = { -t.right * 1.8f, t.right * 1.8f, -t.forward * 3f, t.forward * 3f, -t.right * 3f, t.right * 3f };
            foreach (var o in tries)
            {
                var p = t.position + o;
                if (!Physics.CheckCapsule(p + Vector3.up * 0.65f, p + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                    return p + Vector3.up * 0.1f;
            }
            return t.position + Vector3.up * 2.2f;
        }
    }
}
