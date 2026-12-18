using System.Collections;
using Lemons.Core.Minigames;
using Lemons.Core.Simulation;
using Lemons.Core.Tutorial;
using Lemons.Game;
using Lemons.Game.Customers;
using Lemons.Game.Npc;
using Lemons.Game.Player;
using Lemons.Game.Stand;
using Lemons.Game.Staff;
using Lemons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Lemons.Tests.PlayMode
{
    /// <summary>
    /// Prueba de humo de M2 (§21): se abre Villalimón y, solo con teclado y ratón simulados,
    /// se anda, se habla con Don Paco, se hace una limonada perfecta y se compra la primera mejora.
    /// </summary>
    public sealed class VillalimonPlayTests : InputTestFixture
    {
        private const string ScenePath = "Assets/Scenes/Villalimon.unity";
        private Keyboard keyboard;
        private Mouse mouse;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator LoadScene()
        {
#if UNITY_EDITOR
            Lemons.Game.Session.SessionLaunch.Ephemeral(); // sin título ni guardado
            var op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            while (!op.isDone) yield return null;
#endif
            yield return null;
            yield return null;
        }

        private static T Find<T>() where T : Object => Object.FindFirstObjectByType<T>();

        /// <summary>Desde M4 cada local tiene su cola y su plantilla: estas son las del puesto de limonada.</summary>
        private static CustomerManager LemonadeCustomers() =>
            System.Array.Find(Object.FindObjectsByType<CustomerManager>(FindObjectsSortMode.None), c => c.BusinessId == "lemonade");

        private static StaffPresenter LemonadeStaff() =>
            System.Array.Find(Object.FindObjectsByType<StaffPresenter>(FindObjectsSortMode.None), c => c.BusinessId == "lemonade");

        /// <summary>El objeto con ese nombre más cercano al puesto (los locales repiten nombres).</summary>
        private static Transform NearStand(string name)
        {
            var stand = Find<LemonadeStand>().transform.position;
            Transform best = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == name && (best == null || (t.position - stand).sqrMagnitude < (best.position - stand).sqrMagnitude)) best = t;
            Assert.NotNull(best, "Falta " + name);
            return best;
        }

        private static void LookAt(FirstPersonController player, Vector3 from, Vector3 target)
        {
            var eye = from + Vector3.up * 1.65f; // altura de los ojos tras el teletransporte
            var dir = target - eye;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Teleport(from, yaw, pitch);
        }

        private IEnumerator Tap(ButtonControl button)
        {
            Press(button);
            yield return null;
            Release(button);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerWalksForwardWithW()
        {
            yield return LoadScene();
            var player = Find<FirstPersonController>();
            Assert.NotNull(player, "Falta el jugador en la escena");
            var start = player.transform.position;
            Press(keyboard.wKey);
            for (float t = 0; t < 0.6f; t += Time.deltaTime) yield return null;
            Release(keyboard.wKey);
            Assert.Greater(Vector3.Distance(start, player.transform.position), 0.5f, "El jugador no se ha movido con W");
        }

        [UnityTest]
        public IEnumerator TutorialAndPerfectLemonadeWithSimulatedInput()
        {
            yield return LoadScene();
            var boot = Find<GameBootstrap>();
            var player = Find<FirstPersonController>();
            var paco = Find<DonPaco>();
            var stand = Find<LemonadeStand>();
            var customers = LemonadeCustomers();
            var tutorial = boot.Ctx.Tutorial;
            Assert.AreEqual(TutorialStep.MeetPaco, tutorial.Step);

            // 1. Hablar con Don Paco (tres frases de presentación con E).
            var pacoPos = paco.transform.position;
            LookAt(player, pacoPos + new Vector3(-1.5f, 0.05f, -0.4f), pacoPos + Vector3.up * 1.1f);
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                yield return Tap(keyboard.eKey);
            }
            Assert.AreEqual(TutorialStep.FirstLemonade, tutorial.Step, "Don Paco no ha terminado la presentación");

            // 2. Que haya un cliente esperando en el mostrador (sin esperar a que cruce la calle).
            var slot0 = NearStand("QueueSlot0").position;
            var customer = customers.Front ?? customers.Arrive();
            customer.GetComponent<NavMeshAgent>().Warp(slot0);
            customer.GoTo(slot0, NearStand("CounterLookAt").position);
            for (int i = 0; i < 30 && !customers.CustomerAtCounter; i++) yield return null;
            Assert.IsTrue(customers.CustomerAtCounter, "El cliente no ha llegado al mostrador");

            // 3. Ponerse a trabajar: mirar al mostrador desde el lado del vendedor y pulsar E.
            var counter = stand.transform.position + Vector3.up * 0.9f;
            LookAt(player, stand.transform.position + new Vector3(0.3f, 0.05f, 1.6f), counter);
            yield return null;
            yield return Tap(keyboard.eKey);
            Assert.IsTrue(stand.Working, "No se ha empezado a trabajar en el puesto");

            ManualQuality? result = null;
            stand.RoundFinished += (q, spilled) => result = q;
            double moneyBefore = boot.Ctx.Sim.State.Money;
            for (int i = 0; i < 120 && stand.Round == null; i++) yield return null;
            Assert.NotNull(stand.Round, "No ha empezado la ronda");
            var cfg = stand.Round.Config;

            // 4. Exprimir: mantener el clic izquierdo hasta la marca de "perfecto" sin derramar.
            Press(mouse.leftButton);
            for (float t = 0; t < 10 && stand.Round.Juice < cfg.JuicePerfect + 0.02; t += Time.deltaTime) yield return null;
            Release(mouse.leftButton);
            yield return null;
            Assert.AreEqual(LemonadePhase.Sweeten, stand.Round.Phase);
            Assert.IsFalse(stand.Round.Spilled);

            // 5. Endulzar: rueda del ratón muesca a muesca hasta el centro de la zona buena.
            double target = (cfg.SugarZoneMin + cfg.SugarZoneMax) / 2;
            for (int i = 0; i < 40 && stand.Round.Sugar < target - cfg.SugarPerNotch / 2; i++)
            {
                Set(mouse.scroll, new Vector2(0, 120));
                yield return null;
                Set(mouse.scroll, Vector2.zero);
                yield return null;
            }
            Assert.IsTrue(stand.Round.SugarInZone, $"Azúcar fuera de la zona: {stand.Round.Sugar:0.00}");

            // 6. Confirmar el azúcar y servir.
            yield return Tap(mouse.leftButton);
            Assert.AreEqual(LemonadePhase.Serve, stand.Round?.Phase ?? LemonadePhase.Done);
            yield return Tap(mouse.leftButton);
            for (int i = 0; i < 10 && result == null; i++) yield return null;

            Assert.AreEqual(ManualQuality.Perfect, result, "La limonada no ha salido perfecta");
            Assert.Greater(boot.Ctx.Sim.State.Money, moneyBefore, "No se ha cobrado");
            Assert.AreEqual(TutorialStep.FirstUpgrade, tutorial.Step);

            // 7. Dejar el puesto con clic derecho y comprar la primera mejora con R.
            yield return Tap(mouse.rightButton);
            Assert.IsFalse(stand.Working);
            boot.Ctx.Sim.State.Money += 1000;
            var squeezer = NearStand("Squeezer").position + Vector3.up * 0.15f;
            LookAt(player, stand.transform.position + new Vector3(-0.2f, 0.05f, 1.4f), squeezer);
            yield return null;
            yield return Tap(keyboard.rKey);
            Assert.AreEqual(TutorialStep.FirstHire, tutorial.Step, "No se ha comprado la mejora");

            // 8. Llega el primo: dos frases y a la tercera E queda contratado (M3).
            var staff = LemonadeStaff();
            yield return WaitFor(() => staff.Cousin.gameObject.activeSelf, 2f);
            Assert.IsTrue(staff.Cousin.gameObject.activeSelf, "El primo no ha aparecido");
            var cousinSpot = NearStand("CousinSpot").position;
            staff.Cousin.GetComponent<NavMeshAgent>().Warp(cousinSpot);
            Physics.SyncTransforms();
            yield return null;
            LookAt(player, cousinSpot + new Vector3(0.2f, 0, -1.6f), staff.Cousin.transform.position + Vector3.up * 0.8f);
            yield return null;
            for (int i = 0; i < 3; i++) yield return Tap(keyboard.eKey);
            Assert.AreEqual(TutorialStep.SaveGoal, tutorial.Step, "No se ha contratado al primo");
            var lemonade = boot.Ctx.Sim.State.Businesses[boot.BusinessId];
            Assert.AreEqual(1, lemonade.CountWorkers());
            Assert.IsTrue(staff.Cousin.WorkerId != null, "El primo no se ha convertido en empleado");
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            for (float t = 0; t < seconds && !condition(); t += Time.deltaTime) yield return null;
        }

        private static void Submit(Button b)
        {
            Assert.NotNull(b, "Falta el botón en el panel");
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = b;
                b.SendEvent(e);
            }
        }

        [UnityTest]
        public IEnumerator PanelHiresAndStrikeIsProvokedAndResolved()
        {
            // Criterio de M3 con la interfaz: Tab abre la gestión, se contrata, se provoca una huelga,
            // se habla con el portavoz y se resuelve subiendo sueldos.
            yield return LoadScene();
            var boot = Find<GameBootstrap>();
            var hud = Find<HudPresenter>();
            var staff = LemonadeStaff();
            var player = Find<FirstPersonController>();
            var sim = boot.Ctx.Sim;
            var st = sim.State.Businesses[boot.BusinessId];
            sim.State.Money += 5000;

            yield return Tap(keyboard.tabKey);
            Assert.IsTrue(hud.Management.IsOpen, "Tab no abre el panel de gestión");
            Assert.AreEqual(CursorLockMode.None, UnityEngine.Cursor.lockState, "Con el panel abierto el ratón debe quedar libre");
            var root = hud.Management.View.Root;
            Submit(root.Q<Button>("tab-Staff"));
            yield return null;
            yield return null;
            Submit(root.Q<Button>("hire-0"));
            yield return null;
            Assert.AreEqual(1, st.CountWorkers(), "No se ha contratado desde el panel");
            yield return WaitFor(() => staff.FigureCount == 1, 1f);
            Assert.AreEqual(1, staff.FigureCount, "El empleado no aparece en la calle");

            // Provocar la huelga: sueldo al mínimo y moral por los suelos durante dos días de juego.
            sim.Execute(new SetStaffPolicyCommand { BusinessId = boot.BusinessId, WageMult = 0.5 });
            foreach (var w in st.AllWorkers()) w.Morale = 10;
            for (int i = 0; i < 40 && st.Strike != StrikeStatus.Striking; i++) sim.Advance(boot.Ctx.Data.Economy.SecondsPerGameDay * 0.1);
            Assert.AreEqual(StrikeStatus.Striking, st.Strike, "No ha empezado la huelga");

            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(hud.Management.IsOpen, "Esc debe cerrar el panel");
            Assert.IsFalse(boot.Paused, "Esc con el panel abierto no debe pausar");
            yield return WaitFor(() => false, 0.4f);
            StaffFigure speaker = null;
            foreach (var w in st.AllWorkers()) speaker = staff.FigureOf(w.Id);
            Assert.NotNull(speaker);
            Assert.IsTrue(speaker.Spokesperson, "El huelguista no hace de portavoz");
            var spot = speaker.Target.Value;
            speaker.GetComponent<NavMeshAgent>().Warp(spot);
            Physics.SyncTransforms();
            yield return null;
            int placards = hud.Hud.Root.Query<Label>(className: "placard").Where(l => l.resolvedStyle.display == DisplayStyle.Flex).ToList().Count;
            Assert.Greater(placards, 0, "Los huelguistas no llevan pancarta");

            LookAt(player, spot + new Vector3(0.3f, 0, -1.6f), speaker.transform.position + Vector3.up * 1.0f);
            yield return null;
            yield return null;
            yield return Tap(keyboard.eKey);
            Assert.IsTrue(hud.Management.IsOpen, "Hablar con el portavoz debe abrir la gestión");
            Assert.AreEqual(ManagementPanelView.Tab.Staff, hud.Management.View.Current);
            yield return null;
            Submit(root.Q<Button>("strike-raise"));
            yield return null;
            Assert.AreEqual(StrikeStatus.None, st.Strike, "Subir sueldos no ha acabado con la huelga");
            yield return Tap(keyboard.tabKey);
            Assert.IsFalse(hud.Management.IsOpen);
        }
    }
}
