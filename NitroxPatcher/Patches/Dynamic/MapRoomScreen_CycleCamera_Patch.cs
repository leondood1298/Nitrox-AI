using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The player stays with the current camera until the server grants the lock on the next one.
/// </summary>
public sealed partial class MapRoomScreen_CycleCamera_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomScreen t) => t.CycleCamera(default(int)));

    public static bool Prefix(MapRoomScreen __instance, int direction) =>
        Resolve<MapRoomCameras>().TryStartControl(__instance, direction, () => __instance.CycleCamera(direction));
}
