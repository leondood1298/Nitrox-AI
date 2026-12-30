using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class ResourceRemovedProcessor(ResourceTrackerManager resourceTrackerManager) : IAuthPacketProcessor<ResourceRemoved>
{
    private readonly ResourceTrackerManager resourceTrackerManager = resourceTrackerManager;

    public async Task Process(AuthProcessorContext context, ResourceRemoved packet)
    {
        if (resourceTrackerManager.Remove(packet.Id))
        {
            await context.SendToOthersAsync(packet);
        }
    }
}
