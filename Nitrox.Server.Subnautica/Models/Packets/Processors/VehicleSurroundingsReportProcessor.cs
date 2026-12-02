using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Mirrors what a game reports about the world around its Seamoths and Prawn Suits, and hands a vehicle over when
///     that decides who can simulate it (see <see cref="EntitySimulation.HandOverByReport" />).
/// </summary>
internal sealed class VehicleSurroundingsReportProcessor(EntityRegistry entityRegistry, EntitySimulation entitySimulation) : IAuthPacketProcessor<VehicleSurroundingsReport>
{
    /// <summary>
    ///     More than any world holds; a report beyond it is not read, so that a modified game cannot fill the server's
    ///     memory with ids.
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
            // Only what is a Seamoth or a Prawn Suit on the server is kept
            if (vehicleId == null || !entityRegistry.TryGetEntityById(vehicleId, out VehicleEntity vehicle) || !SimulationSurroundings.ReportsSurroundings(vehicle))
            {
                continue;
            }
            reporter.ReportedVehicleSurroundings.Set(vehicleId, settled);
            entitySimulation.HandOverByReport(reporter, vehicle, settled, handOvers);
        }
    }
}
