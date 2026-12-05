using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Only the simulating player is told, so the energy is taken once.
/// </summary>
internal sealed class VehicleEnergyDrainedProcessor(SimulationOwnershipData simulationOwnershipData) : IAuthPacketProcessor<VehicleEnergyDrained>
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;

    public async Task Process(AuthProcessorContext context, VehicleEnergyDrained packet)
    {
        if (packet.Amount <= 0f || float.IsNaN(packet.Amount))
        {
            return;
        }
        Player? simulator = simulationOwnershipData.GetPlayerForLock(packet.VehicleId);
        if (simulator != null && simulator != context.Sender)
        {
            await context.SendAsync(packet, simulator.SessionId);
        }
    }
}
