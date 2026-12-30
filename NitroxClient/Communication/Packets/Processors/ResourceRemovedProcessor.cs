using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class ResourceRemovedProcessor : IClientPacketProcessor<ResourceRemoved>
{
    public Task Process(ClientProcessorContext context, ResourceRemoved packet)
    {
        ResourceTrackerDatabase.Unregister(packet.Id.ToString(), packet.TechType.ToUnity());
        return Task.CompletedTask;
    }
}
