using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class DrillableMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float[] ChunkHealth { get; }

    [DataMember(Order = 2)]
    public float TimeLastDrilled { get; }

    [IgnoreConstructor]
    protected DrillableMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public DrillableMetadata(float[] chunkHealth, float timeLastDrilled)
    {
        ChunkHealth = chunkHealth;
        TimeLastDrilled = timeLastDrilled;
    }

    public override string ToString()
    {
        // A deposit whose Drillable.Start has not run yet has no chunk health, and protobuf reads an empty array back as null.
        string chunkHealth = ChunkHealth == null ? "null" : string.Join(",", ChunkHealth);
        return $"[DrillableMetadata ChunkHealth: {chunkHealth} TimeLastDrilled: {TimeLastDrilled}]";
    }
}
