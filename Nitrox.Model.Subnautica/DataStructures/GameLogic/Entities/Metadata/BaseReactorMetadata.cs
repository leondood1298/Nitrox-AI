using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class BaseReactorMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float Power { get; }

    [DataMember(Order = 2)]
    public float ToConsume { get; }

    [IgnoreConstructor]
    protected BaseReactorMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public BaseReactorMetadata(float power, float toConsume)
    {
        Power = power;
        ToConsume = toConsume;
    }

    public override string ToString()
    {
        return $"[{nameof(BaseReactorMetadata)} {nameof(Power)}: {Power}, {nameof(ToConsume)}: {ToConsume}]";
    }
}
