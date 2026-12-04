using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A repulsion cannon shot on an object another client simulates, which alone moves it
[Serializable]
public class EntityRepulsed : Packet
{
    public NitroxId Id { get; }
    public NitroxVector3 Velocity { get; }

    public EntityRepulsed(NitroxId id, NitroxVector3 velocity)
    {
        Id = id;
        Velocity = velocity;
    }
}
