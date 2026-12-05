using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A Stalker's client takes the exclusive lock of a shiny item before carrying it, as a propulsion cannon does, and sends
///     where it is while carried and after the drop. Scanner Room cameras are left to <see cref="StalkerCameraGrabs" />.
/// </summary>
public sealed class StalkerShinyGrabs(SimulationOwnership simulationOwnership, StalkerCameraGrabs stalkerCameraGrabs)
{
    // As CollectShiny.TryPickupShinyTarget waits after going for an item a player holds
    private const float HELD_BY_PLAYER_RETRY_SECONDS = 6f;

    private readonly Dictionary<NitroxId, IStalker> carriersByItemId = [];

    // The game tries to pick the item up every frame while the Stalker is close to it
    private readonly HashSet<NitroxId> requestedItemIds = [];

    private bool applyingGrantedPickup;

    /// <returns>False if the item's lock has to be asked for first; the Stalker picks it up when granted.</returns>
    public bool MayPickUp(CollectShiny collectShiny)
    {
        GameObject target = collectShiny.shinyTarget;
        if (applyingGrantedPickup || !target)
        {
            return true;
        }
        if (target.GetComponentInParent<Player>())
        {
            // The game lets go of what its own player holds; asking first would lock an inventory item for good
            return true;
        }
        if (target.GetComponent<MapRoomCamera>())
        {
            return stalkerCameraGrabs.MayPickUp(collectShiny);
        }
        if (target.GetComponentInParent<RemotePlayerIdentifier>())
        {
            // As the game does for its own player's held item
            collectShiny.shinyTarget = null;
            collectShiny.targetPickedUp = false;
            collectShiny.timeNextFindShiny = Time.time + HELD_BY_PLAYER_RETRY_SECONDS;
            return false;
        }
        if (!target.TryGetNitroxId(out NitroxId itemId))
        {
            return true;
        }
        return MayPickUp(new GameStalker(collectShiny, target), itemId);
    }

    /// <summary>
    ///     The game makes a picked-up item kinematic with UWE.Utils.SetIsKinematic, which leaves its interpolation on; Unity
    ///     then keeps moving it back to where it lay, offset from the mouth for the whole carry.
    /// </summary>
    public void PickedUp(CollectShiny collectShiny)
    {
        GameObject target = collectShiny.shinyTarget;
        if (!collectShiny.targetPickedUp || !target || target.transform.parent != collectShiny.shinyTargetAttach ||
            !target.TryGetComponent(out Rigidbody rigidbody) || !rigidbody.isKinematic || rigidbody.interpolation == RigidbodyInterpolation.None)
        {
            return;
        }
        target.TryGetNitroxId(out NitroxId itemId);
        Log.Info($"[SSG1] ev=interpolationOff item={itemId} was={rigidbody.interpolation}");
        rigidbody.interpolation = RigidbodyInterpolation.None;
    }

    public void Dropped(CollectShiny collectShiny, GameObject target)
    {
        if (!target)
        {
            return;
        }
        if (target.GetComponent<MapRoomCamera>())
        {
            stalkerCameraGrabs.Dropped(target);
            return;
        }
        if (target.TryGetNitroxId(out NitroxId itemId))
        {
            if (carriersByItemId.ContainsKey(itemId))
            {
                LogCarry("drop", collectShiny, target);
            }
            Dropped(itemId);
        }
    }

    /// <summary>
    ///     Diagnostics [SSG1]. CollectShiny.ManagedLateUpdate moves the attach point to the mouth each frame while carrying:
    ///     far from the mouth at the drop means it did not run (lateUpdate=-1) or something moved the point afterwards.
    /// </summary>
    private static void LogCarry(string ev, CollectShiny collectShiny, GameObject item)
    {
        if (!collectShiny || !item)
        {
            return;
        }
        Transform attach = collectShiny.shinyTargetAttach;
        Transform mouth = collectShiny.mouth;
        Transform parent = item.transform.parent;
        string parentText = !parent ? "-" : parent == attach ? "attach" : parent.name;
        float attachToMouth = attach && mouth ? Vector3.Distance(attach.position, mouth.position) : -1f;
        float itemToAttach = attach ? Vector3.Distance(item.transform.position, attach.position) : -1f;
        Rigidbody rigidbody = item.GetComponent<Rigidbody>();
        string body = rigidbody ? $"kinematic={rigidbody.isKinematic} interpolation={rigidbody.interpolation}" : "kinematic=-";
        item.TryGetNitroxId(out NitroxId itemId);
        collectShiny.TryGetNitroxId(out NitroxId stalkerId);
        string remote = $"remote={(bool)item.GetComponent<RemotelyControlled>()} stalkerRemote={(bool)collectShiny.GetComponent<RemotelyControlled>()}";
        Log.Info($"[SSG1] ev={ev} item={itemId} stalker={stalkerId} pickedUp={collectShiny.targetPickedUp} lateUpdate={collectShiny.managedLateUpdateIndex} parent={parentText} attachToMouth={attachToMouth:0.00} itemToAttach={itemToAttach:0.00} {body} {remote}");
    }

    public void LockLost(NitroxId itemId)
    {
        if (carriersByItemId.TryGetValue(itemId, out IStalker stalker))
        {
            carriersByItemId.Remove(itemId);
            simulationOwnership.SetCarriedByCreature(itemId, false);
            stalker.Drop();
        }
    }

    internal bool MayPickUp(IStalker stalker, NitroxId itemId)
    {
        if (simulationOwnership.HasExclusiveLock(itemId))
        {
            Carry(stalker, itemId);
            return true;
        }
        if (requestedItemIds.Add(itemId))
        {
            simulationOwnership.RequestSimulationLock(new LockRequest<StalkerShinyGrab>(itemId, SimulationLockType.EXCLUSIVE, LockAnswered, new StalkerShinyGrab(stalker)));
        }
        return false;
    }

    internal void Dropped(NitroxId itemId)
    {
        if (carriersByItemId.Remove(itemId))
        {
            GiveLockBack(itemId);
        }
    }

    private void LockAnswered(NitroxId itemId, bool acquired, StalkerShinyGrab grab)
    {
        requestedItemIds.Remove(itemId);
        IStalker stalker = grab.Stalker;
        if (!acquired)
        {
            stalker.ForgetTarget();
            return;
        }
        if (!stalker.StillWantsTarget)
        {
            GiveLockBack(itemId);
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
            // The game can still refuse: the item went into a player's hands meanwhile, for example
            if (carries)
            {
                Carry(stalker, itemId);
            }
            else
            {
                GiveLockBack(itemId);
            }
        }
    }

    private void Carry(IStalker stalker, NitroxId itemId)
    {
        carriersByItemId[itemId] = stalker;
        simulationOwnership.SetCarriedByCreature(itemId, true);
        if (EntityPositionBroadcaster.Instance)
        {
            EntityPositionBroadcaster.Instance.WatchEntity(itemId);
        }
    }

    /// <summary>
    ///     Like a propulsion cannon's release: the lock goes back to transient and we keep sending where the item is.
    /// </summary>
    private void GiveLockBack(NitroxId itemId)
    {
        simulationOwnership.SetCarriedByCreature(itemId, false);
        if (simulationOwnership.HasExclusiveLock(itemId))
        {
            // Set here at once, so the next Stalker asks for the exclusive lock again
            simulationOwnership.SimulateEntity(itemId, SimulationLockType.TRANSIENT);
            simulationOwnership.RequestSimulationLock(itemId, SimulationLockType.TRANSIENT);
        }
    }

    // A seam for tests
    internal interface IStalker
    {
        bool StillWantsTarget { get; }

        /// <returns>Whether the Stalker carries the item now.</returns>
        bool PickUp();
        void Drop();
        void ForgetTarget();
    }

    private sealed class GameStalker(CollectShiny collectShiny, GameObject item) : IStalker
    {
        public bool StillWantsTarget => collectShiny && item && collectShiny.shinyTarget == item;

        public bool PickUp()
        {
            collectShiny.TryPickupShinyTarget();
            LogCarry("pickup", collectShiny, item);
            return StillWantsTarget && collectShiny.targetPickedUp;
        }

        public void Drop()
        {
            if (StillWantsTarget)
            {
                collectShiny.DropShinyTarget();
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
