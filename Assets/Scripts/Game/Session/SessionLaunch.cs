namespace Lemons.Game.Session
{
    public enum LaunchMode
    {
        /// <summary>Pantalla de título: la ciudad de fondo y las 3 ranuras.</summary>
        Title = 0,
        /// <summary>Partida nueva en una ranura (borra lo que hubiera).</summary>
        NewGame = 1,
        /// <summary>Continuar la partida de una ranura.</summary>
        Continue = 2,
        /// <summary>Partida nueva que no se guarda (tests y capturas).</summary>
        Ephemeral = 3,
    }

    /// <summary>
    /// Qué partida debe arrancar la próxima vez que se cargue la escena de la ciudad.
    /// Es lo único que sobrevive a una recarga de escena; no guarda estado de juego (§20.3).
    /// </summary>
    public static class SessionLaunch
    {
        public static LaunchMode Mode { get; private set; } = LaunchMode.Title;
        public static int Slot { get; private set; } = -1;

        public static void Title() { Mode = LaunchMode.Title; Slot = -1; }
        public static void NewGame(int slot) { Mode = LaunchMode.NewGame; Slot = slot; }
        public static void Continue(int slot) { Mode = LaunchMode.Continue; Slot = slot; }
        public static void Ephemeral() { Mode = LaunchMode.Ephemeral; Slot = -1; }
    }
}
