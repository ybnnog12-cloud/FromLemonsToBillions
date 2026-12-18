using System.Collections;
using Lemons.Core.Simulation;
using Lemons.Game;
using Lemons.Core.Settings;
using Lemons.Game.Player;
using Lemons.Game.Rendering;
using Lemons.Game.Shop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Lemons.Tests.PlayMode
{
    /// <summary>
    /// Criterio de M4.5 (§21): en el Bazar El Chollo se mira un artículo, se compra con E y aparece en el mundo
    /// (en su local cuando el jugador lo mira; la ropa, en las manos al momento).
    /// </summary>
    public sealed class ShopPlayTests : InputTestFixture
    {
        private const string ScenePath = "Assets/Scenes/Villalimon.unity";
        private Keyboard keyboard;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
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

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            for (float t = 0; t < seconds && !condition(); t += Time.deltaTime) yield return null;
        }

        private static void LookAt(FirstPersonController player, Vector3 from, Vector3 target)
        {
            var eye = from + Vector3.up * 1.65f;
            var dir = target - eye;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Teleport(from, yaw, pitch);
        }

        private static ShopShelfItem Shelf(string id)
        {
            foreach (var s in Object.FindObjectsByType<ShopShelfItem>(FindObjectsSortMode.None))
                if (s.ItemId == id) return s;
            Assert.Fail("No está en la estantería: " + id);
            return null;
        }

        private static ShopItemView View(string id)
        {
            foreach (var v in Object.FindObjectsByType<ShopItemView>(FindObjectsSortMode.None))
                if (v.ItemId == id) return v;
            Assert.Fail("No tiene sitio en el mundo: " + id);
            return null;
        }

        [UnityTest]
        public IEnumerator BuyInTheBazaarAndTheItemAppearsAtTheStand()
        {
            yield return LoadScene();
            var boot = Object.FindFirstObjectByType<GameBootstrap>();
            var player = Object.FindFirstObjectByType<FirstPersonController>();
            var interactor = Object.FindFirstObjectByType<Interactor>();
            var sim = boot.Ctx.Sim;
            boot.Ctx.Tutorial.TalkedToPaco();
            Assert.AreEqual(boot.Ctx.Data.Shop.Items.Count, Object.FindObjectsByType<ShopShelfItem>(FindObjectsSortMode.None).Length,
                "Cada artículo debe tener su hueco en la estantería");

            // Ir al bazar y mirar la sombrilla.
            var shelf = Shelf("lemon_parasol");
            var bazaar = GameObject.Find("BazarElChollo").transform;
            var target = shelf.transform.position + Vector3.up * 0.25f;
            var from = new Vector3(target.x, bazaar.position.y + 0.05f, target.z) + bazaar.forward * 1.4f;
            LookAt(player, from, target);
            yield return WaitFor(() => interactor.Current == shelf, 1f);
            Assert.AreEqual(shelf, interactor.Current, "Al mirar el hueco de la estantería debe poder usarse");

            // Sin dinero no se compra; con dinero, E lo compra.
            sim.State.Money = 0;
            Press(keyboard.eKey); yield return null; Release(keyboard.eKey); yield return null;
            Assert.IsFalse(shelf.Owned, "Se ha comprado sin dinero");
            sim.State.Money = 1e6;
            Press(keyboard.eKey); yield return null; Release(keyboard.eKey); yield return null;
            Assert.IsTrue(shelf.Owned, "E no ha comprado la sombrilla");
            Assert.IsTrue(sim.State.OwnedItems.Contains("lemon_parasol"));

            // Los artículos de negocios que no tienes llevan candado y no se venden.
            var locked = Shelf("tacos_lights");
            yield return WaitFor(() => false, 0.6f);
            Assert.IsTrue(locked.Locked);
            Assert.IsTrue(locked.transform.Find("Padlock").gameObject.activeSelf, "Falta el candado");
            Assert.AreEqual(CommandResult.Locked, sim.Execute(new BuyShopItemCommand { ItemId = "tacos_lights" }));

            // La sombrilla espera a que la mires para salir en el puesto.
            var view = View("lemon_parasol");
            Assert.IsTrue(view.Pending, "La sombrilla debería esperar a que se mire su sitio");
            var stand = GameObject.Find("LemonadeStand").transform;
            LookAt(player, stand.position + stand.forward * 6f + Vector3.up * 0.05f, view.transform.position + Vector3.up);
            yield return WaitFor(() => view.Shown, 1f);
            Assert.IsTrue(view.Shown, "La sombrilla no ha aparecido en el puesto");
            yield return WaitFor(() => false, 1f);
            var visual = view.transform.GetChild(0);
            Assert.IsTrue(visual.gameObject.activeInHierarchy);
            Assert.AreEqual(1f, visual.localScale.x, 0.01f, "La animación de aparición no ha terminado en su tamaño");

            // La ropa sale al momento en las manos.
            Assert.AreEqual(CommandResult.Ok, sim.Execute(new BuyShopItemCommand { ItemId = "watch" }));
            yield return null;
            yield return null;
            Assert.IsTrue(View("watch").Shown, "El reloj no está en la muñeca");
        }

        [UnityTest]
        public IEnumerator GraphicsQualityChangesRenderScaleAndRestores()
        {
            yield return LoadScene();
            var boot = Object.FindFirstObjectByType<GameBootstrap>();
            var fx = Object.FindFirstObjectByType<PostFxSettings>();
            var before = boot.Ctx.Settings.Clone();
            try
            {
                var s = before.Clone();
                s.Graphics = GraphicsQuality.Low;
                boot.ApplySettings(s);
                yield return null;
                Assert.AreEqual(GraphicsQuality.Low, fx.Current);
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                Assert.AreEqual(0.75f, urp.renderScale, 0.001f, "Bajo debería dibujar a menos resolución");
                Assert.Less(Camera.main.farClipPlane, 300f, "Bajo debería dibujar menos lejos");

                s.Graphics = GraphicsQuality.High;
                boot.ApplySettings(s);
                yield return null;
                Assert.AreEqual(1f, (GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset).renderScale, 0.001f);
                Assert.GreaterOrEqual(Camera.main.farClipPlane, 300f);
            }
            finally { boot.ApplySettings(before); }
        }
    }
}
