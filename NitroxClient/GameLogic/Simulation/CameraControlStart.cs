using System;

namespace NitroxClient.GameLogic.Simulation;

// What the game was about to do when a Scanner Room camera's lock was asked for
public sealed class CameraControlStart(MapRoomScreen screen, Action runVanilla) : LockRequestContext
{
    public MapRoomScreen Screen { get; } = screen;
    public Action RunVanilla { get; } = runVanilla;
}
