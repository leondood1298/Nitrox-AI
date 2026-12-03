using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>
///     Applies another player's hit on a creature, vehicle or Cyclops we simulate, or our own hit sent back by the server when
///     nobody simulates the target.
/// </summary>
internal sealed class DamageActionProcessor(CreatureHealthManager creatureHealthManager) : IClientPacketProcessor<DamageAction>
{
    private readonly CreatureHealthManager creatureHealthManager = creatureHealthManager;

    public Task Process(ClientProcessorContext context, DamageAction packet)
    {
        creatureHealthManager.ReceiveForwardedHit(packet);
        return Task.CompletedTask;
    }
}
