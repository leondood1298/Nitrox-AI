using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// Not on MapRoomFunctionality.StartScanning, which the game also calls for its own reasons
public sealed partial class uGUI_MapRoomScanner_OnStartScan_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_MapRoomScanner t) => t.OnStartScan(default));

    public static void Postfix(uGUI_MapRoomScanner __instance) => Resolve<MapRoomScans>().TargetChosen(__instance.mapRoom);
}
