using System;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class TeleporterActivated : Packet
{
    public string TeleporterIdentifier { get; }

    public TeleporterActivated(string teleporterIdentifier)
    {
        TeleporterIdentifier = teleporterIdentifier;
    }
}
