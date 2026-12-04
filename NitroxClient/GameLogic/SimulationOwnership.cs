using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class SimulationOwnership
{
    private readonly IMultiplayerSession multiplayerSession;
    private readonly IPacketSender packetSender;
    private readonly Dictionary<NitroxId, SimulationLockType> simulatedIdsByLockType = [];
    private readonly Dictionary<NitroxId, LockRequestBase> lockRequestsById = [];

    private readonly Dictionary<NitroxId, SimulatedEntity> newerSimulationById = [];

    /// <summary>
    ///     Entities another player holds with an exclusive lock: in a propulsion cannon, in the mouth of a Stalker they
    ///     simulate, or that they pilot or control.
    /// </summary>
    private readonly HashSet<NitroxId> exclusivelyHeldElsewhereIds = [];

    /// <summary>
    ///     Entities the server last said another player simulates, whatever the lock. A copy of such an entity is not
    ///     always moved by a <see cref="RemotelyControlled" />: that is only added once a position arrives, and a
    ///     creature that stays still sends none.
    /// </summary>
    private readonly HashSet<NitroxId> simulatedElsewhereIds = [];

    /// <summary>
    ///     The entities whose simulation the server changed while this client was still loading, kept until the list
    ///     from the initial sync has been applied. That list was made before those changes.
    /// </summary>
    private readonly HashSet<NitroxId> changedBeforeInitialList = [];

    private bool initialListApplied;

    /// <summary>
    ///     The server told who simulates an entity now: its id, and whether it is this game.
    /// </summary>
    public event System.Action<NitroxId, bool>? SimulationChanged;

    /// <summary>
    ///     Entities this client holds an exclusive lock on for a creature of its game that carries them (a Stalker with
    ///     an item or a Scanner Room camera in its mouth).
    /// </summary>
    private readonly HashSet<NitroxId> carriedByCreatureIds = [];

    public void SetCarriedByCreature(NitroxId id, bool carried)
    {
        if (carried)
        {
            carriedByCreatureIds.Add(id);
        }
        else
        {
            carriedByCreatureIds.Remove(id);
        }
    }

    public bool IsCarriedByCreature(NitroxId id) => carriedByCreatureIds.Contains(id);

    public SimulationOwnership(IMultiplayerSession multiplayerSession, IPacketSender packetSender)
    {
        this.multiplayerSession = multiplayerSession;
        this.packetSender = packetSender;
    }
    public bool PlayerHasMinLockType(NitroxId id, SimulationLockType lockType)
    {
        if (id != null && simulatedIdsByLockType.TryGetValue(id, out SimulationLockType playerLock))
        {
            return playerLock <= lockType;
        }
        return false;
    }

    public bool HasAnyLockType(NitroxId id)
    {
        return PlayerHasMinLockType(id, SimulationLockType.TRANSIENT);
    }

    public bool HasExclusiveLock(NitroxId id)
    {
        return PlayerHasMinLockType(id, SimulationLockType.EXCLUSIVE);
    }

    public bool IsHeldExclusivelyByAnotherPlayer(NitroxId id)
    {
        return id != null && exclusivelyHeldElsewhereIds.Contains(id);
    }

    /// <summary>
    ///     Whether the server last said that another player simulates this entity (see <see cref="simulatedElsewhereIds" />).
    /// </summary>
    public bool IsSimulatedByAnotherPlayer(NitroxId id)
    {
        return id != null && simulatedElsewhereIds.Contains(id);
    }

    internal static bool IsAnotherPlayersSimulation(bool isLocalPlayer, SessionId sessionId) => !isLocalPlayer && sessionId.IsPlayer;

    /// <summary>
    ///     Called after Pickupable.AllowedToPickUp, which decides whether the player may take an item by hand. An item another
    ///     player holds exclusively cannot be taken from them, as their lock already keeps a propulsion cannon from grabbing it.
    /// </summary>
    public bool MayBeTakenByHand(GameObject item)
    {
        // A Scanner Room camera's exclusive lock is how a player controls it, and its own rules say who may take it (MapRoomCameras)
        return item.GetComponent<MapRoomCamera>() || !item.TryGetNitroxId(out NitroxId id) || !IsHeldExclusivelyByAnotherPlayer(id);
    }

    /// <summary>
    ///     False once the session has ended (its reservation is cleared on disconnect) while the game is still being torn
    ///     down: a Stalker unloaded on the way to the main menu drops what it carries and gives the lock back.
    /// </summary>
    private bool HasSession => multiplayerSession.Reservation != null;

    public void RequestSimulationLock(NitroxId id, SimulationLockType lockType)
    {
        if (!HasSession)
        {
            // Nobody to ask: the server already released this player's locks with the session
            Log.Debug($"No simulation lock asked for {id} ({lockType}): the session has ended");
            return;
        }
        SimulationOwnershipRequest ownershipRequest = new SimulationOwnershipRequest(multiplayerSession.Reservation.SessionId, id, lockType);
        packetSender.Send(ownershipRequest);
    }

    public void RequestSimulationLock(LockRequestBase lockRequest)
    {
        if (!HasSession)
        {
            // Never answered: no request is kept
            RequestSimulationLock(lockRequest.Id, lockRequest.LockType);
            return;
        }
        lockRequestsById[lockRequest.Id] = lockRequest;
        RequestSimulationLock(lockRequest.Id, lockRequest.LockType);
    }

    public void ReceivedSimulationLockResponse(NitroxId id, bool lockAquired, SimulationLockType lockType)
    {
        Log.Info($"Received lock response, id: {id} {lockAquired} {lockType}");

        if (lockAquired)
        {
            bool simulatedBefore = HasAnyLockType(id);
            exclusivelyHeldElsewhereIds.Remove(id);
            SimulateEntity(id, lockType);
            TreatVehicleEntity(id, true, lockType);
            // Taken by asking: the others hear of it from the server, this game only from this answer
            if (!simulatedBefore)
            {
                SimulationChanged?.Invoke(id, true);
            }
        }

        if (lockRequestsById.TryGetValue(id, out LockRequestBase lockRequest))
        {
            lockRequest.LockRequestComplete(id, lockAquired);
            lockRequestsById.Remove(id);
        }
    }

    public void SimulateEntity(NitroxId id, SimulationLockType lockType)
    {
        simulatedIdsByLockType[id] = lockType;
        simulatedElsewhereIds.Remove(id);
    }

    public void StopSimulatingEntity(NitroxId id)
    {
        simulatedIdsByLockType.Remove(id);
        carriedByCreatureIds.Remove(id);
    }

    public bool IsLocalPlayer(SessionId sessionId) => multiplayerSession.Reservation.SessionId == sessionId;

    /// <summary>
    ///     Applies one entry of the list of simulating players that was made when this player began to join.
    ///     <para>
    ///     Loading takes long enough for the server to change an entity's simulation in the meantime: when the only
    ///     player in the world leaves, everything is given to the one who is loading. The entry for such an entity is
    ///     out of date. Applied, it would make this client drop what the server counts on it to simulate, and a base's
    ///     power sources would stop generating until the player joins again.
    ///     </para>
    /// </summary>
    public void TreatInitialSimulatedEntity(SimulatedEntity simulatedEntity)
    {
        if (!changedBeforeInitialList.Contains(simulatedEntity.Id))
        {
            Apply(simulatedEntity);
        }
    }

    /// <summary>
    ///     To be called once every entry of the initial list has been handled.
    /// </summary>
    public void InitialListApplied()
    {
        initialListApplied = true;
        changedBeforeInitialList.Clear();
    }

    /// <summary>
    ///     Applies a change of simulation the server sent to every player, in a running game (not while joining or rebuilding
    ///     bases, when objects are only missing until they are spawned). An entity given to the local player whose object does
    ///     not exist here is reported missing at once, unless it may still come out of the spawn queue: its lock then waits like
    ///     one that came with a spawn (<see cref="ClearNewerSimulations" />).
    /// </summary>
    public void TreatSimulationChange(SimulatedEntity simulatedEntity, bool objectExists, bool spawning)
    {
        bool missing = !objectExists && IsLocalPlayer(simulatedEntity.SessionId) && simulatedEntity.LockType == SimulationLockType.TRANSIENT &&
                       !IsAwaitingSpawn(simulatedEntity.Id);
        if (missing && !spawning)
        {
            ReportMissing(simulatedEntity.Id, "grant");
            return;
        }
        if (missing)
        {
            RegisterNewerSimulation(simulatedEntity.Id, simulatedEntity);
        }
        TreatSimulatedEntity(simulatedEntity);
    }

    /// <summary>
    ///     Tells the server that the object of an entity it counts the local player as seeing does not exist here
    ///     (SimulationOwnershipRelease). It passes a lock held here to another player and sends the entity again.
    /// </summary>
    /// <param name="reason">What showed it missing: grant, spawn, held (<see cref="GetHeldWithoutObject" />) or moved.</param>
    public void ReportMissing(NitroxId id, string reason)
    {
        missingReports++;
        // Once per id until its object is found: a spawn that keeps failing is reported again, not logged again
        if (loggedMissingIds.Count < MAX_LOGGED_MISSING && loggedMissingIds.Add(id))
        {
            Log.Info($"[MOB1] ev=reportMissing id={id} held={HasAnyLockType(id)} reason={reason}");
        }
        StopSimulatingEntity(id);
        packetSender.Send(new SimulationOwnershipRelease(id));
    }

    private const int MAX_LOGGED_MISSING = 4096;
    private readonly HashSet<NitroxId> loggedMissingIds = [];
    private int missingReports;

    public void ForgetLoggedMissing(NitroxId id) => loggedMissingIds.Remove(id);

    /// <summary>How many reports were sent since the last call.</summary>
    public int TakeMissingReportCount()
    {
        int count = missingReports;
        missingReports = 0;
        return count;
    }

    /// <summary>
    ///     The transient locks held here whose object does not exist and is not on its way from the spawn queue. Exclusive locks
    ///     are a pilot, a camera's controller or a creature's catch, whose objects this client has.
    /// </summary>
    /// <param name="needsNoReport">True for an entity that has its object here, or one that needs none.</param>
    public List<NitroxId> GetHeldWithoutObject(System.Func<NitroxId, bool> needsNoReport)
    {
        List<NitroxId> missing = [];
        foreach (KeyValuePair<NitroxId, SimulationLockType> held in simulatedIdsByLockType)
        {
            if (held.Value == SimulationLockType.TRANSIENT && !IsAwaitingSpawn(held.Key) && !needsNoReport(held.Key))
            {
                missing.Add(held.Key);
            }
        }
        return missing;
    }

    public void TreatSimulatedEntity(SimulatedEntity simulatedEntity)
    {
        RememberChangeBeforeInitialList(simulatedEntity.Id);
        Apply(simulatedEntity);
        if (HasSession)
        {
            SimulationChanged?.Invoke(simulatedEntity.Id, multiplayerSession.Reservation.SessionId == simulatedEntity.SessionId);
        }
    }

    private void RememberChangeBeforeInitialList(NitroxId entityId)
    {
        if (!initialListApplied)
        {
            changedBeforeInitialList.Add(entityId);
        }
    }

    private void Apply(SimulatedEntity simulatedEntity)
    {
        // Kicked while entities are still being spawned: there is nobody to simulate for any more
        if (!HasSession)
        {
            return;
        }
        bool isLocalPlayerNewOwner = multiplayerSession.Reservation.SessionId == simulatedEntity.SessionId;
        if (!isLocalPlayerNewOwner && simulatedEntity.LockType == SimulationLockType.EXCLUSIVE)
        {
            exclusivelyHeldElsewhereIds.Add(simulatedEntity.Id);
        }
        else
        {
            exclusivelyHeldElsewhereIds.Remove(simulatedEntity.Id);
        }
        if (IsAnotherPlayersSimulation(isLocalPlayerNewOwner, simulatedEntity.SessionId))
        {
            simulatedElsewhereIds.Add(simulatedEntity.Id);
        }
        else
        {
            simulatedElsewhereIds.Remove(simulatedEntity.Id);
        }

        if (TreatVehicleEntity(simulatedEntity.Id, isLocalPlayerNewOwner, simulatedEntity.LockType) ||
            newerSimulationById.ContainsKey(simulatedEntity.Id))
        {
            return;
        }

        if (isLocalPlayerNewOwner)
        {
            TakeOwnership(simulatedEntity.Id, simulatedEntity.LockType, simulatedEntity.ChangesPosition);
        }
        else if (HasAnyLockType(simulatedEntity.Id))
        {
            // The server has forcibly removed this lock from the client.  This is generally fine for
            // transient locks because it is only broadcasting position.  However, exclusive locks may
            // need additional cleanup (such as a person piloting a vehicle - they need to be kicked out)
            // We can later add a forcibly removed callback but as of right now we have no use-cases for
            // forcibly removing an exclusive lock.  Just log it if it happens....

            if (HasExclusiveLock(simulatedEntity.Id))
            {
                if (IsCarriedByCreature(simulatedEntity.Id))
                {
                    // Expected: the server takes simulation of whatever is in a cell this player stops seeing, and a carried
                    // item is in the cell of the place last sent. A player may also take a camera a Stalker carries.
                    // The creature lets go of it (StalkerShinyGrabs.LockLost, StalkerCameraGrabs.LockLost).
                    Log.Info($"The server gave the exclusive lock on {simulatedEntity.Id}, held for a creature of this game that carries it, to {simulatedEntity.SessionId}; the creature drops it");
                }
                else
                {
                    Log.Warn($"The server has forcibly revoked an exclusive lock - this may cause undefined behaviour.  GUID: {simulatedEntity.Id}");
                }
            }

            StopSimulatingEntity(simulatedEntity.Id);
            // As for a drop, this can arrive before the broadcaster exists (while joining)
            if (EntityPositionBroadcaster.Instance)
            {
                EntityPositionBroadcaster.Instance.StopWatchingEntity(simulatedEntity.Id);
            }
        }

        // Avoid keeping artifacts of the entity's previous ChangesPosition state
        if (!simulatedEntity.ChangesPosition && NitroxEntity.TryGetComponentFrom(simulatedEntity.Id, out RemotelyControlled remotelyControlled))
        {
            Object.Destroy(remotelyControlled);
        }
    }

    /// <summary>
    /// Call this when the Local player is absolutely sure of taking ownership of an entity.
    /// For example, when spawning an entity, you know it's "yours" so you can take ownership of it.
    /// </summary>
    public void TakeOwnership(NitroxId entityId, SimulationLockType lockType, bool changesPosition)
    {
        if (changesPosition)
        {
            EntityPositionBroadcaster.Instance.WatchEntity(entityId);
        }

        SimulateEntity(entityId, lockType);
    }

    public void DropSimulationFrom(NitroxId entityId)
    {
        RememberChangeBeforeInitialList(entityId);
        StopSimulatingEntity(entityId);
        simulatedElsewhereIds.Remove(entityId);
        // A drop can arrive before the broadcaster exists (while joining); there is nothing to stop watching then
        if (EntityPositionBroadcaster.Instance)
        {
            EntityPositionBroadcaster.Instance.StopWatchingEntity(entityId);
        }
        MovementBroadcaster.UnregisterWatched(entityId);
        if (!NitroxEntity.TryGetObjectFrom(entityId, out GameObject gameObject))
        {
            return;
        }

        if (gameObject.TryGetComponent(out RemotelyControlled remotelyControlled))
        {
            Object.Destroy(remotelyControlled);
        }
        if (gameObject.TryGetComponent(out MapRoomCameraMovementReplicator cameraReplicator))
        {
            Object.Destroy(cameraReplicator);
        }
    }

    public bool TryGetLockType(NitroxId nitroxId, out SimulationLockType simulationLockType)
    {
        return simulatedIdsByLockType.TryGetValue(nitroxId, out simulationLockType);
    }

    public bool TreatVehicleEntity(NitroxId entityId, bool isLocalPlayerNewOwner, SimulationLockType simulationLockType)
    {
        if (!NitroxEntity.TryGetObjectFrom(entityId, out GameObject gameObject) || !IsVehicle(gameObject))
        {
            return false;
        }
        
        MovementReplicator movementReplicator = gameObject.GetComponent<MovementReplicator>();
        if (isLocalPlayerNewOwner)
        {
            if (movementReplicator)
            {
                // The copy trails the last place its holder sent by the interpolation delay; this game goes on from
                // that place, which is also the server's
                movementReplicator.MoveToLatestReceived();
                Object.Destroy(movementReplicator);
            }
            MovementBroadcaster.RegisterWatched(gameObject, entityId);
            SimulateEntity(entityId, simulationLockType);
        }
        else
        {
            if (!movementReplicator)
            {
                MovementReplicator.AddReplicatorToObject(gameObject);
            }
            MovementBroadcaster.UnregisterWatched(entityId);
            StopSimulatingEntity(entityId);
        }

        return true;
    }

    /// <summary>
    ///     Called once a vehicle or Cyclops has been spawned in this game. If this game does not simulate it, its copy
    ///     follows the movement its simulating player sends. The ownership that came with the spawn is applied before
    ///     the object exists (SpawnEntitiesProcessor, and a vehicle another player builds is announced before it is
    ///     sent), so <see cref="TreatVehicleEntity" /> found nothing to put the replicator on; without one the game drops
    ///     the holder's movement, and its stale copy was taken for the vehicle's place when this game later became the
    ///     holder.
    /// </summary>
    public void FollowHolderIfNotSimulatedHere(NitroxId entityId, GameObject gameObject)
    {
        if (!ShouldFollowHolder(HasAnyLockType(entityId), IsVehicle(gameObject), gameObject.GetComponent<MovementReplicator>()))
        {
            return;
        }
        MovementReplicator.AddReplicatorToObject(gameObject);
    }

    internal static bool ShouldFollowHolder(bool simulatedHere, bool isVehicle, bool hasReplicator) => isVehicle && !simulatedHere && !hasReplicator;

    public bool IsVehicle(GameObject gameObject)
    {
        if (gameObject.GetComponent<Vehicle>())
        {
            return true;
        }
        if (gameObject.TryGetComponent(out SubRoot subRoot) && !subRoot.isBase)
        {
            return true;
        }

        return false;
    }

    public void RegisterNewerSimulation(NitroxId entityId, SimulatedEntity simulatedEntity)
    {
        newerSimulationById[entityId] = simulatedEntity;
    }

    public void ApplyNewerSimulation(NitroxId nitroxId)
    {
        if (newerSimulationById.TryGetValue(nitroxId, out SimulatedEntity simulatedEntity))
        {
            newerSimulationById.Remove(nitroxId);
            TreatSimulatedEntity(simulatedEntity);
        }
    }

    /// <summary>
    ///     Whether the server gave this player an entity whose spawn has not ended yet.
    /// </summary>
    public bool IsAwaitingSpawn(NitroxId id) => newerSimulationById.ContainsKey(id);

    /// <summary>
    ///     Called when the spawn queue is done. What is left was given to this player but never spawned here (its parent was
    ///     missing, its spawner failed or skipped it): the server would keep sending its hits and changes here, where nobody applies them.
    /// </summary>
    public void ClearNewerSimulations()
    {
        foreach (NitroxId id in newerSimulationById.Keys)
        {
            ReportMissing(id, "spawn");
        }
        newerSimulationById.Clear();
    }
}
