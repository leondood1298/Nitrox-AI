using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class CyclopsDamagedProcessor(Cyclops cyclops) : IClientPacketProcessor<CyclopsDamaged>
{
    private readonly Cyclops cyclops = cyclops;

    public Task Process(ClientProcessorContext context, CyclopsDamaged packet)
    {
        cyclops.ReplayHit(packet);
        return Task.CompletedTask;
    }
}
