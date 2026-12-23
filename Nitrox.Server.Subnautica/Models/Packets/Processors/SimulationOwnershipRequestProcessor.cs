using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class SimulationOwnershipRequestProcessor(EntitySimulation entitySimulation, EntityRegistry entityRegistry, SimulationOwnershipData simulationOwnershipData, ScannerRoomManager scannerRoomManager)
    : IAuthPacketProcessor<SimulationOwnershipRequest>
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ScannerRoomManager scannerRoomManager = scannerRoomManager;

    public async Task Process(AuthProcessorContext context, SimulationOwnershipRequest ownershipRequest)
    {
        await scannerRoomManager.MakeWayForExclusiveRequestAsync(context.Sender, ownershipRequest);

        List<SimulatedEntity> simulatedEntities;
        if (entityRegistry.TryGetEntityById(ownershipRequest.Id, out Entity entity))
        {
            simulatedEntities = [.. entitySimulation.TryAcquireEntity(context.Sender, entity, true, ownershipRequest.LockType, explicitRequest: true)];
        }
        // Unregistered synthetic ID (ex: bench seats)
        else if (simulationOwnershipData.TryAcquire(ownershipRequest.Id, context.Sender, ownershipRequest.LockType))
        {
            simulatedEntities = [new(ownershipRequest.Id, context.Sender.SessionId, false, ownershipRequest.LockType)];
        }
        else
        {
            simulatedEntities = [];
        }

        if (simulatedEntities.Count == 0)
        {
            await context.ReplyAsync(new SimulationOwnershipResponse(ownershipRequest.Id, false, ownershipRequest.LockType));
            await scannerRoomManager.ExclusiveRequestAnsweredAsync(context.Sender, ownershipRequest, false);
            return;
        }

        await context.ReplyAsync(new SimulationOwnershipResponse(ownershipRequest.Id, true, ownershipRequest.LockType));
        await context.SendToAllAsync(new SimulationOwnershipChange(simulatedEntities));
        await scannerRoomManager.ExclusiveRequestAnsweredAsync(context.Sender, ownershipRequest, true);
    }
}
