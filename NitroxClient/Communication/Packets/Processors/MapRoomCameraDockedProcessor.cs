using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class MapRoomCameraDockedProcessor(Entities entities) : IClientPacketProcessor<MapRoomCameraDocked>
{
    private readonly Entities entities = entities;

    public Task Process(ClientProcessorContext context, MapRoomCameraDocked packet)
    {
        if (!NitroxEntity.TryGetComponentFrom(packet.CameraId, out MapRoomCamera camera))
        {
            // A camera which is dropped into a dock is docked right away, it may still be waiting to be spawned
            if (!entities.TryReparentPendingEntity(packet.CameraId, packet.DockId))
            {
                Log.Error($"[{nameof(MapRoomCameraDockedProcessor)}] could not find MapRoomCamera component on {packet.CameraId}");
            }
            return Task.CompletedTask;
        }
        if (!NitroxEntity.TryGetComponentFrom(packet.DockId, out MapRoomCameraDocking dockingPoint))
        {
            Log.Error($"[{nameof(MapRoomCameraDockedProcessor)}] could not find MapRoomCameraDocking component on {packet.DockId}");
            return Task.CompletedTask;
        }

        EntityPositionBroadcaster.Instance.RemoveEntityMovementControl(camera.gameObject, packet.CameraId);
        dockingPoint.DockCamera(camera);
        return Task.CompletedTask;
    }
}
