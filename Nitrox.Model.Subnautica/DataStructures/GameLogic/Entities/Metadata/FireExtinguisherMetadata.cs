using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// FireExtinguisher.fuel; on a wall holder, FireExtinguisherHolderMetadata keeps it instead
[Serializable]
[DataContract]
public class FireExtinguisherMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float Fuel { get; }

    [IgnoreConstructor]
    protected FireExtinguisherMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public FireExtinguisherMetadata(float fuel)
    {
        Fuel = fuel;
    }

    public override string ToString()
    {
        return $"[{nameof(FireExtinguisherMetadata)} Fuel: {Fuel}]";
    }
}
