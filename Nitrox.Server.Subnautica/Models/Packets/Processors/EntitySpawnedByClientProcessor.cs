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
    ScannerRoomManager scannerRoomManager, ItemClaims itemClaims, RepairedBaseLeaks repairedBaseLeaks, ILogger<EntitySpawnedByClientProcessor> logger)
    : IAuthPacketProcessor<EntitySpawnedByClient>
{
    private readonly RepairedBaseLeaks repairedBaseLeaks = repairedBaseLeaks;
    private readonly ILogger<EntitySpawnedByClientProcessor> logger = logger;
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly ScannerRoomManager scannerRoomManager = scannerRoomManager;
    private readonly ItemClaims itemClaims = itemClaims;

    public async Task Process(AuthProcessorContext context, EntitySpawnedByClient packet)
    {
        Entity entity = packet.Entity;

        // Its sender's game closes the leak when the repair reaches it; kept here, the leak would come back on a join
        if (entity is BaseLeakEntity && repairedBaseLeaks.Contains(entity.Id))
        {
            logger.ZLogDebug($"Dropped a report from {context.Sender.Name} of leak {entity.Id}, which was repaired before it arrived");
            return;
        }

        if (!await IsClaimWonAsync(context, packet))
        {
            return;
        }

        // Who saw the entity where it was, before it is replaced. An item someone carries is seen by everyone.
        List<Player> sawItBefore = entityRegistry.TryGetEntityById(entity.Id, out Entity? previous)
            ? playerManager.GetConnectedPlayers().Where(player => player.CanSee(previous)).ToList()
            : [];

        // If the entity already exists in the registry, it is fine to update.  This is a normal case as the player
        // may have an item in their inventory (that the registry knows about) then wants to spawn it into the world.
        MapRoomCameraMetadata? cameraState = scannerRoomManager.KeepCameraStateOnReplacement(entity);
        entityRegistry.AddOrUpdate(entity);
        if (cameraState != null)
        {
            // The others are sent the entity with this state. The client that made the entity has to be told as well:
            // the number of a new camera is the server's to give.
            await context.ReplyAsync(new EntityMetadataUpdate(entity.Id, cameraState));
        }

        List<SimulatedEntity> simulatedEntities = null;
        if (entity is WorldEntity worldEntity)
        {
            worldEntityManager.TrackEntityInTheWorld(worldEntity);

            if (packet.RequireSimulation)
            {
                // The player who made a Seamoth or Prawn Suit stands where it is. Until that game's first report
                // arrives the vehicle would count as loaded by nobody, and a bystander's report would take it away.
                if (SimulationSurroundings.ReportsSurroundings(worldEntity) && context.Sender.ReportedVehicleSurroundings.Get(worldEntity.Id) == null)
                {
                    context.Sender.ReportedVehicleSurroundings.Set(worldEntity.Id, true);
                }
                simulatedEntities = [.. entitySimulation.AssignEntityToPlayer(worldEntity, context.Sender, true)];
                SimulationOwnershipChange ownershipChangePacket = new(simulatedEntities);
                await context.SendToOthersAsync(ownershipChangePacket);
                // The client that made the entity is told too: otherwise it does not know that it simulates it, and a
                // creature it made (a CrashHome's crashfish, a hatched baby) would neither act nor send its position.
                List<SimulatedEntity> sendersEntities = simulatedEntities.Where(simulated => simulated.SessionId == context.Sender.SessionId).ToList();
                if (sendersEntities.Count > 0)
                {
                    await context.ReplyAsync(new SimulationOwnershipChange(sendersEntities));
                }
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
            switch (GetSpawnView(player.CanSee(entity), sawItBefore.Contains(player)))
            {
                case SpawnView.SEES_IT:
                    await context.SendAsync(spawnEntities, player.SessionId);
                    break;
                case SpawnView.SAW_IT_LEAVE:
                    // Forced, so that their game takes away its old copy and finds no awake cell to put the new one in.
                    // It spawns again when that game loads the cell.
                    goneFromView ??= new SpawnEntities(entity, simulatedEntities, true);
                    logger.ZLogInformation($"[DDV1] {entity.TechType} {entity.Id} left {previous?.GetType().Name} under {previous?.ParentId} for a cell {player.Name} has not loaded; telling them to remove their copy");
                    await context.SendAsync(goneFromView, player.SessionId);
                    break;
            }
        }
    }

    internal enum SpawnView
    {
        NONE,
        SEES_IT,
        SAW_IT_LEAVE
    }

    /// <summary>
    ///     Who hears of an entity a game spawned. A player who saw the entity where it was hears of it also when they do
    ///     not see where it went: an item dropped in a cell another game has not loaded otherwise stays in that game's
    ///     copy of the dropping player's inventory until a rejoin.
    /// </summary>
    internal static SpawnView GetSpawnView(bool seesItNow, bool sawItBefore) => seesItNow ? SpawnView.SEES_IT : sawItBefore ? SpawnView.SAW_IT_LEAVE : SpawnView.NONE;

    /// <summary>
    ///     Decides between two games that did the same thing at the same moment (see <see cref="ItemClaims" />). The loser
    ///     is corrected.
    /// </summary>
    /// <returns>True if the entity is to be kept.</returns>
    private async Task<bool> IsClaimWonAsync(AuthProcessorContext context, EntitySpawnedByClient packet)
    {
        Entity entity = packet.Entity;

        // An item made from a source (a fruit picked, an outcrop broken) that another game got first
        if (packet.Source != null && !itemClaims.TryClaimSource(packet.Source, context.Sender, out string? winnerName, out bool reserved))
        {
            await ItemClaimCorrections.RemoveMadeItemAsync(context, entity, winnerName, reserved);
            return false;
        }

        // An item another player holds is dropped, installed or moved by a game that has not heard of it yet
        entityRegistry.TryGetEntityById(entity.Id, out Entity? current);
        if (current != null && itemClaims.TryGetOtherHolder(current, context.Sender, out string? holderName))
        {
            await ItemClaimCorrections.PutBackAsync(context, current, holderName);
            return false;
        }

        // One plant stands on one ground: the later of two seeds planted over each other at the same moment goes to the
        // free slot the server gives it, in every game
        if (entity.ParentId != null && entityRegistry.TryGetEntityById(entity.ParentId, out Entity? planter) && PlanterSlots.IsTaken(planter, entity, out int slotToTake))
        {
            PlantableMetadata planted = (PlantableMetadata)entity.Metadata;
            await context.ReplyAsync(new PlanterSlotTaken(entity.Id, planted.SlotID, slotToTake));
            if (slotToTake < 0)
            {
                return false;
            }
            planted.SlotID = slotToTake;
        }

        // One slot holds one item: two players who filled the same slot at the same moment
        string? occupant = null;
        bool slotFree = entity switch
        {
            InstalledModuleEntity module => itemClaims.TryTakeSlot(module, context.Sender, out occupant),
            InstalledBatteryEntity battery => itemClaims.TryTakeBatterySlot(battery, out occupant),
            _ => true
        };
        if (!slotFree)
        {
            if (current != null)
            {
                await ItemClaimCorrections.PutBackAsync(context, current, occupant!);
            }
            else
            {
                await ItemClaimCorrections.RemoveMadeItemAsync(context, entity, occupant!, false);
            }
            return false;
        }
        return true;
    }
}
