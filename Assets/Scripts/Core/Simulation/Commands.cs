namespace Lemons.Core.Simulation
{
    /// <summary>La presentación nunca toca el estado: emite comandos (§20.3).</summary>
    public interface ICommand { }

    public enum ManualQuality { Skipped = 0, Good = 1, Great = 2, Perfect = 3 }

    public sealed class UnlockBusinessCommand : ICommand { public string BusinessId; }
    /// <summary>Count = -1 significa "Máx".</summary>
    public sealed class BuyLevelCommand : ICommand { public string BusinessId; public int Station; public int Count = 1; }
    public sealed class SetPriceCommand : ICommand { public string BusinessId; public double Price; }
    public sealed class BuyMachineCommand : ICommand { public string BusinessId; public int Station; }
    public sealed class ManualSaleCommand : ICommand { public string BusinessId; public ManualQuality Quality; }
    public sealed class HireWorkerCommand : ICommand { public string BusinessId; public int Station; public int Speed = 3; public double Morale = 70; }

    public enum CommandResult { Ok, NotEnoughMoney, InvalidTarget, AlreadyDone }
}
