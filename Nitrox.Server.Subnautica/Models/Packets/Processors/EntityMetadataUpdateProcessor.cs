using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntityMetadataUpdateProcessor(PlayerManager playerManager, EntityRegistry entityRegistry, SimulationOwnershipData simulationOwnershipData,
    WorldEntityManager worldEntityManager, EntitySimulation entitySimulation, ILogger<EntityMetadataUpdateProcessor> logger) : IAuthPacketProcessor<EntityMetadataUpdate>
{
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly ILogger<EntityMetadataUpdateProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, EntityMetadataUpdate packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity entity))
        {
            logger.ZLogError($"Entity metadata {packet.NewValue.GetType()} updated on an entity unknown to the server {packet.Id}");
            return;
        }

        if (packet.NewValue is CreatureMetadata creatureMetadata)
        {
            await ProcessCreatureMetadataAsync(context, entity, creatureMetadata);
            return;
        }

        if (TryProcessMetadata(context.Sender, entity, packet.NewValue))
        {
            entity.Metadata = packet.NewValue;
            await SendUpdateToVisiblePlayersAsync(context, packet, entity);
            if (packet.NewValue is CyclopsMetadata { IsDestroyed: true } && entity is VehicleEntity cyclops)
            {
                // A wreck is not saved, and the players who left the game aboard would be lost with it
                worldEntityManager.MovePlayerChildrenToRoot(cyclops);
                await DestroyDockedVehiclesAsync(context, cyclops);
            }
        }
    }

    /// <summary>
    ///     An infection is merged into the creature's metadata (see <see cref="CreatureMetadataAuthority" />) but relayed as it was sent.
    /// </summary>
    private async Task ProcessCreatureMetadataAsync(AuthProcessorContext context, Entity entity, CreatureMetadata requested)
    {
        if (requested is CreatureInfectionMetadata && !CreatureMetadataAuthority.IsFromSimulatingPlayer(simulationOwnershipData.GetPlayerForLock(entity.Id), context.Sender))
        {
            return;
        }
        // A client that missed the decided size rolled its own; the stored size is kept and that client is told it.
        // Otherwise sending it back to the sender would undo what its simulation did during the round trip
        bool bringsOtherSize = requested is CreatureInfectionMetadata { HasSize: true } && entity.Metadata is CreatureMetadata { HasSize: true } stored && stored.Size != requested.Size;
        if (CreatureMetadataAuthority.Merge(entity.Metadata, requested) is not { } accepted)
        {
            return;
        }
        entity.Metadata = accepted;
        if (bringsOtherSize)
        {
            requested.WithSize(accepted.Size);
        }
        // Other creature metadata is sent as merged (a Sea Emperor baby's drops only add up)
        CreatureMetadata shared = requested is CreatureInfectionMetadata ? requested : accepted;
        await SendUpdateToVisiblePlayersAsync(context, new EntityMetadataUpdate(entity.Id, shared), entity, bringsOtherSize);
    }

    // In the game docked vehicles die with the Cyclops (its OnKill reaches them)
    private async Task DestroyDockedVehiclesAsync(AuthProcessorContext context, Entity cyclops)
    {
        foreach (VehicleEntity docked in FindDockedVehicles(cyclops))
        {
            entitySimulation.EntityDestroyed(docked.Id);
            worldEntityManager.MovePlayerChildrenToRoot(docked);
            if (!worldEntityManager.TryDestroyEntity(docked.Id, out _))
            {
                continue;
            }
            logger.ZLogInformation($"Vehicle {docked.Id} was destroyed with the Cyclops {cyclops.Id} it was docked in");
            // Every client already lost it to the Cyclops' "OnKill"; this keeps a copy from staying anywhere
            foreach (Player player in playerManager.GetConnectedPlayers())
            {
                await context.SendAsync(new EntityDestroyed(docked.Id), player.SessionId);
            }
        }
    }

    private static List<VehicleEntity> FindDockedVehicles(Entity cyclops)
    {
        List<VehicleEntity> found = [];
        Stack<Entity> toVisit = new(cyclops.ChildEntities);
        while (toVisit.Count > 0)
        {
            Entity entity = toVisit.Pop();
            if (entity is VehicleEntity vehicle)
            {
                found.Add(vehicle);
                continue;
            }
            foreach (Entity child in entity.ChildEntities)
            {
                toVisit.Push(child);
            }
        }
        return found;
    }

    private async Task SendUpdateToVisiblePlayersAsync(AuthProcessorContext context, EntityMetadataUpdate packet, Entity entity, bool includeSender = false)
    {
        foreach (Player player in playerManager.GetConnectedPlayers())
        {
            bool updateVisibleToPlayer = player.CanSee(entity);
            if ((includeSender || player != context.Sender) && updateVisibleToPlayer)
            {
                await context.SendAsync(packet, player.SessionId);
            }
        }
    }

    private bool TryProcessMetadata(Player sendingPlayer, Entity entity, EntityMetadata metadata)
    {
        return metadata switch
        {
            PlayerMetadata playerMetadata => ProcessPlayerMetadata(sendingPlayer, entity, playerMetadata),

            // Every client asks the game's online service with its own account about a time capsule: the first answer is kept for everybody
            TimeCapsuleMetadata => entity.Metadata == null,

            // temperature is a ratchet (see ThermalPlant.QueryTemperature's Mathf.Max), so drop stale updates instead of
            // relaying them. An update with the same temperature brings the plant's power
            ThermalPlantMetadata thermalPlantMetadata => entity.Metadata is not ThermalPlantMetadata currentMetadata || thermalPlantMetadata.Temperature >= currentMetadata.Temperature,

            // A laser cut is a ratchet too: an older report of a second player cutting must not close what is open
            SealedDoorMetadata sealedDoorMetadata => entity.Metadata is not SealedDoorMetadata currentMetadata || sealedDoorMetadata.OpenedAmount >= currentMetadata.OpenedAmount,
            StarshipDoorMetadata starshipDoorMetadata => entity.Metadata is not StarshipDoorMetadata currentMetadata || starshipDoorMetadata.OpenedAmount >= currentMetadata.OpenedAmount,
            SupplyCrateMetadata supplyCrateMetadata => entity.Metadata is not SupplyCrateMetadata currentMetadata || supplyCrateMetadata.OpenedAmount >= currentMetadata.OpenedAmount,

            // Allow metadata updates from any player by default
            _ => true
        };
    }

    private bool ProcessPlayerMetadata(Player sendingPlayer, Entity entity, PlayerMetadata metadata)
    {
        if (sendingPlayer.GameObjectId == entity.Id)
        {
            sendingPlayer.EquippedItems.Clear();
            foreach (PlayerMetadata.EquippedItem item in metadata.EquippedItems)
            {
                sendingPlayer.EquippedItems.Add(item.Slot, item.Id);
            }

            return true;
        }

        logger.ZLogWarningOnce($"Player {sendingPlayer.Name} tried updating metadata of another player's entity {entity.Id}");
        return false;
    }
}
