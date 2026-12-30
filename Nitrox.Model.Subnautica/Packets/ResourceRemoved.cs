using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class ResourceRemoved(NitroxId id, NitroxTechType techType) : Packet
{
    public NitroxId Id { get; } = id;
    public NitroxTechType TechType { get; } = techType;
}
