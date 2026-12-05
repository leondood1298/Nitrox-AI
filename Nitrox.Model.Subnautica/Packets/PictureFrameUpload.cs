using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Kept by the server with the world, or refused with PictureFrameRefused
[Serializable]
public sealed class PictureFrameUpload : Packet
{
    public NitroxId FrameId { get; }
    public byte[] Picture { get; }

    public PictureFrameUpload(NitroxId frameId, byte[] picture)
    {
        FrameId = frameId;
        Picture = picture;
    }
}
