using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// Also holds the laser cut state (Sealed), as an entity has one metadata slot; the item inside is a child entity
[Serializable]
[DataContract]
public class SupplyCrateMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public bool Open { get; }

    [DataMember(Order = 2)]
    public bool Sealed { get; }

    [DataMember(Order = 3)]
    public float OpenedAmount { get; }

    [IgnoreConstructor]
    protected SupplyCrateMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public SupplyCrateMetadata(bool open, bool @sealed, float openedAmount)
    {
        Open = open;
        Sealed = @sealed;
        OpenedAmount = openedAmount;
    }

    public override string ToString()
    {
        return $"[{nameof(SupplyCrateMetadata)} Open: {Open}, Sealed: {Sealed}, OpenedAmount: {OpenedAmount}]";
    }
}
