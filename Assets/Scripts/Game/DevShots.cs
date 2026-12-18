using System;
using System.Collections;
using System.IO;
using Lemons.Core.Simulation;
using Lemons.Game.Player;
using Lemons.Game.Staff;
using Lemons.UI;
using UnityEngine;
using UnityEngine.AI;

namespace Lemons.Game
{
    /// <summary>
    /// Herramienta de desarrollo: con el argumento <c>-lemons-shots &lt;carpeta&gt;</c> monta unas escenas fijas
    /// (primo, plantilla, panel, huelga), guarda capturas y cierra el juego. Sin ese argumento no hace nada.
    /// </summary>
    public sealed class DevShots : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private StaffPresenter staff;
        [SerializeField] private FirstPersonController player;

        private string folder;

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-lemons-shots");
            if (i < 0 || i + 1 >= args.Length) { enabled = false; return; }
            folder = args[i + 1];
            Application.runInBackground = true; // sin gestor de ventanas no hay foco y el juego se pararía
            Directory.CreateDirectory(folder);
            StartCoroutine(Run());
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Debug.Log("[Lemons] Captura " + name);
            Destroy(tex);
        }

        private void Look(Vector3 from, Vector3 target)
        {
            var dir = target - (from + Vector3.up * 1.65f);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Teleport(from, yaw, pitch);
        }

        private void Place(BusinessState st)
        {
            staff.Sync();
            foreach (var w in st.AllWorkers())
            {
                var f = staff.FigureOf(w.Id);
                if (f != null && f.Target.HasValue) f.GetComponent<NavMeshAgent>().Warp(f.Target.Value);
            }
        }

        private IEnumerator Run()
        {
            yield return Wait(1f);
            var sim = boot.Ctx.Sim;
            var id = boot.BusinessId;
            var st = sim.State.Businesses[id];
            sim.State.Money += 3000;

            boot.Ctx.Tutorial.TalkedToPaco();
            sim.OfferCousin(id);
            yield return Wait(0.5f);
            var cousin = staff.Cousin;
            cousin.GetComponent<NavMeshAgent>().Warp(GameObject.Find("CousinSpot").transform.position);
            yield return Wait(0.8f);
            Look(new Vector3(-0.4f, 0.15f, 5.2f), cousin.transform.position + Vector3.up * 0.9f);
            staff.Say(cousin, Loc.T("cousin.name"), "cousin.2");
            yield return Wait(0.4f);
            yield return Shot("m3-cousin");

            staff.HireCousin();
            for (int i = 0; i < 2; i++) sim.Execute(new HireCandidateCommand { BusinessId = id, Candidate = 0, Station = i + 1 });
            sim.Execute(new BuyMachineCommand { BusinessId = id, Station = 1 });
            Place(st);
            yield return Wait(1.5f);
            Look(new Vector3(0.8f, 0.15f, 5.0f), new Vector3(0, 1.1f, 9.2f));
            yield return Wait(0.4f);
            yield return Shot("m3-staff");

            hud.Management.Open(ManagementPanelView.Tab.Business);
            yield return Wait(0.5f);
            yield return Shot("m3-panel-business");
            hud.Management.View.SetTab(ManagementPanelView.Tab.Staff);
            yield return Wait(0.5f);
            yield return Shot("m3-panel-staff");
            hud.Management.Close();

            sim.Execute(new SetStaffPolicyCommand { BusinessId = id, WageMult = 0.5 });
            foreach (var w in st.AllWorkers()) w.Morale = 5;
            for (int i = 0; i < 40 && st.Strike != StrikeStatus.Striking; i++) sim.Advance(boot.Ctx.Data.Economy.SecondsPerGameDay * 0.1);
            Place(st);
            yield return Wait(1.2f);
            Look(new Vector3(-2.4f, 0.15f, 2.4f), new Vector3(-2.6f, 1.3f, 6.0f));
            yield return Wait(0.4f);
            yield return Shot("m3-strike");
            hud.Management.Open(ManagementPanelView.Tab.Staff);
            yield return Wait(0.5f);
            yield return Shot("m3-panel-strike");
            Application.Quit();
        }
    }
}
