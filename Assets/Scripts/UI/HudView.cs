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
        private readonly List<(VisualElement el, float born, float dur, Vector2 from, Vector2 ctrl)> coins = new List<(VisualElement, float, float, Vector2, Vector2)>();
        private readonly VisualElement banner;
        private readonly Label bannerTitle, bannerText;
        private float bannerBorn = -10, moneyPulse;
        private const float BannerSeconds = 3.2f;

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
            banner = Add(root, "milestone");
            bannerTitle = AddLabel(banner, "milestone-title");
            bannerText = AddLabel(banner, "milestone-text");
            banner.style.display = DisplayStyle.None;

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
            own.AddRange(new[] { top, bossTouch, banner, objective, hint, notifications, crosshair, prompt, minigame, speech, floaters });
        }

        private readonly List<VisualElement> own = new List<VisualElement>();

        /// <summary>
        /// Enseña u oculta el HUD (en el título no se ve). Root es la raíz de toda la interfaz, así que se ocultan
        /// solo los elementos propios del HUD, con visibilidad para no chocar con su display de cada fotograma.
        /// </summary>
        public void SetVisible(bool visible)
        {
            foreach (var e in own) e.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }

        public bool HudVisible => own.Count == 0 || own[0].style.visibility != Visibility.Hidden;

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

        /// <summary>Monedas que salen de <paramref name="from"/> y vuelan en curva hasta el contador de dinero (§16.4).</summary>
        public void Coins(Vector2 from, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var c = new VisualElement { pickingMode = PickingMode.Ignore };
                c.AddToClassList("coin");
                c.style.left = from.x;
                c.style.top = from.y;
                floaters.Add(c);
                var ctrl = from + new Vector2(Random.Range(-160f, 160f), Random.Range(-220f, -60f));
                coins.Add((c, Time.unscaledTime + i * 0.05f, Random.Range(0.55f, 0.8f), from, ctrl));
            }
        }

        /// <summary>Cartel grande en el centro: hitos de nivel y momentos importantes.</summary>
        public void Celebrate(string title, string text)
        {
            bannerTitle.text = title;
            bannerText.text = text;
            banner.style.display = DisplayStyle.Flex;
            bannerBorn = Time.unscaledTime;
        }

        public void Tick()
        {
            float now = Time.unscaledTime;
            // Monedas: curva hacia el contador y, al llegar, el contador da un saltito.
            if (coins.Count > 0)
            {
                var target = Root.WorldToLocal(money.worldBound.center);
                for (int i = coins.Count - 1; i >= 0; i--)
                {
                    var (el, born, dur, from, ctrl) = coins[i];
                    float t = (now - born) / dur;
                    if (t < 0) { el.style.opacity = 0; continue; }
                    if (t >= 1) { el.RemoveFromHierarchy(); coins.RemoveAt(i); moneyPulse = 1; continue; }
                    float e = t * t * (3 - 2 * t);
                    var p = (1 - e) * (1 - e) * from + 2 * (1 - e) * e * ctrl + e * e * target;
                    el.style.opacity = 1;
                    el.style.left = p.x;
                    el.style.top = p.y;
                    float s = 1 + Mathf.Sin(t * Mathf.PI) * 0.5f;
                    el.style.scale = new Scale(new Vector3(s * Mathf.Abs(Mathf.Cos(now * 12f + i)), s, 1));
                }
            }
            moneyPulse = Mathf.Max(0, moneyPulse - Time.unscaledDeltaTime * 4f);
            float ms = 1 + moneyPulse * 0.22f;
            money.style.scale = new Scale(new Vector3(ms, ms, 1));
            // Cartel de hito: entra pasándose de tamaño, se queda y se desvanece.
            if (banner.style.display == DisplayStyle.Flex)
            {
                float bt = now - bannerBorn;
                if (bt > BannerSeconds) banner.style.display = DisplayStyle.None;
                else
                {
                    float pop = bt < 0.35f ? Mathf.SmoothStep(0.2f, 1.15f, bt / 0.35f) : 1 + 0.15f * Mathf.Exp(-(bt - 0.35f) * 8f);
                    banner.style.scale = new Scale(new Vector3(pop, pop, 1));
                    banner.style.opacity = bt > BannerSeconds - 0.5f ? (BannerSeconds - bt) / 0.5f : 1;
                    banner.style.rotate = new Rotate(Mathf.Sin(bt * 6f) * 2f * Mathf.Exp(-bt));
                }
            }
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
