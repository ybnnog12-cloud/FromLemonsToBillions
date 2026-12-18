using System;
using Lemons.Core;
using Lemons.Core.Data;
using Lemons.Core.Settings;
using Lemons.Game.Input;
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
            Ctx = GameContext.NewGame(data, (ulong)DateTime.UtcNow.Ticks, settings);
            Input = new LemonsInput();
            Time.timeScale = 1f;
        }

        private void Start() => SettingsChanged?.Invoke(Ctx.Settings);

        private void Update()
        {
            if (!Paused) Ctx.Sim.Advance(Time.deltaTime);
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
