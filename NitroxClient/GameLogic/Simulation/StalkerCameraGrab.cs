namespace NitroxClient.GameLogic.Simulation;

internal sealed class StalkerCameraGrab(StalkerCameraGrabs.IStalker stalker) : LockRequestContext
{
    public StalkerCameraGrabs.IStalker Stalker { get; } = stalker;
}
