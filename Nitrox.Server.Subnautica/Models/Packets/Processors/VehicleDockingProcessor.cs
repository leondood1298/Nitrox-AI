using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class VehicleDockingProcessor(
    EntityRegistry entityRegistry,
    SimulationOwnershipData simulationOwnershipData,
    VehicleDockingTimes dockingTimes,
    ILogger<VehicleDockingProcessor> logger)
    : IAuthPacketProcessor<VehicleDocking>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly VehicleDockingTimes dockingTimes = dockingTimes;
    private readonly ILogger<VehicleDockingProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, VehicleDocking packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.VehicleId, out Entity vehicleEntity))
        {
            logger.ZLogError($"Unable to find vehicle to dock {packet.VehicleId}");
            return;
        }

        if (!entityRegistry.TryGetEntityById(packet.DockId, out Entity dockEntity))
        {
            logger.ZLogError($"Unable to find dock {packet.DockId} for docking vehicle {packet.VehicleId}");
            return;
        }

        if (simulationOwnershipData.GetPlayerForLock(packet.VehicleId) != context.Sender)
        {
            logger.ZLogWarningOnce($"Player {context.Sender.Name} docked vehicle {packet.VehicleId} which it does not simulate");
            return;
        }
        // A bay holds one vehicle: of two docking at once, the first stays and the second is sent out again
        if (dockEntity.ChildEntities.Any(child => child is VehicleEntity && !child.Id.Equals(vehicleEntity.Id)))
        {
            logger.ZLogInformation($"Vehicle {packet.VehicleId} of {context.Sender.Name} docked into bay {packet.DockId} which holds another vehicle; sending it out");
            await context.ReplyAsync(new VehicleUndocking(packet.VehicleId, packet.DockId, context.Sender.SessionId, false));
            return;
        }

        entityRegistry.ReparentEntity(vehicleEntity, dockEntity);
        dockingTimes.Docked(packet.VehicleId);
        // The session is the sender's, whatever the packet said
        await context.SendToOthersAsync(new VehicleDocking(packet.VehicleId, packet.DockId, context.Sender.SessionId));
    }
}
