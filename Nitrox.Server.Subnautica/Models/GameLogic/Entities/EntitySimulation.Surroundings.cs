using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Background simulation of a global entity (a vehicle, a Cyclops, a base) follows the players who have its
///     surroundings loaded (see <see cref="SimulationSurroundings" />). A far player's game holds an unpiloted vehicle
///     still, so a vehicle left with a far player hung where it was while the others' games let it sink.
///     <para>
///         The entity's descendants that carry a lock go with it (power sources, Scanner Rooms and their cameras,
///         docked vehicles), so that a base is simulated by one game. Only transient locks move: a player piloting or
///         controlling something keeps it. Nothing moves while the holder has the surroundings loaded, and nothing
///         moves back when an earlier holder comes back. If nobody has them loaded, the holder keeps the entity, as
///         before.
///     </para>
/// </summary>
internal sealed partial class EntitySimulation
{
    /// <summary>
    ///     What made the server look again at who simulates the global entities. Named in the [OWN1] log line.
    /// </summary>
    internal enum HandOverTrigger
    {
        CELLS,
        SYNC_FINISHED,
        ENTERED,
        DISCONNECT
    }

    /// <summary>
    ///     Kept per thread: cell visibility packets are frequent, and the list is filled and read without awaiting.
    /// </summary>
    [ThreadStatic]
    private static List<GlobalRootEntity>? topLevelRootsBuffer;

    /// <summary>
    ///     One decision at a time: two players' packets must not each hand the same entity to themselves.
    /// </summary>
    private readonly Lock surroundingsLock = new();

    /// <summary>
    ///     Looks at every global entity after <paramref name="changedPlayer" /> loaded or unloaded part of the world,
    ///     finished joining or entered a base or Cyclops. An entity this player now has loaded and whose holder does
    ///     not comes to this player; an entity this player holds and no longer has loaded goes to the best other
    ///     player who has it loaded, if any.
    /// </summary>
    /// <param name="ownershipChanges">Receives the changes, to be sent to every player.</param>
    /// <param name="otherPlayers">The connected players but <paramref name="changedPlayer" />; looked up when needed if null.</param>
    public void HandOverBySurroundings(Player changedPlayer, HandOverTrigger trigger, List<SimulatedEntity> ownershipChanges, IReadOnlyList<Player>? otherPlayers = null)
    {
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
                            continue;
                        }
                        holder = rootLock.Player;
                    }

                    if (SimulationSurroundings.HasLoaded(changedPlayer, root.Id, position))
                    {
                        if (holder == changedPlayer || (holder != null && SimulationSurroundings.HasLoaded(holder, root.Id, position)))
                        {
                            continue;
                        }
                        MoveGlobalEntity(root, position, holder, changedPlayer, trigger, ownershipChanges);
                    }
                    else if (holder == changedPlayer)
                    {
                        otherPlayers ??= playerManager.GetConnectedPlayersExcept(changedPlayer);
                        Player? candidate = SimulationSurroundings.ChooseCandidate(root.Id, position, otherPlayers);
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

    /// <summary>
    ///     Gives <paramref name="root" /> and its lock-bearing descendants to <paramref name="newHolder" />. A descendant
    ///     held by a player who has the surroundings loaded stays with them.
    /// </summary>
    private void MoveGlobalEntity(GlobalRootEntity root, NitroxVector3 position, Player? oldHolder, Player newHolder, HandOverTrigger trigger, List<SimulatedEntity> ownershipChanges)
    {
        if (!simulationOwnershipData.TryTransferTransient(root.Id, oldHolder, newHolder))
        {
            return;
        }
        ownershipChanges.Add(new SimulatedEntity(root.Id, newHolder.SessionId, SimulationWhitelist.ShouldSimulateEntityMovement(root), SimulationLockType.TRANSIENT));
        int descendants = MoveDescendants(root, root.Id, position, newHolder, ownershipChanges);
        LogHandOver(root, oldHolder?.Name, newHolder, trigger, descendants, position);
    }

    private int MoveDescendants(Entity parent, NitroxId rootId, NitroxVector3 rootPosition, Player newHolder, List<SimulatedEntity> ownershipChanges)
    {
        int moved = 0;
        foreach (Entity child in parent.ChildEntities)
        {
            // Another player and what they carry are never simulated by someone else
            if (child is PlayerEntity)
            {
                continue;
            }
            if (ShouldMoveDescendant(parent, child, rootId, rootPosition, newHolder, out Player? childHolder) &&
                simulationOwnershipData.TryTransferTransient(child.Id, childHolder, newHolder))
            {
                bool changesPosition = child is WorldEntity worldChild && SimulationWhitelist.ShouldSimulateEntityMovement(worldChild);
                ownershipChanges.Add(new SimulatedEntity(child.Id, newHolder.SessionId, changesPosition, SimulationLockType.TRANSIENT));
                moved++;
            }
            moved += MoveDescendants(child, rootId, rootPosition, newHolder, ownershipChanges);
        }
        return moved;
    }

    /// <summary>
    ///     A descendant with a lock moves unless the lock is exclusive or its holder has the surroundings loaded. One
    ///     without a lock is taken only if it is something a player is given with the entity today: a global entity
    ///     (at join), or what is simulated together with its parent (the cameras of a Scanner Room).
    /// </summary>
    private bool ShouldMoveDescendant(Entity parent, Entity child, NitroxId rootId, NitroxVector3 rootPosition, Player newHolder, out Player? childHolder)
    {
        childHolder = null;
        if (simulationOwnershipData.TryGetLock(child.Id, out SimulationOwnershipData.PlayerLock childLock))
        {
            childHolder = childLock.Player;
            return childLock.LockType == SimulationLockType.TRANSIENT && childHolder != newHolder &&
                   !SimulationSurroundings.HasLoaded(childHolder, rootId, rootPosition) &&
                   !scannerRoomManager.IsControlledBy(child.Id, childHolder);
        }
        return child is GlobalRootEntity ||
               (SimulationWhitelist.ShouldPropagateSimulation(parent) && SimulationWhitelist.ShouldSimulateEntity(child));
    }

    /// <summary>
    ///     Hands the global entities a leaving player held to whoever is best placed (see
    ///     <see cref="SimulationSurroundings.OrderForDisconnect" />), each with the descendants the player held.
    /// </summary>
    /// <returns>The entities that belong to no such global entity, for the ordinary reassignment.</returns>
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
                List<Player> candidates = SimulationSurroundings.OrderForDisconnect(root.Id, position, otherPlayers);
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
        float distance = SimulationSurroundings.Distance(newHolder.CurrentPosition, position);
        logger.ZLogInformation($"[OWN1] {root.Id} {root.GetType().Name} {root.TechType?.Name} from={oldHolderName ?? "-"} to={newHolder.Name} trigger={trigger} descendants={descendants} distance={distance:0.0}");
    }
}
