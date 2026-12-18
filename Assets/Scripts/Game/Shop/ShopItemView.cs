using Lemons.Core.Events;
using Lemons.Game.Audio;
using UnityEngine;

namespace Lemons.Game.Shop
{
    /// <summary>
    /// Un artículo comprado en su sitio del mundo (el local o tus manos). Antes de comprarlo no está; al comprarlo
    /// "sale": espera a que lo tengas a la vista y aparece de un salto con rebote y confeti (§11.3).
    /// </summary>
    public sealed class ShopItemView : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private string itemId;
        [SerializeField] private GameObject visual;
        [SerializeField] private Confetti confetti;
        [SerializeField] private SfxPlayer sfx;
        /// <summary>En las manos se ve al momento; en un local, cuando el jugador mira hacia él.</summary>
        [SerializeField] private bool immediate;
        /// <summary>Opcional: en vez de un objeto nuevo, cambia el color de estas piezas (los guantes).</summary>
        [SerializeField] private Renderer[] tintRenderers;
        [SerializeField] private Color tint = Color.white;

        private const float PopSeconds = 0.75f;
        private const float SeeDistance = 40f;

        private bool pending;
        private float pop = -1;
        private Vector3 baseScale = Vector3.one;
        private Vector3 basePos;
        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public string ItemId => itemId;
        /// <summary>Ya está a la vista en el mundo (comprado y aparecido).</summary>
        public bool Shown { get; private set; }
        /// <summary>Comprado pero aún esperando a que lo mires.</summary>
        public bool Pending => pending;

        private void Start()
        {
            if (visual != null)
            {
                baseScale = visual.transform.localScale;
                basePos = visual.transform.localPosition;
            }
            bool owned = boot.Ctx.Sim.State.OwnedItems.Contains(itemId);
            Show(owned, false);
            boot.Ctx.Sim.Events.Subscribe<ShopItemBoughtEvent>(OnBought);
        }

        private void OnDestroy()
        {
            if (boot != null && boot.Ctx != null) boot.Ctx.Sim.Events.Unsubscribe<ShopItemBoughtEvent>(OnBought);
        }

        private void OnBought(ShopItemBoughtEvent e)
        {
            if (e.ItemId == itemId) pending = true;
        }

        private void Update()
        {
            if (pending && (immediate || InView()))
            {
                pending = false;
                Show(true, true);
            }
            if (pop < 0 || visual == null) return;
            pop += Time.deltaTime;
            float k = Mathf.Clamp01(pop / PopSeconds);
            // Sale de la nada, se pasa de tamaño y rebota hasta quedarse quieto.
            float s = k < 0.45f ? Mathf.SmoothStep(0, 1.3f, k / 0.45f) : 1 + 0.3f * Mathf.Cos((k - 0.45f) / 0.55f * Mathf.PI * 2.5f) * (1 - k);
            float jump = Mathf.Sin(k * Mathf.PI) * 0.5f * (immediate ? 0.1f : 1f);
            visual.transform.localScale = baseScale * s;
            visual.transform.localPosition = basePos + Vector3.up * jump;
            visual.transform.localRotation = Quaternion.Euler(0, (1 - k) * 360f, 0);
            if (k >= 1)
            {
                pop = -1;
                visual.transform.localScale = baseScale;
                visual.transform.localPosition = basePos;
                visual.transform.localRotation = Quaternion.identity;
            }
        }

        private bool InView()
        {
            var cam = Camera.main;
            if (cam == null) return true;
            var to = transform.position - cam.transform.position;
            return to.magnitude < SeeDistance && Vector3.Dot(cam.transform.forward, to.normalized) > 0.6f;
        }

        /// <summary>Para pruebas y capturas: aparece ya, sin esperar a que se mire.</summary>
        public void ForceShow() { pending = false; Show(true, true); }

        private void Show(bool on, bool animate)
        {
            Shown = on;
            if (visual != null)
            {
                visual.SetActive(on);
                if (on && animate)
                {
                    pop = 0;
                    visual.transform.localScale = Vector3.zero;
                }
            }
            if (tintRenderers != null && tintRenderers.Length > 0)
            {
                block ??= new MaterialPropertyBlock();
                foreach (var r in tintRenderers)
                {
                    if (r == null) continue;
                    if (on) { r.GetPropertyBlock(block); block.SetColor(BaseColor, tint); r.SetPropertyBlock(block); }
                    else r.SetPropertyBlock(null);
                }
            }
            if (on && animate)
            {
                if (confetti != null) confetti.Burst(transform.position + Vector3.up * (immediate ? 0.1f : 1f), immediate ? 25 : 80);
                if (sfx != null) sfx.Play(Sfx.Upgrade);
            }
        }
    }
}
