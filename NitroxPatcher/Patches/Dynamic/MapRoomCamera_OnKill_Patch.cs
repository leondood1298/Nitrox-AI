using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts that a camera was destroyed. It only takes damage for the player who simulates it.
/// </summary>
public sealed partial class MapRoomCamera_OnKill_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.OnKill());

    public static void Prefix(MapRoomCamera __instance)
    {
        if (__instance.TryGetIdOrWarn(out NitroxId id) && Resolve<SimulationOwnership>().HasAnyLockType(id))
        {
            Resolve<SimulationOwnership>().StopSimulatingEntity(id);
            Resolve<IPacketSender>().Send(new EntityDestroyed(id, true));
        }
    }
}
