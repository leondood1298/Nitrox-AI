using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class CreatureHealthChangedProcessor(CreatureHealthManager creatureHealthManager, Entities entities) : IClientPacketProcessor<CreatureHealthChanged>
{
    private readonly CreatureHealthManager creatureHealthManager = creatureHealthManager;
    private readonly Entities entities = entities;

    public Task Process(ClientProcessorContext context, CreatureHealthChanged packet)
    {
        creatureHealthManager.ApplyRemoteHealth(packet, entities.SpawningEntities);
        return Task.CompletedTask;
    }
}
