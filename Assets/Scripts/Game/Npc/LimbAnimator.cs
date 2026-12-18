using UnityEngine;

namespace Lemons.Game.Npc
{
    public enum LimbPose { Idle, Work, Cheer, Angry }

    /// <summary>
    /// Animación procedural de piernas y brazos para los muñecos cabezones (§16.3): piernas y brazos cuelgan de
    /// caderas y hombros, y se balancean al andar. Encima, una postura: trabajar (brazos que van y vienen sobre el
    /// mostrador), celebrar (brazos arriba) o enfadarse (pisotones y puños). La velocidad sale del propio movimiento.
    /// </summary>
    public sealed class LimbAnimator : MonoBehaviour
    {
        [SerializeField] private Transform hipL, hipR, shoulderL, shoulderR;
        [SerializeField] private float armSpread = 10f;

        public LimbPose Pose { get; set; }

        private Vector3 last;
        private float phase, speed, workPhase;
        private float seed;

        private void OnEnable()
        {
            last = transform.position;
            seed = Random.value * 10f;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            var moved = transform.position - last;
            last = transform.position;
            moved.y = 0;
            // Velocidad suavizada para que no tiemble al frenar.
            speed = Mathf.Lerp(speed, moved.magnitude / dt, dt * 8f);
            float walk = Mathf.Clamp01(speed / 1.4f);
            phase += dt * (4f + speed * 4.5f);
            workPhase += dt * 9f;

            float legSwing = Mathf.Sin(phase) * 32f * walk;
            float armSwing = -Mathf.Sin(phase) * 26f * walk;
            float t = Time.time + seed;

            Quaternion l, r, al, ar;
            l = Quaternion.Euler(legSwing, 0, 0);
            r = Quaternion.Euler(-legSwing, 0, 0);
            float breathe = Mathf.Sin(t * 1.7f) * 3f;
            al = Quaternion.Euler(armSwing, 0, -armSpread - breathe);
            ar = Quaternion.Euler(-armSwing, 0, armSpread + breathe);

            switch (Pose)
            {
                case LimbPose.Work when walk < 0.3f:
                    // Brazos hacia el mostrador, alternando como quien prepara pedidos.
                    al = Quaternion.Euler(-55 + Mathf.Sin(workPhase) * 20f, 0, -6);
                    ar = Quaternion.Euler(-55 - Mathf.Sin(workPhase) * 20f, 0, 6);
                    break;
                case LimbPose.Cheer:
                    // Brazos arriba saludando (los huelguistas, con más rabia que alegría).
                    al = Quaternion.Euler(0, 0, -150 + Mathf.Sin(t * 8f) * 18f);
                    ar = Quaternion.Euler(0, 0, 150 - Mathf.Sin(t * 8f + 1f) * 18f);
                    if (walk < 0.3f)
                    {
                        float hop = Mathf.Max(0, Mathf.Sin(t * 8f)) * 8f;
                        l = Quaternion.Euler(-hop, 0, 0);
                        r = Quaternion.Euler(-hop, 0, 0);
                    }
                    break;
                case LimbPose.Angry:
                    // Puños delante agitándose y pisotones.
                    al = Quaternion.Euler(-70 + Mathf.Sin(t * 22f) * 12f, 0, -15);
                    ar = Quaternion.Euler(-70 + Mathf.Sin(t * 22f + 2f) * 12f, 0, 15);
                    float stomp = Mathf.Max(0, Mathf.Sin(t * 10f)) * 22f;
                    l = Quaternion.Euler(legSwing * 1.4f - stomp, 0, 0);
                    r = Quaternion.Euler(-legSwing * 1.4f - (22f - stomp) * (walk < 0.3f ? 1 : 0), 0, 0);
                    break;
            }

            float k = 1 - Mathf.Exp(-dt * 14f);
            Set(hipL, l, k);
            Set(hipR, r, k);
            Set(shoulderL, al, k);
            Set(shoulderR, ar, k);
        }

        private static void Set(Transform t, Quaternion q, float k)
        {
            if (t != null) t.localRotation = Quaternion.Slerp(t.localRotation, q, k);
        }
    }
}
