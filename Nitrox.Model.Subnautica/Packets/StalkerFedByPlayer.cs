using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A Stalker another client simulates ate a fish from the sender's hand; that client feeds it (MeleeAttack.TryEat, Stalker.OnFishEat)
[Serializable]
public class StalkerFedByPlayer : Packet
{
    public NitroxId StalkerId { get; }

    public NitroxId PlayerId { get; }

    // 1, 1.5 or 3 by the fish's kind (MeleeAttack.TryEat)
    public float FoodValue { get; }

    // A hero peeper's enzyme heals the Stalker's infection
    public bool HeroPeeper { get; }

    public StalkerFedByPlayer(NitroxId stalkerId, NitroxId playerId, float foodValue, bool heroPeeper)
    {
        StalkerId = stalkerId;
        PlayerId = playerId;
        FoodValue = foodValue;
        HeroPeeper = heroPeeper;
    }
}
