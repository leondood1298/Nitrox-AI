using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A Stalker carrying a Scanner Room camera holds the camera's exclusive lock, the one a player controls it with. The
///     server gives the camera to any player who asks for it; the Stalker then drops it.
/// </summary>
public sealed class StalkerCameraGrabs(SimulationOwnership simulationOwnership, MapRoomCameras mapRoomCameras)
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
            simulationOwnership.SetCarriedByCreature(cameraId, false);
            stalker.Drop();
        }
    }

    internal bool MayPickUp(IStalker stalker, NitroxId cameraId)
    {
        // The local player is about to get the camera, with the same lock
        if (mapRoomCameras.HasPendingControl(cameraId))
        {
            return false;
        }
        if (simulationOwnership.HasExclusiveLock(cameraId))
        {
            Carry(stalker, cameraId);
            return true;
        }
        simulationOwnership.RequestSimulationLock(new LockRequest<StalkerCameraGrab>(cameraId, SimulationLockType.EXCLUSIVE, LockAnswered, new StalkerCameraGrab(stalker)));
        return false;
    }

    internal void Dropped(NitroxId cameraId)
    {
        if (carriersByCameraId.Remove(cameraId))
        {
            GiveLockBack(cameraId);
        }
    }

    private void LockAnswered(NitroxId cameraId, bool acquired, StalkerCameraGrab grab)
    {
        IStalker stalker = grab.Stalker;
        if (!acquired)
        {
            // A player controls the camera
            stalker.ForgetTarget();
            return;
        }
        if (!stalker.StillWantsTarget)
        {
            GiveLockBack(cameraId);
            stalker.ForgetTarget();
            return;
        }
        bool carries = false;
        try
        {
            applyingGrantedPickup = true;
            carries = stalker.PickUp();
        }
        finally
        {
            applyingGrantedPickup = false;
            // The game can still refuse: the camera went into a player's hands meanwhile, for example
            if (carries)
            {
                Carry(stalker, cameraId);
            }
            else
            {
                GiveLockBack(cameraId);
            }
        }
    }

    private void Carry(IStalker stalker, NitroxId cameraId)
    {
        carriersByCameraId[cameraId] = stalker;
        simulationOwnership.SetCarriedByCreature(cameraId, true);
        // A camera only reports its position while a player flies it
        if (EntityPositionBroadcaster.Instance)
        {
            EntityPositionBroadcaster.Instance.WatchEntity(cameraId);
        }
    }

    private void GiveLockBack(NitroxId cameraId)
    {
        simulationOwnership.SetCarriedByCreature(cameraId, false);
        // Kept if the local player controls the camera with it
        if (simulationOwnership.HasExclusiveLock(cameraId) && !mapRoomCameras.HasLocalControl(cameraId) && !mapRoomCameras.HasPendingControl(cameraId))
        {
            // Set here at once, so the next Stalker or the player asks for the exclusive lock again
            simulationOwnership.SimulateEntity(cameraId, SimulationLockType.TRANSIENT);
            simulationOwnership.RequestSimulationLock(cameraId, SimulationLockType.TRANSIENT);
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
