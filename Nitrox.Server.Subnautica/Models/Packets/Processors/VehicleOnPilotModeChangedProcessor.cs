using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

// Piloting does not take a vehicle out of its bay here: a player can sit in a docked vehicle
internal sealed class VehicleOnPilotModeChangedProcessor : IAuthPacketProcessor<VehicleOnPilotModeChanged>
{
    public async Task Process(AuthProcessorContext context, VehicleOnPilotModeChanged packet)
    {
        if (packet.IsPiloting)
        {
            context.Sender.PlayerContext.DrivingVehicle = packet.VehicleId;
        }
        else if (packet.VehicleId.Equals(context.Sender.PlayerContext.DrivingVehicle))
        {
            // Leaving one vehicle does not end piloting another one entered since
            context.Sender.PlayerContext.DrivingVehicle = null;
        }
        await context.SendToOthersAsync(new VehicleOnPilotModeChanged(packet.VehicleId, context.Sender.SessionId, packet.IsPiloting));
    }
}
