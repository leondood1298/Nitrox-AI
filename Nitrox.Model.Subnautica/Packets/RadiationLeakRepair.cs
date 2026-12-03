using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     A weld on one of the Aurora's radiation leaks. Several players can weld the same leak at once: each game sends
///     the health its weld added, the server adds the welds up, and passes each one on to the others, who add it to
///     their own copy.
/// </summary>
[Serializable]
public class RadiationLeakRepair : Packet
{
    public NitroxId Id { get; }

    public float Amount { get; }

    /// <summary>
    ///     The leak's full health (LiveMixin.maxHealth, a prefab value the server does not have).
    /// </summary>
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
