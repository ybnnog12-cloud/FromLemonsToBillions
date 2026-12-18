using System;
using Lemons.Core;
using Lemons.Core.Data;
using Lemons.Core.Save;
using Lemons.Core.Settings;
using Lemons.Core.Simulation;
using Lemons.Game.Input;
using Lemons.Game.Session;
using Lemons.Platform;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game
{
    /// <summary>
    /// Arranca una partida: carga los datos, los ajustes y el idioma, y hace avanzar la simulación (tick fijo de 10 Hz).
    /// Es el único dueño del GameContext; el resto de componentes lo reciben por referencia (sin singletons).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private TextAsset economyJson;
        [SerializeField] private TextAsset businessesJson;
        [SerializeField] private TextAsset weatherJson;
        [SerializeField] private TextAsset minigamesJson;
        [SerializeField] private TextAsset employeesJson;
        [SerializeField] private TextAsset cityJson;
        [SerializeField] private TextAsset vehiclesJson;
        [SerializeField] private TextAsset shopJson;
        [SerializeField] private string businessId = "lemonade";

        public GameContext Ctx { get; private set; }
        public LemonsInput Input { get; private set; }
        public string BusinessId => businessId;
        public bool Paused { get; private set; }

        /// <summary>Cómo ha arrancado esta escena (título, partida nueva, continuar o efímera).</summary>
        public LaunchMode Mode { get; private set; }
        /// <summary>Ranura de guardado (0-2) o -1 si la partida no se guarda.</summary>
        public int Slot { get; private set; } = -1;
        /// <summary>Segundos jugados en esta partida (se guardan).</summary>
        public double PlaySeconds { get; set; }
        /// <summary>Informe del contable pendiente de enseñar (null si no hubo tiempo fuera).</summary>
        public OfflineReport Offline { get; private set; }
        /// <summary>La partida se recuperó de una copia anterior porque el archivo principal estaba roto.</summary>
        public bool Recovered { get; private set; }
        public SaveStore Saves { get; private set; }

        /// <summary>Ajustes cambiados (desde el menú de pausa).</summary>
        public event Action<GameSettings> SettingsChanged;
        public event Action<bool> PauseChanged;

        private SettingsStore store;

        private void Awake()
        {
            Loc.EnsureReady();
            var data = DataLoader.Load(economyJson.text, businessesJson.text, weatherJson.text, minigamesJson.text, employeesJson.text,
                cityJson != null ? cityJson.text : null, vehiclesJson != null ? vehiclesJson.text : null,
                shopJson != null ? shopJson.text : null);
            store = new SettingsStore(Application.persistentDataPath);
            var settings = store.Load();
            Loc.SetLanguage(settings.ResolveLanguage(Application.systemLanguage == SystemLanguage.Spanish ? "es" : "en"));
            Saves = new SaveStore(Application.persistentDataPath, data.Economy.SecondsPerGameDay);
            Ctx = new GameContext(data, StartState(data), settings);
            if (Offline != null) Ctx.Sim.ApplyOffline(Offline);
            Input = new LemonsInput();
            Time.timeScale = 1f;
        }

        /// <summary>Elige el estado inicial según lo pedido en SessionLaunch (y la línea de órdenes para las capturas).</summary>
        private GameState StartState(GameData data)
        {
            Mode = SessionLaunch.Mode;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-lemons-shots") >= 0) Mode = LaunchMode.Ephemeral;
            ulong seed = (ulong)DateTime.UtcNow.Ticks;
            if (Mode == LaunchMode.Continue && Saves.TryLoad(SessionLaunch.Slot, out var save, out bool recovered))
            {
                Slot = SessionLaunch.Slot;
                Recovered = recovered;
                PlaySeconds = save.PlaySeconds;
                double away = Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeSeconds() - save.SavedAtUnix);
                var report = OfflineModel.Compute(data, save.State, away);
                if (report.HasReport) Offline = report;
                return save.State;
            }
            if (Mode == LaunchMode.Continue) Mode = LaunchMode.NewGame; // ranura vacía o rota del todo: se empieza de cero
            if (Mode == LaunchMode.NewGame) Slot = SessionLaunch.Slot;
            return GameSimulation.NewGame(data, seed);
        }

        /// <summary>Guarda la partida en su ranura (no hace nada en el título ni en partidas efímeras).</summary>
        public bool Save()
        {
            if (Slot < 0 || Ctx == null) return false;
            try
            {
                Saves.Save(Slot, SaveCodec.Serialize(Ctx.Sim.State, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), PlaySeconds));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Lemons] No se pudo guardar la partida: " + e.Message);
                return false;
            }
        }

        private void Start() => SettingsChanged?.Invoke(Ctx.Settings);

        private void Update()
        {
            if (Paused) return;
            // En el título la ciudad sigue viva de fondo, pero esa partida no cuenta ni se guarda.
            Ctx.Sim.Advance(Time.deltaTime);
            if (Mode != LaunchMode.Title) PlaySeconds += Time.deltaTime;
        }

        public void ApplySettings(GameSettings settings)
        {
            Ctx.Settings = settings.Sanitize();
            try { store.Save(Ctx.Settings); }
            catch (Exception e) { Debug.LogWarning("[Lemons] No se pudieron guardar los ajustes: " + e.Message); }
            Loc.SetLanguage(Ctx.Settings.ResolveLanguage(Application.systemLanguage == SystemLanguage.Spanish ? "es" : "en"));
            SettingsChanged?.Invoke(Ctx.Settings);
        }

        public void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            PauseChanged?.Invoke(paused);
        }

        private void OnDestroy()
        {
            Input?.Dispose();
            Time.timeScale = 1f;
        }
    }
}
