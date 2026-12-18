using UnityEngine;

namespace Lemons.Game.Player
{
    /// <summary>Busca lo que el jugador tiene delante, lo resalta y muestra su rótulo (§4).</summary>
    public sealed class Interactor : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private FirstPersonController controller;
        [SerializeField] private float reach = 2.8f;

        public Interactable Current { get; private set; }

        private void Update()
        {
            Interactable found = null;
            if (!controller.Suspended && !boot.Paused)
            {
                var cam = controller.Camera.transform;
                if (Physics.SphereCast(cam.position, 0.12f, cam.forward, out var hit, reach, ~0, QueryTriggerInteraction.Collide))
                    found = hit.collider.GetComponentInParent<Interactable>();
                if (found != null && !found.Available) found = null;
            }
            if (found != Current)
            {
                if (Current != null) Current.Highlight.Set(false);
                Current = found;
                if (Current != null) Current.Highlight.Set(true);
            }
            if (Current == null) return;
            var input = boot.Input;
            if (input.Interact.WasPressedThisFrame()) Current.Interact();
            else if (input.Upgrade.WasPressedThisFrame()) Current.Upgrade();
        }
    }
}
