using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Sent by a player whose game has no object for an entity that the server gave it to simulate, or whose movement the
///     server keeps sending it. The server then gives the simulation to someone else and sends the entity again if the player
///     sees its cell.
/// </summary>
[Serializable]
public sealed class SimulationOwnershipRelease : Packet
{
    public NitroxId Id { get; }

    public SimulationOwnershipRelease(NitroxId id)
    {
        Id = id;
    }
}
