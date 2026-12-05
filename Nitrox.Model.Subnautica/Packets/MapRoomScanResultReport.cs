using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

namespace Nitrox.Model.Subnautica.Packets;

// From the room's simulating client when its scan finds or loses a resource
[Serializable]
public class MapRoomScanResultReport : Packet
{
    public NitroxId MapRoomId { get; }
    public long Generation { get; }
    public MapRoomScanResultRecord Result { get; }
    public bool Removed { get; }

    // False when the sender merely unloaded it; only the server knows whether an unloaded resource still exists
    public bool IsRangeExit { get; }

    public NitroxVector3 ScanOrigin { get; }
    public float ScanRange { get; }

    public MapRoomScanResultReport(NitroxId mapRoomId, long generation, MapRoomScanResultRecord result, bool removed, bool isRangeExit, NitroxVector3 scanOrigin,
        float scanRange)
    {
        MapRoomId = mapRoomId;
        Generation = generation;
        Result = result;
        Removed = removed;
        IsRangeExit = isRangeExit;
        ScanOrigin = scanOrigin;
        ScanRange = scanRange;
    }
}
