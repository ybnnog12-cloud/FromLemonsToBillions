using System;
using System.Collections.Generic;
using Lemons.Core.Format;
using Lemons.Core.Settings;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// Menú de ajustes completo (§4, §14.2, M5): confort, controles, imagen, sonido e idioma.
    /// Lo usan la pausa y la pantalla de título. Cada cambio se avisa al momento con una copia.
    /// </summary>
    public sealed class SettingsPanel
    {
        public readonly VisualElement Root;
        public event Action<GameSettings> Changed;
        public event Action Back;

        private GameSettings current = new GameSettings();

        public SettingsPanel(VisualElement parent)
        {
            Root = new VisualElement { name = "settings" };
            Root.style.flexShrink = 1;
            parent.Add(Root);
        }

        public void Show(GameSettings settings)
        {
            current = settings.Clone();
            Build();
            Root.Q<Button>("settings-back")?.Focus();
        }

        public void Rebuild()
        {
            if (Root.panel != null) Build();
        }

        private void Build()
        {
            Root.Clear();
            Root.Add(new Label(Loc.T("settings.title")) { name = "pause-title" });
            var scroll = new ScrollView { name = "pause-scroll" };
            scroll.RegisterCallback<FocusInEvent>(e => { if (e.target is VisualElement v && v != scroll) scroll.ScrollTo(v); }, TrickleDown.TrickleDown);
            Root.Add(scroll);

            Section(scroll, "settings.section.comfort");
            AddSlider(scroll, "settings.fov", GameSettings.FovMin, GameSettings.FovMax, current.FieldOfView, v => current.FieldOfView = v, "0");
            AddToggle(scroll, "settings.headBob", current.HeadBob, v => current.HeadBob = v);
            AddSlider(scroll, "settings.crosshairSize", GameSettings.CrosshairSizeMin, GameSettings.CrosshairSizeMax, current.CrosshairSize, v => current.CrosshairSize = v, "0.0");
            var shapes = new List<string> { Loc.T("crosshair.dot"), Loc.T("crosshair.cross"), Loc.T("crosshair.circle"), Loc.T("crosshair.none") };
            var shape = new DropdownField(Loc.T("settings.crosshairShape"), shapes, (int)current.Crosshair);
            shape.RegisterValueChangedCallback(_ => { current.Crosshair = (CrosshairShape)shape.index; Emit(); });
            scroll.Add(shape);
            AddToggle(scroll, "settings.motionBlur", current.MotionBlur, v => current.MotionBlur = v);
            AddToggle(scroll, "settings.reduceFlashes", current.ReduceFlashes, v => current.ReduceFlashes = v);

            Section(scroll, "settings.section.controls");
            AddSlider(scroll, "settings.mouseSensitivity", GameSettings.SensitivityMin, GameSettings.SensitivityMax, current.MouseSensitivity, v => current.MouseSensitivity = v, "0.0");
            AddSlider(scroll, "settings.padSensitivity", GameSettings.SensitivityMin, GameSettings.SensitivityMax, current.GamepadSensitivity, v => current.GamepadSensitivity = v, "0.0");
            AddToggle(scroll, "settings.invertY", current.InvertY, v => current.InvertY = v);

            Section(scroll, "settings.section.display");
            var qualities = new List<string> { Loc.T("graphics.auto"), Loc.T("graphics.low"), Loc.T("graphics.medium"), Loc.T("graphics.high") };
            var quality = new DropdownField(Loc.T("settings.graphics"), qualities, current.Graphics.HasValue ? (int)current.Graphics.Value + 1 : 0) { name = "graphics" };
            quality.RegisterValueChangedCallback(_ => { current.Graphics = quality.index == 0 ? (GraphicsQuality?)null : (GraphicsQuality)(quality.index - 1); Emit(); });
            scroll.Add(quality);
            AddToggle(scroll, "settings.fullscreen", current.Fullscreen, v => current.Fullscreen = v);
            AddToggle(scroll, "settings.vsync", current.VSync, v => current.VSync = v);
            AddPercent(scroll, "settings.uiScale", GameSettings.UiScaleMin, GameSettings.UiScaleMax, current.UiScale, v => current.UiScale = v);

            Section(scroll, "settings.section.sound");
            AddPercent(scroll, "settings.masterVolume", 0f, 1f, current.MasterVolume, v => current.MasterVolume = v);
            AddPercent(scroll, "settings.sfxVolume", 0f, 1f, current.SfxVolume, v => current.SfxVolume = v);
            AddPercent(scroll, "settings.voiceVolume", 0f, 1f, current.VoiceVolume, v => current.VoiceVolume = v);

            Section(scroll, "settings.section.language");
            var langs = new List<string> { Loc.T("lang.en"), Loc.T("lang.es") };
            var lang = new DropdownField(Loc.T("settings.language"), langs, Loc.Current == Language.Spanish ? 1 : 0);
            lang.RegisterValueChangedCallback(_ => { current.Language = lang.index == 1 ? Language.Spanish : Language.English; Emit(); });
            scroll.Add(lang);

            var row = new VisualElement { name = "settings-buttons" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.Add(new Button(() => Back?.Invoke()) { name = "settings-back", text = Loc.T("settings.back") });
            row.Add(new Button(() => { current = GameSettings.Defaults(current); Emit(); Build(); }) { name = "settings-reset", text = Loc.T("settings.reset") });
            Root.Add(row);
        }

        private static void Section(VisualElement parent, string key) => parent.Add(new Label(Loc.T(key)) { name = "pause-section" });

        private void AddSlider(VisualElement parent, string key, float min, float max, float value, Action<float> set, string fmt)
        {
            var s = new Slider(Loc.T(key), min, max) { value = value, showInputField = false };
            var readout = new Label(Loc.Num(value, fmt)) { name = "readout" };
            s.Add(readout);
            s.RegisterValueChangedCallback(e => { set(e.newValue); readout.text = Loc.Num(e.newValue, fmt); Emit(); });
            parent.Add(s);
        }

        private void AddPercent(VisualElement parent, string key, float min, float max, float value, Action<float> set)
        {
            var s = new Slider(Loc.T(key), min, max) { value = value, showInputField = false };
            var readout = new Label(Percent(value)) { name = "readout" };
            s.Add(readout);
            // La escala de la interfaz se aplica al soltar, para que el control no se mueva bajo el ratón.
            s.RegisterValueChangedCallback(e => { set(e.newValue); readout.text = Percent(e.newValue); if (key != "settings.uiScale") Emit(); });
            if (key == "settings.uiScale")
            {
                s.RegisterCallback<PointerCaptureOutEvent>(_ => Emit());
                s.RegisterCallback<NavigationMoveEvent>(_ => s.schedule.Execute(Emit));
            }
            parent.Add(s);
        }

        private static string Percent(float v) => Loc.T("settings.percent", (int)Math.Round(v * 100));

        private void AddToggle(VisualElement parent, string key, bool value, Action<bool> set)
        {
            var t = new Toggle(Loc.T(key)) { value = value };
            t.RegisterValueChangedCallback(e => { set(e.newValue); Emit(); });
            parent.Add(t);
        }

        private void Emit() => Changed?.Invoke(current.Clone());
    }
}
