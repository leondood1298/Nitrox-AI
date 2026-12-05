using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Chosen by the spotlight's simulating client; a null target sweeps
[Serializable]
public sealed class SpotLightTargetChanged : Packet
{
    public NitroxId SpotLightId { get; }
    public NitroxId? TargetId { get; }

    public SpotLightTargetChanged(NitroxId spotLightId, NitroxId? targetId)
    {
        SpotLightId = spotLightId;
        TargetId = targetId;
    }
}
