using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// The game has one time capsule, so opening it from another rocket's cockpit asks for that rocket's content
[Serializable]
public class PlayerTimeCapsuleContentRequest : Packet
{
    public NitroxId CapsuleId { get; }

    public PlayerTimeCapsuleContentRequest(NitroxId capsuleId)
    {
        CapsuleId = capsuleId;
    }
}
