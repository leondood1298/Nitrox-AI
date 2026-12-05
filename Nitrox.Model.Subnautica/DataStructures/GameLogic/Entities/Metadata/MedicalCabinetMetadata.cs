using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class MedicalCabinetMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public bool DoorOpen { get; }

    [DataMember(Order = 2)]
    public bool HasMedKit { get; }

    // In DayNightCycle.timePassed
    [DataMember(Order = 3)]
    public float TimeSpawnMedKit { get; }

    [IgnoreConstructor]
    protected MedicalCabinetMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public MedicalCabinetMetadata(bool doorOpen, bool hasMedKit, float timeSpawnMedKit)
    {
        DoorOpen = doorOpen;
        HasMedKit = hasMedKit;
        TimeSpawnMedKit = timeSpawnMedKit;
    }

    public override string ToString()
    {
        return $"[{nameof(MedicalCabinetMetadata)} DoorOpen: {DoorOpen}, HasMedKit: {HasMedKit}, TimeSpawnMedKit: {TimeSpawnMedKit}]";
    }
}
