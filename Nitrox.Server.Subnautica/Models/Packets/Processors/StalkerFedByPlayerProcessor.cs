using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class StalkerFedByPlayerProcessor(SimulationOwnershipData simulationOwnershipData) : IAuthPacketProcessor<StalkerFedByPlayer>
{
    // The most a fish feeds (MeleeAttack.TryEat, a shark-sized one)
    private const float MAX_FOOD_VALUE = 3f;

    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;

    public async Task Process(AuthProcessorContext context, StalkerFedByPlayer packet)
    {
        Player? simulatingPlayer = simulationOwnershipData.GetPlayerForLock(packet.StalkerId);
        // The simulating player's own feeding never leaves its client
        if (simulatingPlayer == null || simulatingPlayer.SessionId == context.Sender.SessionId)
        {
            return;
        }
        // A player only feeds from their own hand
        if (packet.PlayerId != context.Sender.GameObjectId || packet.FoodValue is not (> 0f and <= MAX_FOOD_VALUE))
        {
            return;
        }
        await context.SendAsync(packet, simulatingPlayer.SessionId);
    }
}
