using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     What is known about a room's scan ends with its object, as a room built in its place gets the same id.
/// </summary>
public sealed partial class MapRoomFunctionality_OnDestroy_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomFunctionality t) => t.OnDestroy());

    public static void Postfix(MapRoomFunctionality __instance) => Resolve<MapRoomScans>().RoomDestroyed(__instance);
}
