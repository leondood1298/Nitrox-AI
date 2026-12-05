using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// The server did not keep an uploaded picture; the other players never see it
[Serializable]
public sealed class PictureFrameRefused : Packet
{
    public NitroxId FrameId { get; }
    public PictureFrameRefusal Reason { get; }

    // In bytes: of one picture, or what is left of the world's room for pictures
    public long Limit { get; }

    public PictureFrameRefused(NitroxId frameId, PictureFrameRefusal reason, long limit)
    {
        FrameId = frameId;
        Reason = reason;
        Limit = limit;
    }
}

public enum PictureFrameRefusal
{
    // Unknown to the server, or not a picture frame
    NO_FRAME,

    TOO_LARGE,

    WORLD_FULL
}
