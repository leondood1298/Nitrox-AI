using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class MapRoomCameraUndockedProcessor(EntityRegistry entityRegistry, WorldEntityManager worldEntityManager, ILogger<MapRoomCameraUndockedProcessor> logger) : IAuthPacketProcessor<MapRoomCameraUndocked>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly ILogger<MapRoomCameraUndockedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, MapRoomCameraUndocked packet)
    {
        // Another player may have picked it up in the meantime, which makes it an inventory item
        if (!entityRegistry.TryGetEntityById(packet.CameraId, out WorldEntity cameraEntity))
        {
            logger.ZLogError($"Unable to find camera to undock {packet.CameraId}");
            return;
        }

        entityRegistry.RemoveFromParent(cameraEntity);
        worldEntityManager.TrackEntityInTheWorld(cameraEntity);
        await context.SendToOthersAsync(packet);
    }
}
