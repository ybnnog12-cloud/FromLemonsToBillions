using Lemons.Game.Shop;
using UnityEngine;

namespace Lemons.Game.Stand
{
    /// <summary>
    /// Adorno que aparece cuando alguna estación de un negocio llega a cierto nivel (§16.4: el puesto cambia al
    /// mejorar). Sale de un salto con confeti; si ya se tenía al cargar, está desde el principio.
    /// </summary>
    public sealed class LevelDecor : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private string businessId;
        [SerializeField] private int minLevel = 10;
        [SerializeField] private GameObject visual;
        [SerializeField] private Confetti confetti;

        private float check, pop = -1;
        private Vector3 baseScale;

        public bool Shown => visual.activeSelf;

        private void Start()
        {
            baseScale = visual.transform.localScale;
            visual.SetActive(Reached());
        }

        private bool Reached()
        {
            if (!boot.Ctx.Sim.State.Businesses.TryGetValue(string.IsNullOrEmpty(businessId) ? boot.BusinessId : businessId, out var st)) return false;
            foreach (var s in st.Stations) if (s.Level >= minLevel) return true;
            return false;
        }

        private void Update()
        {
            if (pop >= 0)
            {
                pop += Time.deltaTime;
                float k = Mathf.Clamp01(pop / 0.7f);
                float s = k < 0.45f ? Mathf.SmoothStep(0, 1.3f, k / 0.45f) : 1 + 0.3f * Mathf.Cos((k - 0.45f) / 0.55f * Mathf.PI * 2.5f) * (1 - k);
                visual.transform.localScale = baseScale * s;
                if (k >= 1) { pop = -1; visual.transform.localScale = baseScale; }
            }
            check -= Time.deltaTime;
            if (check > 0) return;
            check = 0.4f;
            if (visual.activeSelf || !Reached()) return;
            visual.SetActive(true);
            visual.transform.localScale = Vector3.zero;
            pop = 0;
            if (confetti != null) confetti.Burst(visual.transform.position + Vector3.up * 0.5f, 60);
        }
    }
}
