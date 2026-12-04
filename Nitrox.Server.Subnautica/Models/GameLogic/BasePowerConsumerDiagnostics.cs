using Nitrox.Model.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

// What one player reported as consumed from a source it does not simulate, and what became of the reports.
internal readonly record struct BasePowerConsumerDiagnostics(
    SessionId Consumer,
    long Forwarded,
    float ForwardedAmount,
    long ServerApplied,
    float ServerAppliedAmount,
    long Rejected);
