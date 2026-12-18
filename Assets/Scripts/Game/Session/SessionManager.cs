using System;
using System.Collections.Generic;
using System.Globalization;
using Lemons.Core.Format;
using Lemons.Core.Save;
using Lemons.Game.Player;
using Lemons.UI;
using Lemons.UI.Session;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lemons.Game.Session
{
    /// <summary>
    /// Ciclo de vida de una partida (§20.3, §13, §14.4): pantalla de título con 3 ranuras, autoguardado cada 60 s
    /// y al salir, "Guardar y volver al título" y el informe del contable al volver.
    /// </summary>
    public sealed class SessionManager : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private Lemons.Game.Audio.SfxPlayer sfx;
        [SerializeField] private float autosaveSeconds = 60f;
        /// <summary>Desde dónde se ve el puesto en el título (al atardecer, §14.4).</summary>
        [SerializeField] private Vector3 titleCameraFrom = new Vector3(-4.5f, 0.15f, 2.2f);
        [SerializeField] private Vector3 titleCameraAt = new Vector3(0.5f, 1.8f, 8.5f);

        public TitleView Title { get; private set; }
        public AccountantView Accountant { get; private set; }

        /// <summary>El título o el informe tapan el juego: el resto de la interfaz no debe reaccionar.</summary>
        public bool Blocking => (Title != null && Title.Visible) || (Accountant != null && Accountant.Visible) || consumedFrame == Time.frameCount;

        /// <summary>Fotograma en el que Esc/B ya cerró algo aquí: así la misma pulsación no abre la pausa.</summary>
        private int consumedFrame = -1;

        private float sinceSave;
        private bool leaving;

        private void Start()
        {
            // En Start (no en Awake) para quedar por encima del HUD y la pausa, que se crean en sus Awake.
            var root = hud.Root;
            Accountant = new AccountantView(root);
            Title = new TitleView(root);
            Accountant.Closed += OnAccountantClosed;
            Title.Continue += slot => Launch(() => SessionLaunch.Continue(slot));
            Title.NewGame += slot => { boot.Saves.Delete(slot); Launch(() => SessionLaunch.NewGame(slot)); };
            Title.Delete += slot => { boot.Saves.Delete(slot); Title.SetSlots(Summaries()); sfx.Play(Lemons.Game.Audio.Sfx.Click); };
            Title.SettingsChanged += s => boot.ApplySettings(s);
            Title.Quit += Quit;

            hud.PauseMenu.SaveAndTitle += () => { boot.Save(); Launch(SessionLaunch.Title); };
            hud.PauseMenu.Quit += Quit;

            switch (boot.Mode)
            {
                case LaunchMode.Title:
                    ShowTitle();
                    break;
                case LaunchMode.NewGame:
                    boot.Save(); // la ranura existe desde el primer segundo
                    break;
                case LaunchMode.Continue:
                    if (boot.Recovered) hud.Notify(Loc.T("save.recovered"), 8f);
                    if (boot.Offline != null) ShowReport(boot.Offline);
                    break;
            }
        }

        private void Update()
        {
            if (leaving) return;
            if (boot.Input.Pause.WasPressedThisFrame() || boot.Input.Back.WasPressedThisFrame())
            {
                if (Accountant.Visible) { Accountant.Close(); consumedFrame = Time.frameCount; }
                else if (Title.Visible) { Title.Back(); consumedFrame = Time.frameCount; }
            }
            if (boot.Slot < 0 || boot.Mode == LaunchMode.Title) return;
            sinceSave += Time.unscaledDeltaTime;
            if (sinceSave >= autosaveSeconds)
            {
                sinceSave = 0;
                boot.Save();
            }
        }

        private void OnApplicationQuit()
        {
            if (!leaving) boot.Save();
        }

        // ------------------------------------------------------------------ título

        public void ShowTitle()
        {
            // El puesto al atardecer (19:30 del primer día), con la ciudad viva detrás.
            var state = boot.Ctx.Sim.State;
            state.Time = boot.Ctx.Data.Economy.SecondsPerGameDay * 13.5 / 24.0;
            var dir = titleCameraAt - (titleCameraFrom + Vector3.up * 1.65f);
            player.Teleport(titleCameraFrom, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg);
            hud.Hud.SetVisible(false);
            boot.Input.UseMenu();
            FirstPersonController.LockCursor(false);
            Title.Show(Summaries(), boot.Ctx.Settings);
        }

        private List<SlotSummary> Summaries()
        {
            var list = new List<SlotSummary>();
            foreach (var info in boot.Saves.ListSlots())
            {
                var s = new SlotSummary { Exists = info.Exists, Damaged = info.Corrupt };
                if (info.Exists)
                {
                    s.Main = Loc.T("title.slotMain", Loc.Money(info.Money), info.Day + 1);
                    s.Detail = Loc.T("title.slotDetail", Duration(info.PlaySeconds), SavedAt(info.SavedAtUnix));
                }
                list.Add(s);
            }
            return list;
        }

        /// <summary>Recarga la escena con otra partida (o el título), dejando un "Cargando...".</summary>
        private void Launch(Action request)
        {
            if (leaving) return;
            leaving = true;
            request();
            sfx.Play(Lemons.Game.Audio.Sfx.Click);
            if (!Title.Visible)
            {
                hud.PauseMenu.Hide();
                Title.Show(Summaries(), boot.Ctx.Settings);
            }
            Title.ShowLoading();
            // Un fotograma para que se vea el "Cargando..." antes de la carga, que congela la pantalla un momento.
            StartCoroutine(LoadNextFrame());
        }

        private System.Collections.IEnumerator LoadNextFrame()
        {
            yield return null;
            yield return null;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void Quit()
        {
            boot.Save();
            leaving = true;
            Application.Quit();
        }

        // ------------------------------------------------------------------ informe del contable

        public void ShowReport(OfflineReport r)
        {
            boot.SetPaused(true);
            boot.Input.UseMenu();
            FirstPersonController.LockCursor(false);
            var lines = new List<ReportLine>();
            foreach (var l in r.Lines)
                lines.Add(new ReportLine(Loc.T("accountant.from", Loc.T("biz." + l.BusinessId)), Loc.Money(l.Revenue)));
            if (r.Lines.Count == 0) lines.Add(new ReportLine(Loc.T("accountant.noManagers"), Loc.Money(0)));
            if (r.Supplies > 0) lines.Add(new ReportLine(Loc.T("accountant.supplies"), "−" + Loc.Money(r.Supplies), true));
            if (r.Wages > 0) lines.Add(new ReportLine(Loc.T("accountant.wages"), "−" + Loc.Money(r.Wages), true));
            if (r.Taxes > 0) lines.Add(new ReportLine(Loc.T("accountant.taxes"), "−" + Loc.Money(r.Taxes), true));
            lines.Add(new ReportLine(Loc.T("accountant.net"), (r.Net < 0 ? "−" : "+") + Loc.Money(Math.Abs(r.Net)), r.Net < 0, true));
            string note = r.Capped ? Loc.T("accountant.capped", Duration(r.CountedSeconds)) : null;
            Accountant.Show(Loc.T("accountant.away", Duration(r.AwaySeconds)), note, lines,
                Loc.T("accountant.comment." + Mathf.Clamp(r.CommentIndex, 0, OfflineModel.CommentCount - 1)));
            sfx.Play(r.Net > 0 ? Lemons.Game.Audio.Sfx.CashBig : Lemons.Game.Audio.Sfx.Error);
        }

        private void OnAccountantClosed()
        {
            boot.SetPaused(false);
            hud.RestoreInput();
            sfx.Play(Lemons.Game.Audio.Sfx.Click);
        }

        // ------------------------------------------------------------------ formatos

        /// <summary>"2 h 15 min", "5 min" o "menos de un minuto".</summary>
        public static string Duration(double seconds)
        {
            long minutes = (long)Math.Floor(seconds / 60.0);
            if (minutes < 1) return Loc.T("time.lessMinute");
            long days = minutes / 1440, hours = minutes / 60 % 24, mins = minutes % 60;
            if (days > 0) return Loc.T("time.dh", days, hours);
            return hours > 0 ? Loc.T("time.hm", hours, mins) : Loc.T("time.m", mins);
        }

        private static string SavedAt(long unix)
        {
            var culture = Loc.Current == Language.Spanish ? CultureInfo.GetCultureInfo("es-ES") : CultureInfo.GetCultureInfo("en-US");
            return DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("g", culture);
        }
    }
}
