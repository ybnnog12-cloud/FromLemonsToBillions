using UnityEngine;

namespace Lemons.Game.Shop
{
    /// <summary>Un único sistema de partículas de confeti que se mueve a donde haga falta y suelta una ráfaga.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class Confetti : MonoBehaviour
    {
        private static readonly Color[] Colors =
        {
            new Color(1f, 0.85f, 0.15f), new Color(0.3f, 0.75f, 0.95f), new Color(0.95f, 0.35f, 0.45f),
            new Color(0.4f, 0.85f, 0.4f), new Color(1f, 1f, 1f),
        };

        private ParticleSystem ps;

        private void Awake() => ps = GetComponent<ParticleSystem>();

        public void Burst(Vector3 position, int count = 70)
        {
            if (ps == null) ps = GetComponent<ParticleSystem>();
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            transform.position = position;
            for (int i = 0; i < count; i++)
            {
                p.startColor = Colors[i % Colors.Length];
                p.velocity = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(3f, 6f), Random.Range(-2.2f, 2.2f));
                p.position = position;
                p.startSize = Random.Range(0.05f, 0.11f);
                p.rotation3D = new Vector3(Random.Range(0, 360f), Random.Range(0, 360f), Random.Range(0, 360f));
                ps.Emit(p, 1);
            }
        }
    }
}
