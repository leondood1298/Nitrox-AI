using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class ResourceDiscoveredProcessor : IClientPacketProcessor<ResourceDiscovered>
{
    public Task Process(ClientProcessorContext context, ResourceDiscovered packet)
    {
        TrackedResource resource = packet.Resource;
        ResourceTrackerDatabase.Register(resource.Id.ToString(), resource.Position.ToUnity(), resource.TechType.ToUnity());
        return Task.CompletedTask;
    }
}
