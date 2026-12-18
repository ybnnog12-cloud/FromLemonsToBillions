using UnityEngine;

namespace Lemons.Game.Player
{
    public enum HandsMode { Idle, Squeeze, Squeezing, Stir, Stirring, Serve }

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
        private float t, celebrate;

        private void Awake()
        {
            leftRest = left.localPosition;
            rightRest = right.localPosition;
        }

        public void SetMode(HandsMode m) => mode = m;
        public void Celebrate() => celebrate = 0.5f;

        private void LateUpdate()
        {
            t += Time.deltaTime;
            celebrate = Mathf.Max(0, celebrate - Time.deltaTime);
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
            }
            if (celebrate > 0) r += new Vector3(0, Mathf.Sin(celebrate * Mathf.PI * 2) * 0.05f, 0.08f * celebrate);
            left.localPosition = Vector3.Lerp(left.localPosition, l, Time.deltaTime * 14f);
            right.localPosition = Vector3.Lerp(right.localPosition, r, Time.deltaTime * 14f);
            left.localRotation = Quaternion.Slerp(left.localRotation, lr, Time.deltaTime * 14f);
            right.localRotation = Quaternion.Slerp(right.localRotation, rr, Time.deltaTime * 14f);
        }
    }
}
