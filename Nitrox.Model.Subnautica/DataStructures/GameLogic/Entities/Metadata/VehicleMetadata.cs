using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable, DataContract]
[ProtoInclude(50, typeof(SeamothMetadata))]
[ProtoInclude(60, typeof(ExosuitMetadata))]
public abstract class VehicleMetadata : NamedColoredMetadata
{
    [DataMember(Order = 1)]
    public float Health { get; init; }

    [DataMember(Order = 2)]
    public bool InPrecursor { get; init; }

    // Counts renames and recolours, so the server can tell a rename from a simulating client's report with the former name
    [DataMember(Order = 3)]
    public int NameVersion { get; init; }

    // The game's DamageType of the last hit: the other players' copies show a loss of health as that kind of hit
    [DataMember(Order = 4)]
    public int LastHitType { get; init; }

    [IgnoreConstructor]
    protected VehicleMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public VehicleMetadata(float health, bool inPrecusor, string name, NitroxVector3[] colors, int nameVersion, int lastHitType = 0) : base(name, colors)
    {
        Health = health;
        InPrecursor = inPrecusor;
        NameVersion = nameVersion;
        LastHitType = lastHitType;
    }

    public override string ToString()
    {
        return $"[{nameof(VehicleMetadata)} Health: {Health}, InPrecursor: {InPrecursor}, NameVersion: {NameVersion}, LastHitType: {LastHitType}, {base.ToString()}]";
    }
}
