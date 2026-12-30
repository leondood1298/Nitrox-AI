namespace NitroxClient.GameLogic.Simulation;

public class MapRoomCameraCycle(MapRoomScreen screen, int direction) : LockRequestContext
{
    public MapRoomScreen Screen { get; } = screen;
    public int Direction { get; } = direction;
}
