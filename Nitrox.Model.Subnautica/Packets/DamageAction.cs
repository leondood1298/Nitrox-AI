using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     A hit dealt in one game on a creature, a vehicle or a Cyclops that another game simulates. The server sends it to
///     the target's simulating player, the only one changing the target's health, or back to the sender when nobody
///     simulates the target.
/// </summary>
[Serializable]
public class DamageAction : Packet
{
    /// <summary>
    ///     How many times a player who couldn't apply the hit (target not loaded, or no longer simulated there) can send it
    ///     back to the server so that it reaches the current simulating player.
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
    ///     Hit position in the target's local space because the target isn't at exactly the same place for every player.
    ///     Zero means the target's position, like when no position is given to LiveMixin.TakeDamage.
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

    /// <summary>
    ///     The hit was a creature's attack, after which the game calls LiveMixin.NotifyCreatureDeathsOfCreatureAttack: a creature
    ///     it killed spawns the respawner of creatures that only come back when a creature killed them.
    /// </summary>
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
