using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// For a creature with no other lasting state; also sent when a creature's infection or enzyme changes
[Serializable, DataContract]
public class CreatureInfectionMetadata : CreatureMetadata
{
    [IgnoreConstructor]
    protected CreatureInfectionMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public CreatureInfectionMetadata(float infectedAmount, float enzymeEndTime = NO_ENZYME, bool hasLeash = false, Nitrox.Model.DataStructures.Unity.NitroxVector3 leashPosition = default,
                                     bool hasSize = false, float size = 0f, float health = UNKNOWN_HEALTH, float tempDamage = 0f)
        : base(infectedAmount, enzymeEndTime, hasLeash, leashPosition, hasSize, size, health, tempDamage)
    {
    }

    public override string ToString()
    {
        return $"[{nameof(CreatureInfectionMetadata)} {base.ToString()}]";
    }
}
