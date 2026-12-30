using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A Stalker's client takes a Scanner Room camera over with its exclusive lock and goes back to a transient one at once,
///     so that any player can still take control of the camera. The Stalker then drops it.
/// </summary>
public sealed class StalkerCameraGrabs(SimulationOwnership simulationOwnership)
{
    private readonly Dictionary<NitroxId, IStalker> carriersByCameraId = [];

    private bool applyingGrantedPickup;

    /// <returns>False if it is a camera whose lock has to be asked for first; the Stalker picks it up when granted.</returns>
    public bool MayPickUp(CollectShiny collectShiny)
    {
        if (applyingGrantedPickup || !collectShiny.shinyTarget || !collectShiny.shinyTarget.TryGetComponent(out MapRoomCamera camera) || !camera.TryGetNitroxId(out NitroxId cameraId))
        {
            return true;
        }
        return MayPickUp(new GameStalker(collectShiny, camera.gameObject), cameraId);
    }

    public void Dropped(GameObject target)
    {
        if (target && target.TryGetComponent(out MapRoomCamera camera) && camera.TryGetNitroxId(out NitroxId cameraId))
        {
            Dropped(cameraId);
        }
    }

    public void LockLost(NitroxId cameraId)
    {
        if (carriersByCameraId.TryGetValue(cameraId, out IStalker stalker))
        {
            carriersByCameraId.Remove(cameraId);
            stalker.Drop();
        }
    }

    internal bool MayPickUp(IStalker stalker, NitroxId cameraId)
    {
        // The local player controls it. As in the game, that does not stop the Stalker
        if (simulationOwnership.HasExclusiveLock(cameraId))
        {
            Carry(stalker, cameraId);
            return true;
        }
        // The game tries every frame while the Stalker is close to the camera
        if (!simulationOwnership.IsLockRequested(cameraId))
        {
            simulationOwnership.RequestSimulationLock(new LockRequest<StalkerCameraGrab>(cameraId, SimulationLockType.EXCLUSIVE, LockAnswered, new StalkerCameraGrab(stalker)));
        }
        return false;
    }

    internal void Dropped(NitroxId cameraId) => carriersByCameraId.Remove(cameraId);

    private void LockAnswered(NitroxId cameraId, bool acquired, StalkerCameraGrab grab)
    {
        IStalker stalker = grab.Stalker;
        if (!acquired)
        {
            // Another player controls the camera
            stalker.ForgetTarget();
            return;
        }

        // Set here at once, so that the local player asks for the exclusive lock again before taking control
        simulationOwnership.SimulateEntity(cameraId, SimulationLockType.TRANSIENT);
        simulationOwnership.RequestSimulationLock(cameraId, SimulationLockType.TRANSIENT);
        if (!stalker.StillWantsTarget)
        {
            stalker.ForgetTarget();
            return;
        }

        try
        {
            applyingGrantedPickup = true;
            // The game can still refuse: the camera went into a player's hands meanwhile, for example
            if (stalker.PickUp())
            {
                Carry(stalker, cameraId);
            }
        }
        finally
        {
            applyingGrantedPickup = false;
        }
    }

    private void Carry(IStalker stalker, NitroxId cameraId)
    {
        carriersByCameraId[cameraId] = stalker;
        // A camera only reports its position while a player controls it
        if (EntityPositionBroadcaster.Instance)
        {
            EntityPositionBroadcaster.Instance.WatchEntity(cameraId);
        }
    }

    // A seam for tests
    internal interface IStalker
    {
        bool StillWantsTarget { get; }

        /// <returns>Whether the Stalker carries the camera now.</returns>
        bool PickUp();
        void Drop();
        void ForgetTarget();
    }

    private sealed class GameStalker(CollectShiny collectShiny, GameObject camera) : IStalker
    {
        public bool StillWantsTarget => collectShiny && camera && collectShiny.shinyTarget == camera;

        public bool PickUp()
        {
            collectShiny.TryPickupShinyTarget();
            return StillWantsTarget && collectShiny.targetPickedUp;
        }

        public void Drop()
        {
            if (StillWantsTarget)
            {
                collectShiny.DropShinyTarget(camera);
            }
        }

        public void ForgetTarget()
        {
            if (StillWantsTarget)
            {
                collectShiny.shinyTarget = null;
                collectShiny.targetPickedUp = false;
            }
        }
    }
}
