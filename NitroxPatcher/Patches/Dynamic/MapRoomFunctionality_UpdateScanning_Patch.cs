using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game updates a room's scan every frame on every client and drains its power here; only the simulating client keeps the drain.
/// </summary>
public sealed partial class MapRoomFunctionality_UpdateScanning_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomFunctionality t) => t.UpdateScanning());

    public static void Prefix(MapRoomFunctionality __instance, out bool __state) => __state = Resolve<MapRoomScans>().BeforeScanUpdate(__instance);

    public static void Finalizer(bool __state) => Resolve<MapRoomScans>().ScanUpdated(__state);
}
