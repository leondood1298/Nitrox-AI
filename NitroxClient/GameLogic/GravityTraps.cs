using Nitrox.Model.DataStructures;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Only the client simulating a gravity trap pulls; it takes over what it pulls, so their positions are broadcast.
/// </summary>
public class GravityTraps
{
    private readonly SimulationOwnership simulationOwnership;

    public GravityTraps(SimulationOwnership simulationOwnership)
    {
        this.simulationOwnership = simulationOwnership;
    }

    public bool MayAttract(Gravsphere gravsphere, Collider collider)
    {
        if (!Simulates(gravsphere))
        {
            return false;
        }
        Rigidbody rigidbody = collider ? UWE.Utils.GetComponentInHierarchy<Rigidbody>(collider.gameObject) : null;
        if (!rigidbody)
        {
            return true;
        }
        NitroxEntity entity = rigidbody.GetComponentInParent<NitroxEntity>();
        if (!entity || simulationOwnership.HasAnyLockType(entity.Id))
        {
            return true;
        }
        // Held by another player's propulsion cannon or a Stalker they simulate
        if (simulationOwnership.IsHeldExclusivelyByAnotherPlayer(entity.Id))
        {
            return false;
        }
        simulationOwnership.RequestSimulationLock(entity.Id, SimulationLockType.TRANSIENT);
        return true;
    }

    // A client that stopped simulating the trap lets go of what it held
    public void Pulling(Gravsphere gravsphere)
    {
        if (gravsphere.attractableList.Count > 0 && !Simulates(gravsphere))
        {
            gravsphere.ClearAll();
        }
    }

    private bool Simulates(Gravsphere gravsphere)
    {
        // A trap without an id yet was just thrown here
        return !gravsphere.TryGetNitroxId(out NitroxId id) || simulationOwnership.HasAnyLockType(id);
    }
}
