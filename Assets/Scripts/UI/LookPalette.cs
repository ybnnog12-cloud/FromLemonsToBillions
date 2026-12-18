using UnityEngine;

namespace Lemons.UI
{
    /// <summary>
    /// Colores de piel, pelo y ropa a partir de la semilla de aspecto de un personaje.
    /// Lo usan la cara del panel y el muñeco 3D, así el empleado se reconoce en los dos sitios.
    /// </summary>
    public static class LookPalette
    {
        public static readonly Color[] Skins =
        {
            new Color(1f, 0.85f, 0.72f), new Color(0.88f, 0.67f, 0.5f), new Color(0.65f, 0.45f, 0.32f), new Color(0.45f, 0.3f, 0.2f),
        };
        public static readonly Color[] Hairs =
        {
            new Color(0.15f, 0.12f, 0.1f), new Color(0.45f, 0.28f, 0.15f), new Color(0.9f, 0.78f, 0.45f),
            new Color(0.75f, 0.75f, 0.75f), new Color(0.7f, 0.25f, 0.12f),
        };
        public static readonly Color[] Shirts =
        {
            new Color(0.16f, 0.6f, 0.68f), new Color(0.95f, 0.45f, 0.3f), new Color(0.55f, 0.4f, 0.75f),
            new Color(0.3f, 0.6f, 0.35f), new Color(0.95f, 0.6f, 0.75f), new Color(0.25f, 0.35f, 0.6f),
        };

        private static int Part(int look, int shift, int count) => (int)(((uint)look >> shift) % (uint)count);
        public static Color Skin(int look) => Skins[Part(look, 0, Skins.Length)];
        public static Color Hair(int look) => Hairs[Part(look, 5, Hairs.Length)];
        public static Color Shirt(int look) => Shirts[Part(look, 10, Shirts.Length)];
        /// <summary>Peinado: 0 corto, 1 moño, 2 calvo con patillas, 3 flequillo.</summary>
        public static int HairStyle(int look) => Part(look, 15, 4);
    }
}
