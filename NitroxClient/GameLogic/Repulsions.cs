using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A repulsion shot on an object another client simulates is handed to that client (<see cref="EntityRepulsed" />).
/// </summary>
public class Repulsions
{
    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;

    public Repulsions(IPacketSender packetSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
    }

    public void Shot(Rigidbody rigidbody, Vector3 velocity)
    {
        if (!rigidbody)
        {
            return;
        }
        NitroxEntity entity = rigidbody.GetComponentInParent<NitroxEntity>();
        if (!entity || simulationOwnership.HasAnyLockType(entity.Id))
        {
            return;
        }
        packetSender.Send(new EntityRepulsed(entity.Id, velocity.ToDto()));
    }

    public void Repulsed(NitroxId id, Vector3 velocity)
    {
        if (!simulationOwnership.HasAnyLockType(id) || !NitroxEntity.TryGetObjectFrom(id, out GameObject gameObject) || !gameObject.TryGetComponent(out Rigidbody rigidbody))
        {
            return;
        }
        // As RepulsionCannon.ShootObject does
        UWE.Utils.SetIsKinematicAndUpdateInterpolation(rigidbody, false);
        rigidbody.velocity = velocity;
    }
}
