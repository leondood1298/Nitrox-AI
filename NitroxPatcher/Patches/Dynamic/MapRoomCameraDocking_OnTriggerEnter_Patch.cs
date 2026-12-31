using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Only the player simulating a camera docks it, the others are told by a packet.
/// </summary>
public sealed partial class MapRoomCameraDocking_OnTriggerEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCameraDocking t) => t.OnTriggerEnter(default));

    public static bool Prefix(MapRoomCameraDocking __instance, Collider other, out bool __state)
    {
        __state = __instance.camera;
        return !other.TryGetComponent(out MapRoomCamera camera) ||
               (camera.TryGetNitroxId(out NitroxId cameraId) && Resolve<SimulationOwnership>().HasAnyLockType(cameraId));
    }

    /// <param name="__state">Whether there was a camera in the dock already</param>
    public static void Postfix(MapRoomCameraDocking __instance, bool __state)
    {
        if (__state || !__instance.camera)
        {
            return;
        }

        if (__instance.TryGetIdOrWarn(out NitroxId dockId) && __instance.camera.TryGetIdOrWarn(out NitroxId cameraId))
        {
            EntityPositionBroadcaster.Instance.StopWatchingEntity(cameraId);
            Resolve<IPacketSender>().Send(new MapRoomCameraDocked(cameraId, dockId));
        }
    }
}
