using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

// A remote player's seed took the planter slot we planted in a moment before
internal sealed class PlanterSlotTakenProcessor(Planters planters) : IClientPacketProcessor<PlanterSlotTaken>
{
    private readonly Planters planters = planters;

    public Task Process(ClientProcessorContext context, PlanterSlotTaken packet)
    {
        planters.SlotTaken(packet.PlantableId, packet.SlotId, packet.NewSlotId);
        return Task.CompletedTask;
    }
}
