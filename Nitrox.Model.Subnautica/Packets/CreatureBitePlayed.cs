using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A simulated creature bit something (MeleeAttack.OnTouch); the other clients only show the pose and sound
[Serializable]
public class CreatureBitePlayed : Packet
{
    public NitroxId CreatureId { get; }

    public CreatureBitePlayed(NitroxId creatureId)
    {
        CreatureId = creatureId;
    }
}
