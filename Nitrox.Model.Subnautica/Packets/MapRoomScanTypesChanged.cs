using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

// To a Scanner Room's subscribers when the types it offers to scan for changed
[Serializable]
public class MapRoomScanTypesChanged : Packet
{
    public NitroxId MapRoomId { get; }
    public List<NitroxTechType> TechTypes { get; }

    public MapRoomScanTypesChanged(NitroxId mapRoomId, List<NitroxTechType> techTypes)
    {
        MapRoomId = mapRoomId;
        TechTypes = techTypes;
    }
}
