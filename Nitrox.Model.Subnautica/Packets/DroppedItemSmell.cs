using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Pickupable.Drop adds a Smell; a Stalker, maybe simulated elsewhere, befriends whoever it smells of (Stalker.OnShinyPickUp)
[Serializable]
public class DroppedItemSmell : Packet
{
    public NitroxId ItemId { get; }

    public NitroxId PlayerId { get; }

    public float Strength { get; }

    // Strength lost per second
    public float Falloff { get; }

    public DroppedItemSmell(NitroxId itemId, NitroxId playerId, float strength, float falloff)
    {
        ItemId = itemId;
        PlayerId = playerId;
        Strength = strength;
        Falloff = falloff;
    }
}
