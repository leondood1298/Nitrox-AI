using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     The health of a fire growing back after it was sprayed, sent by the player who simulates it to the server only:
///     every client grows its copy in step by itself, the server keeps the value for players who join later.
/// </summary>
[Serializable]
public sealed class FireRegrowth : Packet
{
    public NitroxId Id { get; }
    public float Health { get; }

    public FireRegrowth(NitroxId id, float health)
    {
        Id = id;
        Health = health;
    }
}
