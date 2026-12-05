using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

/// <summary>
///     The time capsule in a rocket's cockpit. The game has a single PlayerTimeCapsule scene object, which takes this id.
/// </summary>
[Serializable, DataContract]
public class PlayerTimeCapsuleEntity : Entity
{
    [IgnoreConstructor]
    protected PlayerTimeCapsuleEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public PlayerTimeCapsuleEntity(NitroxId id, NitroxId rocketId, PlayerTimeCapsuleMetadata? metadata)
    {
        Id = id;
        ParentId = rocketId;
        TechType = NitroxTechType.None;
        Metadata = metadata;
        ChildEntities = [];
    }

    /// <remarks>Used for deserialization</remarks>
    public PlayerTimeCapsuleEntity(NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities)
    {
        Id = id;
        TechType = techType;
        Metadata = metadata;
        ParentId = parentId;
        ChildEntities = childEntities;
    }

    public override string ToString()
    {
        return $"[{nameof(PlayerTimeCapsuleEntity)} {base.ToString()}]";
    }
}
