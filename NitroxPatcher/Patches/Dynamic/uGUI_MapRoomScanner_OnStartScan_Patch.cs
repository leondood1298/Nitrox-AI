using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Synchronizes the resource a scanner room scans for.
/// </summary>
public sealed partial class uGUI_MapRoomScanner_OnStartScan_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_MapRoomScanner t) => t.OnStartScan(default));

    public static void Postfix(uGUI_MapRoomScanner __instance) => BroadcastScan(__instance.mapRoom);

    internal static void BroadcastScan(MapRoomFunctionality mapRoom)
    {
        if (mapRoom.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<Entities>().BroadcastMetadataUpdate(id, new MapRoomMetadata(mapRoom.typeToScan.ToDto(), DayNightCycle.main.timePassedAsFloat));
        }
    }
}
