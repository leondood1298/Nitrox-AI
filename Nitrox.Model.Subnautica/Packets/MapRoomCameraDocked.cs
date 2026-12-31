using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public sealed class MapRoomCameraDocked(NitroxId cameraId, NitroxId dockId) : Packet
{
    public NitroxId CameraId { get; } = cameraId;
    public NitroxId DockId { get; } = dockId;
}
