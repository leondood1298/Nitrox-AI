using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class SimulationOwnership(IMultiplayerSession multiplayerSession, IPacketSender packetSender)
{
    private readonly IMultiplayerSession multiplayerSession = multiplayerSession;
    private readonly IPacketSender packetSender = packetSender;
    private readonly Dictionary<NitroxId, SimulationLockType> simulatedIdsByLockType = [];
    private readonly Dictionary<NitroxId, LockRequestBase> lockRequestsById = [];

    private readonly Dictionary<NitroxId, SimulatedEntity> newerSimulationById = [];

    private readonly HashSet<NitroxId> exclusivelyHeldElsewhereIds = [];

    // A RemotelyControlled is only added once a position arrives, and a creature that stays still sends none
    private readonly HashSet<NitroxId> simulatedElsewhereIds = [];

    // The initial sync's list was made before these changes
    private readonly HashSet<NitroxId> changedBeforeInitialList = [];

    private bool initialListApplied;

    // The entity's id, and whether the local player simulates it now
    public event System.Action<NitroxId, bool>? SimulationChanged;

    // Held for a local creature that carries them (a Stalker with an item or a Scanner Room camera in its mouth)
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

    public bool IsSimulatedByAnotherPlayer(NitroxId id)
    {
        return id != null && simulatedElsewhereIds.Contains(id);
    }

    internal static bool IsAnotherPlayersSimulation(bool isLocalPlayer, SessionId sessionId) => !isLocalPlayer && sessionId.IsPlayer;

    public bool MayBeTakenByHand(GameObject item)
    {
        // A Scanner Room camera's exclusive lock is how a player controls it; MapRoomCameras says who may take it
        return item.GetComponent<MapRoomCamera>() || !item.TryGetNitroxId(out NitroxId id) || !IsHeldExclusivelyByAnotherPlayer(id);
    }

    // False once the session has ended while the game is still being torn down
    private bool HasSession => multiplayerSession.Reservation != null;

    public void RequestSimulationLock(NitroxId id, SimulationLockType lockType)
    {
        if (!HasSession)
        {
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
            // The other clients hear of it from the server, we only from this answer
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
    ///     Skips an entry of the initial sync's list whose simulation the server changed while we were loading.
    /// </summary>
    public void TreatInitialSimulatedEntity(SimulatedEntity simulatedEntity)
    {
        if (!changedBeforeInitialList.Contains(simulatedEntity.Id))
        {
            Apply(simulatedEntity);
        }
    }

    public void InitialListApplied()
    {
        initialListApplied = true;
        changedBeforeInitialList.Clear();
    }

    /// <summary>
    ///     An entity given to the local player whose object does not exist here is reported missing at once, unless it may
    ///     still come out of the spawn queue (<see cref="ClearNewerSimulations" />).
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
    ///     Tells the server that an entity's object does not exist here; it passes the lock on and sends the entity again.
    /// </summary>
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

    public int TakeMissingReportCount()
    {
        int count = missingReports;
        missingReports = 0;
        return count;
    }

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
        // Kicked while entities are still being spawned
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

        bool postponedTreatment = newerSimulationById.ContainsKey(simulatedEntity.Id);

        if (isLocalPlayerNewOwner)
        {
            if (postponedTreatment)
            {
                // Replace with the newest grant but still need to wait for it to exist to apply ownership
                newerSimulationById[simulatedEntity.Id] = simulatedEntity;
                return;
            }
            TakeOwnership(simulatedEntity.Id, simulatedEntity.LockType, simulatedEntity.ChangesPosition);
        }
        else
        {
            if (!NitroxEntity.TryGetObjectFrom(simulatedEntity.Id, out GameObject gameObject) || postponedTreatment)
            {
                // Replace with the newest grant in case the entity is still waiting to be spawned
                newerSimulationById[simulatedEntity.Id] = simulatedEntity;
            }

            if (TreatVehicleEntity(simulatedEntity.Id, gameObject, false, simulatedEntity.LockType))
            {
                return;
            }

            if (HasAnyLockType(simulatedEntity.Id))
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
                        // Expected: the creature lets go of it (StalkerShinyGrabs.LockLost, StalkerCameraGrabs.LockLost)
                        Log.Info($"The server gave the exclusive lock on {simulatedEntity.Id}, held for a creature of this game that carries it, to {simulatedEntity.SessionId}; the creature drops it");
                    }
                    else
                    {
                        Log.Warn($"The server has forcibly revoked an exclusive lock on {simulatedEntity.Id}, this may cause undefined behaviour.");
                    }
                }

                StopSimulatingEntity(simulatedEntity.Id);
                if (EntityPositionBroadcaster.Instance)
                {
                    EntityPositionBroadcaster.Instance.StopWatchingEntity(simulatedEntity.Id);
                }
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
        if (TreatVehicleEntity(entityId, true, lockType))
        {
            return;
        }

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
        // A drop can arrive before the broadcaster exists (while joining)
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
        return NitroxEntity.TryGetObjectFrom(entityId, out GameObject gameObject) && TreatVehicleEntity(entityId, gameObject, isLocalPlayerNewOwner, simulationLockType);
    }

    public bool TreatVehicleEntity(NitroxId entityId, GameObject gameObject, bool isLocalPlayerNewOwner, SimulationLockType simulationLockType)
    {
        if (!gameObject || !IsVehicle(gameObject))
        {
            return false;
        }

        MovementReplicator movementReplicator = gameObject.GetComponent<MovementReplicator>();
        if (isLocalPlayerNewOwner)
        {
            if (movementReplicator)
            {
                // The copy trails the last received place by the interpolation delay; we go on from that place, which is also the server's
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
    ///     The ownership that came with the spawn was applied before the object existed (<see cref="TreatVehicleEntity" />).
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

    // Other players' entities without an object here are kept there too
    public bool IsAwaitingSpawn(NitroxId id) => newerSimulationById.TryGetValue(id, out SimulatedEntity pending) && IsGivenToLocalPlayer(pending);

    private bool IsGivenToLocalPlayer(SimulatedEntity pending) => HasSession && IsLocalPlayer(pending.SessionId);

    /// <summary>
    ///     Called when the spawn queue is done. What is left was given to the local player but never spawned here, or was
    ///     made outside the queue (a bench's seat).
    /// </summary>
    public void ClearNewerSimulations()
    {
        List<SimulatedEntity> left = [.. newerSimulationById.Values.Where(IsGivenToLocalPlayer)];
        newerSimulationById.Clear();
        foreach (SimulatedEntity pending in left)
        {
            if (NitroxEntity.TryGetObjectFrom(pending.Id, out _))
            {
                TreatSimulatedEntity(pending);
            }
            else
            {
                ReportMissing(pending.Id, "spawn");
            }
        }
    }
}
