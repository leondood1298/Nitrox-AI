using System;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class ResourceDiscovered(TrackedResource resource) : Packet
{
    public TrackedResource Resource { get; } = resource;
}
