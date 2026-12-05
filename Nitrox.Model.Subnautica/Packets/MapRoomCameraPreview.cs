using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// The last flown camera's picture for every screen, sent once when the controlling player leaves its view
[Serializable]
public class MapRoomCameraPreview(NitroxId cameraId, byte[] jpegBytes) : Packet
{
    public NitroxId CameraId { get; } = cameraId;
    public byte[] JpegBytes { get; } = jpegBytes;
}
