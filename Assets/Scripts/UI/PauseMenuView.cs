using System;
using Lemons.Core.Settings;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// Pausa (Esc): seguir, ajustes, guardar y volver al título, y salir (guardando).
    /// Los ajustes son el mismo panel que en el título.
    /// </summary>
    public sealed class PauseMenuView
    {
        public readonly VisualElement Root;
        public event Action<GameSettings> Changed;
        public event Action Resume;
        public event Action SaveAndTitle;
        public event Action Quit;

        private readonly VisualElement panel, main;
        private readonly SettingsPanel settings;
        private GameSettings current = new GameSettings();

        public PauseMenuView(VisualElement root)
        {
            Root = new VisualElement { name = "pause" };
            root.Add(Root);
            panel = new VisualElement { name = "pause-panel" };
            Root.Add(panel);
            main = new VisualElement { name = "pause-main" };
            panel.Add(main);
            settings = new SettingsPanel(panel);
            settings.Changed += s => { current = s; Changed?.Invoke(s); };
            settings.Back += ShowMain;
            Root.style.display = DisplayStyle.None;
            // Reconstruir al cambiar de idioma, pero fuera del callback del desplegable que lo provocó.
            Loc.Changed += () => { if (Visible) panel.schedule.Execute(Refresh); };
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;
        public bool InSettings => settings.Root.style.display == DisplayStyle.Flex;

        public void Show(GameSettings s)
        {
            current = s.Clone();
            Root.style.display = DisplayStyle.Flex;
            ShowMain();
        }

        public void Hide() => Root.style.display = DisplayStyle.None;

        /// <summary>Atrás (B / Esc): de los ajustes a la pausa; desde la pausa devuelve false.</summary>
        public bool Back()
        {
            if (!InSettings) return false;
            ShowMain();
            return true;
        }

        private void Refresh()
        {
            if (InSettings) settings.Rebuild(); else BuildMain();
        }

        private void ShowMain()
        {
            settings.Root.style.display = DisplayStyle.None;
            main.style.display = DisplayStyle.Flex;
            BuildMain();
            main.Q<Button>("resume")?.Focus();
        }

        private void ShowSettings()
        {
            main.style.display = DisplayStyle.None;
            settings.Root.style.display = DisplayStyle.Flex;
            settings.Show(current);
        }

        private void BuildMain()
        {
            main.Clear();
            main.Add(new Label(Loc.T("pause.title")) { name = "pause-title" });
            main.Add(new Button(() => Resume?.Invoke()) { name = "resume", text = Loc.T("pause.resume") });
            main.Add(new Button(ShowSettings) { name = "open-settings", text = Loc.T("pause.settings") });
            main.Add(new Button(() => SaveAndTitle?.Invoke()) { name = "save-title", text = Loc.T("pause.saveTitle") });
            main.Add(new Button(() => Quit?.Invoke()) { name = "quit", text = Loc.T("pause.quit") });
            foreach (var b in main.Query<Button>().ToList()) b.style.marginTop = 8;
        }
    }
}
