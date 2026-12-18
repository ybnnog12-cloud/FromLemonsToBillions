using UnityEngine;

namespace Lemons.Game.Player
{
    public enum HandsMode { Idle, Squeeze, Squeezing, Stir, Stirring, Serve, Tap, Scrub, Scrubbing, Draw, Drawing, Pull, Pulling }

    /// <summary>
    /// Manos con guantes amarillo limón en primera persona (§4), animadas por código según lo que se esté haciendo.
    /// </summary>
    public sealed class FirstPersonHands : MonoBehaviour
    {
        [SerializeField] private Transform left;
        [SerializeField] private Transform right;
        [SerializeField] private FirstPersonController controller;

        private HandsMode mode = HandsMode.Idle;
        private Vector3 leftRest, rightRest;
        private float t, celebrate, poke;

        private void Awake()
        {
            leftRest = left.localPosition;
            rightRest = right.localPosition;
        }

        public void SetMode(HandsMode m) => mode = m;
        public void Celebrate() => celebrate = 0.5f;
        /// <summary>Golpecito rápido hacia delante (añadir un ingrediente, parar la ruleta...).</summary>
        public void Poke() => poke = 0.22f;

        private void LateUpdate()
        {
            t += Time.deltaTime;
            celebrate = Mathf.Max(0, celebrate - Time.deltaTime);
            poke = Mathf.Max(0, poke - Time.deltaTime);
            Vector3 l = leftRest, r = rightRest;
            Quaternion lr = Quaternion.identity, rr = Quaternion.identity;

            float speed = controller != null ? new Vector2(controller.Velocity.x, controller.Velocity.z).magnitude : 0;
            switch (mode)
            {
                case HandsMode.Idle:
                    float sway = Mathf.Sin(t * (speed > 0.1f ? 9f : 1.5f)) * (speed > 0.1f ? 0.02f : 0.006f);
                    l += new Vector3(0, sway, 0);
                    r += new Vector3(0, -sway, 0);
                    break;
                case HandsMode.Squeeze:
                case HandsMode.Squeezing:
                    // Las dos manos aprietan el limón en el centro.
                    float press = mode == HandsMode.Squeezing ? 0.03f + Mathf.Abs(Mathf.Sin(t * 14f)) * 0.03f : 0;
                    l = new Vector3(-0.09f, -0.2f - press, 0.45f);
                    r = new Vector3(0.09f, -0.2f - press, 0.45f);
                    lr = Quaternion.Euler(0, 0, -25);
                    rr = Quaternion.Euler(0, 0, 25);
                    break;
                case HandsMode.Stir:
                case HandsMode.Stirring:
                    float a = mode == HandsMode.Stirring ? t * 14f : 0;
                    r = new Vector3(0.12f + Mathf.Cos(a) * 0.04f, -0.22f, 0.5f + Mathf.Sin(a) * 0.04f);
                    break;
                case HandsMode.Serve:
                    r = new Vector3(0.05f, -0.18f, 0.55f + Mathf.Sin(t * 4f) * 0.01f);
                    break;
                case HandsMode.Tap:
                    // Mano derecha lista sobre los ingredientes; la izquierda sujeta la tortilla.
                    r = new Vector3(0.12f, -0.17f, 0.5f);
                    l = new Vector3(-0.14f, -0.26f, 0.48f);
                    lr = Quaternion.Euler(0, 0, -70);
                    break;
                case HandsMode.Scrub:
                case HandsMode.Scrubbing:
                    float s = mode == HandsMode.Scrubbing ? t * 16f : 0;
                    r = new Vector3(0.1f + Mathf.Cos(s) * 0.07f, -0.2f + Mathf.Sin(s) * 0.05f, 0.5f);
                    rr = Quaternion.Euler(0, 0, Mathf.Sin(s) * 15f);
                    break;
                case HandsMode.Draw:
                case HandsMode.Drawing:
                    float dd = mode == HandsMode.Drawing ? t * 9f : 0;
                    r = new Vector3(0.08f + Mathf.Cos(dd) * 0.025f, -0.22f, 0.52f + Mathf.Sin(dd) * 0.025f);
                    l = new Vector3(-0.1f, -0.28f, 0.47f);
                    rr = Quaternion.Euler(-20, 0, 10);
                    break;
                case HandsMode.Pull:
                case HandsMode.Pulling:
                    float pull = mode == HandsMode.Pulling ? 0.08f + Mathf.Abs(Mathf.Sin(t * 10f)) * 0.03f : 0;
                    l = new Vector3(-0.2f, -0.24f, 0.5f - pull);
                    r = new Vector3(0.2f, -0.24f, 0.5f - pull);
                    lr = Quaternion.Euler(20, 0, -10);
                    rr = Quaternion.Euler(20, 0, 10);
                    break;
            }
            if (celebrate > 0) r += new Vector3(0, Mathf.Sin(celebrate * Mathf.PI * 2) * 0.05f, 0.08f * celebrate);
            if (poke > 0) r += new Vector3(0, -0.04f, 0.1f) * Mathf.Sin(poke / 0.22f * Mathf.PI);
            left.localPosition = Vector3.Lerp(left.localPosition, l, Time.deltaTime * 14f);
            right.localPosition = Vector3.Lerp(right.localPosition, r, Time.deltaTime * 14f);
            left.localRotation = Quaternion.Slerp(left.localRotation, lr, Time.deltaTime * 14f);
            right.localRotation = Quaternion.Slerp(right.localRotation, rr, Time.deltaTime * 14f);
        }
    }
}
