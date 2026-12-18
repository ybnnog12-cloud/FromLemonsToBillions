using System;
using System.Collections.Generic;
using Lemons.Core.Settings;
using UnityEngine.UIElements;

namespace Lemons.UI.Session
{
    /// <summary>Resumen de una ranura ya escrito para enseñar (lo prepara el presentador).</summary>
    public sealed class SlotSummary
    {
        public bool Exists;
        public bool Damaged;
        /// <summary>Dinero y día.</summary>
        public string Main;
        /// <summary>Tiempo jugado y cuándo se guardó.</summary>
        public string Detail;
    }

    /// <summary>
    /// Pantalla de título (§14.4): el logo, las 3 ranuras de partida (continuar, nueva, borrar),
    /// los ajustes y salir. Se ve la ciudad detrás.
    /// </summary>
    public sealed class TitleView
    {
        public readonly VisualElement Root;
        public event Action<int> Continue;
        public event Action<int> NewGame;
        public event Action<int> Delete;
        public event Action<GameSettings> SettingsChanged;
        public event Action Quit;

        private readonly VisualElement panel, main;
        private readonly SettingsPanel settings;
        private IReadOnlyList<SlotSummary> slots = Array.Empty<SlotSummary>();
        private GameSettings current = new GameSettings();
        /// <summary>Ranura que pide confirmar (borrar o empezar de nuevo encima), y qué acción.</summary>
        private int confirmSlot = -1;
        private bool confirmDelete;
        private bool loading;

        public TitleView(VisualElement root)
        {
            Root = new VisualElement { name = "title" };
            root.Add(Root);
            panel = new VisualElement { name = "title-panel" };
            Root.Add(panel);
            main = new VisualElement { name = "title-main" };
            panel.Add(main);
            settings = new SettingsPanel(panel);
            settings.Root.AddToClassList("title-settings");
            settings.Changed += s => { current = s; SettingsChanged?.Invoke(s); };
            settings.Back += ShowMain;
            settings.Root.style.display = DisplayStyle.None;
            Root.style.display = DisplayStyle.None;
            Loc.Changed += () => { if (Visible) panel.schedule.Execute(() => { if (InSettings) settings.Rebuild(); else Build(); }); };
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;
        public bool InSettings => settings.Root.style.display == DisplayStyle.Flex;

        public void Show(IReadOnlyList<SlotSummary> summaries, GameSettings s)
        {
            slots = summaries;
            current = s.Clone();
            confirmSlot = -1;
            loading = false;
            Root.style.display = DisplayStyle.Flex;
            ShowMain();
        }

        public void SetSlots(IReadOnlyList<SlotSummary> summaries)
        {
            slots = summaries;
            confirmSlot = -1;
            if (Visible && !InSettings) Build();
        }

        public void Hide() => Root.style.display = DisplayStyle.None;

        /// <summary>Atrás (B / Esc): cierra los ajustes o la confirmación.</summary>
        public bool Back()
        {
            if (InSettings) { ShowMain(); return true; }
            if (confirmSlot >= 0) { confirmSlot = -1; Build(); return true; }
            return false;
        }

        /// <summary>Mientras recarga la escena: solo un "Cargando...".</summary>
        public void ShowLoading()
        {
            loading = true;
            Build();
        }

        private void ShowMain()
        {
            settings.Root.style.display = DisplayStyle.None;
            main.style.display = DisplayStyle.Flex;
            Build();
        }

        private void Build()
        {
            main.Clear();
            main.Add(new Label(Loc.T("title.logo")) { name = "title-logo" });
            main.Add(new Label(Loc.T("title.tagline")) { name = "title-tagline" });
            if (loading)
            {
                main.Add(new Label(Loc.T("title.loading")) { name = "title-loading" });
                return;
            }

            Button focus = null;
            for (int i = 0; i < 3; i++)
            {
                var s = i < slots.Count ? slots[i] : new SlotSummary();
                int slot = i;
                var card = new VisualElement();
                card.AddToClassList("slot");
                card.Add(new Label(Loc.T("title.slot", i + 1)) { name = "slot-name" });
                if (confirmSlot == i)
                {
                    card.Add(new Label(Loc.T(confirmDelete ? "title.confirmDelete" : "title.confirmNew")) { name = "slot-main" });
                    var row = Row(card);
                    var yes = Btn(row, "title.yes", () =>
                    {
                        confirmSlot = -1;
                        if (confirmDelete) Delete?.Invoke(slot); else NewGame?.Invoke(slot);
                    });
                    yes.AddToClassList("danger");
                    var no = Btn(row, "title.no", () => { confirmSlot = -1; Build(); });
                    focus = no;
                }
                else if (s.Exists)
                {
                    card.Add(new Label(s.Main) { name = "slot-main" });
                    card.Add(new Label(s.Detail) { name = "slot-detail" });
                    if (s.Damaged) card.Add(new Label(Loc.T("title.damaged")) { name = "slot-detail" });
                    var row = Row(card);
                    var cont = Btn(row, "title.continue", () => Continue?.Invoke(slot));
                    cont.name = "continue-" + slot;
                    Btn(row, "title.new", () => { confirmSlot = slot; confirmDelete = false; Build(); });
                    Btn(row, "title.delete", () => { confirmSlot = slot; confirmDelete = true; Build(); });
                    if (focus == null) focus = cont;
                }
                else
                {
                    card.Add(new Label(Loc.T("title.empty")) { name = "slot-main" });
                    var row = Row(card);
                    var nb = Btn(row, "title.start", () => NewGame?.Invoke(slot));
                    nb.name = "new-" + slot;
                    if (focus == null) focus = nb;
                }
                main.Add(card);
            }
            var bottom = Row(main);
            Btn(bottom, "pause.settings", ShowSettings).name = "title-settings";
            Btn(bottom, "title.quit", () => Quit?.Invoke()).name = "title-quit";
            focus?.schedule.Execute(() => focus.Focus());
        }

        private void ShowSettings()
        {
            main.style.display = DisplayStyle.None;
            settings.Root.style.display = DisplayStyle.Flex;
            settings.Show(current);
        }

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.AddToClassList("slot-row");
            parent.Add(row);
            return row;
        }

        private static Button Btn(VisualElement parent, string key, Action click)
        {
            var b = new Button(click) { text = Loc.T(key) };
            parent.Add(b);
            return b;
        }
    }
}
