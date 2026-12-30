using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Synchronizes the end of a scanner room's scan.
/// </summary>
public sealed partial class uGUI_MapRoomScanner_OnCancelScan_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_MapRoomScanner t) => t.OnCancelScan());

    public static void Postfix(uGUI_MapRoomScanner __instance) => uGUI_MapRoomScanner_OnStartScan_Patch.BroadcastScan(__instance.mapRoom);
}
