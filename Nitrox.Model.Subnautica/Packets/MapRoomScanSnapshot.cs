using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

namespace Nitrox.Model.Subnautica.Packets;

// Sent on subscribing, after a full report, and as the correction of a refused change
[Serializable]
public class MapRoomScanSnapshot : Packet
{
    public NitroxId MapRoomId { get; }
    public long Generation { get; }
    public List<MapRoomScanResultRecord> Results { get; }

    // Empty until someone reports the types, as after a server start
    public List<NitroxTechType> AvailableTypes { get; }

    public MapRoomScanSnapshot(NitroxId mapRoomId, long generation, List<MapRoomScanResultRecord> results, List<NitroxTechType> availableTypes)
    {
        MapRoomId = mapRoomId;
        Generation = generation;
        Results = results;
        AvailableTypes = availableTypes;
    }
}
