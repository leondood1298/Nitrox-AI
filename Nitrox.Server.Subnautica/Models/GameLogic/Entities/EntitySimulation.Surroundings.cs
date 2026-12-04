using System.Collections.Concurrent;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Background simulation of a global entity (vehicle, Cyclops, base) follows the players who have its surroundings loaded,
///     as a far client holds an unpiloted vehicle still. Its locked descendants go with it; only transient locks move.
/// </summary>
internal sealed partial class EntitySimulation
{
    internal enum HandOverTrigger
    {
        CELLS,
        SYNC_FINISHED,
        ENTERED,
        DISCONNECT,
        MOVED,
        FIRST_POSITION,
        SETTLED,
        UNSETTLED
    }

    /// <summary>
    ///     A client reported whether the world around a Seamoth or Prawn Suit is built there. Settled while the simulating player's is not:
    ///     the vehicle comes here. Not settled at the simulating player: it goes to the nearest player who is settled, if any.
    /// </summary>
    public void HandOverByReport(Player reporter, GlobalRootEntity vehicle, bool settled, List<SimulatedEntity> ownershipChanges, IReadOnlyList<Player>? otherPlayers = null)
    {
        if (vehicle.ParentId != null || !SimulationSurroundings.ReportsSurroundings(vehicle) || !SimulationSurroundings.IsHandOverRoot(vehicle, out NitroxVector3 position))
        {
            // A docked vehicle goes with its base or Cyclops
            return;
        }
        lock (surroundingsLock)
        {
            Player? holder = null;
            if (simulationOwnershipData.TryGetLock(vehicle.Id, out SimulationOwnershipData.PlayerLock heldLock))
            {
                if (heldLock.LockType == SimulationLockType.EXCLUSIVE)
                {
                    return;
                }
                holder = heldLock.Player;
            }
            if (settled)
            {
                if (holder != reporter && SimulationSurroundings.HasLoaded(reporter, vehicle, position) &&
                    (holder == null || !SimulationSurroundings.HasLoaded(holder, vehicle, position)))
                {
                    MoveGlobalEntity(vehicle, position, holder, reporter, HandOverTrigger.SETTLED, ownershipChanges);
                }
                return;
            }
            if (holder == reporter)
            {
                otherPlayers ??= playerManager.GetConnectedPlayersExcept(reporter);
                Player? candidate = SimulationSurroundings.ChooseCandidate(vehicle, position, otherPlayers);
                if (candidate != null)
                {
                    MoveGlobalEntity(vehicle, position, holder, candidate, HandOverTrigger.UNSETTLED, ownershipChanges);
                }
            }
        }
    }

    internal static ReportedSurroundingsState GetReportedSurroundings(Player player, Entity entity) => SimulationSurroundings.GetReportedState(player, entity);

    private void ForgetReportedSurroundings(NitroxId id)
    {
        foreach (Player player in playerManager.GetConnectedPlayers())
        {
            player.ReportedVehicleSurroundings.Remove(id);
        }
    }

    /// <summary>
    ///     How far, along any axis, a player or a global entity moves before the server looks again. Clients report no cell change
    ///     over open water. Half a level 0 cell: a leaving simulating player is noticed before the game starts to hold a vehicle still (48 to 64 m).
    /// </summary>
    internal const float MOVED_THRESHOLD = 8f;

    private readonly ConcurrentDictionary<NitroxId, NitroxVector3> lastRootCheckPositionById = new();

    internal static bool HasMovedSinceCheck(NitroxVector3? lastCheck, NitroxVector3 current) =>
        lastCheck is not { } last ||
        Math.Abs(current.X - last.X) >= MOVED_THRESHOLD || Math.Abs(current.Y - last.Y) >= MOVED_THRESHOLD || Math.Abs(current.Z - last.Z) >= MOVED_THRESHOLD;

    public async Task HandOverIfPlayerMovedAsync(Player player)
    {
        // The first position of a session always counts: until now the player had nothing loaded by distance
        bool firstReport = !player.HasReportedPosition;
        player.HasReportedPosition = true;
        if (!firstReport && !HasMovedSinceCheck(player.LastSurroundingsCheckPosition, player.Position))
        {
            return;
        }
        List<SimulatedEntity> handOvers = [];
        HandOverBySurroundings(player, firstReport ? HandOverTrigger.FIRST_POSITION : HandOverTrigger.MOVED, handOvers);
        await BroadcastSimulationChanges(handOvers);
    }

    // A Cyclops left with its engine on or a sinking vehicle can leave its simulating player's surroundings while nobody moves
    public async Task HandOverIfRootMovedAsync(WorldEntity entity)
    {
        if (entity is not GlobalRootEntity root || root.ParentId != null || !SimulationSurroundings.IsHandOverRoot(root, out NitroxVector3 position) ||
            !HasMovedSinceCheck(lastRootCheckPositionById.TryGetValue(root.Id, out NitroxVector3 last) ? last : null, position))
        {
            return;
        }
        lastRootCheckPositionById[root.Id] = position;
        // The common case, checked before the list of players is built
        if (!simulationOwnershipData.TryGetLock(root.Id, out SimulationOwnershipData.PlayerLock rootLock) || rootLock.LockType == SimulationLockType.EXCLUSIVE ||
            SimulationSurroundings.HasLoaded(rootLock.Player, root, position))
        {
            return;
        }
        List<SimulatedEntity> handOvers = [];
        HandOverRootIfHolderLeft(root, position, playerManager.GetConnectedPlayers(), handOvers);
        await BroadcastSimulationChanges(handOvers);
    }

    internal void HandOverRootIfHolderLeft(GlobalRootEntity root, NitroxVector3 position, IReadOnlyList<Player> players, List<SimulatedEntity> ownershipChanges)
    {
        lock (surroundingsLock)
        {
            if (!simulationOwnershipData.TryGetLock(root.Id, out SimulationOwnershipData.PlayerLock rootLock) || rootLock.LockType == SimulationLockType.EXCLUSIVE ||
                SimulationSurroundings.HasLoaded(rootLock.Player, root, position))
            {
                return;
            }
            Player? candidate = SimulationSurroundings.ChooseCandidate(root, position, players);
            if (candidate != null && candidate != rootLock.Player)
            {
                MoveGlobalEntity(root, position, rootLock.Player, candidate, HandOverTrigger.MOVED, ownershipChanges);
            }
        }
    }

    private void ForgetRootCheck(NitroxId id) => lastRootCheckPositionById.TryRemove(id, out _);

    // Per thread: cell visibility packets are frequent, and the list is filled and read without awaiting
    [ThreadStatic]
    private static List<GlobalRootEntity>? topLevelRootsBuffer;

    // Two players' packets must not each hand the same entity to themselves
    private readonly Lock surroundingsLock = new();

    /// <summary>
    ///     An entity the player now has loaded and its simulating player does not comes to this player; one this player
    ///     simulates and no longer has loaded goes to the best other player who has it loaded.
    /// </summary>
    public void HandOverBySurroundings(Player changedPlayer, HandOverTrigger trigger, List<SimulatedEntity> ownershipChanges, IReadOnlyList<Player>? otherPlayers = null)
    {
        changedPlayer.LastSurroundingsCheckPosition = changedPlayer.Position;
        List<GlobalRootEntity> roots = topLevelRootsBuffer ??= [];
        worldEntityManager.FillTopLevelGlobalRootEntities(roots);
        try
        {
            lock (surroundingsLock)
            {
                foreach (GlobalRootEntity root in roots)
                {
                    if (!SimulationSurroundings.IsHandOverRoot(root, out NitroxVector3 position))
                    {
                        continue;
                    }
                    Player? holder = null;
                    if (simulationOwnershipData.TryGetLock(root.Id, out SimulationOwnershipData.PlayerLock rootLock))
                    {
                        if (rootLock.LockType == SimulationLockType.EXCLUSIVE)
                        {
                            // Not on cell changes, which come many times a second
                            if (trigger != HandOverTrigger.CELLS)
                            {
                                MovePartsToPilot(root, position, rootLock.Player, trigger, ownershipChanges);
                            }
                            continue;
                        }
                        holder = rootLock.Player;
                    }

                    if (SimulationSurroundings.HasLoaded(changedPlayer, root, position))
                    {
                        if (holder == changedPlayer || (holder != null && SimulationSurroundings.HasLoaded(holder, root, position)))
                        {
                            continue;
                        }
                        MoveGlobalEntity(root, position, holder, changedPlayer, trigger, ownershipChanges);
                    }
                    else if (holder == changedPlayer)
                    {
                        otherPlayers ??= playerManager.GetConnectedPlayersExcept(changedPlayer);
                        Player? candidate = SimulationSurroundings.ChooseCandidate(root, position, otherPlayers);
                        if (candidate != null)
                        {
                            MoveGlobalEntity(root, position, holder, candidate, trigger, ownershipChanges);
                        }
                    }
                }
            }
        }
        finally
        {
            roots.Clear();
        }
    }

    // A descendant simulated by a player who has the surroundings loaded stays with them
    private void MoveGlobalEntity(GlobalRootEntity root, NitroxVector3 position, Player? oldHolder, Player newHolder, HandOverTrigger trigger, List<SimulatedEntity> ownershipChanges)
    {
        if (!simulationOwnershipData.TryTransferTransient(root.Id, oldHolder, newHolder))
        {
            return;
        }
        ownershipChanges.Add(new SimulatedEntity(root.Id, newHolder.SessionId, SimulationWhitelist.ShouldSimulateEntityMovement(root), SimulationLockType.TRANSIENT));
        int descendants = MoveDescendants(root, root, position, newHolder, ownershipChanges);
        LogHandOver(root, oldHolder?.Name, newHolder, trigger, descendants, position);
    }

    // Parts simulated in the background by a player without the surroundings loaded go to the pilot
    private void MovePartsToPilot(GlobalRootEntity root, NitroxVector3 position, Player pilot, HandOverTrigger trigger, List<SimulatedEntity> ownershipChanges)
    {
        if (!SimulationSurroundings.HasLoaded(pilot, root, position))
        {
            return;
        }
        int moved = MoveDescendants(root, root, position, pilot, ownershipChanges);
        if (moved > 0)
        {
            LogHandOver(root, "parts", pilot, trigger, moved, position);
        }
    }

    private int MoveDescendants(Entity parent, GlobalRootEntity root, NitroxVector3 rootPosition, Player newHolder, List<SimulatedEntity> ownershipChanges)
    {
        int moved = 0;
        foreach (Entity child in parent.ChildEntities)
        {
            // A player and what they carry are never simulated by someone else
            if (child is PlayerEntity)
            {
                continue;
            }
            if (ShouldMoveDescendant(parent, child, root, rootPosition, newHolder, out Player? childHolder) &&
                simulationOwnershipData.TryTransferTransient(child.Id, childHolder, newHolder))
            {
                bool changesPosition = child is WorldEntity worldChild && SimulationWhitelist.ShouldSimulateEntityMovement(worldChild);
                ownershipChanges.Add(new SimulatedEntity(child.Id, newHolder.SessionId, changesPosition, SimulationLockType.TRANSIENT));
                moved++;
            }
            moved += MoveDescendants(child, root, rootPosition, newHolder, ownershipChanges);
        }
        return moved;
    }

    /// <summary>
    ///     A locked descendant moves unless the lock is exclusive or its simulating player has the surroundings loaded. An unlocked
    ///     one is taken only if it is a global entity or simulated with its parent (a Scanner Room's cameras).
    /// </summary>
    private bool ShouldMoveDescendant(Entity parent, Entity child, GlobalRootEntity root, NitroxVector3 rootPosition, Player newHolder, out Player? childHolder)
    {
        childHolder = null;
        if (simulationOwnershipData.TryGetLock(child.Id, out SimulationOwnershipData.PlayerLock childLock))
        {
            childHolder = childLock.Player;
            return childLock.LockType == SimulationLockType.TRANSIENT && childHolder != newHolder &&
                   !SimulationSurroundings.HasLoaded(childHolder, root, rootPosition) &&
                   !scannerRoomManager.IsControlledBy(child.Id, childHolder);
        }
        return child is GlobalRootEntity ||
               (SimulationWhitelist.ShouldPropagateSimulation(parent) && SimulationWhitelist.ShouldSimulateEntity(child));
    }

    /// <returns>The entities that belong to no global entity, for the ordinary reassignment.</returns>
    private List<Entity> HandOverGlobalEntitiesOfLeaver(SessionId leaverSessionId, Player? leaver, List<Entity> revokedEntities, List<SimulatedEntity> ownershipChanges)
    {
        List<Entity> remaining = [];
        Dictionary<NitroxId, (GlobalRootEntity Root, NitroxVector3 Position, List<Entity> Entities)> groups = [];
        foreach (Entity entity in revokedEntities)
        {
            if (!SimulationSurroundings.TryGetRoot(entityRegistry, entity, out GlobalRootEntity? root, out NitroxVector3 position))
            {
                remaining.Add(entity);
                continue;
            }
            if (!groups.TryGetValue(root.Id, out (GlobalRootEntity Root, NitroxVector3 Position, List<Entity> Entities) group))
            {
                group = (root, position, []);
                groups[root.Id] = group;
            }
            group.Entities.Add(entity);
        }
        if (groups.Count == 0)
        {
            return remaining;
        }

        List<Player> otherPlayers = playerManager.GetConnectedPlayersExcept(leaverSessionId);
        lock (surroundingsLock)
        {
            foreach ((GlobalRootEntity root, NitroxVector3 position, List<Entity> entities) in groups.Values)
            {
                List<Player> candidates = SimulationSurroundings.OrderForDisconnect(root, position, otherPlayers);
                if (candidates.Count == 0)
                {
                    foreach (Entity entity in entities)
                    {
                        ownershipChanges.Add(new SimulatedEntity(entity.Id, SessionId.SERVER_ID, false, SimulationLockType.TRANSIENT));
                    }
                    continue;
                }
                Player newHolder = candidates[0];
                int descendants = 0;
                foreach (Entity entity in entities)
                {
                    int before = ownershipChanges.Count;
                    ownershipChanges.AddRange(TryAcquireEntity(newHolder, entity, false));
                    if (ownershipChanges.Count > before && entity.Id != root.Id)
                    {
                        descendants++;
                    }
                }
                LogHandOver(root, leaver?.Name, newHolder, HandOverTrigger.DISCONNECT, descendants, position);
            }
        }
        return remaining;
    }

    private void LogHandOver(GlobalRootEntity root, string? oldHolderName, Player newHolder, HandOverTrigger trigger, int descendants, NitroxVector3 position)
    {
        NitroxVector3 holderPosition = newHolder.CurrentPosition;
        float distance = SimulationSurroundings.Distance(holderPosition, position);
        float axis = SimulationSurroundings.AxisDistance(holderPosition, position);
        string loadedBy = SimulationSurroundings.DescribeLoaded(newHolder, root, position);
        logger.ZLogInformation($"[OWN1] {root.Id} {root.GetType().Name} {root.TechType?.Name} from={oldHolderName ?? "-"} to={newHolder.Name} trigger={trigger} descendants={descendants} distance={distance:0.0} axis={axis:0.0} by={loadedBy} holderAt=({holderPosition.X:0.0},{holderPosition.Y:0.0},{holderPosition.Z:0.0}) entityAt=({position.X:0.0},{position.Y:0.0},{position.Z:0.0})");
    }
}
