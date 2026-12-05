using System;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// The player came back to where they died, which removes the beacon there
[Serializable]
public sealed class DeathMarkerReached : Packet
{
    public NitroxVector3 Position { get; }

    public DeathMarkerReached(NitroxVector3 position)
    {
        Position = position;
    }
}
