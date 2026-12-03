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
        DISCONNECT,
        MOVED,
        FIRST_POSITION,
        SETTLED,
        UNSETTLED
    }

    /// <summary>
    ///     A player's game reported whether the world around a Seamoth or Prawn Suit is built there (see
    ///     <see cref="ReportedVehicleSurroundings" />). Reported settled while the holder's is not: the vehicle comes to
    ///     this player. Reported not settled by the holder: it goes to the nearest player whose game is settled around
    ///     it, else the holder keeps it (anybody else would hold it still too). Anything else changes nothing.
    /// </summary>
    /// <param name="otherPlayers">The connected players but <paramref name="reporter" />; looked up when needed if null.</param>
    public void HandOverByReport(Player reporter, GlobalRootEntity vehicle, bool settled, List<SimulatedEntity> ownershipChanges, IReadOnlyList<Player>? otherPlayers = null)
    {
        if (vehicle.ParentId != null || !SimulationSurroundings.ReportsSurroundings(vehicle) || !SimulationSurroundings.IsHandOverRoot(vehicle, out NitroxVector3 position))
        {
            // A docked vehicle is a part of its base or Cyclops and goes with it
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

    /// <summary>
    ///     What the server holds of <paramref name="player" />'s report on <paramref name="entity" />. For the
    ///     diagnostics (the test bridge's audit).
    /// </summary>
    internal static ReportedSurroundingsState GetReportedSurroundings(Player player, Entity entity) => SimulationSurroundings.GetReportedState(player, entity);

    private void ForgetReportedSurroundings(NitroxId id)
    {
        foreach (Player player in playerManager.GetConnectedPlayers())
        {
            player.ReportedVehicleSurroundings.Remove(id);
        }
    }

    /// <summary>
    ///     How far, along any axis, a player or a global entity moves before the server looks again. Games report no
    ///     cell change while moving over open water, so movement has to be a trigger too. 8 m is half a level 0 cell
    ///     and less than a fifth of <see cref="SimulationSurroundings.LOADED_RANGE" />: a holder who leaves is noticed
    ///     before 53 m, inside the 48 to 64 m at which the game starts to hold a vehicle still. A Seamoth at full speed
    ///     crosses it about twice a second, which is how often the server then walks the global entities.
    /// </summary>
    internal const float MOVED_THRESHOLD = 8f;

    /// <summary>
    ///     Where each global entity was when it was last looked at for its own movement.
    /// </summary>
    private readonly ConcurrentDictionary<NitroxId, NitroxVector3> lastRootCheckPositionById = new();

    /// <summary>
    ///     Whether <paramref name="current" /> is at least <see cref="MOVED_THRESHOLD" /> from where it was last
    ///     looked at, along any axis. Never looked at counts as moved.
    /// </summary>
    internal static bool HasMovedSinceCheck(NitroxVector3? lastCheck, NitroxVector3 current) =>
        lastCheck is not { } last ||
        Math.Abs(current.X - last.X) >= MOVED_THRESHOLD || Math.Abs(current.Y - last.Y) >= MOVED_THRESHOLD || Math.Abs(current.Z - last.Z) >= MOVED_THRESHOLD;

    /// <summary>
    ///     Called whenever the server learns a player's new position. Looks again at the global entities only when
    ///     the player has moved <see cref="MOVED_THRESHOLD" /> since the last look, whatever triggered that.
    /// </summary>
    public async Task HandOverIfPlayerMovedAsync(Player player)
    {
        // The first position of a session always counts: until now the player had nothing loaded by distance (a new
        // player's position was the origin), and a returning player may stand where the server last had them.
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

    /// <summary>
    ///     Called when a global entity's own movement was accepted: a Cyclops left with its engine on or a vehicle
    ///     sinking can leave its holder's surroundings while nobody moves. When it has moved
    ///     <see cref="MOVED_THRESHOLD" /> since the last look and its holder no longer has it loaded, it goes to the
    ///     best player who has.
    /// </summary>
    public async Task HandOverIfRootMovedAsync(WorldEntity entity)
    {
        if (entity is not GlobalRootEntity root || root.ParentId != null || !SimulationSurroundings.IsHandOverRoot(root, out NitroxVector3 position) ||
            !HasMovedSinceCheck(lastRootCheckPositionById.TryGetValue(root.Id, out NitroxVector3 last) ? last : null, position))
        {
            return;
        }
        lastRootCheckPositionById[root.Id] = position;
        // A piloted vehicle, or one whose holder is still near, is the common case and needs no list of players
        if (!simulationOwnershipData.TryGetLock(root.Id, out SimulationOwnershipData.PlayerLock rootLock) || rootLock.LockType == SimulationLockType.EXCLUSIVE ||
            SimulationSurroundings.HasLoaded(rootLock.Player, root, position))
        {
            return;
        }
        List<SimulatedEntity> handOvers = [];
        HandOverRootIfHolderLeft(root, position, playerManager.GetConnectedPlayers(), handOvers);
        await BroadcastSimulationChanges(handOvers);
    }

    /// <summary>
    ///     Moves one global entity to the best player who has it loaded, if its holder does not.
    /// </summary>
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

    /// <summary>
    ///     Forgets what is remembered of a global entity that no longer exists.
    /// </summary>
    private void ForgetRootCheck(NitroxId id) => lastRootCheckPositionById.TryRemove(id, out _);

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
                            // Not on cell changes, which come many times a second: the walk goes through every part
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
        int descendants = MoveDescendants(root, root, position, newHolder, ownershipChanges);
        LogHandOver(root, oldHolder?.Name, newHolder, trigger, descendants, position);
    }

    /// <summary>
    ///     The pilot of a vehicle or Cyclops keeps it, but its parts held in the background by a player who does not
    ///     have its surroundings loaded go to the pilot, who has.
    /// </summary>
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
            // Another player and what they carry are never simulated by someone else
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
    ///     A descendant with a lock moves unless the lock is exclusive or its holder has the surroundings loaded. One
    ///     without a lock is taken only if it is something a player is given with the entity today: a global entity
    ///     (at join), or what is simulated together with its parent (the cameras of a Scanner Room).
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

    /// <remarks>
    ///     The places are the ones the decision was made with. A fast move (a warp, a vehicle at speed) is decided at
    ///     the first position the server hears that passes the rule, which can be far from where the player stops.
    /// </remarks>
    private void LogHandOver(GlobalRootEntity root, string? oldHolderName, Player newHolder, HandOverTrigger trigger, int descendants, NitroxVector3 position)
    {
        NitroxVector3 holderPosition = newHolder.CurrentPosition;
        float distance = SimulationSurroundings.Distance(holderPosition, position);
        float axis = SimulationSurroundings.AxisDistance(holderPosition, position);
        string loadedBy = SimulationSurroundings.DescribeLoaded(newHolder, root, position);
        logger.ZLogInformation($"[OWN1] {root.Id} {root.GetType().Name} {root.TechType?.Name} from={oldHolderName ?? "-"} to={newHolder.Name} trigger={trigger} descendants={descendants} distance={distance:0.0} axis={axis:0.0} by={loadedBy} holderAt=({holderPosition.X:0.0},{holderPosition.Y:0.0},{holderPosition.Z:0.0}) entityAt=({position.X:0.0},{position.Y:0.0},{position.Z:0.0})");
    }
}
