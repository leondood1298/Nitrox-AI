using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class MapRoomCameraUndockedProcessor : IClientPacketProcessor<MapRoomCameraUndocked>
{
    public Task Process(ClientProcessorContext context, MapRoomCameraUndocked packet)
    {
        if (!NitroxEntity.TryGetComponentFrom(packet.CameraId, out MapRoomCamera camera))
        {
            Log.Error($"[{nameof(MapRoomCameraUndockedProcessor)}] could not find MapRoomCamera component on {packet.CameraId}");
            return Task.CompletedTask;
        }

        if (camera.dockingPoint)
        {
            using (PacketSuppressor<MapRoomCameraUndocked>.Suppress())
            {
                camera.dockingPoint.UndockCamera();
            }
        }
        return Task.CompletedTask;
    }
}
