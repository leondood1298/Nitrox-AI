using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

// Without a PrefabIdentifier, named by its index among the pod's RegeneratePowerSource components (inactive ones included)
[Serializable, DataContract]
public class EscapePodPowerCellEntity : GlobalRootEntity
{
    [DataMember(Order = 1)]
    public int CellIndex { get; set; }

    [IgnoreConstructor]
    protected EscapePodPowerCellEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public EscapePodPowerCellEntity(NitroxId id, int cellIndex, NitroxId podId)
    {
        Id = id;
        CellIndex = cellIndex;
        ParentId = podId;
        TechType = NitroxTechType.None;
        SpawnedByServer = true;
        Transform = new();
        ChildEntities = [];
    }

    /// <remarks>Used for deserialization</remarks>
    public EscapePodPowerCellEntity(int cellIndex, NitroxTransform transform, int level, string classId, bool spawnedByServer, NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities) :
        base(transform, level, classId, spawnedByServer, id, techType, metadata, parentId, childEntities)
    {
        CellIndex = cellIndex;
    }

    public override string ToString()
    {
        return $"[EscapePodPowerCellEntity CellIndex: {CellIndex} {base.ToString()}]";
    }
}
