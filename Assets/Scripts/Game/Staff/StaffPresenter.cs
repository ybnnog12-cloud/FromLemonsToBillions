using System.Collections.Generic;
using Lemons.Core.Simulation;
using Lemons.Game.Audio;
using Lemons.Game.Npc;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.Staff
{
    /// <summary>
    /// Dibuja la plantilla de la simulación (§8): empleados tras el mostrador, gerente a un lado, huelguistas con
    /// pancarta delante del puesto, el primo pidiendo trabajo y las máquinas compradas. Solo lee el estado; las
    /// órdenes van como comandos.
    /// </summary>
    public sealed class StaffPresenter : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        /// <summary>Negocio que dibuja (vacío: el de la partida, el puesto de limonada).</summary>
        [SerializeField] private string businessId;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private StaffFigure workerPrefab;
        [SerializeField] private CousinNpc cousin;
        [SerializeField] private Transform door;
        [SerializeField] private Transform cousinSpot;
        [SerializeField] private Transform[] behindSlots;
        [SerializeField] private Transform[] strikeSpots;
        [SerializeField] private Transform managerSpot;
        [SerializeField] private Transform lookFront;
        [SerializeField] private Transform lookBack;
        [SerializeField] private GameObject[] machines;
        [SerializeField] private Color uniform = new Color(1f, 0.85f, 0.2f);
        [SerializeField] private Color suit = new Color(0.22f, 0.24f, 0.32f);
        [SerializeField] private Color cousinShirt = new Color(0.3f, 0.6f, 0.35f);
        [SerializeField] private Color cousinSkin = new Color(0.88f, 0.67f, 0.5f);
        [SerializeField] private Color cousinHair = new Color(0.45f, 0.28f, 0.15f);
        [SerializeField] private float walkSpeed = 1.8f;
        [SerializeField] private float voicePitch = 1.15f;

        private readonly Dictionary<string, StaffFigure> figures = new Dictionary<string, StaffFigure>();
        private readonly List<StaffFigure> pool = new List<StaffFigure>();
        private readonly List<StaffFigure> striking = new List<StaffFigure>();
        private readonly HashSet<string> alive = new HashSet<string>();
        private float syncIn;

        public int FigureCount => figures.Count;
        public CousinNpc Cousin => cousin;
        public StaffFigure FigureOf(string workerId) => figures.TryGetValue(workerId, out var f) ? f : null;

        public string BusinessId => string.IsNullOrEmpty(businessId) ? boot.BusinessId : businessId;
        private BusinessState Business => boot.Ctx.Sim.State.Businesses.TryGetValue(BusinessId, out var b) ? b : null;
        /// <summary>Hacia dónde están los clientes (los empleados los miran; los huelguistas, a la calle).</summary>
        private Vector3 Front
        {
            get { var d = lookFront.position - lookBack.position; d.y = 0; return d.sqrMagnitude > 0.001f ? d.normalized : Vector3.back; }
        }

        private void Start()
        {
            if (cousin != null)
            {
                cousin.Owner = this;
                cousin.Body.Dress(cousinShirt, cousinSkin, cousinHair);
                cousin.gameObject.SetActive(false);
            }
            Sync();
        }

        private void Update()
        {
            syncIn -= Time.deltaTime;
            if (syncIn <= 0) { syncIn = 0.25f; Sync(); }
            UpdatePlacards();
        }

        /// <summary>Pone los muñecos de acuerdo con la plantilla actual.</summary>
        public void Sync()
        {
            var st = Business;
            if (st == null) return;
            for (int i = 0; i < machines.Length && i < st.Stations.Count; i++)
                if (machines[i] != null && machines[i].activeSelf != st.Stations[i].HasMachine) machines[i].SetActive(st.Stations[i].HasMachine);

            // El primo llega cuando hay una oferta suya y aún no está en escena.
            if (cousin != null && cousin.WorkerId == null && !cousin.gameObject.activeSelf && st.Candidates.Exists(c => c.IsCousin))
            {
                cousin.Talked = 0;
                cousin.Body.Spawn(door.position, walkSpeed * 1.2f);
                cousin.Body.GoTo(cousinSpot.position, lookBack.position);
                cousin.Target = cousinSpot.position;
            }
            // Si la oferta desaparece sin contratarle (p. ej. partida nueva), se va.
            if (cousin != null && cousin.WorkerId == null && cousin.gameObject.activeSelf && cousin.Target == cousinSpot.position
                && !st.Candidates.Exists(c => c.IsCousin))
            {
                cousin.Target = door.position;
                cousin.Body.Leave(door.position, false, c => c.gameObject.SetActive(false));
            }

            bool strike = st.Strike == StrikeStatus.Striking;
            alive.Clear();
            striking.Clear();
            int k = 0;
            for (int s = 0; s < st.Stations.Count; s++)
                foreach (var w in st.Stations[s].Workers)
                {
                    alive.Add(w.Id);
                    var f = Ensure(w, uniform);
                    var spots = strike ? strikeSpots : behindSlots;
                    var spot = spots[Mathf.Min(k, spots.Length - 1)].position;
                    if (k >= spots.Length) spot += new Vector3((k - spots.Length + 1) * 0.6f, 0, 0);
                    // Trabajando miran a los clientes; en huelga, a la calle (se les ve la cara y la pancarta).
                    Send(f, spot, spot + Front * 3f);
                    f.Body.Cheering = strike;
                    f.Body.Working = !strike;
                    if (strike) striking.Add(f);
                    k++;
                }
            if (st.Manager != null)
            {
                alive.Add(st.Manager.Id);
                var f = Ensure(st.Manager, suit);
                f.Body.Cheering = false;
                f.Body.Working = false;
                Send(f, managerSpot.position, lookFront.position);
            }
            for (int i = 0; i < striking.Count; i++) striking[i].Spokesperson = i == 0;
            foreach (var f in figures.Values) if (!striking.Contains(f)) f.Spokesperson = false;

            // Despedidos o sustituidos por máquinas: se van a casa.
            List<string> gone = null;
            foreach (var kv in figures) if (!alive.Contains(kv.Key)) (gone ??= new List<string>()).Add(kv.Key);
            if (gone != null)
                foreach (var id in gone)
                {
                    var f = figures[id];
                    figures.Remove(id);
                    f.WorkerId = null;
                    f.Spokesperson = false;
                    f.Body.Cheering = false;
                    f.Body.Working = false;
                    f.Target = door.position;
                    f.Body.Leave(door.position, false, c =>
                    {
                        c.gameObject.SetActive(false);
                        if (f != cousin) pool.Add(f);
                    });
                }
        }

        private StaffFigure Ensure(WorkerState w, Color shirt)
        {
            if (figures.TryGetValue(w.Id, out var f))
            {
                if (f != cousin) f.Body.Dress(shirt, LookPalette.Skin(w.Look), LookPalette.Hair(w.Look));
                return f;
            }
            if (w.IsCousin && cousin != null)
            {
                f = cousin;
                if (!cousin.gameObject.activeSelf) cousin.Body.Spawn(door.position, walkSpeed);
            }
            else
            {
                if (pool.Count > 0) { f = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); }
                else { f = Instantiate(workerPrefab, transform); f.Owner = this; }
                f.Body.Dress(shirt, LookPalette.Skin(w.Look), LookPalette.Hair(w.Look));
                f.Body.Spawn(door.position, walkSpeed);
                f.Target = null;
            }
            f.WorkerId = w.Id;
            figures[w.Id] = f;
            return f;
        }

        private static void Send(StaffFigure f, Vector3 spot, Vector3 face)
        {
            if (f.Target.HasValue && (f.Target.Value - spot).sqrMagnitude < 0.01f) return;
            f.Target = spot;
            f.Body.GoTo(spot, face);
        }

        // Las pancartas son del HUD y las comparten todos los negocios: se numeran por fotograma.
        private static int placardFrame, placardCount;

        private void UpdatePlacards()
        {
            if (placardFrame != Time.frameCount) { placardFrame = Time.frameCount; placardCount = 0; }
            int shown = placardCount;
            if (!boot.Paused && !hud.Management.IsOpen)
                for (int i = 0; i < striking.Count; i++)
                {
                    var f = striking[i];
                    if (f == null || !f.gameObject.activeInHierarchy || !hud.TryPanel(f.HeadPosition + Vector3.up * 0.55f, out var p)) continue;
                    int slogan = (int)((uint)(f.WorkerId?.GetHashCode() ?? i) % 6u);
                    hud.Hud.SetPlacard(shown++, Loc.T("strike.slogan." + slogan), p);
                }
            placardCount = shown;
            hud.Hud.HidePlacardsFrom(shown);
        }

        public void Say(ISpeaker who, string name, string key)
        {
            string text = Loc.T(key);
            hud.Speak(name, text, who, 5f);
            sfx.Speak(text, voicePitch);
        }

        public void TalkToSpokesperson(StaffFigure f)
        {
            var w = Find(f.WorkerId);
            Say(f, w != null ? ManagementPanelView.DisplayName(w) : "", "spokesperson.line");
            hud.Management.Open(ManagementPanelView.Tab.Staff);
        }

        /// <summary>Contrata al primo en el primer puesto sin nadie (o en el exprimidor).</summary>
        public void HireCousin()
        {
            var st = Business;
            if (st == null || cousin == null) return;
            int index = st.Candidates.FindIndex(c => c.IsCousin);
            if (index < 0) return;
            int station = 0;
            for (int s = 0; s < st.Stations.Count; s++)
                if (st.Stations[s].Workers.Count == 0 && !st.Stations[s].HasMachine) { station = s; break; }
            var result = boot.Ctx.Sim.Execute(new HireCandidateCommand { BusinessId = st.Id, Candidate = index, Station = station });
            if (result != CommandResult.Ok) { sfx.Play(Sfx.Error); return; }
            Sync();
            Say(cousin, Loc.T("cousin.name"), "cousin.hired");
        }

        private WorkerState Find(string id)
        {
            if (id == null) return null;
            var st = Business;
            if (st == null) return null;
            foreach (var w in st.AllWorkers()) if (w.Id == id) return w;
            return null;
        }
    }
}
