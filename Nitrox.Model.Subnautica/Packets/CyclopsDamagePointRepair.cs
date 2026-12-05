using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A weld that does not close a Cyclops hull breach; the server adds up the welds of several players
[Serializable]
public class CyclopsDamagePointRepair : Packet
{
    public NitroxId Id { get; }

    public float Amount { get; }

    // LiveMixin.maxHealth, a prefab value the server does not have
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
