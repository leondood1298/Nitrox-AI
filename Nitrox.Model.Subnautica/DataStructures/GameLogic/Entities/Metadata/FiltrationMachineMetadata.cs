using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// FiltrationMachine.timeRemainingWater and timeRemainingSalt
[Serializable]
[DataContract]
public class FiltrationMachineMetadata : EntityMetadata
{
    // A stopped timer (FiltrationMachine's constructor and UpdateFiltering)
    public const float IDLE = -1f;

    // Start values in FiltrationMachine.TryFilterWater and TryFilterSalt
    public const float WATER_SECONDS = 840f;

    public const float SALT_SECONDS = 420f;

    [DataMember(Order = 1)]
    public float TimeRemainingWater { get; }

    [DataMember(Order = 2)]
    public float TimeRemainingSalt { get; }

    [IgnoreConstructor]
    protected FiltrationMachineMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public FiltrationMachineMetadata(float timeRemainingWater, float timeRemainingSalt)
    {
        TimeRemainingWater = timeRemainingWater;
        TimeRemainingSalt = timeRemainingSalt;
    }

    public override string ToString()
    {
        return $"[{nameof(FiltrationMachineMetadata)} TimeRemainingWater: {TimeRemainingWater}, TimeRemainingSalt: {TimeRemainingSalt}]";
    }
}
