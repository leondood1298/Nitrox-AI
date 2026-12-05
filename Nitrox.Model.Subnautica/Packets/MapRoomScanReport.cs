using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

namespace Nitrox.Model.Subnautica.Packets;

// From the room's simulating client; the server adds what it knows and passes it on as a MapRoomScanSnapshot
[Serializable]
public class MapRoomScanReport : Packet
{
    public NitroxId MapRoomId { get; }

    // A report for an older target is dropped
    public long Generation { get; }

    public NitroxVector3 ScanOrigin { get; }
    public float ScanRange { get; }
    public List<MapRoomScanResultRecord> Results { get; }

    public MapRoomScanReport(NitroxId mapRoomId, long generation, NitroxVector3 scanOrigin, float scanRange, List<MapRoomScanResultRecord> results)
    {
        MapRoomId = mapRoomId;
        Generation = generation;
        ScanOrigin = scanOrigin;
        ScanRange = scanRange;
        Results = results;
    }
}
