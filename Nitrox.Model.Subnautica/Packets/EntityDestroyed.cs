using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class EntityDestroyed : Packet
{
    public NitroxId Id { get; }

    /// <summary>
    ///     True when the entity died (LiveMixin.Kill): the receiving clients show its death before they remove it.
    /// </summary>
    public bool Killed { get; }

    public EntityDestroyed(NitroxId id, bool killed = false)
    {
        Id = id;
        Killed = killed;
    }
}
