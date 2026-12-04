using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Handles a player's report that its game has no object for an entity. The simulation moves away from that player if it
///     held it: without this the entity stays frozen for everyone, a base power source would neither generate nor lose what others
///     take from it. An entity of a cell the player sees is sent to it again.
/// </summary>
internal sealed class SimulationOwnershipReleaseProcessor(PlayerManager playerManager, EntitySimulation entitySimulation, EntityRegistry entityRegistry, BasePowerDiagnostics? basePowerDiagnostics = null)
    : IAuthPacketProcessor<SimulationOwnershipRelease>
{
    public async Task Process(AuthProcessorContext context, SimulationOwnershipRelease packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity entity))
        {
            return;
        }
        bool firstReport = context.Sender.RememberMissingHere(packet.Id);
        List<Player> otherPlayers = playerManager.GetConnectedPlayersExcept(context.Sender);
        bool released = entitySimulation.TryReleaseBackgroundSimulation(context.Sender, entity, otherPlayers, out List<SimulatedEntity>? takenOver);
        basePowerDiagnostics?.RecordHandBack(entity, context.Sender.SessionId, released, takenOver != null);
        if (takenOver != null)
        {
            await entitySimulation.BroadcastSimulationChanges(takenOver);
        }

        if (entitySimulation.TryResendMissingEntity(context.Sender, entity, firstReport, out List<SimulatedEntity> simulations))
        {
            // The others hear of the new simulation; the player itself from the spawn, where its lock waits for the object
            await context.ReplyAsync(new SpawnEntities(entity, simulations));
            if (simulations.Count > 0)
            {
                await context.SendToOthersAsync(new SimulationOwnershipChange(simulations));
                return;
            }
        }
        if (released && takenOver == null)
        {
            // No player has taken simulation on the entity
            await context.SendToAllAsync(new DropSimulationOwnership([packet.Id]));
        }
    }
}
