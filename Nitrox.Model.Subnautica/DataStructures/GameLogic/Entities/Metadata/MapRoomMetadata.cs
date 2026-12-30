using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class MapRoomMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public NitroxTechType TypeToScan { get; }

    /// <summary>
    ///     Game time at which the scan was started. A room reveals its results one by one at a fixed interval, so this tells how many are revealed.
    /// </summary>
    [DataMember(Order = 2)]
    public float StartTime { get; }

    [IgnoreConstructor]
    protected MapRoomMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public MapRoomMetadata(NitroxTechType typeToScan, float startTime)
    {
        TypeToScan = typeToScan;
        StartTime = startTime;
    }

    public override string ToString()
    {
        return $"[{nameof(MapRoomMetadata)} TypeToScan: {TypeToScan}, StartTime: {StartTime}]";
    }
}
