using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Sent when a player comes close enough to a frame and does not have its picture yet
[Serializable]
public sealed class PictureFrameImageRequest : Packet
{
    public NitroxId FrameId { get; }
    public string PictureHash { get; }

    public PictureFrameImageRequest(NitroxId frameId, string pictureHash)
    {
        FrameId = frameId;
        PictureHash = pictureHash;
    }
}
