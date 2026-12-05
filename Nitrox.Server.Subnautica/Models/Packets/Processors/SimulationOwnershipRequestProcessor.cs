using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class SimulationOwnershipRequestProcessor(SimulationOwnershipData simulationOwnershipData,
    EntitySimulation entitySimulation, EntityRegistry entityRegistry, ScannerRoomManager scannerRoomManager) : IAuthPacketProcessor<SimulationOwnershipRequest>
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ScannerRoomManager scannerRoomManager = scannerRoomManager;

    public async Task Process(AuthProcessorContext context, SimulationOwnershipRequest ownershipRequest)
    {
        await scannerRoomManager.MakeWayForExclusiveRequestAsync(context.Sender, ownershipRequest);

        if (!entityRegistry.TryGetEntityById(ownershipRequest.Id, out WorldEntity worldEntity))
        {
            await ProcessNonWorldEntityRequest(context, ownershipRequest);
            return;
        }

        List<SimulatedEntity> simulatedEntities = [.. entitySimulation.TryAcquireEntity(context.Sender, worldEntity, true, ownershipRequest.LockType, explicitRequest: true)];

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

    /// <summary>
    ///     Such as the fabricator in a Cyclops or a lifepod: no cell and nothing to propagate the lock to.
    /// </summary>
    private async Task ProcessNonWorldEntityRequest(AuthProcessorContext context, SimulationOwnershipRequest ownershipRequest)
    {
        bool acquiredLock = simulationOwnershipData.TryAcquire(ownershipRequest.Id, context.Sender, ownershipRequest.LockType);
        if (acquiredLock)
        {
            await context.SendToOthersAsync(new SimulationOwnershipChange(ownershipRequest.Id, context.Sender.SessionId, ownershipRequest.LockType));
        }
        await context.ReplyAsync(new SimulationOwnershipResponse(ownershipRequest.Id, acquiredLock, ownershipRequest.LockType));
        await scannerRoomManager.ExclusiveRequestAnsweredAsync(context.Sender, ownershipRequest, acquiredLock);
    }
}
