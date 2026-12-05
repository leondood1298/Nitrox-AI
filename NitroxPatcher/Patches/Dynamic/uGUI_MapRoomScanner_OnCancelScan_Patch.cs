using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// The stop button on the room's screen; the game's other caller, OnDisable, is skipped
public sealed partial class uGUI_MapRoomScanner_OnCancelScan_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_MapRoomScanner t) => t.OnCancelScan());

    public static void Postfix(uGUI_MapRoomScanner __instance) => Resolve<MapRoomScans>().TargetChosen(__instance.mapRoom);
}
