using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     What a client reports about the world around its Seamoths and Prawn Suits (see <see cref="EntitySimulation.HandOverByReport" />).
/// </summary>
internal sealed class VehicleSurroundingsReportProcessor(EntityRegistry entityRegistry, EntitySimulation entitySimulation) : IAuthPacketProcessor<VehicleSurroundingsReport>
{
    /// <summary>
    ///     More than any world holds, so that a modified client cannot fill our memory with ids.
    /// </summary>
    internal const int MAX_VEHICLES_PER_REPORT = 512;

    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly EntitySimulation entitySimulation = entitySimulation;

    public async Task Process(AuthProcessorContext context, VehicleSurroundingsReport packet)
    {
        if (packet.Settled == null || packet.Unsettled == null || packet.Settled.Count + packet.Unsettled.Count > MAX_VEHICLES_PER_REPORT)
        {
            return;
        }
        List<SimulatedEntity> handOvers = [];
        Apply(context.Sender, packet.Unsettled, false, handOvers);
        Apply(context.Sender, packet.Settled, true, handOvers);
        await entitySimulation.BroadcastSimulationChanges(handOvers);
    }

    private void Apply(Player reporter, List<NitroxId> vehicleIds, bool settled, List<SimulatedEntity> handOvers)
    {
        foreach (NitroxId vehicleId in vehicleIds)
        {
            if (vehicleId == null || !entityRegistry.TryGetEntityById(vehicleId, out VehicleEntity vehicle) || !SimulationSurroundings.ReportsSurroundings(vehicle))
            {
                continue;
            }
            reporter.ReportedVehicleSurroundings.Set(vehicleId, settled);
            entitySimulation.HandOverByReport(reporter, vehicle, settled, handOvers);
        }
    }
}
