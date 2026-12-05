using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     A hit on a target another client simulates; sent to the simulating client, or back to the sender when nobody simulates it.
/// </summary>
[Serializable]
public class DamageAction : Packet
{
    /// <summary>
    ///     How many times a client that couldn't apply the hit can send it back to reach the current simulating client.
    /// </summary>
    public const byte MAX_HOPS = 2;

    public NitroxId TargetId { get; }

    /// <summary>
    ///     Damage before DamageSystem.CalculateDamage, which the receiver runs again through LiveMixin.TakeDamage.
    ///     Can be the sum of several hits of the same type dealt within a short time.
    /// </summary>
    public float OriginalDamage { get; }

    public DamageType Type { get; }

    /// <summary>
    ///     In the target's local space, as it is not at the same place on every client. Zero means the target's position.
    /// </summary>
    public NitroxVector3 LocalPosition { get; }

    /// <summary>
    ///     Id of the object given as dealer to LiveMixin.TakeDamage (the player, a creature, a vehicle, a thrown object), if it has one.
    /// </summary>
    public Optional<NitroxId> DealerId { get; }

    /// <summary>
    ///     Times this hit was sent back to the server by a player who couldn't apply it, see <see cref="MAX_HOPS" />.
    /// </summary>
    public byte Hops { get; }

    // The game then calls LiveMixin.NotifyCreatureDeathsOfCreatureAttack, which spawns a killed creature's respawner
    public bool ByCreatureAttack { get; }

    public DamageAction(NitroxId targetId, float originalDamage, DamageType type, NitroxVector3 localPosition, Optional<NitroxId> dealerId, byte hops, bool byCreatureAttack)
    {
        TargetId = targetId;
        OriginalDamage = originalDamage;
        Type = type;
        LocalPosition = localPosition;
        DealerId = dealerId;
        Hops = hops;
        ByCreatureAttack = byCreatureAttack;
    }
}
