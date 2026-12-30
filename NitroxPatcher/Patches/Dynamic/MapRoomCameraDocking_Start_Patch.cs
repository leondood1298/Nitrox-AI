using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The game gives a dock a new camera every time it loads. Cameras are entities, so they are spawned by Nitrox instead.
/// </summary>
public sealed partial class MapRoomCameraDocking_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCameraDocking t) => t.Start());

    public static bool Prefix() => false;
}
