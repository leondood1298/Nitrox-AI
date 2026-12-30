using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Lets the screens skip cameras which are controlled by another player.
/// </summary>
public sealed partial class MapRoomCamera_CanBeControlled_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.CanBeControlled(default));

    public static void Postfix(MapRoomCamera __instance, ref bool __result)
    {
        __result = __result && !(__instance.TryGetNitroxId(out NitroxId id) && Resolve<SimulationOwnership>().IsHeldExclusivelyByAnotherPlayer(id));
    }
}
