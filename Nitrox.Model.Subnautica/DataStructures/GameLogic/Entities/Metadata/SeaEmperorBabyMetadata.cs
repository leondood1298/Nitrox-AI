using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// A Sea Emperor baby out of the prison (SeaEmperorBabiesSpawner); the drop count keeps it within the game's limit on any client
[Serializable, DataContract]
public class SeaEmperorBabyMetadata : CreatureMetadata
{
    [DataMember(Order = 1)]
    public float Scale { get; }

    // DropEnzymes.spawnCount and spawnLimit
    [DataMember(Order = 2)]
    public int DropCount { get; }

    [DataMember(Order = 3)]
    public int DropLimit { get; }

    [IgnoreConstructor]
    protected SeaEmperorBabyMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public SeaEmperorBabyMetadata(float scale, int dropCount, int dropLimit, float infectedAmount, float enzymeEndTime = NO_ENZYME, bool hasLeash = false,
                                  Nitrox.Model.DataStructures.Unity.NitroxVector3 leashPosition = default, bool hasSize = false, float size = 0f,
                                  float health = UNKNOWN_HEALTH, float tempDamage = 0f)
        : base(infectedAmount, enzymeEndTime, hasLeash, leashPosition, hasSize, size, health, tempDamage)
    {
        Scale = scale;
        DropCount = dropCount;
        DropLimit = dropLimit;
    }

    public override string ToString()
    {
        return $"[{nameof(SeaEmperorBabyMetadata)} Scale: {Scale}, DropCount: {DropCount}, DropLimit: {DropLimit}, {base.ToString()}]";
    }
}
