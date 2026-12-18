using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Lemons.Core.Format;
using Lemons.Core.Save;
using Lemons.Game;
using Lemons.Game.Session;
using Lemons.Platform;
using Lemons.UI;
using Lemons.UI.Session;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Lemons.Tests.PlayMode
{
    /// <summary>
    /// Criterios de M5 (§21): título con 3 ranuras, guardar y continuar, informe del contable,
    /// menús con mando y "cambiar a inglés no deja ni una cadena en español".
    /// </summary>
    public sealed class SessionPlayTests : InputTestFixture
    {
        private const string ScenePath = "Assets/Scenes/Villalimon.unity";
        private const int TestSlot = 2;
        private Gamepad pad;

        public override void Setup()
        {
            base.Setup();
            pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator Load(Action launch)
        {
            launch();
#if UNITY_EDITOR
            var op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            while (!op.isDone) yield return null;
#endif
            yield return null;
            yield return null;
        }

        private IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            Press(button);
            yield return null;
            Release(button);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TitleShowsThreeSlotsOverTheCity()
        {
            yield return Load(SessionLaunch.Title);
            var boot = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
            var session = UnityEngine.Object.FindFirstObjectByType<SessionManager>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HudPresenter>();
            Assert.AreEqual(LaunchMode.Title, boot.Mode);
            Assert.IsTrue(session.Title.Visible, "No se ve el título");
            Assert.AreEqual(3, session.Title.Root.Query(className: "slot").ToList().Count, "Deberían verse 3 ranuras");
            Assert.IsFalse(hud.Hud.HudVisible, "El HUD no debería verse en el título");
            // Lo que se dibuja de verdad: el panel del título tiene tamaño y está en pantalla.
            var titlePanel = session.Title.Root.Q("title-panel");
            Assert.IsTrue(Shown(titlePanel), "El panel del título está oculto");
            Assert.Greater(titlePanel.worldBound.width, 100f, "El panel del título no tiene tamaño");
            Assert.Greater(titlePanel.worldBound.height, 100f, "El panel del título no tiene tamaño");
            Assert.IsTrue(session.Blocking);
            SessionLaunch.Ephemeral();
        }

        [UnityTest]
        public IEnumerator SaveAndContinueKeepsTheGame()
        {
            var store = new SaveStore(Application.persistentDataPath);
            store.Delete(TestSlot);
            try
            {
                yield return Load(() => SessionLaunch.NewGame(TestSlot));
                var boot = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
                Assert.AreEqual(TestSlot, boot.Slot);
                Assert.IsTrue(store.ListSlots()[TestSlot].Exists, "La partida nueva debería guardarse al empezar");
                boot.Ctx.Sim.State.Money = 4321;
                boot.Ctx.Sim.State.OwnedItems.Add("gloves");
                Assert.IsTrue(boot.Save());

                yield return Load(() => SessionLaunch.Continue(TestSlot));
                var again = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
                Assert.AreEqual(LaunchMode.Continue, again.Mode);
                Assert.AreEqual(4321, again.Ctx.Sim.State.Money, 1.0, "El dinero no se ha conservado");
                CollectionAssert.Contains(again.Ctx.Sim.State.OwnedItems, "gloves");
                Assert.IsNull(again.Offline, "Menos de 2 minutos fuera no da informe");
            }
            finally
            {
                store.Delete(TestSlot);
                SessionLaunch.Ephemeral();
            }
        }

        [UnityTest]
        public IEnumerator AccountantReportPausesAndClosesWithB()
        {
            yield return Load(SessionLaunch.Ephemeral);
            var boot = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
            var session = UnityEngine.Object.FindFirstObjectByType<SessionManager>();
            session.ShowReport(FakeReport());
            yield return null;
            Assert.IsTrue(session.Accountant.Visible);
            Assert.IsTrue(boot.Paused, "El informe debería parar el juego");
            yield return Tap(pad.buttonEast);
            Assert.IsFalse(session.Accountant.Visible, "B debería cerrar el informe");
            Assert.IsFalse(boot.Paused);
        }

        [UnityTest]
        public IEnumerator GamepadOpensAndClosesMenus()
        {
            yield return Load(SessionLaunch.Ephemeral);
            var boot = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HudPresenter>();

            yield return Tap(pad.startButton);
            Assert.IsTrue(boot.Paused, "Start debería pausar");
            yield return Tap(pad.buttonEast);
            Assert.IsFalse(boot.Paused, "B debería quitar la pausa");

            yield return Tap(pad.selectButton);
            Assert.IsTrue(hud.Management.IsOpen, "Vista debería abrir la gestión");
            var first = hud.Management.View.Current;
            yield return Tap(pad.rightShoulder);
            Assert.AreNotEqual(first, hud.Management.View.Current, "RB debería cambiar de pestaña");
            yield return Tap(pad.leftShoulder);
            Assert.AreEqual(first, hud.Management.View.Current, "LB debería volver a la pestaña anterior");
            yield return Tap(pad.dpad.up);
            Assert.IsTrue(hud.Management.IsOpen, "La cruceta no debería abrir el mapa encima de la gestión");
            Assert.IsFalse(hud.Map.IsOpen);
            yield return Tap(pad.buttonEast);
            Assert.IsFalse(hud.Management.IsOpen, "B debería cerrar la gestión");
        }

        [UnityTest]
        public IEnumerator EnglishLeavesNoSpanishText()
        {
            yield return Load(SessionLaunch.Ephemeral);
            var boot = UnityEngine.Object.FindFirstObjectByType<GameBootstrap>();
            var hud = UnityEngine.Object.FindFirstObjectByType<HudPresenter>();
            var session = UnityEngine.Object.FindFirstObjectByType<SessionManager>();
            var before = boot.Ctx.Settings.Clone();
            var spanish = SpanishOnlyPatterns();
            var problems = new List<string>();
            try
            {
                // Control: en español el detector sí encuentra español (si no, la prueba no demostraría nada).
                var es = before.Clone();
                es.Language = Language.Spanish;
                boot.ApplySettings(es);
                hud.Management.Open(ManagementPanelView.Tab.Business);
                yield return null;
                yield return null;
                var control = new List<string>();
                Collect(hud.Root, spanish, control, "control");
                hud.Management.Close();
                Assert.Greater(control.Count, 5, "El detector no reconoce los textos en español: la prueba no sería fiable");

                var s = before.Clone();
                s.Language = Language.English;
                boot.ApplySettings(s);
                yield return null;
                yield return null;
                Collect(hud.Root, spanish, problems, "HUD");

                foreach (ManagementPanelView.Tab tab in Enum.GetValues(typeof(ManagementPanelView.Tab)))
                {
                    hud.Management.Open(tab);
                    yield return null;
                    yield return null;
                    Collect(hud.Root, spanish, problems, "gestión " + tab);
                }
                hud.Management.Close();

                hud.SetPaused(true);
                yield return null;
                Collect(hud.Root, spanish, problems, "pausa");
                var open = hud.Root.Q<Button>("open-settings");
                using (var e = NavigationSubmitEvent.GetPooled()) { e.target = open; open.SendEvent(e); }
                yield return null;
                yield return null;
                Collect(hud.Root, spanish, problems, "ajustes");
                hud.SetPaused(false);

                session.ShowReport(FakeReport());
                yield return null;
                Collect(hud.Root, spanish, problems, "informe");
                session.Accountant.Close();

                session.Title.Show(new List<SlotSummary>
                {
                    new SlotSummary { Exists = true, Main = "x", Detail = "y" }, new SlotSummary(), new SlotSummary { Exists = true, Damaged = true, Main = "x", Detail = "y" },
                }, boot.Ctx.Settings);
                yield return null;
                Collect(hud.Root, spanish, problems, "título");
                session.Title.Hide();
            }
            finally
            {
                boot.ApplySettings(before);
            }
            Assert.IsEmpty(problems, "Textos en español con el juego en inglés:\n" + string.Join("\n", problems));
        }

        private static OfflineReport FakeReport() => new OfflineReport
        {
            AwaySeconds = 3 * 3600 + 120, CountedSeconds = 3 * 3600, Revenue = 1000, Supplies = 50, Wages = 200, Taxes = 100, Net = 650, CommentIndex = 4,
            Lines = { new OfflineLine { BusinessId = "lemonade", Revenue = 1000 } },
        };

        private static void Collect(VisualElement root, List<Regex> spanish, List<string> problems, string where)
        {
            root.Query<TextElement>().ForEach(t =>
            {
                if (string.IsNullOrWhiteSpace(t.text) || !Shown(t)) return;
                foreach (var r in spanish)
                    if (r.IsMatch(t.text)) { problems.Add($"[{where}] \"{t.text}\" ~ {r}"); break; }
            });
        }

        private static bool Shown(VisualElement v)
        {
            for (var e = v; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.style.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        [Serializable] private sealed class Entry { public string key, en, es; }
        [Serializable] private sealed class Table { public List<Entry> entries; }

        /// <summary>Cada texto en español que no es igual en inglés, como patrón (los {0} valen cualquier cosa).</summary>
        private static List<Regex> SpanishOnlyPatterns()
        {
            var table = JsonUtility.FromJson<Table>(File.ReadAllText(Path.Combine(Application.dataPath, "Localization/Source/strings.json")));
            var list = new List<Regex>();
            foreach (var e in table.entries)
            {
                if (string.IsNullOrEmpty(e.es) || e.es == e.en) continue;
                string literal = Regex.Replace(e.es, @"\{\d+(:[^}]*)?\}", "");
                if (literal.Trim().Length < 4) continue;
                string pattern = Regex.Replace(Regex.Escape(e.es), @"\\\{\d+(:[^}]*)?}", ".*?");
                // Frases largas: basta con que aparezcan dentro; cortas: el rótulo entero.
                list.Add(new Regex(literal.Length >= 12 ? pattern : "^" + pattern + "$", RegexOptions.Singleline));
            }
            return list;
        }
    }
}
