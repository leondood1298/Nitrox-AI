namespace Nitrox.Server.Subnautica.Models.GameLogic;

// The history is bounded and the log thinned out, so only these say how often something happened
internal readonly record struct ScannerRoomDiagnosticCounters(
    long Recorded,
    long Accepted,
    long Rejected,
    long InvariantFailures,
    long Checkpoints,
    long SuppressedWarnings = 0);
