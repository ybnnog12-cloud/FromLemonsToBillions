using Lemons.Core.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lemons.Game.Rendering
{
    /// <summary>Aplica las opciones de confort al posproceso: desenfoque de movimiento y reducir destellos (§4).</summary>
    public sealed class PostFxSettings : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private Volume volume;
        [SerializeField] private float bloomNormal = 0.6f;
        [SerializeField] private float bloomReduced = 0.15f;

        private void OnEnable() => boot.SettingsChanged += Apply;
        private void OnDisable() => boot.SettingsChanged -= Apply;

        private void Apply(GameSettings s)
        {
            var profile = volume.profile;
            if (profile.TryGet<MotionBlur>(out var blur)) blur.active = s.MotionBlur;
            if (profile.TryGet<Bloom>(out var bloom)) bloom.intensity.Override(s.ReduceFlashes ? bloomReduced : bloomNormal);
        }
    }
}
