using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public sealed class VendingMachineUse : Packet
{
    public NitroxId Id { get; }

    public VendingMachineUse(NitroxId id)
    {
        Id = id;
    }
}
