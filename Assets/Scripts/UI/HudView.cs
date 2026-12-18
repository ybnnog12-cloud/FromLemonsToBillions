using System.Collections.Generic;
using Lemons.Core.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// HUD mínimo (§14.1): barra superior, objetivo, avisos, punto de mira, rótulo de interacción,
    /// panel del minijuego, bocadillos y números flotantes. Vista pasiva: la capa de juego le pasa textos ya traducidos.
    /// </summary>
    public sealed class HudView
    {
        public readonly VisualElement Root;
        private readonly Label money, perSecond, netWorth, clock, weather, bossTouch;
        private readonly VisualElement repFill;
        private readonly VisualElement objective, objectiveBar, objectiveFill;
        private readonly Label objectiveText;
        private readonly VisualElement hint;
        private readonly Label hintText;
        private readonly VisualElement notifications;
        private readonly VisualElement crosshair;
        private readonly VisualElement prompt;
        private readonly Label promptMain, promptUpgrade;
        private readonly VisualElement minigame, juiceFill, juiceGreat, juicePerfect, sugarFill, sugarZone;
        private readonly Label mgHint, mgSkip, mgJuiceLabel, mgSugarLabel;
        private readonly VisualElement speech;
        private readonly Label speechName, speechText;
        private readonly VisualElement floaters;
        private float hintUntil;
        private readonly List<(VisualElement el, float until)> notes = new List<(VisualElement, float)>();
        private readonly List<(Label el, float born, Vector2 pos)> floating = new List<(Label, float, Vector2)>();

        public HudView(VisualElement root)
        {
            Root = root;
            root.AddToClassList("hud");
            root.pickingMode = PickingMode.Ignore;

            var top = Add(root, "top-bar");
            money = AddLabel(top, "money");
            perSecond = AddLabel(top, "per-second");
            netWorth = AddLabel(top, "net-worth");
            var rep = Add(top, "rep");
            Add(rep, "rep-shark");
            var repBar = Add(rep, "rep-bar");
            repFill = Add(repBar, "rep-fill");
            Add(rep, "rep-halo");
            clock = AddLabel(top, "clock");
            weather = AddLabel(top, "weather");
            bossTouch = AddLabel(root, "boss-touch");

            objective = Add(root, "objective");
            objectiveText = AddLabel(objective, "objective-text");
            objectiveBar = Add(objective, "objective-bar");
            objectiveFill = Add(objectiveBar, "objective-fill");

            hint = Add(root, "hint");
            hintText = AddLabel(hint, "hint-text");
            hint.style.display = DisplayStyle.None;

            notifications = Add(root, "notifications");

            crosshair = Add(root, "crosshair");
            Add(crosshair, "ch-h");
            Add(crosshair, "ch-v");

            prompt = Add(root, "prompt");
            promptMain = AddLabel(prompt, "prompt-main");
            promptUpgrade = AddLabel(prompt, "prompt-upgrade");

            minigame = Add(root, "minigame");
            var bars = Add(minigame, "mg-bars");
            var juiceCol = Add(bars, "mg-col");
            var juiceBar = Add(juiceCol, "mg-bar");
            juiceFill = Add(juiceBar, "juice-fill");
            juiceGreat = Add(juiceBar, "juice-great");
            juicePerfect = Add(juiceBar, "juice-perfect");
            mgJuiceLabel = AddLabel(juiceCol, "mg-label");
            var sugarCol = Add(bars, "mg-col");
            var sugarBar = Add(sugarCol, "mg-bar");
            sugarZone = Add(sugarBar, "sugar-zone");
            sugarFill = Add(sugarBar, "sugar-fill");
            mgSugarLabel = AddLabel(sugarCol, "mg-label");
            mgHint = AddLabel(minigame, "mg-hint");
            mgSkip = AddLabel(minigame, "mg-skip");
            minigame.style.display = DisplayStyle.None;

            speech = Add(root, "speech");
            speechName = AddLabel(speech, "speech-name");
            speechText = AddLabel(speech, "speech-text");
            speech.style.display = DisplayStyle.None;

            floaters = Add(root, "floaters");
        }

        private static VisualElement Add(VisualElement parent, string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            parent.Add(e);
            return e;
        }

        private static Label AddLabel(VisualElement parent, string name)
        {
            var l = new Label { name = name, pickingMode = PickingMode.Ignore };
            parent.Add(l);
            return l;
        }

        public void SetTopBar(string moneyText, string perSecondText, string netWorthText, int reputation, string clockText, string weatherText)
        {
            money.text = moneyText;
            perSecond.text = perSecondText;
            netWorth.text = netWorthText;
            repFill.style.width = Length.Percent((reputation + 100) / 2f);
            clock.text = clockText;
            weather.text = weatherText;
        }

        public void SetBossTouch(string text)
        {
            bossTouch.text = text ?? "";
            bossTouch.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>Objetivo actual; progress &lt; 0 oculta la barra.</summary>
        public void SetObjective(string text, float progress)
        {
            objectiveText.text = text;
            objectiveBar.style.display = progress < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            objectiveFill.style.width = Length.Percent(Mathf.Clamp01(progress) * 100f);
            objective.EnableInClassList("done", progress >= 1f);
        }

        public void ShowHint(string text, float seconds)
        {
            hintText.text = text;
            hint.style.display = DisplayStyle.Flex;
            hintUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Aviso abajo a la derecha (máximo 3 a la vez, §14.1).</summary>
        public void Notify(string text, float seconds = 4f)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("note");
            notifications.Add(l);
            notes.Add((l, Time.unscaledTime + seconds));
            while (notes.Count > 3) { notes[0].el.RemoveFromHierarchy(); notes.RemoveAt(0); }
        }

        public void SetCrosshair(CrosshairShape shape, float size, bool visible)
        {
            crosshair.ClearClassList();
            crosshair.AddToClassList("ch-" + shape.ToString().ToLowerInvariant());
            crosshair.style.scale = new Scale(new Vector3(size, size, 1));
            crosshair.style.display = visible && shape != CrosshairShape.None ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetPrompt(string main, string upgrade)
        {
            promptMain.text = main ?? "";
            promptUpgrade.text = upgrade ?? "";
            promptMain.style.display = string.IsNullOrEmpty(main) ? DisplayStyle.None : DisplayStyle.Flex;
            promptUpgrade.style.display = string.IsNullOrEmpty(upgrade) ? DisplayStyle.None : DisplayStyle.Flex;
            prompt.style.display = string.IsNullOrEmpty(main) && string.IsNullOrEmpty(upgrade) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void ShowMinigame(bool visible) => minigame.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Estado del minijuego de limonada. Las cantidades van de 0 a 1 (el jugo puede pasar de 1 al rebosar).</summary>
        public void SetMinigame(float juice, float great, float perfect, bool spilled, float sugar, float zoneMin, float zoneMax,
            string juiceLabel, string sugarLabel, string hintText, string skipText)
        {
            juiceFill.style.height = Length.Percent(Mathf.Clamp01(juice) * 100f);
            juiceFill.EnableInClassList("spilled", spilled);
            juiceGreat.style.bottom = Length.Percent(great * 100f);
            juicePerfect.style.bottom = Length.Percent(perfect * 100f);
            sugarFill.style.height = Length.Percent(Mathf.Clamp01(sugar) * 100f);
            bool inZone = sugar >= zoneMin && sugar <= zoneMax;
            sugarFill.EnableInClassList("in-zone", inZone);
            sugarZone.style.bottom = Length.Percent(zoneMin * 100f);
            sugarZone.style.height = Length.Percent((zoneMax - zoneMin) * 100f);
            mgJuiceLabel.text = juiceLabel;
            mgSugarLabel.text = sugarLabel;
            mgHint.text = hintText;
            mgSkip.text = skipText;
        }

        /// <summary>Bocadillo de un personaje en una posición del panel (null para ocultar).</summary>
        public void SetSpeech(string who, string text, Vector2? panelPos)
        {
            if (text == null || panelPos == null) { speech.style.display = DisplayStyle.None; return; }
            speech.style.display = DisplayStyle.Flex;
            speechName.text = who;
            speechText.text = text;
            var p = panelPos.Value;
            speech.style.left = p.x;
            speech.style.top = p.y;
        }

        private readonly List<Label> placards = new List<Label>();

        /// <summary>
        /// Pancarta de huelguista sobre una cabeza (índice estable por huelguista). Las que no se pidan este
        /// fotograma se ocultan con <see cref="HidePlacardsFrom"/>.
        /// </summary>
        public void SetPlacard(int index, string text, Vector2 panelPos)
        {
            while (placards.Count <= index)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.AddToClassList("placard");
                floaters.Add(l);
                placards.Add(l);
            }
            var p = placards[index];
            p.style.display = DisplayStyle.Flex;
            p.text = text;
            p.style.left = panelPos.x;
            p.style.top = panelPos.y;
            p.style.rotate = new Rotate(new Angle(index % 2 == 0 ? -4 : 3));
        }

        public void HidePlacardsFrom(int index)
        {
            for (int i = index; i < placards.Count; i++) placards[i].style.display = DisplayStyle.None;
        }

        /// <summary>Número flotante que sube y se desvanece (§16.4).</summary>
        public void Float(Vector2 panelPos, string text, string cssClass)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("floater");
            if (!string.IsNullOrEmpty(cssClass)) l.AddToClassList(cssClass);
            l.style.left = panelPos.x;
            l.style.top = panelPos.y;
            floaters.Add(l);
            floating.Add((l, Time.unscaledTime, panelPos));
        }

        public void Tick()
        {
            float now = Time.unscaledTime;
            if (hint.style.display == DisplayStyle.Flex && now > hintUntil) hint.style.display = DisplayStyle.None;
            for (int i = notes.Count - 1; i >= 0; i--)
                if (now > notes[i].until) { notes[i].el.RemoveFromHierarchy(); notes.RemoveAt(i); }
            for (int i = floating.Count - 1; i >= 0; i--)
            {
                var (el, born, pos) = floating[i];
                float t = (now - born) / 1.4f;
                if (t >= 1) { el.RemoveFromHierarchy(); floating.RemoveAt(i); continue; }
                float ease = 1 - (1 - t) * (1 - t);
                el.style.top = pos.y - 90 * ease;
                el.style.opacity = 1 - t * t;
            }
        }
    }
}
