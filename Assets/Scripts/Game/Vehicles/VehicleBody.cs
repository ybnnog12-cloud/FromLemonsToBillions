using UnityEngine;

namespace Lemons.Game.Vehicles
{
    /// <summary>
    /// Un vehículo arcade (§4): acelera con W, frena y da marcha atrás con S, gira con A/D o el stick, y Mayús da
    /// un acelerón. Sin daños: choca y se para. La velocidad punta sale de vehicles.json.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class VehicleBody : MonoBehaviour
    {
        [SerializeField] private string vehicleId;
        [SerializeField] private Transform seat;
        [SerializeField] private Transform[] wheels;
        [SerializeField] private Transform tilt;
        [SerializeField] private float acceleration = 9f;
        [SerializeField] private float brake = 18f;
        [SerializeField] private float turnDegreesPerSecond = 95f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float wheelRadius = 0.3f;
        [SerializeField] private float leanDegrees = 10f;

        private CharacterController body;
        private float speed, verticalSpeed, steerVisual;

        public string VehicleId => vehicleId;
        public Transform Seat => seat;
        public float Speed => speed;
        public Vector3 Velocity => transform.forward * speed;
        public float TopSpeed { get; set; } = 11f;

        private void Awake() => body = GetComponent<CharacterController>();

        /// <summary>Un paso de conducción con la entrada de este fotograma (x giro, y acelerador).</summary>
        public void Drive(Vector2 input, bool boost, float dt)
        {
            float top = TopSpeed * (boost ? 1.15f : 1f);
            float throttle = Mathf.Clamp(input.y, -1, 1);
            if (throttle > 0.05f) speed = Mathf.MoveTowards(speed, top * throttle, acceleration * dt);
            else if (throttle < -0.05f) speed = Mathf.MoveTowards(speed, speed > 0.5f ? 0 : -top * 0.35f, (speed > 0.5f ? brake : acceleration) * dt);
            else speed = Mathf.MoveTowards(speed, 0, acceleration * 0.6f * dt);

            // Gira más fácil despacio que a tope (sensación arcade estable).
            float steerFactor = Mathf.Clamp01(Mathf.Abs(speed) / 3f) * Mathf.Lerp(1f, 0.55f, Mathf.Abs(speed) / Mathf.Max(1, top));
            float turn = input.x * turnDegreesPerSecond * steerFactor * Mathf.Sign(speed == 0 ? 1 : speed) * dt;
            transform.Rotate(0, turn, 0, Space.World);
            steerVisual = Mathf.Lerp(steerVisual, input.x * steerFactor, dt * 6f);

            if (body.isGrounded) verticalSpeed = -2f;
            verticalSpeed += gravity * dt;
            var before = transform.position;
            body.Move((transform.forward * speed + Vector3.up * verticalSpeed) * dt);
            // Si ha chocado contra algo, la velocidad real baja: sin daños, solo un frenazo.
            var moved = transform.position - before;
            moved.y = 0;
            float real = moved.magnitude / Mathf.Max(dt, 1e-4f);
            if (Mathf.Abs(speed) > 1f && real < Mathf.Abs(speed) * 0.35f) speed *= 0.5f;
            Animate(dt);
        }

        /// <summary>Aparcado: cae al suelo y se queda quieto.</summary>
        public void Park(float dt)
        {
            speed = Mathf.MoveTowards(speed, 0, brake * dt);
            if (body.isGrounded) verticalSpeed = -2f;
            verticalSpeed += gravity * dt;
            if (body.enabled) body.Move((transform.forward * speed + Vector3.up * verticalSpeed) * dt);
            steerVisual = Mathf.Lerp(steerVisual, 0, dt * 4f);
            Animate(dt);
        }

        public void Stop() => speed = 0;

        private void Animate(float dt)
        {
            if (wheels != null)
                foreach (var w in wheels)
                    if (w != null) w.Rotate(speed * dt / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg, 0, 0, Space.Self);
            if (tilt != null) tilt.localRotation = Quaternion.Euler(0, 0, -steerVisual * leanDegrees);
        }

        /// <summary>Coloca el vehículo (pruebas y aparcar).</summary>
        public void Place(Vector3 position, float yaw)
        {
            body.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            body.enabled = true;
            speed = 0;
        }
    }
}
