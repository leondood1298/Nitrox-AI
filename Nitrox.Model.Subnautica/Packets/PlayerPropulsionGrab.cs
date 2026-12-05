using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A propulsion cannon or Prawn arm grabbed or let go (null) of an object; only for the beam and glow, the object moves on its own
[Serializable]
public class PlayerPropulsionGrab : Packet
{
    public SessionId SessionId { get; }
    public NitroxId? GrabbedId { get; }

    public PlayerPropulsionGrab(SessionId sessionId, NitroxId? grabbedId)
    {
        SessionId = sessionId;
        GrabbedId = grabbedId;
    }

    public override string ToString() => $"[{nameof(PlayerPropulsionGrab)} SessionId: {SessionId}, GrabbedId: {GrabbedId}]";
}
