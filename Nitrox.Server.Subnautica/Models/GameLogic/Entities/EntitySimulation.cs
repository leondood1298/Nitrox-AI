using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

internal sealed partial class EntitySimulation : ISessionCleaner
{
    private const SimulationLockType DEFAULT_ENTITY_SIMULATION_LOCKTYPE = SimulationLockType.TRANSIENT;
    private readonly EntityRegistry entityRegistry;
    private readonly ILogger<EntitySimulation> logger;
    private readonly ScannerRoomManager scannerRoomManager;

    private readonly IPacketSender packetSender;
    private readonly PlayerManager playerManager;
    private readonly SimulationOwnershipData simulationOwnershipData;
    private readonly WorldEntityManager worldEntityManager;

    public EntitySimulation(IPacketSender packetSender, EntityRegistry entityRegistry, WorldEntityManager worldEntityManager,
        SimulationOwnershipData simulationOwnershipData, PlayerManager playerManager,
        ScannerRoomManager scannerRoomManager, ILogger<EntitySimulation> logger)
    {
        this.packetSender = packetSender;
        this.entityRegistry = entityRegistry;
        this.worldEntityManager = worldEntityManager;
        this.simulationOwnershipData = simulationOwnershipData;
        this.playerManager = playerManager;
        this.scannerRoomManager = scannerRoomManager;
        this.logger = logger;
    }

    /// <returns>The successfully acquired entities from the provided <paramref name="cell"/>.</returns>
    public IEnumerable<SimulatedEntity> TryAcquireCellEntities(Player player, AbsoluteEntityCell cell)
    {
        return TryAcquireEntities(player, worldEntityManager.EnumerateCellEntities(cell), true, true);
    }

    private IEnumerable<SimulatedEntity> TryAcquireEntities(Player player, IEnumerable<Entity> entities, bool checkPlayerCanSee, bool propagate)
    {
        foreach (Entity entity in entities)
        {
            if (!SimulationWhitelist.ShouldSimulateEntity(entity))
            {
                continue;
            }

            if (checkPlayerCanSee && !player.CanSee(entity))
            {
                continue;
            }

            foreach (SimulatedEntity simulatedEntity in TryAcquireEntity(player, entity, propagate))
            {
                yield return simulatedEntity;
            }
        }
    }

    /// <param name="explicitRequest">
    ///     True when the player asked for exactly this lock type. Otherwise this is a refresh (a cell coming into view, a
    ///     reassignment), which must not weaken an exclusive lock the player already holds: they may be piloting a
    ///     vehicle or controlling a Scanner Room camera.
    /// </param>
    public IEnumerable<SimulatedEntity> TryAcquireEntity(Player player, Entity entity, bool propagate, SimulationLockType simulationLockType = DEFAULT_ENTITY_SIMULATION_LOCKTYPE, bool explicitRequest = false)
    {
        SimulationLockType acquiredLockType = simulationLockType;
        if (explicitRequest)
        {
            if (!simulationOwnershipData.TryAcquire(entity.Id, player, simulationLockType))
            {
                yield break;
            }
        }
        else
        {
            if (!simulationOwnershipData.TryAcquirePreservingExistingExclusive(entity.Id, player, simulationLockType, out SimulationOwnershipData.PlayerLock acquiredLock))
            {
                yield break;
            }
            acquiredLockType = acquiredLock.LockType;
        }

        bool doesEntityMove = entity is WorldEntity worldEntity && SimulationWhitelist.ShouldSimulateEntityMovement(worldEntity);
        yield return new SimulatedEntity(entity.Id, player.SessionId, doesEntityMove, acquiredLockType);

        if (propagate && SimulationWhitelist.ShouldPropagateSimulation(entity))
        {
            foreach (SimulatedEntity simulatedEntity in TryAcquireEntities(player, entity.ChildEntities, false, propagate))
            {
                yield return simulatedEntity;
            }
        }
    }

    /// <returns>The successfully revoked simulated entities from the provided <paramref name="cell"/>.</returns>
    public IEnumerable<WorldEntity> RevokeSimulatedCellEntities(Player simulatingPlayer, AbsoluteEntityCell cell)
    {
        return RevokeEntities(simulatingPlayer, worldEntityManager.EnumerateCellEntities(cell), true);
    }

    private IEnumerable<WorldEntity> RevokeEntities(Player simulatingPlayer, IEnumerable<WorldEntity> entities, bool checkCanPlayerSee)
    {
        foreach (WorldEntity worldEntity in entities)
        {
            if (checkCanPlayerSee && simulatingPlayer.CanSee(worldEntity))
            {
                continue;
            }
            // A Scanner Room camera being controlled stays with its controller; control ends through its own lifecycle
            if (!scannerRoomManager.IsControlledBy(worldEntity.Id, simulatingPlayer) && simulationOwnershipData.RevokeIfOwner(worldEntity.Id, simulatingPlayer))
            {
                yield return worldEntity;
            }

            if (!SimulationWhitelist.ShouldPropagateSimulation(worldEntity))
            {
                continue;
            }

            // PlayerSeeOutOfCell state might remain in a tiny time frame while player unloads cell, so we propagate without checking CanSee
            foreach (WorldEntity childWorldEntity in RevokeEntities(simulatingPlayer, worldEntity.ChildEntities.OfType<WorldEntity>(), false))
            {
                yield return childWorldEntity;
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="ownershipChanges"/> with ownership changes from revoking <paramref name="player"/>'s simulated entities in <paramref name="removedCell"/>.
    /// </summary>
    public void RevokeAndReassignCellEntities(Player player, AbsoluteEntityCell removedCell, List<SimulatedEntity> ownershipChanges)
    {
        AssignEntitiesToOtherPlayers(player.SessionId, RevokeSimulatedCellEntities(player, removedCell), ownershipChanges, true);
    }

    public async Task BroadcastSimulationChanges(List<SimulatedEntity> ownershipChanges)
    {
        if (ownershipChanges.Count > 0)
        {
            SimulationOwnershipChange ownershipChange = new(ownershipChanges);
            await packetSender.SendPacketToAllAsync(ownershipChange);
        }
    }

    /// <summary>
    /// Forcefully assign an entity to a player, revoking any previous ownership.
    /// </summary>
    public IEnumerable<SimulatedEntity> AssignEntityToPlayer(WorldEntity worldEntity, Player player, bool propagate)
    {
        // An exclusive lock held by someone else means they are piloting or controlling the entity right now; that is
        // not taken away. The player keeps an exclusive lock of their own. A transient lock is taken on purpose: the
        // sender's version of the entity has just replaced the registry's, and its game already simulates it (Items.Dropped
        // takes the lock before sending). An item another player holds was refused before (ItemClaims.TryGetOtherHolder).
        bool isLocked = simulationOwnershipData.TryGetLock(worldEntity.Id, out SimulationOwnershipData.PlayerLock currentLock);
        if (!isLocked || currentLock.LockType != SimulationLockType.EXCLUSIVE)
        {
            simulationOwnershipData.ForceAcquire(worldEntity.Id, player, DEFAULT_ENTITY_SIMULATION_LOCKTYPE);
        }
        return TryAcquireEntity(player, worldEntity, propagate);
    }

    public List<SimulatedEntity> AssignGlobalRootEntitiesAndGetData(Player player)
    {
        List<SimulatedEntity> simulatedEntities = [];
        foreach (GlobalRootEntity entity in worldEntityManager.GetGlobalRootEntities())
        {
            simulationOwnershipData.TryAcquirePreservingExistingExclusive(entity.Id, player, SimulationLockType.TRANSIENT, out _);
            if (!simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock playerLock))
            {
                continue;
            }
            bool doesEntityMove = SimulationWhitelist.ShouldSimulateEntityMovement(entity);
            SimulatedEntity simulatedEntity = new(entity.Id, playerLock.Player.SessionId, doesEntityMove, playerLock.LockType);
            simulatedEntities.Add(simulatedEntity);
        }
        return simulatedEntities;
    }

    public bool TryAssignEntityToPlayers(List<Player> players, Entity entity, bool propagate, [NotNullWhen(true)] out List<SimulatedEntity>? simulatedEntities)
    {
        NitroxId id = entity.Id;

        foreach (Player player in players)
        {
            if (!player.CanSee(entity))
            {
                continue;
            }

            simulatedEntities = [.. TryAcquireEntity(player, entity, false)];
            if (simulatedEntities.Count == 0)
            {
                continue;
            }

            if (propagate && SimulationWhitelist.ShouldPropagateSimulation(entity))
            {
                foreach (Entity childEntity in entity.ChildEntities)
                {
                    simulatedEntities.AddRange(TryAcquireEntity(player, childEntity, false));
                }
            }

            logger.ZLogTrace($"Player {player.Name} has taken over simulating {id}");
            return true;

        }

        simulatedEntities = null;
        return false;
    }

    /// <summary>
    ///     Puts the players who finished loading first, keeping the order otherwise. A player who is still loading has
    ///     not spawned the world yet: an entity given to it is simulated by nobody until it has, which for a base power
    ///     source means no generation and other players' consumption being dropped.
    /// </summary>
    internal static List<Player> PreferPlayersInTheWorld(List<Player> players)
    {
        return [.. players.OrderByDescending(player => player.HasFinishedInitialSync)];
    }

    /// <summary>
    ///     Takes background simulation of <paramref name="entity" /> away from a player who cannot simulate it and
    ///     offers it to <paramref name="otherPlayers" />.
    /// </summary>
    /// <param name="takenOver">The new simulation, or null when no other player could take it.</param>
    /// <returns>False when <paramref name="player" /> does not hold background simulation of the entity.</returns>
    public bool TryReleaseBackgroundSimulation(Player player, Entity entity, List<Player> otherPlayers, out List<SimulatedEntity>? takenOver)
    {
        takenOver = null;
        // An exclusive lock is a player piloting or controlling the entity; that only ends through its own lifecycle
        if (!simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock heldLock) ||
            heldLock.Player != player || heldLock.LockType != SimulationLockType.TRANSIENT ||
            !simulationOwnershipData.RevokeIfOwner(entity.Id, player))
        {
            return false;
        }

        // A player who reported missing it too would hand it back again
        List<Player> candidates = [.. otherPlayers.Where(other => !other.HasReportedMissingHere(entity.Id))];
        if (TryAssignEntityToPlayers(PreferPlayersInTheWorld(candidates), entity, false, out List<SimulatedEntity>? simulatedEntities))
        {
            takenOver = simulatedEntities;
        }
        return true;
    }

    /// <summary>
    ///     Decides how an entity is sent again to a player whose game reported having no object for it. Only an entity of a cell
    ///     comes with that cell's entities; one the player cannot see is not missing there.
    /// </summary>
    /// <param name="offerSimulation">
    ///     False when the player already reported it since its cells last changed: its spawn failed again, and the lock would only
    ///     come back.
    /// </param>
    /// <param name="simulations">The player's simulation of the entity and its children, when nobody else holds it.</param>
    /// <returns>False if the entity is not to be sent to the player.</returns>
    public bool TryResendMissingEntity(Player player, Entity entity, bool offerSimulation, out List<SimulatedEntity> simulations)
    {
        simulations = [];
        if (entity is not WorldEntity { ParentId: null } worldEntity || worldEntity is GlobalRootEntity ||
            !player.HasCellLoaded(worldEntity.AbsoluteEntityCell))
        {
            return false;
        }
        if (offerSimulation && SimulationWhitelist.ShouldSimulateEntity(entity))
        {
            simulations.AddRange(TryAcquireEntity(player, entity, true));
        }
        return true;
    }

    public bool ShouldSimulateEntityMovement(NitroxId entityId)
    {
        return entityRegistry.TryGetEntityById(entityId, out WorldEntity worldEntity) && SimulationWhitelist.ShouldSimulateEntityMovement(worldEntity);
    }

    public void EntityDestroyed(NitroxId id)
    {
        simulationOwnershipData.RevokeOwnerOfId(id);
        ForgetRootCheck(id);
        ForgetReportedSurroundings(id);
    }

    public async Task OnEventAsync(ISessionCleaner.Args args)
    {
        // Control of Scanner Room cameras ends first, with its own packet; only then may another player be given
        // ordinary simulation of what the session held.
        List<SimulationOwnershipData.RevokedLock> revokedLocks = await scannerRoomManager.RevokeLocksOfSessionAsync(args.Session.Id);
        List<NitroxId> revokedEntityIds = revokedLocks.Select(revoked => revoked.EntityId).ToList();
        List<Entity> revokedEntities = entityRegistry.GetEntities(revokedEntityIds);
        List<NitroxId> unregisteredRevokedIds = revokedEntityIds.Except(revokedEntities.Select(entity => entity.Id)).ToList();

        List<SimulatedEntity> ownershipChanges = [];
        Player? leaver = revokedLocks.Count > 0 ? revokedLocks[0].Lock.Player : null;
        leaver?.ReportedVehicleSurroundings.Clear();
        revokedEntities = HandOverGlobalEntitiesOfLeaver(args.Session.Id, leaver, revokedEntities, ownershipChanges);
        AssignEntitiesToOtherPlayers(args.Session.Id, revokedEntities, ownershipChanges, false);
        await BroadcastSimulationChanges(ownershipChanges);

        // Locks on ids that are not registered entities cannot be reassigned; players are told to forget them.
        if (unregisteredRevokedIds.Count > 0)
        {
            logger.ZLogInformation($"Dropping {unregisteredRevokedIds.Count} unregistered simulation lock(s) after session {args.Session.Id} disconnected");
            await packetSender.SendPacketToAllAsync(new DropSimulationOwnership(unregisteredRevokedIds));
        }
    }

    public void AssignEntitiesToOtherPlayers(SessionId oldSessionId, IEnumerable<Entity> entities, List<SimulatedEntity> ownershipChanges, bool propagate)
    {
        // In case the enumerator can be counted (e.g. a list)
        if (entities.TryGetNonEnumeratedCount(out int count))
        {
            ownershipChanges.EnsureCapacity(ownershipChanges.Count + count);
        }

        // TODO: (optional) Find out if ordering the otherPlayers by distance to the previous simulator improves performance (ascending)
        List<Player> otherPlayers = PreferPlayersInTheWorld(playerManager.GetConnectedPlayersExcept(oldSessionId));
        foreach (Entity entity in entities)
        {
            if (TryAssignEntityToPlayers(otherPlayers, entity, propagate, out List<SimulatedEntity> simulatedEntities))
            {
                ownershipChanges.AddRange(simulatedEntities);
                continue;
            }

            ownershipChanges.Add(new(entity.Id, SessionId.SERVER_ID, false, SimulationLockType.TRANSIENT));
            if (propagate && SimulationWhitelist.ShouldPropagateSimulation(entity))
            {
                foreach (Entity childEntity in entity.ChildEntities)
                {
                    if (simulationOwnershipData.GetPlayerForLock(childEntity.Id) == null)
                    {
                        ownershipChanges.Add(new(childEntity.Id, SessionId.SERVER_ID, false, SimulationLockType.TRANSIENT));
                    }
                }
            }
        }
    }
}
