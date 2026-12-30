using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Tells the other players that a camera left its dock, and starts broadcasting its position if the local player simulates it.
/// </summary>
public sealed partial class MapRoomCameraDocking_UndockCamera_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCameraDocking t) => t.UndockCamera());

    public static void Prefix(MapRoomCameraDocking __instance, out MapRoomCamera __state) => __state = __instance.camera;

    public static void Postfix(MapRoomCamera __state)
    {
        // Picking up a camera already moves it out of the dock for everyone
        if (PacketSuppressor<EntityReparented>.IsSuppressed || Resolve<Items>().PickingUpCount > 0 || !__state.TryGetIdOrWarn(out NitroxId cameraId))
        {
            return;
        }

        Resolve<IPacketSender>().Send(new EntityReparented(cameraId, null));
        if (Resolve<SimulationOwnership>().HasAnyLockType(cameraId))
        {
            EntityPositionBroadcaster.Instance.WatchEntity(cameraId);
        }
    }
}
