using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     A vehicle leaves a docking bay in the game of the player who took it (that player asked for its lock first). See
///     <see cref="VehicleDockingAuthority" />.
/// </summary>
internal sealed class VehicleUndockingProcessor(
    EntityRegistry entityRegistry,
    SimulationOwnershipData simulationOwnershipData,
    VehicleDockingTimes dockingTimes,
    ILogger<VehicleUndockingProcessor> logger)
    : IAuthPacketProcessor<VehicleUndocking>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly VehicleDockingTimes dockingTimes = dockingTimes;
    private readonly ILogger<VehicleUndockingProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, VehicleUndocking packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.VehicleId, out Entity vehicleEntity))
        {
            logger.ZLogError($"Unable to find vehicle to undock {packet.VehicleId}");
            return;
        }

        bool senderSimulates = simulationOwnershipData.GetPlayerForLock(packet.VehicleId) == context.Sender;
        entityRegistry.TryGetEntityById(packet.DockId, out Entity dockEntity);
        bool mayUndock = VehicleDockingAuthority.MayUndock(vehicleEntity, dockEntity, senderSimulates);
        if (packet.UndockingStart)
        {
            if (!mayUndock)
            {
                logger.ZLogWarningOnce($"Player {context.Sender.Name} undocked vehicle {packet.VehicleId} from {packet.DockId} without simulating it or while it is not docked there");
                return;
            }
        }
        else if (!senderSimulates)
        {
            return;
        }

        // Also at the end of an undocking: should its start have been missed, the bay would otherwise stay taken
        if (mayUndock)
        {
            entityRegistry.RemoveFromParent(vehicleEntity);
            dockingTimes.Left(packet.VehicleId);
        }

        // The session is the sender's, whatever the packet said
        await context.SendToOthersAsync(new VehicleUndocking(packet.VehicleId, packet.DockId, context.Sender.SessionId, packet.UndockingStart));
    }
}
