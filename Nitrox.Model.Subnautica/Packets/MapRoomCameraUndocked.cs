using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public sealed class MapRoomCameraUndocked(NitroxId cameraId) : Packet
{
    public NitroxId CameraId { get; } = cameraId;
}
