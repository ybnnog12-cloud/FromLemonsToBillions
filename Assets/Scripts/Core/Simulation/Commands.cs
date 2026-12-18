namespace Lemons.Core.Simulation
{
    /// <summary>La presentación nunca toca el estado: emite comandos (§20.3).</summary>
    public interface ICommand { }

    public enum ManualQuality { Skipped = 0, Good = 1, Great = 2, Perfect = 3 }

    public sealed class UnlockBusinessCommand : ICommand { public string BusinessId; }
    /// <summary>Permiso municipal de un barrio; con <see cref="Bribe"/>, "agilizado" con un sobre (§5.1).</summary>
    public sealed class BuyPermitCommand : ICommand { public string DistrictId; public bool Bribe; }
    public sealed class BuyVehicleCommand : ICommand { public string VehicleId; }
    /// <summary>Compra en el Bazar El Chollo (§11.3).</summary>
    public sealed class BuyShopItemCommand : ICommand { public string ItemId; }
    /// <summary>Count = -1 significa "Máx".</summary>
    public sealed class BuyLevelCommand : ICommand { public string BusinessId; public int Station; public int Count = 1; }
    public sealed class SetPriceCommand : ICommand { public string BusinessId; public double Price; }
    public sealed class BuyMachineCommand : ICommand { public string BusinessId; public int Station; }
    /// <summary>Venta hecha a mano. ExtraTip: propina adicional (fracción, p. ej. combo de tacos); ReputationDelta: el gimnasio.</summary>
    public sealed class ManualSaleCommand : ICommand { public string BusinessId; public ManualQuality Quality; public double ExtraTip; public int ReputationDelta; }
    public sealed class HireWorkerCommand : ICommand { public string BusinessId; public int Station; public int Speed = 3; public double Morale = 70; }

    // --- Plantilla (§8) ---
    /// <summary>Contratar al candidato número <c>Candidate</c> para la estación <c>Station</c>.</summary>
    public sealed class HireCandidateCommand : ICommand { public string BusinessId; public int Candidate; public int Station; }
    public sealed class FireWorkerCommand : ICommand { public string BusinessId; public string WorkerId; }
    public sealed class MoveWorkerCommand : ICommand { public string BusinessId; public string WorkerId; public int Station; }
    public sealed class PromoteManagerCommand : ICommand { public string BusinessId; public string WorkerId; }
    /// <summary>Pagar al headhunter para tener candidatos nuevos ya.</summary>
    public sealed class RefreshCandidatesCommand : ICommand { public string BusinessId; }
    /// <summary>Políticas del negocio; lo que vaya a null no cambia.</summary>
    public sealed class SetStaffPolicyCommand : ICommand { public string BusinessId; public double? WageMult; public bool? Overtime; public bool? CulturePerk; }

    public enum StrikeOption { RaiseWages, PizzaParty, ReplaceWithMachines }
    public sealed class ResolveStrikeCommand : ICommand { public string BusinessId; public StrikeOption Option; }


    // --- Eventos, periódico y rival (M6, §9-§10) ---
    public sealed class ResolveEventCommand : ICommand { public int Option; }
    public sealed class BuyPlotCommand : ICommand { public string PlotId; }
    public sealed class MarkNewspaperReadCommand : ICommand { }

    /// <summary>Failed: se intentó y salió mal (la pizza no convenció), pero el coste se paga.</summary>
    public enum CommandResult { Ok, NotEnoughMoney, InvalidTarget, AlreadyDone, Failed, Locked }
}
