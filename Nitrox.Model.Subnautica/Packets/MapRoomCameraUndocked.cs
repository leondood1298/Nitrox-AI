using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Sent by the camera's simulating client, or by the server when anyone picks up a docked camera
[Serializable]
public class MapRoomCameraUndocked(NitroxId cameraId, NitroxId mapRoomId) : Packet
{
    public NitroxId CameraId { get; } = cameraId;
    public NitroxId MapRoomId { get; } = mapRoomId;
}
