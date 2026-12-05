using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game only gives the dock a new camera here. A room's cameras are entities the server sends, made once by the
///     player who builds the room (<see cref="NitroxClient.GameLogic.MapRoomCameraDocks.CreateDefaultCameras" />).
/// </summary>
public sealed partial class MapRoomCameraDocking_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCameraDocking t) => t.Start());

    public static bool Prefix() => false;
}
