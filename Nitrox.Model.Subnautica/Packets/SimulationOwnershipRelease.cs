using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Sent for an entity the client was given to simulate, or keeps receiving movement for, but has no object for
[Serializable]
public sealed class SimulationOwnershipRelease : Packet
{
    public NitroxId Id { get; }

    public SimulationOwnershipRelease(NitroxId id)
    {
        Id = id;
    }
}
