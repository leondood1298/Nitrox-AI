namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <param name="UntrackedSourceEvents">Events for sources beyond <see cref="BasePowerDiagnostics.SOURCE_CAPACITY" />, counted only here.</param>
internal readonly record struct BasePowerDiagnosticTotals(
    long Events,
    long AcceptedUpdates,
    long RejectedUpdates,
    long ConsumptionForwarded,
    float ConsumptionForwardedAmount,
    long ConsumptionAppliedByServer,
    float ConsumptionAppliedByServerAmount,
    long ConsumptionRejected,
    long UntrackedSourceEvents);
