using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Sent once the player has the camera's exclusive lock and when they leave its view; also by the server when control ends otherwise
[Serializable]
public class MapRoomCameraControlChanged(NitroxId cameraId, SessionId sessionId, bool isControlling) : Packet
{
    public NitroxId CameraId { get; } = cameraId;
    public SessionId SessionId { get; } = sessionId;
    public bool IsControlling { get; } = isControlling;
}
