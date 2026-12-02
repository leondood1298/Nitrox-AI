using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

internal sealed class BuildingManager
{
    private readonly IPacketSender packetSender;
    private readonly EntityRegistry entityRegistry;
    private readonly WorldEntityManager worldEntityManager;
    private readonly IOptions<SubnauticaServerOptions> options;
    private readonly ScannerRoomManager scannerRoomManager;
    private readonly ILogger<BuildingManager> logger;

    /// <summary>
    ///     The ghost each base's last finish turned into a piece, and the operation it made.
    /// </summary>
    private readonly Dictionary<NitroxId, FinishedGhost> lastFinishByBase = [];

    private sealed record FinishedGhost(NitroxId GhostId, int OperationId);

    public BuildingManager(IPacketSender packetSender, EntityRegistry entityRegistry, WorldEntityManager worldEntityManager, IOptions<SubnauticaServerOptions> options,
        ScannerRoomManager scannerRoomManager, ILogger<BuildingManager> logger)
    {
        this.packetSender = packetSender;
        this.entityRegistry = entityRegistry;
        this.worldEntityManager = worldEntityManager;
        this.options = options;
        this.scannerRoomManager = scannerRoomManager;
        this.logger = logger;
    }

    public bool AddGhost(PlaceGhost placeGhost)
    {
        GhostEntity ghostEntity = placeGhost.GhostEntity;
        if (ghostEntity.ParentId == null)
        {
            if (entityRegistry.GetEntityById(ghostEntity.Id).HasValue)
            {
                logger.ZLogError($"Trying to add a ghost to Global Root but another entity with the same id already exists (GhostId: {ghostEntity.Id})");
                return false;
            }

            worldEntityManager.AddOrUpdateGlobalRootEntity(ghostEntity);
            return true;
        }

        if (!entityRegistry.TryGetEntityById(ghostEntity.ParentId, out Entity parentEntity))
        {
            logger.ZLogError($"Trying to add a ghost to a build that isn't registered (ParentId: {ghostEntity.ParentId})");
            return false;
        }
        if (parentEntity is not BuildEntity)
        {
            logger.ZLogError($"Trying to add a ghost to an entity that is not a building (ParentId: {ghostEntity.ParentId})");
            return false;
        }
        if (parentEntity.ChildEntities.Any(childEntity => childEntity.Id.Equals(ghostEntity.Id)))
        {
            logger.ZLogError($"Trying to add a ghost to a building but another child with the same id already exists (GhostId: {ghostEntity.Id})");
            return false;
        }

        worldEntityManager.AddOrUpdateGlobalRootEntity(ghostEntity);
        return true;
    }

    public bool AddModule(PlaceModule placeModule)
    {
        ModuleEntity moduleEntity = placeModule.ModuleEntity;
        if (moduleEntity.ParentId == null)
        {
            if (entityRegistry.GetEntityById(moduleEntity.Id).HasValue)
            {
                logger.ZLogError($"Trying to add a module to Global Root but another entity with the same id already exists ({moduleEntity.Id})");
                return false;
            }

            worldEntityManager.AddOrUpdateGlobalRootEntity(moduleEntity);
            return true;
        }

        if (!entityRegistry.TryGetEntityById(moduleEntity.ParentId, out Entity parentEntity))
        {
            logger.ZLogError($"Trying to add a module to a build that isn't registered (ParentId: {moduleEntity.ParentId})");
            return false;
        }
        if (parentEntity is not BuildEntity && parentEntity is not VehicleEntity)
        {
            logger.ZLogError($"Trying to add a module to an entity that is not a building/vehicle (ParentId: {moduleEntity.ParentId})");
            return false;
        }
        if (parentEntity.ChildEntities.Any(childEntity => childEntity.Id.Equals(moduleEntity.Id)))
        {
            logger.ZLogError($"Trying to add a module to a building but another child with the same id already exists (ModuleId: {moduleEntity.Id})");
            return false;
        }

        worldEntityManager.AddOrUpdateGlobalRootEntity(moduleEntity);
        return true;
    }

    public bool ModifyConstructedAmount(Player player, ModifyConstructedAmount modifyConstructedAmount)
    {
        if (!entityRegistry.TryGetEntityById(modifyConstructedAmount.GhostId, out Entity entity))
        {
            logger.ZLogError($"Trying to modify the constructed amount of a non-registered object (GhostId: {modifyConstructedAmount.GhostId})");
            return false;
        }

        // A built piece of a base keeps the id of the ghost it came from. A player whose deconstruction of that piece was
        // refused (late operation) still has a ghost with this id and goes on unbuilding it; the server's piece is not a
        // ghost and must not be removed by it, nor would the other players' games remove it.
        if (IsBuiltBasePart(entity))
        {
            logger.ZLogWarning($"Ignoring a constructed amount from [{player.Name}] for {entity.GetType().Name} {entity.Id}, which is no ghost on the server");
            NotifyPlayerDesync(player, entity is BuildEntity ? entity.Id : entity.ParentId);
            return false;
        }

        // Certain entities with a Constructable are just "regular" WorldEntities (e.g. starship boxes) and for simplicity we'll just not persist their progress
        // since their only use is to be deconstructed to give materials to players
        if (entity is not GhostEntity && entity is not ModuleEntity)
        {
            // In case the entity was fully deconstructed
            if (modifyConstructedAmount.ConstructedAmount == 0f)
            {
                if (entity is GlobalRootEntity)
                {
                    worldEntityManager.RemoveGlobalRootEntity(entity.Id);
                }
                else
                {
                    entityRegistry.RemoveEntity(entity.Id);
                }
            }

            // In any case we'll broadcast the packet
            return true;
        }
        if (modifyConstructedAmount.ConstructedAmount == 0f)
        {
            worldEntityManager.RemoveGlobalRootEntity(entity.Id);
            return true;
        }

        switch (entity)
        {
            case GhostEntity ghostEntity:
                ghostEntity.ConstructedAmount = modifyConstructedAmount.ConstructedAmount;
                break;
            case ModuleEntity moduleEntity:
                moduleEntity.ConstructedAmount = modifyConstructedAmount.ConstructedAmount;
                break;
        }
        return true;
    }

    /// <summary>
    ///     Whether the entity is a finished part of a base (or the base itself), which only the ordered building packets change.
    /// </summary>
    internal static bool IsBuiltBasePart(Entity entity) => entity is BuildEntity or InteriorPieceEntity or MapRoomEntity or MoonpoolEntity;

    public bool CreateBase(PlaceBase placeBase)
    {
        if (!entityRegistry.TryGetEntityById(placeBase.FormerGhostId, out Entity entity))
        {
            logger.ZLogError($"Trying to place a base from a non-registered ghost (Id: {placeBase.FormerGhostId})");
            return false;
        }
        if (entity is not GhostEntity)
        {
            logger.ZLogError($"Trying to add a new build to Global Root but another build with the same id already exists (GhostId: {placeBase.FormerGhostId})");
            return false;
        }

        worldEntityManager.RemoveGlobalRootEntity(entity.Id);
        foreach (MapRoomEntity mapRoom in placeBase.BuildEntity.ChildEntities.OfType<MapRoomEntity>())
        {
            scannerRoomManager.RoomBuilt(mapRoom);
        }
        worldEntityManager.AddOrUpdateGlobalRootEntity(placeBase.BuildEntity);
        // A Scanner Room can be the first piece of a base. It then arrives nested in the base instead of as the built
        // piece of an update, and has to be tracked the same way: simulation ownership is only handed out, at build
        // time and to joining players, for tracked global root entities.
        foreach (MapRoomEntity mapRoom in placeBase.BuildEntity.ChildEntities.OfType<MapRoomEntity>())
        {
            worldEntityManager.AddOrUpdateGlobalRootEntity(mapRoom, false);
        }
        return true;
    }

    public bool UpdateBase(Player player, UpdateBase updateBase, out int operationId)
    {
        if (!entityRegistry.TryGetEntityById(updateBase.FormerGhostId, out GhostEntity formerGhost))
        {
            if (IsSameFinishAsLast(updateBase))
            {
                // Two players finished this ghost at the same moment and made the same piece: the later one has it already
                logger.ZLogInformation($"[{player.Name}] also finished ghost {updateBase.FormerGhostId} of base {updateBase.BaseId}, which is built already");
                operationId = -1;
                return false;
            }
            logger.ZLogError($"Trying to place a base from a non-registered ghost (GhostId: {updateBase.FormerGhostId})");
            NotifyPlayerDesync(player, updateBase.BaseId);
            operationId = -1;
            return false;
        }
        if (!entityRegistry.TryGetEntityById(updateBase.BaseId, out BuildEntity buildEntity))
        {
            logger.ZLogError($"Trying to update a non-registered build (BaseId: {updateBase.BaseId})");
            NotifyPlayerDesync(player, updateBase.BaseId);
            operationId = -1;
            return false;
        }
        int deltaOperations = buildEntity.OperationId + 1 - updateBase.OperationId;
        if (deltaOperations != 0 && options.Value.SafeBuilding)
        {
            logger.ZLogWarning($"Ignoring an {nameof(UpdateBase)} packet from [{player.Name}] which is {Math.Abs(deltaOperations) + (deltaOperations > 0 ? " operations ahead" : " operations late")}");
            NotifyPlayerDesync(player, updateBase.BaseId);
            operationId = -1;
            return false;
        }

        if (!ScannerRoomManager.IsValidRoomTopology(entityRegistry, updateBase))
        {
            logger.ZLogWarning($"Rejected invalid Scanner Room topology update for base {updateBase.BaseId} from [{player.Name}]");
            NotifyPlayerDesync(player, updateBase.BaseId);
            operationId = -1;
            return false;
        }

        GiveBackModuleContents(formerGhost, updateBase.BuiltPieceEntity);
        worldEntityManager.RemoveGlobalRootEntity(updateBase.FormerGhostId);
        buildEntity.BaseData = updateBase.BaseData;

        foreach (KeyValuePair<NitroxId, NitroxBaseFace> updatedChild in updateBase.UpdatedChildren)
        {
            if (entityRegistry.TryGetEntityById(updatedChild.Key, out InteriorPieceEntity childEntity))
            {
                childEntity.BaseFace = updatedChild.Value;
            }
        }
        foreach (KeyValuePair<NitroxId, NitroxInt3> updatedMoonpool in updateBase.UpdatedMoonpools)
        {
            if (entityRegistry.TryGetEntityById(updatedMoonpool.Key, out MoonpoolEntity childEntity))
            {
                childEntity.Cell = updatedMoonpool.Value;
            }
        }
        scannerRoomManager.MoveRooms(updateBase.UpdatedMapRooms);

        if (updateBase.BuiltPieceEntity != null && updateBase.BuiltPieceEntity is GlobalRootEntity builtPieceEntity)
        {
            if (builtPieceEntity is MapRoomEntity builtMapRoom)
            {
                scannerRoomManager.RoomBuilt(builtMapRoom);
            }
            worldEntityManager.AddOrUpdateGlobalRootEntity(builtPieceEntity);
        }

        NitroxId transferFromId = updateBase.ChildrenTransfer.Item1;
        NitroxId transferToId = updateBase.ChildrenTransfer.Item2;
        // A transfer is between water parks of the updated base; one naming another base's pieces is stale
        if (transferFromId != null && transferToId != null && IsChildOf(transferFromId, updateBase.BaseId) && IsChildOf(transferToId, updateBase.BaseId))
        {
            // NB: we don't want certain entities to be transferred (e.g. planters)
            entityRegistry.TransferChildren(transferFromId, transferToId, entity => entity is not PlanterEntity);

            // Edge case for when you place a new water park under another one
            if (transferFromId == transferToId && entityRegistry.TryGetEntityById(updateBase.ChildrenTransfer.Item1, out InteriorPieceEntity interiorPieceEntity) &&
                interiorPieceEntity.IsWaterPark)
            {
                // Cleaning all elements from the planter because plants are not kept in this case
                CleanPlanterChildren(interiorPieceEntity);
            }
        }

        // After transferring required children, we need to clean the waterparks that were potentially removed when being merged
        List<NitroxId> removedChildIds = buildEntity.ChildEntities.OfType<InteriorPieceEntity>()
            .Where(entity => entity.IsWaterPark).Select(childEntity => childEntity.Id)
            .Except(updateBase.UpdatedChildren.Keys).ToList();

        foreach (NitroxId removedChildId in removedChildIds)
        {
            if (!entityRegistry.TryGetEntityById(removedChildId, out InteriorPieceEntity removedWaterPark))
            {
                continue;
            }
            // The merged one gave its fish to the other above. Another missing from the builder's list may only be
            // missing from the builder's game (one that failed to spawn it): it is not removed with what lives in it.
            if (removedChildId != transferFromId && !IsEmptyWaterPark(removedWaterPark))
            {
                logger.ZLogWarning($"[{player.Name}] did not list water park {removedChildId} of base {updateBase.BaseId}, which still holds {removedWaterPark.ChildEntities.Count} entities; keeping it");
                continue;
            }
            worldEntityManager.RemoveGlobalRootEntity(removedChildId);
        }
        buildEntity.OperationId++;
        operationId = buildEntity.OperationId;
        lock (lastFinishByBase)
        {
            lastFinishByBase[updateBase.BaseId] = new FinishedGhost(updateBase.FormerGhostId, operationId);
        }
        return true;
    }

    /// <summary>
    ///     Whether an update for a ghost that is gone is a second player's finish of the ghost the base's last operation
    ///     finished, which left that player's game exactly as the server has the base: same operation, same base shape, and
    ///     a piece both games make alike (none, or an interior piece keeping the ghost's id). A Scanner Room (whose cameras
    ///     each game makes) and a moonpool or water park (whose ids and contents move) are left to the resync.
    /// </summary>
    internal bool IsSameFinishAsLast(UpdateBase updateBase)
    {
        FinishedGhost? last;
        lock (lastFinishByBase)
        {
            lastFinishByBase.TryGetValue(updateBase.BaseId, out last);
        }
        if (last == null || last.GhostId != updateBase.FormerGhostId || last.OperationId != updateBase.OperationId)
        {
            return false;
        }
        if (!entityRegistry.TryGetEntityById(updateBase.BaseId, out BuildEntity buildEntity) || buildEntity.OperationId != last.OperationId ||
            !IsComplete(buildEntity.BaseData) || !IsComplete(updateBase.BaseData) || !buildEntity.BaseData.Equals(updateBase.BaseData))
        {
            return false;
        }
        if (updateBase.ChildrenTransfer.Item1 != null || updateBase.ChildrenTransfer.Item2 != null)
        {
            return false;
        }
        return updateBase.BuiltPieceEntity switch
        {
            null => true,
            InteriorPieceEntity piece => piece.Id == updateBase.FormerGhostId && !piece.IsWaterPark,
            _ => false
        };
    }

    private static bool IsComplete([NotNullWhen(true)] BaseData? baseData) =>
        baseData is { Faces: not null, Cells: not null, Links: not null, IsGlass: not null };

    private static bool IsEmptyWaterPark(InteriorPieceEntity waterPark) =>
        waterPark.ChildEntities.All(child => child is PlanterEntity && child.ChildEntities.Count == 0);

    private bool IsChildOf(NitroxId entityId, NitroxId parentId) => entityRegistry.TryGetEntityById(entityId, out Entity entity) && entity.ParentId == parentId;

    /// <summary>
    /// Removes all children from the planter(s) of the param water park (<paramref name="interiorPieceEntity"/>)
    /// </summary>
    private void CleanPlanterChildren(InteriorPieceEntity interiorPieceEntity)
    {
        NitroxId leftPlanterId = interiorPieceEntity.Id.Increment();
        NitroxId rightPlanterId = leftPlanterId.Increment();

        // We don't care if either one of those doesn't exist, we just treat both possibility
        // which avoids an o(n) search in interiorPieceEntity's children, and makes it into a o(1) get
        if (entityRegistry.TryGetEntityById(leftPlanterId, out PlanterEntity leftPlanterEntity))
        {
            entityRegistry.CleanChildren(leftPlanterEntity);
        }
        if (entityRegistry.TryGetEntityById(rightPlanterId, out PlanterEntity rightPlanterEntity))
        {
            entityRegistry.CleanChildren(rightPlanterEntity);
        }
    }

    public bool ReplaceBaseByGhost(Player player, BaseDeconstructed baseDeconstructed)
    {
        if (!entityRegistry.TryGetEntityById(baseDeconstructed.FormerBaseId, out BuildEntity buildEntity))
        {
            logger.ZLogError($"Trying to replace a non-registered build (BaseId: {baseDeconstructed.FormerBaseId})");
            return false;
        }
        // The player removed what was, for them, the last piece. Another player may have finished a piece on it meanwhile.
        int deltaOperations = buildEntity.OperationId + 1 - baseDeconstructed.OperationId;
        if (deltaOperations != 0 && options.Value.SafeBuilding)
        {
            logger.ZLogWarning($"Ignoring a {nameof(BaseDeconstructed)} packet from [{player.Name}] which is {Math.Abs(deltaOperations) + (deltaOperations > 0 ? " operations ahead" : " operations late")}");
            NotifyPlayerDesync(player, baseDeconstructed.FormerBaseId);
            return false;
        }

        worldEntityManager.RemoveGlobalRootEntity(baseDeconstructed.FormerBaseId);
        worldEntityManager.AddOrUpdateGlobalRootEntity(baseDeconstructed.ReplacerGhost);
        return true;
    }

    public bool ReplacePieceByGhost(Player player, PieceDeconstructed pieceDeconstructed, [NotNullWhen(true)] out Entity? removedEntity, out int operationId)
    {
        if (!entityRegistry.TryGetEntityById(pieceDeconstructed.BaseId, out BuildEntity buildEntity))
        {
            logger.ZLogError($"Trying to replace a non-registered build (BaseId: {pieceDeconstructed.BaseId})");
            removedEntity = null;
            operationId = -1;
            return false;
        }
        if (entityRegistry.TryGetEntityById(pieceDeconstructed.PieceId, out GhostEntity _))
        {
            logger.ZLogError($"Trying to add a ghost to a building but another ghost child with the same id already exists (GhostId: {pieceDeconstructed.PieceId})");
            NotifyPlayerDesync(player, pieceDeconstructed.BaseId);
            removedEntity = null;
            operationId = -1;
            return false;
        }

        int deltaOperations = buildEntity.OperationId + 1 - pieceDeconstructed.OperationId;
        if (deltaOperations != 0 && options.Value.SafeBuilding)
        {
            logger.ZLogWarning($"Ignoring a {nameof(PieceDeconstructed)} packet from [{player.Name}] which is {Math.Abs(deltaOperations) + (deltaOperations > 0 ? " operations ahead" : " operations late")}");
            NotifyPlayerDesync(player, pieceDeconstructed.BaseId);
            removedEntity = null;
            operationId = -1;
            return false;
        }

        removedEntity = worldEntityManager.RemoveGlobalRootEntity(pieceDeconstructed.PieceId).Value;
        GhostEntity ghostEntity = pieceDeconstructed.ReplacerGhost;
        KeepModuleContents(removedEntity, ghostEntity);

        worldEntityManager.AddOrUpdateGlobalRootEntity(ghostEntity);
        buildEntity.BaseData = pieceDeconstructed.BaseData;
        buildEntity.OperationId++;
        operationId = buildEntity.OperationId;
        return true;
    }

    /// <summary>
    ///     What a module holds (a reactor's rods or organic matter) stays in it while it is partly deconstructed, as in the
    ///     game. The server keeps it as children of the ghost until the piece is finished again or fully removed.
    /// </summary>
    private static void KeepModuleContents(Entity? removedEntity, GhostEntity ghostEntity)
    {
        if (removedEntity is not InteriorPieceEntity { IsWaterPark: false } piece)
        {
            return;
        }
        List<Entity> contents = [.. piece.ChildEntities.Where(IsModuleContent)];
        foreach (Entity content in contents)
        {
            piece.ChildEntities.Remove(content);
            content.ParentId = ghostEntity.Id;
            ghostEntity.ChildEntities.Add(content);
        }
    }

    private static bool IsModuleContent(Entity entity) => entity is InventoryItemEntity or InstalledModuleEntity;

    /// <summary>
    ///     A module finished from a ghost gets back what the ghost kept for it. The server's copy is used: a player who
    ///     joined while it was a ghost had it from the server as well.
    /// </summary>
    private static void GiveBackModuleContents(GhostEntity ghost, Entity? builtPiece)
    {
        if (builtPiece is not InteriorPieceEntity piece || piece.Id != ghost.Id)
        {
            return;
        }
        List<Entity> kept = [.. ghost.ChildEntities.Where(IsModuleContent)];
        if (kept.Count == 0)
        {
            return;
        }
        piece.ChildEntities.RemoveAll(IsModuleContent);
        foreach (Entity content in kept)
        {
            ghost.ChildEntities.Remove(content);
            content.ParentId = piece.Id;
            piece.ChildEntities.Add(content);
        }
    }

    public bool CreateWaterParkPiece(WaterParkDeconstructed waterParkDeconstructed, Entity removedEntity)
    {
        if (!entityRegistry.TryGetEntityById(waterParkDeconstructed.BaseId, out BuildEntity buildEntity))
        {
            logger.ZLogError($"Trying to create a WaterPark piece in a non-registered build ({waterParkDeconstructed.BaseId})");
            return false;
        }

        InteriorPieceEntity newPiece = waterParkDeconstructed.NewWaterPark;
        worldEntityManager.AddOrUpdateGlobalRootEntity(newPiece);

        // This part doesn't need all the below register again code because in this very case
        // (a water park split between a below and an above one) the below water park is still the same
        foreach (NitroxId childId in waterParkDeconstructed.MovedChildrenIds)
        {
            entityRegistry.ReparentEntity(childId, newPiece);
        }

        if (removedEntity != null && waterParkDeconstructed.Transfer)
        {
            // Children are all removed by BuildingManager.ReplacePieceByGhost which is called before
            // so we need to re-register them
            // NB: must copy the list before because the below functions do modify newPiece.ChildEntities

            List<Entity> childEntities = [.. removedEntity.ChildEntities.Where(e => e is not PlanterEntity)];

            foreach (Entity childEntity in childEntities)
            {
                entityRegistry.RemoveFromParent(childEntity);
                childEntity.ParentId = newPiece.Id;
                if (childEntity is GlobalRootEntity childGlobalRootEntity)
                {
                    worldEntityManager.AddOrUpdateGlobalRootEntity(childGlobalRootEntity);
                }
                else
                {
                    entityRegistry.AddOrUpdate(childEntity);
                }
            }
        }

        return true;
    }

    public bool SeparateChildrenToWaterParks(LargeWaterParkDeconstructed packet)
    {
        if (packet.MovedChildrenIdsByNewHostId.Count == 0)
        {
            return true;
        }

        if (packet.PieceId == null || !entityRegistry.TryGetEntityById(packet.PieceId, out InteriorPieceEntity deconstructedPiece))
        {
            logger.ZLogError($"Could not find {nameof(InteriorPieceEntity)} with id {packet.PieceId} to be deconstructed");
            return false;
        }

        foreach (KeyValuePair<NitroxId, List<NitroxId>> entry in packet.MovedChildrenIdsByNewHostId)
        {
            if (!entityRegistry.TryGetEntityById(entry.Key, out InteriorPieceEntity waterPark))
            {
                logger.ZLogError($"Could not find {nameof(InteriorPieceEntity)} id {entry.Key} to move {entry.Value} entities to");
                continue;
            }

            foreach (NitroxId entityId in entry.Value)
            {
                entityRegistry.ReparentEntity(entityId, waterPark);
            }
        }

        return true;
    }

    /// <param name="baseId">The base the refused operation was on: the player's game resyncs it at once.</param>
    private void NotifyPlayerDesync(Player player, NitroxId? baseId)
    {
        Dictionary<NitroxId, int> operations = GetEntitiesOperations(worldEntityManager.GetGlobalRootEntities(true));
        packetSender.SendPacketAsync(new BuildingDesyncWarning(operations, baseId), player.SessionId);
    }

    public static Dictionary<NitroxId, int> GetEntitiesOperations(List<GlobalRootEntity> entities)
    {
        return entities.OfType<BuildEntity>().ToDictionary(entity => entity.Id, entity => entity.OperationId);
    }
}
