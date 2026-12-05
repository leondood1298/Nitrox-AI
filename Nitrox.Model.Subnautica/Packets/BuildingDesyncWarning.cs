using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A base operation was refused; carries the operation every base is at
[Serializable]
public sealed class BuildingDesyncWarning : Packet
{
    public Dictionary<NitroxId, int> Operations { get; }

    public NitroxId? BaseId { get; }

    public BuildingDesyncWarning(Dictionary<NitroxId, int> operations, NitroxId? baseId)
    {
        Operations = operations;
        BaseId = baseId;
    }
}
