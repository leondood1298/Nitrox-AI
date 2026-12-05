using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// Any player may choose the target; the progress comes from the room's simulating client
[Serializable]
[DataContract]
public class MapRoomMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public NitroxTechType TypeToScan { get; }

    [DataMember(Order = 2)]
    public int NumNodesScanned { get; }

    // Counts the room's scan targets, set by the server, so requests and results for an older target can be told apart
    [DataMember(Order = 3)]
    public long Generation { get; }

    [IgnoreConstructor]
    protected MapRoomMetadata()
    {
    }

    public MapRoomMetadata(NitroxTechType typeToScan, int numNodesScanned, long generation = 0)
    {
        TypeToScan = typeToScan;
        NumNodesScanned = numNodesScanned;
        Generation = generation;
    }

    public override string ToString()
    {
        return $"[MapRoomMetadata TypeToScan: {TypeToScan} NumNodesScanned: {NumNodesScanned} Generation: {Generation}]";
    }
}
