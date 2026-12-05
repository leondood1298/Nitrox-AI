using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// To the server only, for players who join later: every client grows its copy in step by itself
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
