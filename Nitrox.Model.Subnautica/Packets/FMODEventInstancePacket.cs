using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Model.Subnautica.Packets;

// A 2D event of an entity's emitter; the receiver fades it by its distance to the entity
[Serializable]
public class FMODEventInstancePacket : FMODAssetPacket
{
    public NitroxId Id { get; }
    public bool Play { get; }

    public bool Looping { get; }

    public FMODEventInstancePacket(NitroxId id, bool play, string assetPath, NitroxVector3 position, float volume, bool looping) : base(assetPath, position, volume)
    {
        Id = id;
        Play = play;
        Looping = looping;
    }
}
