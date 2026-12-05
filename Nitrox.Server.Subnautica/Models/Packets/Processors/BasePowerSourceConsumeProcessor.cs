using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Routes energy consumed from a base power source to whoever simulates it, often not the player simulating the consumer.
/// </summary>
internal sealed class BasePowerSourceConsumeProcessor(EntityRegistry entityRegistry, BasePowerManager basePowerManager)
    : IAuthPacketProcessor<BasePowerSourceConsume>
{
    public async Task Process(AuthProcessorContext context, BasePowerSourceConsume packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.SourceId, out Entity entity))
        {
            return;
        }

        ConsumptionRoute route = basePowerManager.RouteConsumption(context.Sender, entity, packet.Amount, out Player? simulator, out PowerSourceMetadata? accepted);
        switch (route)
        {
            case ConsumptionRoute.FORWARD_TO_SIMULATOR:
                await context.SendAsync(packet, simulator!.SessionId);
                break;
            case ConsumptionRoute.APPLIED_BY_SERVER:
                // Nobody simulates the source, so nobody else will tell the players its new level
                await context.SendToAllAsync(new EntityMetadataUpdate(packet.SourceId, accepted!));
                break;
            default:
                return;
        }

    }
}
