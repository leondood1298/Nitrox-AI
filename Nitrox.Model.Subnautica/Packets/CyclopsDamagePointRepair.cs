using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     A weld on a breach of a Cyclops' hull that does not close it. Several players can weld one breach at once: each
///     client sends the health its weld added, the server adds the welds up and passes each one on to the others.
/// </summary>
[Serializable]
public class CyclopsDamagePointRepair : Packet
{
    public NitroxId Id { get; }

    public float Amount { get; }

    /// <summary>
    ///     The breach's full health (LiveMixin.maxHealth, a prefab value the server does not have).
    /// </summary>
    public float MaxHealth { get; }

    public CyclopsDamagePointRepair(NitroxId id, float amount, float maxHealth)
    {
        Id = id;
        Amount = amount;
        MaxHealth = maxHealth;
    }

    public override string ToString()
    {
        return $"[{nameof(CyclopsDamagePointRepair)} Id: {Id}, Amount: {Amount}, MaxHealth: {MaxHealth}]";
    }
}
