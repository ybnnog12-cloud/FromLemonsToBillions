using Lemons.Core.Settings;
using Lemons.Game.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.Game.Rendering
{
    /// <summary>
    /// Aplica los ajustes de pantalla y sonido: pantalla completa, sincronía vertical, escala de la interfaz
    /// (§14.2, 75-150 %) y volúmenes general, de efectos y de voces.
    /// </summary>
    public sealed class DisplaySettings : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private UIDocument document;
        [SerializeField] private SfxPlayer sfx;

        private float baseScale = -1f;

        private void OnEnable() => boot.SettingsChanged += Apply;
        private void OnDisable() => boot.SettingsChanged -= Apply;

        private void OnDestroy()
        {
            // El PanelSettings es un asset: se deja como estaba (en el editor se guardaría el cambio).
            if (baseScale > 0 && document != null && document.panelSettings != null) document.panelSettings.scale = baseScale;
        }

        private void Apply(GameSettings s)
        {
            AudioListener.volume = s.MasterVolume;
            if (sfx != null) sfx.SetVolumes(s.SfxVolume, s.VoiceVolume);
            QualitySettings.vSyncCount = s.VSync ? 1 : 0;
            // Sin sincronía, un tope razonable para no calentar el equipo en los menús.
            Application.targetFrameRate = s.VSync ? -1 : 144;
            if (!Application.isEditor)
            {
                var mode = s.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (Screen.fullScreenMode != mode)
                {
                    if (s.Fullscreen) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, mode);
                    else Screen.SetResolution(Mathf.Min(1600, Display.main.systemWidth * 4 / 5), Mathf.Min(900, Display.main.systemHeight * 4 / 5), mode);
                }
            }
            if (document != null && document.panelSettings != null)
            {
                if (baseScale < 0) baseScale = document.panelSettings.scale;
                document.panelSettings.scale = baseScale * s.UiScale;
            }
        }
    }
}
