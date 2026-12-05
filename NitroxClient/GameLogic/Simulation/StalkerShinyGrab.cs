namespace NitroxClient.GameLogic.Simulation;

internal sealed class StalkerShinyGrab(StalkerShinyGrabs.IStalker stalker) : LockRequestContext
{
    public StalkerShinyGrabs.IStalker Stalker { get; } = stalker;
}
