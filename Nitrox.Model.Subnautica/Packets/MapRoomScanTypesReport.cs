using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

// From the room's simulating client: the types its screen offers to scan for
[Serializable]
public class MapRoomScanTypesReport : Packet
{
    public NitroxId MapRoomId { get; }
    public List<NitroxTechType> TechTypes { get; }

    // Lets the server add the types of resources in range the sender has not loaded
    public List<NitroxTechType> DetectableTechTypes { get; }

    public NitroxVector3 ScanOrigin { get; }
    public float ScanRange { get; }

    public MapRoomScanTypesReport(NitroxId mapRoomId, List<NitroxTechType> techTypes, List<NitroxTechType> detectableTechTypes, NitroxVector3 scanOrigin, float scanRange)
    {
        MapRoomId = mapRoomId;
        TechTypes = techTypes;
        DetectableTechTypes = detectableTechTypes;
        ScanOrigin = scanOrigin;
        ScanRange = scanRange;
    }
}
