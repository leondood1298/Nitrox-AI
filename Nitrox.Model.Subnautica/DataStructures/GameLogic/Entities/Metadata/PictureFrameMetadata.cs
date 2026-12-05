using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// Only the server sets it, when it has accepted an upload
[Serializable]
[DataContract]
public class PictureFrameMetadata : EntityMetadata
{
    // SHA-256 of the JPEG bytes the server keeps with the world
    [DataMember(Order = 1)]
    public string PictureHash { get; }

    [IgnoreConstructor]
    protected PictureFrameMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public PictureFrameMetadata(string pictureHash)
    {
        PictureHash = pictureHash;
    }

    public override string ToString()
    {
        return $"[{nameof(PictureFrameMetadata)} PictureHash: {PictureHash}]";
    }
}
