using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class ResourceDiscoveredProcessor(ResourceTrackerManager resourceTrackerManager) : IAuthPacketProcessor<ResourceDiscovered>
{
    private readonly ResourceTrackerManager resourceTrackerManager = resourceTrackerManager;

    public async Task Process(AuthProcessorContext context, ResourceDiscovered packet)
    {
        if (resourceTrackerManager.TryAdd(packet.Resource))
        {
            await context.SendToOthersAsync(packet);
        }
    }
}
