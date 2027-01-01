using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntitySpawnedByClientProcessor(PlayerManager playerManager, EntityRegistry entityRegistry, WorldEntityManager worldEntityManager, EntitySimulation entitySimulation,
    RepairedBaseLeaks repairedBaseLeaks, ILogger<EntitySpawnedByClientProcessor> logger)
    : IAuthPacketProcessor<EntitySpawnedByClient>
{
    private readonly RepairedBaseLeaks repairedBaseLeaks = repairedBaseLeaks;
    private readonly ILogger<EntitySpawnedByClientProcessor> logger = logger;
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;

    public async Task Process(AuthProcessorContext context, EntitySpawnedByClient packet)
    {
        Entity entity = packet.Entity;

        // Kept here, a leak repaired before its report arrived would come back on a join
        if (entity is BaseLeakEntity && repairedBaseLeaks.Contains(entity.Id))
        {
            logger.ZLogDebug($"Dropped a report from {context.Sender.Name} of leak {entity.Id}, which was repaired before it arrived");
            return;
        }

        // The later of two seeds planted in one slot at the same moment moves to a free slot, or is refused when we have none to give
        if (entity.ParentId != null && entityRegistry.TryGetEntityById(entity.ParentId, out Entity? planter) && PlanterSlots.IsTaken(planter, entity, out int slotToTake))
        {
            PlantableMetadata planted = (PlantableMetadata)entity.Metadata;
            await context.ReplyAsync(new PlanterSlotTaken(entity.Id, planted.SlotID, slotToTake));
            if (slotToTake < 0)
            {
                return;
            }
            planted.SlotID = slotToTake;
        }

        List<Player> sawItBefore = entityRegistry.TryGetEntityById(entity.Id, out Entity? previous)
            ? playerManager.GetConnectedPlayers().Where(player => player.CanSee(previous)).ToList()
            : [];

        // If the entity already exists in the registry, it is fine to update.  This is a normal case as the player
        // may have an item in their inventory (that the registry knows about) then wants to spawn it into the world.
        entityRegistry.AddOrUpdate(entity);

        List<SimulatedEntity> simulatedEntities = null;
        if (entity is WorldEntity worldEntity)
        {
            worldEntityManager.TrackEntityInTheWorld(worldEntity);

            if (packet.RequireSimulation)
            {
                // Until the maker's first report the vehicle would count as loaded by nobody
                if (SimulationSurroundings.ReportsSurroundings(worldEntity) && context.Sender.ReportedVehicleSurroundings.Get(worldEntity.Id) == null)
                {
                    context.Sender.ReportedVehicleSurroundings.Set(worldEntity.Id, true);
                }
                simulatedEntities = [.. entitySimulation.AssignEntityToPlayer(worldEntity, context.Sender, true)];
                SimulationOwnershipChange ownershipChangePacket = new(simulatedEntities);
                await context.SendToAllAsync(ownershipChangePacket);
            }
        }

        SpawnEntities spawnEntities = new(entity, simulatedEntities, packet.RequireRespawn);
        SpawnEntities? goneFromView = null;
        foreach (Player player in playerManager.GetConnectedPlayers())
        {
            if (player == context.Sender)
            {
                continue;
            }
            if (player.CanSee(entity))
            {
                await context.SendAsync(spawnEntities, player.SessionId);
            }
            else if (sawItBefore.Contains(player))
            {
                // An item dropped into a cell they have not loaded would stay in their copy of the dropper's inventory.
                // Forced, so that the client removes its old copy; it spawns again when the cell loads
                goneFromView ??= new SpawnEntities(entity, simulatedEntities, true);
                await context.SendAsync(goneFromView, player.SessionId);
            }
        }
    }
}
