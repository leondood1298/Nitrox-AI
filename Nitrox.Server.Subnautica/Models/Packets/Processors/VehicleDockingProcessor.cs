using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     A vehicle docked in its simulating player's game. See <see cref="VehicleDockingAuthority" />.
/// </summary>
internal sealed class VehicleDockingProcessor(
    EntityRegistry entityRegistry,
    SimulationOwnershipData simulationOwnershipData,
    PlayerManager playerManager,
    VehicleDockingTimes dockingTimes,
    ILogger<VehicleDockingProcessor> logger)
    : IAuthPacketProcessor<VehicleDocking>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly PlayerManager playerManager = playerManager;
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

        bool senderSimulates = simulationOwnershipData.GetPlayerForLock(packet.VehicleId) == context.Sender;
        if (senderSimulates)
        {
            HashSet<NitroxId> piloted = playerManager.ConnectedPlayers().Select(player => player.PlayerContext?.DrivingVehicle).OfType<NitroxId>().ToHashSet();
            foreach (Entity leftAlready in VehicleDockingAuthority.OccupantsElsewhere(dockEntity, vehicleEntity, piloted.Contains, dockingTimes.SinceDocked))
            {
                logger.ZLogInformation($"Bay {packet.DockId} still held vehicle {leftAlready.Id}, which a player pilots; it left the bay");
                entityRegistry.RemoveFromParent(leftAlready);
                dockingTimes.Left(leftAlready.Id);
            }
        }

        switch (VehicleDockingAuthority.MayDock(vehicleEntity, dockEntity, senderSimulates))
        {
            case VehicleDockingAuthority.Decision.IGNORE:
                logger.ZLogWarningOnce($"Player {context.Sender.Name} docked vehicle {packet.VehicleId} which it does not simulate");
                return;
            case VehicleDockingAuthority.Decision.SEND_OUT:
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
