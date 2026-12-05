using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Sent by the camera's simulating client; the server makes the camera a child of the room
[Serializable]
public class MapRoomCameraDocked(NitroxId cameraId, NitroxId mapRoomId, int dockingIndex) : Packet
{
    public NitroxId CameraId { get; } = cameraId;
    public NitroxId MapRoomId { get; } = mapRoomId;
    public int DockingIndex { get; } = dockingIndex;
}
