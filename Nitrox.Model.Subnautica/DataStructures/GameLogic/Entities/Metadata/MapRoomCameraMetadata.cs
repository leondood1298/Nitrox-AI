using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class MapRoomCameraMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public int CameraNumber { get; }

    [DataMember(Order = 2)]
    public bool LightOn { get; }

    [IgnoreConstructor]
    protected MapRoomCameraMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public MapRoomCameraMetadata(int cameraNumber, bool lightOn)
    {
        CameraNumber = cameraNumber;
        LightOn = lightOn;
    }

    public override string ToString()
    {
        return $"[{nameof(MapRoomCameraMetadata)} CameraNumber: {CameraNumber}, LightOn: {LightOn}]";
    }
}
