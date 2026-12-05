using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// A rocket's time capsule (PlayerTimeCapsule); the picture stays a local screenshot
[Serializable]
[DataContract]
public class PlayerTimeCapsuleMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public string Text { get; }

    [DataMember(Order = 2)]
    public string Title { get; }

    [IgnoreConstructor]
    protected PlayerTimeCapsuleMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public PlayerTimeCapsuleMetadata(string text, string title)
    {
        Text = text;
        Title = title;
    }

    public override string ToString()
    {
        return $"[{nameof(PlayerTimeCapsuleMetadata)} Text: {Text}, Title: {Title}]";
    }
}
