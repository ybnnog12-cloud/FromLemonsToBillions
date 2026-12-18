using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Minigames;
using Lemons.Core.Settings;
using Lemons.Core.Simulation;
using Lemons.Core.Tutorial;
using Lemons.Game.Audio;
using Lemons.Game.City;
using Lemons.Game.Minigames;
using Lemons.Game.Vehicles;
using Lemons.Game.Npc;
using Lemons.Game.Player;
using Lemons.Game.Stand;
using Lemons.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.Game
{
    /// <summary>
    /// Lleva el estado de la partida al HUD (UI Toolkit) y gestiona la pausa. Los textos salen siempre de Loc.
    /// </summary>
    public sealed class HudPresenter : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private UIDocument document;
        [SerializeField] private StyleSheet styleSheet;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private Interactor interactor;
        [SerializeField] private LemonadeStand stand;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private MinigameHost host;
        [SerializeField] private CityView city;
        [SerializeField] private VehicleGarage garage;
        [SerializeField] private MapPresenter map;
        [SerializeField] private float floatRange = 40f;
        [SerializeField] private Lemons.Game.Shop.Confetti confetti;
        [SerializeField] private FirstPersonHands hands;
        [SerializeField] private Lemons.Game.Session.SessionManager session;

        public HudView Hud { get; private set; }
        /// <summary>Raíz de la interfaz (para las pantallas de sesión: título e informe del contable).</summary>
        public VisualElement Root => document.rootVisualElement;
        public PauseMenuView PauseMenu { get; private set; }
        public ManagementController Management { get; private set; }
        public MinigameOverlayView Minigame { get; private set; }
        public MapPresenter Map => map;

        /// <summary>El jugador está trabajando en una estación (limonada o minijuegos 2-6).</summary>
        public bool Busy => stand.Working || (host != null && host.Working);

        private ISpeaker speaker;
        private string speechName, speechText;
        private float speechUntil;
        private bool goalNotified;
        private GameSettings settings;
        /// <summary>Dinero que enseña el contador: corre hacia el real en vez de saltar.</summary>
        private double shownMoney = double.NaN;
        private readonly System.Collections.Generic.Dictionary<(string, int), int> knownLevels = new System.Collections.Generic.Dictionary<(string, int), int>();

        private void Awake()
        {
            var root = document.rootVisualElement;
            if (styleSheet != null) root.styleSheets.Add(styleSheet);
            Hud = new HudView(root);
            PauseMenu = new PauseMenuView(root);
            PauseMenu.Changed += s => boot.ApplySettings(s);
            PauseMenu.Resume += () => SetPaused(false);
            Minigame = new MinigameOverlayView(root);
            Management = new ManagementController(boot, this, sfx, root);
        }

        private void OnEnable()
        {
            boot.SettingsChanged += OnSettings;
            stand.RoundFinished += OnRound;
            stand.WorkingChanged += OnWorking;
            if (host != null) { host.RoundFinished += OnVenueRound; host.WorkingChanged += OnHostWorking; }
            if (city != null) city.DistrictOpened += OnDistrictOpened;
        }

        private void OnDisable()
        {
            boot.SettingsChanged -= OnSettings;
            stand.RoundFinished -= OnRound;
            stand.WorkingChanged -= OnWorking;
            if (host != null) { host.RoundFinished -= OnVenueRound; host.WorkingChanged -= OnHostWorking; }
            if (city != null) city.DistrictOpened -= OnDistrictOpened;
        }

        private void Start()
        {
            boot.Ctx.Sim.Events.Subscribe<SaleEvent>(OnSale);
            boot.Ctx.Sim.Events.Subscribe<TutorialStepEvent>(OnStep);
            boot.Ctx.Sim.Events.Subscribe<LevelBoughtEvent>(OnLevel);
            Management.Subscribe();
            settings = boot.Ctx.Settings;
            Debug.Log("[Lemons] Arranque correcto: Villalimón lista");
        }

        private void OnDestroy()
        {
            if (boot == null || boot.Ctx == null) return;
            boot.Ctx.Sim.Events.Unsubscribe<SaleEvent>(OnSale);
            boot.Ctx.Sim.Events.Unsubscribe<TutorialStepEvent>(OnStep);
            boot.Ctx.Sim.Events.Unsubscribe<LevelBoughtEvent>(OnLevel);
            Management.Unsubscribe();
        }

        private void OnSettings(GameSettings s) => settings = s;

        public void Notify(string text) => Hud.Notify(text);
        public void Notify(string text, float seconds) => Hud.Notify(text, seconds);

        /// <summary>Devuelve el control al modo que toque (andar, conducir o trabajar) tras cerrar un menú.</summary>
        public void RestoreInput()
        {
            if (stand.Working) { boot.Input.UseMinigame(); FirstPersonController.LockCursor(true); }
            else if (host != null && host.Working) { boot.Input.UseMinigame(); FirstPersonController.LockCursor(false); UnityEngine.Cursor.visible = false; }
            else { boot.Input.UseGameplay(); FirstPersonController.LockCursor(true); }
        }

        /// <summary>Bocadillo sobre la cabeza de un personaje durante unos segundos.</summary>
        public void Speak(string who, string text, ISpeaker from, float seconds)
        {
            speaker = from;
            speechName = who;
            speechText = text;
            speechUntil = Time.time + seconds;
        }

        public bool IsSpeaking(ISpeaker who) => speaker == who && Time.time < speechUntil;

        public void SetPaused(bool paused)
        {
            if (paused == boot.Paused) return;
            boot.SetPaused(paused);
            if (paused)
            {
                Management.View.Hide();
                if (map != null) map.Hide(false);
                boot.Input.UseMenu();
                PauseMenu.Show(boot.Ctx.Settings);
                FirstPersonController.LockCursor(false);
            }
            else
            {
                PauseMenu.Hide();
                RestoreInput();
            }
            sfx.Play(Sfx.Click);
        }

        private void OnWorking(bool working)
        {
            Hud.ShowMinigame(working);
            if (working && boot.Ctx.Tutorial.Step <= TutorialStep.FirstLemonade) Hud.ShowHint(Loc.T("hint.bossTouch"), 8f);
        }

        private void OnSale(SaleEvent e)
        {
            if (!e.Manual) return;
            string cls = e.Quality switch
            {
                ManualQuality.Perfect => "q-perfect",
                ManualQuality.Great => "q-great",
                ManualQuality.Good => "q-good",
                _ => null,
            };
            var at = CounterOf(e.BusinessId);
            if (at.HasValue) FloatAt(at.Value + Vector3.up * 0.4f, "+" + Loc.Money(e.Amount), cls);
            // Monedas hacia el contador: más cuanto mejor ha salido.
            int n = e.Quality switch { ManualQuality.Perfect => 9, ManualQuality.Great => 6, ManualQuality.Good => 4, _ => 2 };
            if (at.HasValue && TryPanel(at.Value + Vector3.up * 0.4f, out var p)) Hud.Coins(p, n);
        }

        /// <summary>Hitos de nivel (§6.2): cartel, confeti y fanfarria al cruzar 10, 25, 50...</summary>
        private void OnLevel(LevelBoughtEvent e)
        {
            var key = (e.BusinessId, e.Station);
            int before = knownLevels.TryGetValue(key, out var k) ? k : e.NewLevel - 1;
            knownLevels[key] = e.NewLevel;
            var def = boot.Ctx.Data.Business(e.BusinessId);
            foreach (var m in boot.Ctx.Data.Economy.LevelMilestones)
            {
                if (m.Level <= before || m.Level > e.NewLevel) continue;
                string station = Loc.T("station." + def.Stations[e.Station].Id);
                Hud.Celebrate(Loc.T("milestone.title"), Loc.T(m.Kind == "speed" ? "milestone.speed" : "milestone.ticket",
                    char.ToUpperInvariant(station[0]) + station.Substring(1), m.Level, Loc.Num(m.Multiplier, "0.#")));
                sfx.Play(Sfx.CashBig);
                if (hands != null) hands.Celebrate();
                var at = CounterOf(e.BusinessId);
                if (confetti != null && at.HasValue) confetti.Burst(at.Value + Vector3.up * 0.8f, 120);
                break;
            }
        }

        private Vector3? CounterOf(string businessId)
        {
            Vector3 p;
            if (businessId == boot.BusinessId) p = stand.CounterPoint;
            else
            {
                var v = city != null ? city.Venue(businessId) : null;
                if (v == null) return null;
                p = v.CounterPoint;
            }
            return (p - player.Camera.transform.position).sqrMagnitude <= floatRange * floatRange ? p : (Vector3?)null;
        }

        private void OnHostWorking(bool working)
        {
            if (working && boot.Ctx.Tutorial.Step <= TutorialStep.FirstLemonade) Hud.ShowHint(Loc.T("hint.bossTouch"), 8f);
        }

        private void OnVenueRound(VenueView venue, ManualQuality q, string comment)
        {
            string key = q switch
            {
                ManualQuality.Perfect => "quality.perfect",
                ManualQuality.Great => "quality.great",
                ManualQuality.Good => "quality.good",
                _ => "quality.skipped",
            };
            FloatAt(venue.CounterPoint + Vector3.up * 0.9f, Loc.T(key), q == ManualQuality.Perfect ? "q-perfect" : null);
            if (comment != null) FloatAt(venue.CounterPoint + Vector3.up * 1.4f, comment, "q-comment");
        }

        private void OnDistrictOpened(string districtId)
        {
            Hud.Notify(Loc.T("notif.district", Loc.T("district." + districtId)), 6f);
            sfx.Play(Sfx.CashBig);
        }

        private void OnRound(ManualQuality q, bool spilled)
        {
            string key = q switch
            {
                ManualQuality.Perfect => "quality.perfect",
                ManualQuality.Great => "quality.great",
                ManualQuality.Good => spilled ? "quality.spilled" : "quality.good",
                _ => "quality.skipped",
            };
            FloatAt(stand.CounterPoint + Vector3.up * 0.9f, Loc.T(key), q == ManualQuality.Perfect ? "q-perfect" : null);
        }

        private void OnStep(TutorialStepEvent e)
        {
            if (e.Step == TutorialStep.FirstUpgrade) Hud.ShowHint(Loc.T("hint.upgrade", boot.Input.UpgradeKey), 12f);
            else if (e.Step == TutorialStep.FirstHire) Hud.ShowHint(Loc.T("hint.firstHire"), 10f);
            else if (e.Step == TutorialStep.SaveGoal) Hud.ShowHint(Loc.T("hint.panel", boot.Input.PanelKey), 12f);
        }

        private void FloatAt(Vector3 world, string text, string cls)
        {
            if (TryPanel(world, out var p)) Hud.Float(p, text, cls);
        }

        public bool TryPanel(Vector3 world, out Vector2 panelPos)
        {
            panelPos = default;
            var cam = player.Camera;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0 || document.rootVisualElement.panel == null) return false;
            panelPos = RuntimePanelUtils.ScreenToPanel(document.rootVisualElement.panel, new Vector2(sp.x, Screen.height - sp.y));
            return true;
        }

        private void Update()
        {
            var input = boot.Input;
            bool sessionScreen = session != null && session.Blocking;
            if (sessionScreen) { }
            else if (input.Pause.WasPressedThisFrame() || input.Back.WasPressedThisFrame())
            {
                bool back = !input.Pause.WasPressedThisFrame();
                // Esc / B cierran primero el panel de gestión o el mapa; en la pausa, de los ajustes vuelven a la pausa.
                if (Management.IsOpen) Management.Close();
                else if (map != null && map.IsOpen) map.Hide(true);
                else if (boot.Paused) { if (!PauseMenu.Back()) SetPaused(false); }
                else if (!back) SetPaused(true);
            }
            else if (input.Panel.WasPressedThisFrame() && !boot.Paused) { if (map != null) map.Hide(false); Management.Toggle(); }
            // La cruceta arriba también navega por los menús: solo abre el mapa cuando no hay ninguno abierto.
            else if (input.Map.WasPressedThisFrame() && !boot.Paused && map != null && !Busy && !Management.IsOpen) map.Toggle();
            else if (Management.IsOpen && input.TabPrev.WasPressedThisFrame()) { Management.View.CycleTab(-1); sfx.Play(Sfx.Click); }
            else if (Management.IsOpen && input.TabNext.WasPressedThisFrame()) { Management.View.CycleTab(1); sfx.Play(Sfx.Click); }
            Management.Tick();

            var ctx = boot.Ctx;
            var state = ctx.Sim.State;
            var econ = ctx.Data.Economy;
            double profit = 0;
            foreach (var kv in state.Businesses) profit += EconomyModel.Flow(ctx.Data, ctx.Data.Business(kv.Key), kv.Value, state).Profit;
            string workId = host != null && host.Working ? host.BusinessId : boot.BusinessId;
            var st = state.Businesses[workId];

            double hour = EconomyModel.HourOfDay(econ, state.Time);
            int h = (int)hour, m = (int)((hour - h) * 60);
            string clock = Loc.T("hud.day", EconomyModel.Day(econ, state.Time) + 1, $"{h:00}:{m:00}");
            // Patrimonio = dinero + parte de lo invertido en negocios (economy.json, BusinessBookValue).
            // El contador corre hacia el dinero real: subir se nota (y bajar también).
            if (double.IsNaN(shownMoney)) shownMoney = state.Money;
            shownMoney += (state.Money - shownMoney) * System.Math.Min(1.0, Time.unscaledDeltaTime * 7.0);
            if (System.Math.Abs(state.Money - shownMoney) < System.Math.Max(0.005, System.Math.Abs(state.Money) * 1e-4)) shownMoney = state.Money;
            Hud.SetTopBar(Loc.Money(shownMoney), Loc.T("hud.perSecond", Loc.Money(profit)),
                Loc.T("hud.netWorth", Loc.Money(ctx.Sim.NetWorth())), state.Reputation, clock, Loc.T("weather." + state.WeatherId));
            Hud.SetBossTouch(st.BossTouch > 0 ? Loc.T("hud.bossTouch", $"{(int)st.BossTouch / 60}:{(int)st.BossTouch % 60:00}") : null);

            UpdateObjective(ctx.Tutorial);
            UpdatePrompt();
            if (stand.Working) UpdateMinigame();

            if (speaker != null && Time.time < speechUntil && TryPanel(speaker.HeadPosition, out var sp)) Hud.SetSpeech(speechName, speechText, sp);
            else Hud.SetSpeech(null, null, null);

            bool mapOpen = map != null && map.IsOpen;
            bool driving = garage != null && garage.Driving != null;
            Hud.SetCrosshair(settings.Crosshair, settings.CrosshairSize, !Busy && !boot.Paused && !Management.IsOpen && !mapOpen && !driving);
            Hud.Tick();
        }

        private void UpdateObjective(TutorialFlow t)
        {
            switch (t.Step)
            {
                case TutorialStep.MeetPaco: Hud.SetObjective(Loc.T("obj.meetPaco"), -1); break;
                case TutorialStep.FirstLemonade: Hud.SetObjective(Loc.T("obj.firstLemonade"), -1); break;
                case TutorialStep.FirstUpgrade:
                    Hud.SetObjective(t.UpgradesNeeded > 1 ? Loc.T("obj.upgrades", t.UpgradesDone, t.UpgradesNeeded) : Loc.T("obj.firstUpgrade"),
                        t.UpgradesNeeded > 1 ? (float)t.Progress : -1);
                    break;
                case TutorialStep.FirstHire: Hud.SetObjective(Loc.T("obj.firstHire"), -1); break;
                default:
                    Hud.SetObjective(Loc.T("obj.save", Loc.Money(t.SaveGoal)), (float)t.Progress);
                    if (t.Progress >= 1 && !goalNotified) { goalNotified = true; Hud.Notify(Loc.T("notif.goal"), 8f); sfx.Play(Sfx.CashBig); }
                    break;
            }
        }

        private void UpdatePrompt()
        {
            var cur = interactor.Current;
            if (Busy || boot.Paused || Management.IsOpen || (map != null && map.IsOpen)) { Hud.SetPrompt(null, null); return; }
            string vehicle = garage != null ? garage.Prompt(boot.Input) : null;
            if (cur == null) { Hud.SetPrompt(vehicle, null); return; }
            Hud.SetPrompt(cur.Prompt(boot.Input), cur.UpgradePrompt(boot.Input) ?? vehicle);
        }

        private void UpdateMinigame()
        {
            var input = boot.Input;
            var round = stand.Round;
            var cfg = stand.Round?.Config ?? boot.Ctx.Data.Minigames.Lemonade;
            string leave = Loc.T("mg.leave", input.LeaveKey);
            string skip = Loc.T("mg.skip", input.SkipKey) + "\n" + leave;
            if (round == null)
            {
                Hud.SetMinigame(0, (float)cfg.JuiceGreat, (float)cfg.JuicePerfect, false, 0, (float)cfg.SugarZoneMin, (float)cfg.SugarZoneMax,
                    Loc.T("mg.juice"), Loc.T("mg.sugar"), Loc.T(stand.IsOpen ? "mg.noCustomer" : "mg.closed"), leave);
                return;
            }
            string hint = round.Phase switch
            {
                LemonadePhase.Squeeze => Loc.T("mg.squeeze", input.SqueezeKey),
                LemonadePhase.Sweeten => Loc.T("mg.sweeten", input.StirKey, input.ConfirmKey),
                _ => Loc.T("mg.serve", input.ConfirmKey),
            };
            Hud.SetMinigame((float)round.Juice, (float)cfg.JuiceGreat, (float)cfg.JuicePerfect, round.Spilled, (float)round.Sugar,
                (float)cfg.SugarZoneMin, (float)cfg.SugarZoneMax, Loc.T("mg.juice"), Loc.T("mg.sugar"), hint, skip);
        }
    }
}
