using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Carries the lid state rather than a toggle, so a client that missed a change does not stay inverted
[Serializable]
public sealed class SmallStorageLidChanged : Packet
{
    public NitroxId Id { get; }
    public bool Open { get; }

    public SmallStorageLidChanged(NitroxId id, bool open)
    {
        Id = id;
        Open = open;
    }
}
