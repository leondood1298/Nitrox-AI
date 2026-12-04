using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

// A remote player got an item first that we had already given to the local player
internal sealed class ItemClaimLostProcessor(ItemClaims itemClaims) : IClientPacketProcessor<ItemClaimLost>
{
    private readonly ItemClaims itemClaims = itemClaims;

    public Task Process(ClientProcessorContext context, ItemClaimLost packet)
    {
        itemClaims.Lost(packet);
        return Task.CompletedTask;
    }
}
