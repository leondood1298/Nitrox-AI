using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A hit the simulating client's Cyclops took (SubRoot.OnTakeDamage), for the warnings and effects; the health travels in its metadata
[Serializable]
public sealed class CyclopsDamaged : Packet
{
    public NitroxId Id { get; }

    public float Health { get; }

    public float Damage { get; }

    // Decides between a creature-attack and a collision warning
    public int DamageType { get; }

    public NitroxVector3 Position { get; }

    public CyclopsDamaged(NitroxId id, float health, float damage, int damageType, NitroxVector3 position)
    {
        Id = id;
        Health = health;
        Damage = damage;
        DamageType = damageType;
        Position = position;
    }

    public override string ToString()
    {
        return $"[{nameof(CyclopsDamaged)} Id: {Id}, Health: {Health}, Damage: {Damage}, DamageType: {DamageType}, Position: {Position}]";
    }
}
