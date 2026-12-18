using UnityEngine;

namespace Lemons.Game
{
    /// <summary>Escena de arranque de M0: muestra "Hola, limón". Texto provisional hasta M5 (Localization).</summary>
    public sealed class HelloLemon : MonoBehaviour
    {
        [SerializeField] private string message = "Hola, limón";

        private void Start() => Debug.Log("[Lemons] Arranque correcto: " + message);

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 48, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = new Color(1f, 0.87f, 0.1f);
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), message, style);
        }
    }
}
