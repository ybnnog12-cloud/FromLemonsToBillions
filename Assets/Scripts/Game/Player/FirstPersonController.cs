using Lemons.Core.Settings;
using UnityEngine;

namespace Lemons.Game.Player
{
    /// <summary>
    /// Controlador en primera persona (§4): andar 4 m/s, correr 7 m/s, saltar, mirar con ratón o mando,
    /// y las opciones de confort (FOV, balanceo de cabeza, sensibilidad, invertir Y).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private Camera cam;
        [SerializeField] private Transform head;
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float runSpeed = 7f;
        [SerializeField] private float jumpHeight = 1.0f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float mouseDegreesPerPixel = 0.08f;
        [SerializeField] private float bobAmplitude = 0.035f;
        [SerializeField] private float bobFrequency = 1.8f;
        [SerializeField] private float eyeHeight = 1.65f;

        private CharacterController body;
        private float yaw, pitch, verticalSpeed, bobPhase;
        private GameSettings settings = new GameSettings();

        /// <summary>Mientras está suspendido (minijuego, pausa), no se mueve ni mira; otro componente puede mover la cámara.</summary>
        public bool Suspended { get; private set; }
        public Camera Camera => cam;
        public Vector3 Velocity { get; private set; }

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
        }

        private void OnEnable()
        {
            boot.SettingsChanged += Apply;
            boot.PauseChanged += OnPause;
        }

        private void OnDisable()
        {
            boot.SettingsChanged -= Apply;
            boot.PauseChanged -= OnPause;
        }

        private void Start()
        {
            Apply(boot.Ctx.Settings);
            LockCursor(true);
        }

        private void Apply(GameSettings s)
        {
            settings = s;
            cam.fieldOfView = s.FieldOfView;
        }

        private void OnPause(bool paused) => LockCursor(!paused && !Suspended);

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void Suspend(bool suspended)
        {
            Suspended = suspended;
            if (!suspended)
            {
                // Recupera la orientación desde donde haya dejado la cámara quien la movía.
                var e = cam.transform.rotation.eulerAngles;
                yaw = e.y;
                pitch = NormalizePitch(e.x);
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.identity;
                head.localPosition = new Vector3(0, eyeHeight, 0);
                head.localRotation = Quaternion.Euler(pitch, 0, 0);
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                head.rotation = Quaternion.Euler(pitch, yaw, 0);
            }
        }

        /// <summary>Coloca al jugador (para pruebas y para el arranque).</summary>
        public void Teleport(Vector3 position, float newYaw, float newPitch = 0)
        {
            body.enabled = false;
            transform.position = position;
            body.enabled = true;
            yaw = newYaw;
            pitch = newPitch;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            head.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        private void Update()
        {
            if (Suspended || boot.Paused) { Velocity = Vector3.zero; return; }
            var input = boot.Input;

            Vector2 look = input.Look.ReadValue<Vector2>();
            bool pad = input.UsingGamepad;
            float sens = pad ? settings.GamepadSensitivity : settings.MouseSensitivity;
            // Ratón: píxeles por fotograma. Mando: grados por segundo (ya escalados en la acción).
            Vector2 delta = pad ? look * Time.deltaTime * sens : look * mouseDegreesPerPixel * sens;
            yaw += delta.x;
            pitch += (settings.InvertY ? 1 : -1) * delta.y;
            pitch = Mathf.Clamp(pitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            Vector2 move = Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1f);
            float speed = input.Sprint.IsPressed() ? runSpeed : walkSpeed;
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y) * speed;

            if (body.isGrounded)
            {
                verticalSpeed = -2f;
                if (input.Jump.WasPressedThisFrame()) verticalSpeed = Mathf.Sqrt(2f * jumpHeight * -gravity);
            }
            verticalSpeed += gravity * Time.deltaTime;
            Velocity = horizontal + Vector3.up * verticalSpeed;
            body.Move(Velocity * Time.deltaTime);

            // Balanceo de cabeza suave al andar (desactivable, §4).
            float planar = new Vector2(horizontal.x, horizontal.z).magnitude;
            float bob = 0;
            if (settings.HeadBob && body.isGrounded && planar > 0.1f)
            {
                bobPhase += Time.deltaTime * bobFrequency * (planar / walkSpeed) * Mathf.PI * 2;
                bob = Mathf.Sin(bobPhase) * bobAmplitude;
            }
            head.localPosition = new Vector3(0, eyeHeight + bob, 0);
            head.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        private static float NormalizePitch(float x) => x > 180 ? x - 360 : x;
    }
}
