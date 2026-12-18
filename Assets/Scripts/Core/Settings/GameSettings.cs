using System;
using Lemons.Core.Format;

namespace Lemons.Core.Settings
{
    public enum CrosshairShape { Dot = 0, Cross = 1, Circle = 2, None = 3 }

    /// <summary>Calidad gráfica. Bajo está pensado para gráficas integradas (≥ 30 FPS en la calle del puesto).</summary>
    public enum GraphicsQuality { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// Ajustes del jugador, incluidas las opciones de confort obligatorias de §4.
    /// Los rangos vienen del diseño (no son balance), por eso viven aquí y no en JSON.
    /// </summary>
    public sealed class GameSettings
    {
        public const float FovMin = 60f, FovMax = 110f;
        public const float SensitivityMin = 0.1f, SensitivityMax = 5f;
        public const float CrosshairSizeMin = 0.5f, CrosshairSizeMax = 2f;
        public const float UiScaleMin = 0.75f, UiScaleMax = 1.5f;
        public const int CurrentVersion = 2;

        public int Version { get; set; } = CurrentVersion;
        public float FieldOfView { get; set; } = 75f;
        public bool HeadBob { get; set; } = true;
        public float MouseSensitivity { get; set; } = 1f;
        public float GamepadSensitivity { get; set; } = 1f;
        public bool InvertY { get; set; }
        public float CrosshairSize { get; set; } = 1f;
        public CrosshairShape Crosshair { get; set; } = CrosshairShape.Dot;
        /// <summary>Desenfoque de movimiento: desactivado por defecto (§4, §16.1).</summary>
        public bool MotionBlur { get; set; }
        public bool ReduceFlashes { get; set; }
        /// <summary>Null = el idioma del sistema (español si es español, si no inglés).</summary>
        public Language? Language { get; set; }
        /// <summary>Null = automático: Bajo en gráficas integradas o con poca memoria, Alto en el resto.</summary>
        public GraphicsQuality? Graphics { get; set; }
        /// <summary>Volúmenes 0-1: general, efectos y voces (galimatías).</summary>
        public float MasterVolume { get; set; } = 1f;
        public float SfxVolume { get; set; } = 1f;
        public float VoiceVolume { get; set; } = 1f;
        /// <summary>Escala de la interfaz (§14.2: 75-150 %).</summary>
        public float UiScale { get; set; } = 1f;
        public bool Fullscreen { get; set; } = true;
        public bool VSync { get; set; } = true;

        /// <summary>Corrige valores fuera de rango (archivo editado a mano o de otra versión).</summary>
        public GameSettings Sanitize()
        {
            FieldOfView = Clamp(FieldOfView, FovMin, FovMax, 75f);
            MouseSensitivity = Clamp(MouseSensitivity, SensitivityMin, SensitivityMax, 1f);
            GamepadSensitivity = Clamp(GamepadSensitivity, SensitivityMin, SensitivityMax, 1f);
            CrosshairSize = Clamp(CrosshairSize, CrosshairSizeMin, CrosshairSizeMax, 1f);
            MasterVolume = Clamp(MasterVolume, 0f, 1f, 1f);
            SfxVolume = Clamp(SfxVolume, 0f, 1f, 1f);
            VoiceVolume = Clamp(VoiceVolume, 0f, 1f, 1f);
            UiScale = Clamp(UiScale, UiScaleMin, UiScaleMax, 1f);
            if (!Enum.IsDefined(typeof(CrosshairShape), Crosshair)) Crosshair = CrosshairShape.Dot;
            if (Language.HasValue && !Enum.IsDefined(typeof(Language), Language.Value)) Language = null;
            if (Graphics.HasValue && !Enum.IsDefined(typeof(GraphicsQuality), Graphics.Value)) Graphics = null;
            Version = CurrentVersion;
            return this;
        }

        public GameSettings Clone() => (GameSettings)MemberwiseClone();

        /// <summary>Vuelve a los valores por defecto, pero conserva el idioma elegido.</summary>
        public static GameSettings Defaults(GameSettings keepLanguageFrom) =>
            new GameSettings { Language = keepLanguageFrom?.Language };

        /// <summary>Idioma efectivo a partir del código ISO del sistema ("es", "en"...).</summary>
        public Language ResolveLanguage(string systemIsoCode) =>
            Language ?? (string.Equals(systemIsoCode, "es", StringComparison.OrdinalIgnoreCase) ? Format.Language.Spanish : Format.Language.English);

        /// <summary>Calidad efectiva: la elegida o, en automático, según la gráfica del equipo.</summary>
        public GraphicsQuality ResolveGraphics(bool weakGpu) => Graphics ?? (weakGpu ? GraphicsQuality.Low : GraphicsQuality.High);

        /// <summary>Gráfica floja: integrada (Intel, la mayoría) o con menos de 2 GB propios.</summary>
        public static bool IsWeakGpu(string deviceName, int memoryMb) =>
            memoryMb < 2048 || (deviceName != null && deviceName.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0);

        private static float Clamp(float v, float min, float max, float fallback) =>
            float.IsNaN(v) || float.IsInfinity(v) ? fallback : Math.Max(min, Math.Min(max, v));
    }
}
