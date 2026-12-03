using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class VehicleOnPilotModeChangedProcessor(EntityRegistry entityRegistry, VehicleDockingTimes dockingTimes, ILogger<VehicleOnPilotModeChangedProcessor> logger)
    : IAuthPacketProcessor<VehicleOnPilotModeChanged>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly VehicleDockingTimes dockingTimes = dockingTimes;
    private readonly ILogger<VehicleOnPilotModeChangedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, VehicleOnPilotModeChanged packet)
    {
        if (packet.IsPiloting)
        {
            context.Sender.PlayerContext.DrivingVehicle = packet.VehicleId;
            // A docked vehicle cannot be piloted: its undocking was missed
            if (entityRegistry.TryGetEntityById(packet.VehicleId, out Entity vehicle) &&
                VehicleDockingAuthority.HasLeftBay(vehicle, false, true, dockingTimes.SinceDocked(packet.VehicleId)))
            {
                logger.ZLogInformation($"Vehicle {packet.VehicleId} is piloted by {context.Sender.Name} while the server had it docked in {vehicle.ParentId}; it left the bay");
                entityRegistry.RemoveFromParent(vehicle);
                dockingTimes.Left(packet.VehicleId);
            }
        }
        else if (packet.VehicleId.Equals(context.Sender.PlayerContext.DrivingVehicle))
        {
            // Leaving one vehicle does not end piloting another one entered since
            context.Sender.PlayerContext.DrivingVehicle = null;
        }
        // A player only seats or unseats itself, whatever session the packet named
        await context.SendToOthersAsync(new VehicleOnPilotModeChanged(packet.VehicleId, context.Sender.SessionId, packet.IsPiloting));
    }
}
