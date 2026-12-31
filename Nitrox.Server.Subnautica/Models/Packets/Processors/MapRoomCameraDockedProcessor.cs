using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class MapRoomCameraDockedProcessor(EntityRegistry entityRegistry, ILogger<MapRoomCameraDockedProcessor> logger) : IAuthPacketProcessor<MapRoomCameraDocked>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<MapRoomCameraDockedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, MapRoomCameraDocked packet)
    {
        // Another player may have picked it up in the meantime, which makes it an inventory item
        if (!entityRegistry.TryGetEntityById(packet.CameraId, out WorldEntity cameraEntity))
        {
            logger.ZLogError($"Unable to find camera to dock {packet.CameraId}");
            return;
        }
        if (!entityRegistry.TryGetEntityById(packet.DockId, out Entity dockEntity))
        {
            logger.ZLogError($"Unable to find dock {packet.DockId} for docking camera {packet.CameraId}");
            return;
        }

        entityRegistry.ReparentEntity(cameraEntity, dockEntity);
        await context.SendToOthersAsync(packet);
    }
}
