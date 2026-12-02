using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     A hit on a Cyclops' hull, as the game simulating the Cyclops took it (SubRoot.OnTakeDamage). The other games show
///     its consequences: the creature-attack and hull warnings to those aboard, the shield flash, the abandon-ship
///     countdown at zero. The health itself travels with the Cyclops' metadata.
/// </summary>
[Serializable]
public sealed class CyclopsDamaged : Packet
{
    public NitroxId Id { get; }

    /// <summary>The hull's health right after the hit.</summary>
    public float Health { get; }

    public float Damage { get; }

    /// <summary>The game's DamageType: it decides between a creature-attack and a collision warning.</summary>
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
