using UnityEngine;

namespace Lemons.Game.Rendering
{
    /// <summary>Gira sobre su eje vertical y flota un poco (el limón gigante del puesto, carteles...).</summary>
    public sealed class Spinner : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 60f;
        [SerializeField] private float bob = 0.08f;

        private Vector3 basePos;

        private void Awake() => basePos = transform.localPosition;

        private void Update()
        {
            transform.localRotation = Quaternion.Euler(0, Time.time * degreesPerSecond, 0);
            transform.localPosition = basePos + Vector3.up * Mathf.Sin(Time.time * 2f) * bob;
        }
    }
}
