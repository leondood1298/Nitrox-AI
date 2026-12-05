using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// BurryInSand.TriggerSandCoverEffect: the burrow sound and dune; whether it then lies buried is SandSharkMetadata
[Serializable]
public class SandSharkCoverStarted : Packet
{
    public NitroxId CreatureId { get; }

    // BurryInSand.burryPosition and floorAlign
    public NitroxVector3 Position { get; }

    public NitroxQuaternion Rotation { get; }

    public SandSharkCoverStarted(NitroxId creatureId, NitroxVector3 position, NitroxQuaternion rotation)
    {
        CreatureId = creatureId;
        Position = position;
        Rotation = rotation;
    }
}
