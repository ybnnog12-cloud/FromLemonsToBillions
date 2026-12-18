using UnityEngine;

namespace Lemons.Game.Rendering
{
    /// <summary>Resalta un objeto interactuable con contorno blanco más grueso (§4).</summary>
    public sealed class OutlineHighlight : MonoBehaviour
    {
        private static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineWidth = Shader.PropertyToID("_OutlineWidth");

        [SerializeField] private Color highlightColor = Color.white;
        [SerializeField] private float highlightWidth = 3.5f;

        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        public bool IsOn { get; private set; }

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        public void Set(bool on)
        {
            if (on == IsOn || renderers == null) return;
            IsOn = on;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (on)
                {
                    r.GetPropertyBlock(block);
                    block.SetColor(OutlineColor, highlightColor);
                    block.SetFloat(OutlineWidth, highlightWidth);
                    r.SetPropertyBlock(block);
                }
                else r.SetPropertyBlock(null);
            }
        }
    }
}
