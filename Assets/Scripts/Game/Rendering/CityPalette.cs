using UnityEngine;

namespace Lemons.Game.Rendering
{
    /// <summary>Paleta de una ciudad (§16.1). La de Villalimón la genera el builder.</summary>
    [CreateAssetMenu(menuName = "Lemons/City Palette")]
    public sealed class CityPalette : ScriptableObject
    {
        public Color skyTop = new Color(0.33f, 0.72f, 0.86f);
        public Color skyHorizon = new Color(0.86f, 0.95f, 0.93f);
        public Color fog = new Color(0.8f, 0.92f, 0.92f);
        public Color sun = new Color(1f, 0.95f, 0.82f);
        public Color ambient = new Color(0.62f, 0.72f, 0.8f);
        public Color shadowTint = new Color(0.55f, 0.52f, 0.78f);
        public Color[] facades = { new Color(0.98f, 0.97f, 0.92f), new Color(0.99f, 0.86f, 0.38f), new Color(0.4f, 0.8f, 0.78f), new Color(0.97f, 0.7f, 0.55f) };
        public Color[] accents = { new Color(0.16f, 0.6f, 0.68f), new Color(0.95f, 0.45f, 0.3f), new Color(1f, 0.83f, 0.15f) };
        public Color ground = new Color(0.86f, 0.8f, 0.66f);
        public Color road = new Color(0.36f, 0.37f, 0.42f);
        public Color sidewalk = new Color(0.82f, 0.8f, 0.76f);
        public Color grass = new Color(0.5f, 0.78f, 0.4f);
        public Color sea = new Color(0.2f, 0.65f, 0.75f);
    }
}
