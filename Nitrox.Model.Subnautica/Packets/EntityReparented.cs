using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class EntityReparented : Packet
{
    public NitroxId Id { get; }

    /// <summary>
    ///     Null if the entity is no longer in any parent.
    /// </summary>
    public NitroxId? NewParentId { get; }

    public EntityReparented(NitroxId id, NitroxId? newParentId)
    {
        Id = id;
        NewParentId = newParentId;
    }
}
