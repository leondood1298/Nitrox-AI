using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game fills a room's results with the resources loaded locally in range. Only the room's simulating client does
///     and reports the list; the others keep what the server sent.
/// </summary>
public sealed partial class MapRoomFunctionality_ObtainResourceNodes_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomFunctionality t) => t.ObtainResourceNodes(default));

    public static bool Prefix(MapRoomFunctionality __instance, TechType typeToScan) => Resolve<MapRoomScans>().ObtainsResultsLocally(__instance, typeToScan);

    public static void Postfix(MapRoomFunctionality __instance) => Resolve<MapRoomScans>().ResultsObtained(__instance);
}
