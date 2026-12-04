using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

/// <summary>
///     Where a new item came from (a medkit, a fruit, a fabricator, an outcrop). When several clients take from one source at once, the first gets the item.
/// </summary>
[Serializable]
[DataContract]
public class ItemSource
{
    [DataMember(Order = 1)]
    public NitroxId SourceId { get; set; }

    // The same on every client taking the same thing (e.g. a fruit's index on its plant)
    [DataMember(Order = 2)]
    public string Token { get; set; }

    [IgnoreConstructor]
    protected ItemSource()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public ItemSource(NitroxId sourceId, string token)
    {
        SourceId = sourceId;
        Token = token;
    }

    public override string ToString()
    {
        return $"[{nameof(ItemSource)} {SourceId} {Token}]";
    }
}
