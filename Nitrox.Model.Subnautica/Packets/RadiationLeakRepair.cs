using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A weld on an Aurora radiation leak; the server adds up the welds of several players
[Serializable]
public class RadiationLeakRepair : Packet
{
    public NitroxId Id { get; }

    public float Amount { get; }

    // LiveMixin.maxHealth, a prefab value the server does not have
    public float MaxHealth { get; }

    public RadiationLeakRepair(NitroxId id, float amount, float maxHealth)
    {
        Id = id;
        Amount = amount;
        MaxHealth = maxHealth;
    }

    public override string ToString()
    {
        return $"[{nameof(RadiationLeakRepair)} Id: {Id}, Amount: {Amount}, MaxHealth: {MaxHealth}]";
    }
}
