using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// The listed types come from what is loaded locally: only the room's simulating client works them out and reports them
public sealed partial class uGUI_MapRoomScanner_UpdateAvailableTechTypes_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_MapRoomScanner t) => t.UpdateAvailableTechTypes());

    public static bool Prefix(uGUI_MapRoomScanner __instance) => Resolve<MapRoomScans>().ObtainsTypesLocally(__instance);

    public static void Postfix(uGUI_MapRoomScanner __instance) => Resolve<MapRoomScans>().TypesObtained(__instance);
}
