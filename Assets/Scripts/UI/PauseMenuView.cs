using System;
using System.Collections.Generic;
using Lemons.Core.Format;
using Lemons.Core.Settings;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// Pausa (Esc) con las opciones de confort obligatorias (§4) y el idioma.
    /// Cada cambio se avisa al momento con una copia de los ajustes.
    /// </summary>
    public sealed class PauseMenuView
    {
        public readonly VisualElement Root;
        public event Action<GameSettings> Changed;
        public event Action Resume;
        public event Action Quit;

        private GameSettings current = new GameSettings();
        private readonly VisualElement panel;

        public PauseMenuView(VisualElement root)
        {
            Root = new VisualElement { name = "pause" };
            root.Add(Root);
            panel = new VisualElement { name = "pause-panel" };
            Root.Add(panel);
            Root.style.display = DisplayStyle.None;
            // Reconstruir al cambiar de idioma, pero fuera del callback del desplegable que lo provocó.
            Loc.Changed += () => { if (Visible) panel.schedule.Execute(Build); };
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;

        public void Show(GameSettings settings)
        {
            current = settings.Clone();
            Root.style.display = DisplayStyle.Flex;
            Build();
            panel.Q<Button>("resume")?.Focus();
        }

        public void Hide() => Root.style.display = DisplayStyle.None;

        private void Build()
        {
            panel.Clear();
            panel.Add(new Label(Loc.T("pause.title")) { name = "pause-title" });

            var resume = new Button(() => Resume?.Invoke()) { name = "resume", text = Loc.T("pause.resume") };
            panel.Add(resume);

            panel.Add(new Label(Loc.T("pause.comfort")) { name = "pause-section" });
            var scroll = new ScrollView { name = "pause-scroll" };
            panel.Add(scroll);

            AddSlider(scroll, "settings.fov", GameSettings.FovMin, GameSettings.FovMax, current.FieldOfView, v => current.FieldOfView = v, "0");
            AddToggle(scroll, "settings.headBob", current.HeadBob, v => current.HeadBob = v);
            AddSlider(scroll, "settings.mouseSensitivity", GameSettings.SensitivityMin, GameSettings.SensitivityMax, current.MouseSensitivity, v => current.MouseSensitivity = v, "0.0");
            AddSlider(scroll, "settings.padSensitivity", GameSettings.SensitivityMin, GameSettings.SensitivityMax, current.GamepadSensitivity, v => current.GamepadSensitivity = v, "0.0");
            AddToggle(scroll, "settings.invertY", current.InvertY, v => current.InvertY = v);
            AddSlider(scroll, "settings.crosshairSize", GameSettings.CrosshairSizeMin, GameSettings.CrosshairSizeMax, current.CrosshairSize, v => current.CrosshairSize = v, "0.0");

            var shapes = new List<string> { Loc.T("crosshair.dot"), Loc.T("crosshair.cross"), Loc.T("crosshair.circle"), Loc.T("crosshair.none") };
            var shape = new DropdownField(Loc.T("settings.crosshairShape"), shapes, (int)current.Crosshair);
            shape.RegisterValueChangedCallback(_ => { current.Crosshair = (CrosshairShape)shape.index; Emit(); });
            scroll.Add(shape);

            // Calidad gráfica: automática o fija.
            var qualities = new List<string> { Loc.T("graphics.auto"), Loc.T("graphics.low"), Loc.T("graphics.medium"), Loc.T("graphics.high") };
            var quality = new DropdownField(Loc.T("settings.graphics"), qualities, current.Graphics.HasValue ? (int)current.Graphics.Value + 1 : 0) { name = "graphics" };
            quality.RegisterValueChangedCallback(_ => { current.Graphics = quality.index == 0 ? (GraphicsQuality?)null : (GraphicsQuality)(quality.index - 1); Emit(); });
            scroll.Add(quality);

            AddToggle(scroll, "settings.motionBlur", current.MotionBlur, v => current.MotionBlur = v);
            AddToggle(scroll, "settings.reduceFlashes", current.ReduceFlashes, v => current.ReduceFlashes = v);

            var langs = new List<string> { Loc.T("lang.en"), Loc.T("lang.es") };
            var lang = new DropdownField(Loc.T("settings.language"), langs, Loc.Current == Language.Spanish ? 1 : 0);
            lang.RegisterValueChangedCallback(_ => { current.Language = lang.index == 1 ? Language.Spanish : Language.English; Emit(); });
            scroll.Add(lang);

            panel.Add(new Button(() => Quit?.Invoke()) { name = "quit", text = Loc.T("pause.quit") });
        }

        private void AddSlider(VisualElement parent, string key, float min, float max, float value, Action<float> set, string fmt)
        {
            var s = new Slider(Loc.T(key), min, max) { value = value, showInputField = false };
            var readout = new Label(value.ToString(fmt)) { name = "readout" };
            s.Add(readout);
            s.RegisterValueChangedCallback(e => { set(e.newValue); readout.text = e.newValue.ToString(fmt); Emit(); });
            parent.Add(s);
        }

        private void AddToggle(VisualElement parent, string key, bool value, Action<bool> set)
        {
            var t = new Toggle(Loc.T(key)) { value = value };
            t.RegisterValueChangedCallback(e => { set(e.newValue); Emit(); });
            parent.Add(t);
        }

        private void Emit() => Changed?.Invoke(current.Clone());
    }
}
