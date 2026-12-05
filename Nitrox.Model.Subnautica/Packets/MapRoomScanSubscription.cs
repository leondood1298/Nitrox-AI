using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Starts or stops receiving a Scanner Room's results; a start is answered with a MapRoomScanSnapshot
[Serializable]
public class MapRoomScanSubscription(NitroxId mapRoomId, bool subscribed) : Packet
{
    public NitroxId MapRoomId { get; } = mapRoomId;
    public bool Subscribed { get; } = subscribed;
}
