using Lemons.Core.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lemons.Game.Rendering
{
    /// <summary>
    /// Aplica los ajustes gráficos: desenfoque de movimiento y reducir destellos (§4) y la calidad
    /// (Bajo, Medio, Alto). La calidad se aplica sobre una copia del asset de URP para no tocar el del proyecto.
    /// </summary>
    public sealed class PostFxSettings : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private Volume volume;
        [SerializeField] private float bloomNormal = 0.6f;
        [SerializeField] private float bloomReduced = 0.15f;

        private RenderPipelineAsset original;
        private UniversalRenderPipelineAsset runtime;
        private bool swapped;

        /// <summary>Calidad aplicada ahora mismo (para los tests y las capturas).</summary>
        public GraphicsQuality Current { get; private set; } = GraphicsQuality.High;

        private void OnEnable() => boot.SettingsChanged += Apply;
        private void OnDisable() => boot.SettingsChanged -= Apply;

        private void OnDestroy()
        {
            if (swapped) QualitySettings.renderPipeline = original;
            if (runtime != null) Destroy(runtime);
        }

        private void Apply(GameSettings s)
        {
            var profile = volume.profile;
            if (profile.TryGet<MotionBlur>(out var blur)) blur.active = s.MotionBlur;
            var q = s.ResolveGraphics(GameSettings.IsWeakGpu(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize));
            if (profile.TryGet<Bloom>(out var bloom))
            {
                bloom.intensity.Override(s.ReduceFlashes ? bloomReduced : bloomNormal);
                // El resplandor es lo más caro del posproceso en gráficas integradas: fuera en Bajo.
                bloom.active = q != GraphicsQuality.Low;
            }
            ApplyQuality(q);
        }

        private void ApplyQuality(GraphicsQuality q)
        {
            Current = q;
            if (runtime == null)
            {
                var src = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (src == null) return;
                original = QualitySettings.renderPipeline;
                runtime = Instantiate(src);
                runtime.name = src.name + " (runtime)";
                QualitySettings.renderPipeline = runtime;
                swapped = true;
            }
            switch (q)
            {
                case GraphicsQuality.Low:
                    runtime.renderScale = 0.75f;
                    runtime.shadowDistance = 30f;
                    runtime.shadowCascadeCount = 2;
                    runtime.mainLightShadowmapResolution = 1024;
                    runtime.msaaSampleCount = 1;
                    break;
                case GraphicsQuality.Medium:
                    runtime.renderScale = 0.9f;
                    runtime.shadowDistance = 40f;
                    runtime.shadowCascadeCount = 2;
                    runtime.mainLightShadowmapResolution = 2048;
                    runtime.msaaSampleCount = 1;
                    break;
                default:
                    runtime.renderScale = 1f;
                    runtime.shadowDistance = 60f;
                    runtime.shadowCascadeCount = 4;
                    runtime.mainLightShadowmapResolution = 2048;
                    runtime.msaaSampleCount = 2;
                    break;
            }
            var cam = Camera.main;
            if (cam != null)
            {
                // En Bajo, menos distancia de dibujado (la niebla ya tapa lo lejano).
                cam.farClipPlane = q == GraphicsQuality.Low ? 240f : 320f;
            }
        }
    }
}
