using Lemons.Core.Economy;
using Lemons.Core.Events;
using Lemons.Core.Minigames;
using Lemons.Core.Settings;
using Lemons.Core.Simulation;
using Lemons.Core.Tutorial;
using Lemons.Game.Audio;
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

        public HudView Hud { get; private set; }
        public PauseMenuView PauseMenu { get; private set; }
        public ManagementController Management { get; private set; }

        private ISpeaker speaker;
        private string speechName, speechText;
        private float speechUntil;
        private bool goalNotified;
        private GameSettings settings;

        private void Awake()
        {
            var root = document.rootVisualElement;
            if (styleSheet != null) root.styleSheets.Add(styleSheet);
            Hud = new HudView(root);
            PauseMenu = new PauseMenuView(root);
            PauseMenu.Changed += s => boot.ApplySettings(s);
            PauseMenu.Resume += () => SetPaused(false);
            PauseMenu.Quit += Application.Quit;
            Management = new ManagementController(boot, this, stand, sfx, root);
        }

        private void OnEnable()
        {
            boot.SettingsChanged += OnSettings;
            stand.RoundFinished += OnRound;
            stand.WorkingChanged += OnWorking;
        }

        private void OnDisable()
        {
            boot.SettingsChanged -= OnSettings;
            stand.RoundFinished -= OnRound;
            stand.WorkingChanged -= OnWorking;
        }

        private void Start()
        {
            boot.Ctx.Sim.Events.Subscribe<SaleEvent>(OnSale);
            boot.Ctx.Sim.Events.Subscribe<TutorialStepEvent>(OnStep);
            Management.Subscribe();
            settings = boot.Ctx.Settings;
            Debug.Log("[Lemons] Arranque correcto: Villalimón lista");
        }

        private void OnDestroy()
        {
            if (boot == null || boot.Ctx == null) return;
            boot.Ctx.Sim.Events.Unsubscribe<SaleEvent>(OnSale);
            boot.Ctx.Sim.Events.Unsubscribe<TutorialStepEvent>(OnStep);
            Management.Unsubscribe();
        }

        private void OnSettings(GameSettings s) => settings = s;

        public void Notify(string text) => Hud.Notify(text);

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
                boot.Input.UseMenu();
                PauseMenu.Show(boot.Ctx.Settings);
                FirstPersonController.LockCursor(false);
            }
            else
            {
                PauseMenu.Hide();
                if (stand.Working) boot.Input.UseMinigame(); else boot.Input.UseGameplay();
                FirstPersonController.LockCursor(true);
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
            FloatAt(stand.CounterPoint + Vector3.up * 0.4f, "+" + Loc.Money(e.Amount), cls);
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
            if (input.Pause.WasPressedThisFrame())
            {
                // Esc cierra primero el panel de gestión; si no hay panel, pausa.
                if (Management.IsOpen) Management.Close(); else SetPaused(!boot.Paused);
            }
            else if (input.Panel.WasPressedThisFrame() && !boot.Paused) Management.Toggle();
            Management.Tick();

            var ctx = boot.Ctx;
            var state = ctx.Sim.State;
            var econ = ctx.Data.Economy;
            var def = ctx.Data.Business(boot.BusinessId);
            var st = state.Businesses[boot.BusinessId];
            var flow = EconomyModel.Flow(ctx.Data, def, st, state);

            double hour = EconomyModel.HourOfDay(econ, state.Time);
            int h = (int)hour, m = (int)((hour - h) * 60);
            string clock = Loc.T("hud.day", EconomyModel.Day(econ, state.Time) + 1, $"{h:00}:{m:00}");
            // Patrimonio en M2 = dinero: aún no hay inmuebles ni valor de negocios (M7).
            Hud.SetTopBar(Loc.Money(state.Money), Loc.T("hud.perSecond", Loc.Money(flow.Profit)),
                Loc.T("hud.netWorth", Loc.Money(state.Money)), state.Reputation, clock, Loc.T("weather." + state.WeatherId));
            Hud.SetBossTouch(st.BossTouch > 0 ? Loc.T("hud.bossTouch", $"{(int)st.BossTouch / 60}:{(int)st.BossTouch % 60:00}") : null);

            UpdateObjective(ctx.Tutorial);
            UpdatePrompt();
            if (stand.Working) UpdateMinigame();

            if (speaker != null && Time.time < speechUntil && TryPanel(speaker.HeadPosition, out var sp)) Hud.SetSpeech(speechName, speechText, sp);
            else Hud.SetSpeech(null, null, null);

            Hud.SetCrosshair(settings.Crosshair, settings.CrosshairSize, !stand.Working && !boot.Paused && !Management.IsOpen);
            Hud.Tick();
        }

        private void UpdateObjective(TutorialFlow t)
        {
            switch (t.Step)
            {
                case TutorialStep.MeetPaco: Hud.SetObjective(Loc.T("obj.meetPaco"), -1); break;
                case TutorialStep.FirstLemonade: Hud.SetObjective(Loc.T("obj.firstLemonade"), -1); break;
                case TutorialStep.FirstUpgrade: Hud.SetObjective(Loc.T("obj.firstUpgrade"), -1); break;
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
            if (cur == null || stand.Working || boot.Paused || Management.IsOpen) { Hud.SetPrompt(null, null); return; }
            Hud.SetPrompt(cur.Prompt(boot.Input), cur.UpgradePrompt(boot.Input));
        }

        private void UpdateMinigame()
        {
            var input = boot.Input;
            var round = stand.Round;
            var cfg = boot.Ctx.Data.Minigames.Lemonade;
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
