namespace Nitrox.Server.Subnautica.Models.GameLogic;

internal enum ScannerRoomDiagnosticOutcome
{
    ACCEPTED,
    REJECTED,
    INVARIANT_FAILURE,

    // No request: a room's state at a named moment (load, save), to compare two moments by
    CHECKPOINT
}
