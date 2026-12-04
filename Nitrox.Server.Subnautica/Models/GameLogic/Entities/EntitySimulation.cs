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
            if (!CanHold(player, entity))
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
    ///     The answer to a player's report that its client has no object for an entity (SimulationOwnershipRelease).
    /// </summary>
    /// <param name="Released">The reporter's transient lock was taken.</param>
    /// <param name="TakenOver">The simulation another player took, or null.</param>
    /// <param name="ResentWith">
    ///     Null if the entity is not sent again to the reporter; else the simulations that come with it, none when someone
    ///     else holds it.
    /// </param>
    internal readonly record struct MissingReportAnswer(bool Released, List<SimulatedEntity>? TakenOver, List<SimulatedEntity>? ResentWith);

    /// <summary>
    ///     Answers a player's report that its client has no object for an entity. A lock it held goes to another player who
    ///     can have the entity and did not just report it missing too; an entity nobody holds is offered the same way. An
    ///     entity of a cell the reporter has loaded is sent to it again, with the lock when nobody else holds it, but not again
    ///     within <see cref="Player.MISSING_REPORT_SPAN" />: its spawn failed again, and the lock would only come back.
    ///     Vehicles and the Cyclops are left to the surroundings rule and the joins, which would hand the lock straight back.
    /// </summary>
    public MissingReportAnswer AnswerMissingReport(Player reporter, Entity entity, List<Player> otherPlayers, DateTimeOffset now)
    {
        if (entity is VehicleEntity)
        {
            return default;
        }
        bool resend = entity is WorldEntity { ParentId: null } inWorld && inWorld is not GlobalRootEntity and not CreatureRespawnEntity &&
                      CanHold(reporter, entity) && !reporter.WasSentAgainRecently(entity.Id, now);
        reporter.RememberMissing(entity.Id, now);

        // An exclusive lock is a player piloting or controlling the entity; that only ends through its own lifecycle
        bool released = simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock heldLock) && heldLock.Player == reporter &&
                        heldLock.LockType == SimulationLockType.TRANSIENT && simulationOwnershipData.RevokeIfOwner(entity.Id, reporter);
        List<SimulatedEntity>? takenOver = null;
        if (released || (SimulationWhitelist.ShouldSimulateEntity(entity) && simulationOwnershipData.GetPlayerForLock(entity.Id) == null))
        {
            List<Player> candidates = PreferPlayersInTheWorld([.. otherPlayers.Where(other => !other.ReportedMissingRecently(entity.Id, now))]);
            TryAssignEntityToPlayers(candidates, entity, false, out takenOver);
        }
        if (!resend)
        {
            return new MissingReportAnswer(released, takenOver, null);
        }
        reporter.RememberSentAgain(entity.Id, now);
        List<SimulatedEntity> resentWith = [];
        if (SimulationWhitelist.ShouldSimulateEntity(entity) && simulationOwnershipData.GetPlayerForLock(entity.Id) == null)
        {
            resentWith.AddRange(TryAcquireEntity(reporter, entity, true));
        }
        return new MissingReportAnswer(released, takenOver, resentWith);
    }

    /// <summary>
    ///     Whether the server counts <paramref name="player" /> as able to have the entity's object, which a player needs to
    ///     simulate it: what lies in a cell needs that cell loaded, or the entity reported as seen out of its cell. A vehicle,
    ///     a base and what they hold follow their surroundings instead, and what a player carries goes with the player.
    /// </summary>
    public bool CanHold(Player player, Entity entity)
    {
        Entity root = entity;
        // Bounded, in case parents ever form a loop
        for (int depth = 0; root.ParentId != null && depth < 64 && entityRegistry.TryGetEntityById(root.ParentId, out Entity parent); depth++)
        {
            root = parent;
        }
        return root is not WorldEntity rootInWorld || player.CanSee(rootInWorld) || player.CanSee(entity);
    }

    /// <summary>
    ///     Called when an entity's own movement took it to another cell. If its holder does not have that cell, a player who
    ///     has it takes the entity over. With nobody, the holder keeps it: its client may go on simulating it out of its cells
    ///     (OutOfCellEntity), or drops it when it goes to sleep there; <see cref="AuditLocks" /> ends what is left.
    /// </summary>
    public void HandOverIfHolderCannotHold(Player holder, WorldEntity entity, List<SimulatedEntity> ownershipChanges)
    {
        if (CanHold(holder, entity))
        {
            return;
        }
        Player? candidate = PreferPlayersInTheWorld(playerManager.GetConnectedPlayersExcept(holder)).FirstOrDefault(other => CanHold(other, entity));
        if (candidate != null)
        {
            TransferWithChildren(entity, holder, candidate, ownershipChanges);
        }
    }

    /// <summary>How long a holder may be unable to have an entity before <see cref="AuditLocks" /> takes it: a cell report or an
    ///     out-of-cell report can be on its way.</summary>
    internal static readonly TimeSpan AUDIT_GRACE = TimeSpan.FromSeconds(2);

    /// <summary>Holders seen unable to have the entity at the last audit, with when that was first seen. Only the audit uses it.</summary>
    private Dictionary<NitroxId, (Player Holder, DateTimeOffset Since)> unableHolderSinceById = [];

    /// <summary>
    ///     A safety net under the rule that a player only holds the transient lock of an entity it can have
    ///     (<see cref="CanHold" />), which the grants, the cell changes and the entity's movement keep. A lock that broke it for
    ///     <see cref="AUDIT_GRACE" /> goes to a player who can have the entity, else to nobody. Exclusive locks (a pilot, a
    ///     camera's controller) and whatever follows its surroundings are never touched.
    /// </summary>
    public void AuditLocks(DateTimeOffset now, List<SimulatedEntity> ownershipChanges)
    {
        Dictionary<NitroxId, (Player Holder, DateTimeOffset Since)> stillUnable = [];
        List<Player>? players = null;
        foreach (SimulationOwnershipData.RevokedLock held in simulationOwnershipData.GetLocks())
        {
            Player holder = held.Lock.Player;
            if (held.Lock.LockType != SimulationLockType.TRANSIENT || !entityRegistry.TryGetEntityById(held.EntityId, out Entity entity) || CanHold(holder, entity))
            {
                continue;
            }
            DateTimeOffset since = unableHolderSinceById.TryGetValue(held.EntityId, out (Player Holder, DateTimeOffset Since) seen) && seen.Holder == holder ? seen.Since : now;
            if (now - since < AUDIT_GRACE)
            {
                stillUnable[held.EntityId] = (holder, since);
                continue;
            }
            players ??= PreferPlayersInTheWorld(playerManager.GetConnectedPlayers());
            Player? candidate = players.FirstOrDefault(other => other != holder && CanHold(other, entity));
            if (candidate != null)
            {
                TransferWithChildren(entity, holder, candidate, ownershipChanges);
            }
            else if (simulationOwnershipData.RevokeIfOwner(held.EntityId, holder))
            {
                ownershipChanges.Add(new SimulatedEntity(held.EntityId, SessionId.SERVER_ID, false, SimulationLockType.TRANSIENT));
            }
            string place = entity is WorldEntity { Transform: not null } inWorld ? inWorld.Transform.Position.ToString() : "-";
            logger.ZLogInformation($"[OWN1] {entity.Id} {entity.GetType().Name} {entity.TechType?.Name} from={holder.Name} to={candidate?.Name ?? "-"} trigger=AUDIT entityAt={place} holderAt={holder.Position}");
        }
        unableHolderSinceById = stillUnable;
    }

    /// <summary>Moves a transient lock and those of the children simulated with the entity, if <paramref name="from" /> still holds them.</summary>
    private void TransferWithChildren(Entity entity, Player from, Player to, List<SimulatedEntity> ownershipChanges)
    {
        if (!simulationOwnershipData.TryTransferTransient(entity.Id, from, to))
        {
            return;
        }
        ownershipChanges.Add(new SimulatedEntity(entity.Id, to.SessionId, entity is WorldEntity inWorld && SimulationWhitelist.ShouldSimulateEntityMovement(inWorld),
                                                 SimulationLockType.TRANSIENT));
        if (!SimulationWhitelist.ShouldPropagateSimulation(entity))
        {
            return;
        }
        foreach (Entity child in entity.ChildEntities)
        {
            if (simulationOwnershipData.GetPlayerForLock(child.Id) == from)
            {
                TransferWithChildren(child, from, to, ownershipChanges);
            }
        }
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
